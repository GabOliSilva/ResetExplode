using System.Management;

namespace ResetExplode;

/// <summary>
/// Enumeração WMI com descarte garantido: a coleção de resultados e cada
/// ManagementObject (wrapper COM) são descartados ao avançar, ao sair com
/// break/return ou ao abandonar a enumeração. Antes, cada consulta vazava
/// a coleção e todos os objetos até o coletor passar. Quem consome só pode
/// ler valores durante a iteração — nunca guardar o objeto para depois.
/// O laço de descarte em si vive em WmiEnumeration, testado sem WMI (C-40);
/// aqui ficam o timeout e o descarte da coleção.
/// </summary>
internal static class WmiQuery
{
    internal static IEnumerable<ManagementObject> Objects(ManagementObjectSearcher searcher)
    {
        // Provedor WMI travado (disco/driver problemático, justamente
        // o PC que o app diagnostica) prendia a página em "lendo..."
        // para sempre: sem timeout, o Get() nunca voltava e a trava
        // de ocupado da página nunca limpava. Um ponto só cobre
        // todas as consultas; a falha vira exceção já tratada.
        searcher.Options.Timeout = TimeSpan.FromSeconds(10);
        using ManagementObjectCollection results = searcher.Get();
        foreach (ManagementObject objeto in WmiEnumeration.WithDisposal(
                     results.Cast<ManagementObject>(), static o => o.Dispose()))
        {
            yield return objeto;
        }
    }
}

/// <summary>Veredito de três estados de uma consulta WMI (MF-PROVEDOR-TRES-ESTADOS).</summary>
public enum WmiOutcome
{
    /// <summary>Consulta respondeu com pelo menos uma instância.</summary>
    Ok,
    /// <summary>Ausência provada: classe/namespace inexistente nesta máquina, ou consulta sem erro e zero instâncias. Não é falha.</summary>
    Ausente,
    /// <summary>Falha real do provedor (acesso negado, provedor quebrado, timeout, exceção inesperada).</summary>
    Falha,
}

/// <summary>
/// Classificação pura código × veredito das consultas WMI. Antes, "classe
/// que não existe neste PC" e "provedor falhou" caíam no mesmo erro/null
/// ambíguo (a mesma classe de defeito da pílula de bateria): ausência era
/// registrada e tratada como falha. Classe ou namespace inválido é
/// ausência provada; qualquer outro ManagementStatus é falha; sem erro,
/// quem decide é a contagem de instâncias.
/// </summary>
internal static class WmiClassification
{
    internal static WmiOutcome Classify(ManagementStatus? status, int instanceCount)
    {
        if (status is null)
            return instanceCount > 0 ? WmiOutcome.Ok : WmiOutcome.Ausente;
        return status.Value switch
        {
            ManagementStatus.InvalidClass => WmiOutcome.Ausente,
            ManagementStatus.InvalidNamespace => WmiOutcome.Ausente,
            _ => WmiOutcome.Falha,
        };
    }

    internal static WmiOutcome Classify(Exception? error, int instanceCount = 0)
    {
        if (error is null)
            return Classify((ManagementStatus?)null, instanceCount);
        if (error is ManagementException management)
            return Classify(management.ErrorCode, instanceCount);
        return WmiOutcome.Falha;
    }
}
