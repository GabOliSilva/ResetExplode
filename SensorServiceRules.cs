namespace ResetExplode;

/// <summary>
/// Estado do serviço de sensores (desenho em servico-sensores/MAPA.md):
/// ausente, instalado mas parado, ou rodando. A detecção real (SCM +
/// sonda do pipe) entra nas fatias seguintes; aqui mora só o vocabulário
/// e a regra pura de fonte.
/// </summary>
public enum SensorServiceStatus { NotInstalled, Stopped, Running }

/// <summary>De onde vêm os lotes de sensores: leitura local de hoje ou o serviço.</summary>
public enum SensorSource { Local, Service }

/// <summary>
/// Regra pura da fonte dos sensores: Service só com o serviço rodando E
/// o pipe respondendo. Parado, ausente ou pipe mudo ⇒ Local (a
/// degradação de hoje, intacta — nunca leitura vinda de fonte morta).
/// </summary>
public static class SensorServiceRules
{
    public static SensorSource DecideSource(SensorServiceStatus status, bool pipeResponds) =>
        status == SensorServiceStatus.Running && pipeResponds
            ? SensorSource.Service
            : SensorSource.Local;
}
