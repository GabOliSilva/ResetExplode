using System.Management;

namespace ResetExplode;

/// <summary>
/// Enumeração WMI com descarte garantido: a coleção de resultados e cada
/// ManagementObject (wrapper COM) são descartados ao avançar, ao sair com
/// break/return ou ao abandonar a enumeração. Antes, cada consulta vazava
/// a coleção e todos os objetos até o coletor passar. Quem consome só pode
/// ler valores durante a iteração — nunca guardar o objeto para depois.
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
        ManagementObject? atual = null;
        try
        {
            foreach (ManagementObject objeto in results)
            {
                atual = objeto;
                yield return objeto;
                objeto.Dispose();
                atual = null;
            }
        }
        finally
        {
            // Saída antecipada (break/return/exceção): o objeto da iteração
            // corrente ainda não passou pelo Dispose do laço.
            atual?.Dispose();
        }
    }
}
