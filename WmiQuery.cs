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
