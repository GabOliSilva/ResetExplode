using System.Diagnostics;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Frescor da leitura de sensor. Dois sinais distintos, porque a API
/// do LibreHardwareMonitor não expõe carimbo nem sequência:
/// visita (a linha foi percorrida no Refresh) detecta sensor que
/// some ou refresh parcial; impressão digital do grupo de hardware
/// detecta driver congelado devolvendo cache sem exceção — a
/// temperatura pode ficar idêntica legitimamente, mas carga, clock,
/// consumo e ventoinha do grupo inteiro não ficam sob carga.
/// </summary>
internal static class SensorFreshness
{
    /// <summary>Idade máxima da visita: tick de 1 s coalesce sob
    /// carga e o Refresh pode demorar; 3 s = 2 ticks perdidos.
    /// Somado à carência de 5 s da supervisão, o aborto vem ~8 s
    /// após a última visita.</summary>
    internal static readonly TimeSpan MaxReadingAge = TimeSpan.FromSeconds(3);

    /// <summary>Grupos lentos (disco/SMART e rede) atualizam a cada
    /// 5 s no Refresh (O-1): a janela de frescor deles acompanha a
    /// cadência, com a mesma folga de 2 ticks dos demais (5 + 2).
    /// Grupo rápido segue em 3 s — a supervisão térmica da CPU não
    /// ganha folga nenhuma com esta mudança.</summary>
    internal static readonly TimeSpan SlowMaxReadingAge = TimeSpan.FromSeconds(7);

    /// <summary>Janela de frescor conforme a cadência do grupo.</summary>
    internal static TimeSpan MaxAgeFor(HardwareType type) =>
        type is HardwareType.Storage or HardwareType.Network
            ? SlowMaxReadingAge : MaxReadingAge;

    /// <summary>Frescor com a janela do grupo do hardware.</summary>
    internal static bool IsFresh(long lastSeenTimestamp, long nowTimestamp, HardwareType type) =>
        lastSeenTimestamp > 0 && nowTimestamp >= lastSeenTimestamp &&
        Stopwatch.GetElapsedTime(lastSeenTimestamp, nowTimestamp) <= MaxAgeFor(type);

    /// <summary>Grupo de hardware sem nenhuma mudança de valor por
    /// este tempo, durante teste de carga, conta como congelado.
    /// Fora de teste grupo parado é normal e nada é escondido.</summary>
    internal static readonly TimeSpan GroupFrozenAfter = TimeSpan.FromSeconds(30);

    /// <summary>Mínimo de sensores no grupo para a impressão digital
    /// valer: grupo de um sensor só pode ficar idêntico de verdade.</summary>
    internal const int MinGroupSensors = 3;

    internal static bool IsFresh(long lastSeenTimestamp, long nowTimestamp) =>
        lastSeenTimestamp > 0 && nowTimestamp >= lastSeenTimestamp &&
        Stopwatch.GetElapsedTime(lastSeenTimestamp, nowTimestamp) <= MaxReadingAge;

    /// <summary>Grupo congelado? Sem carimbo, grupo pequeno ou
    /// carimbo regressivo nunca congela (só a idade de visita decide).</summary>
    internal static bool GroupFrozen(long? groupChangedTimestamp, int groupSensorCount,
                                     long nowTimestamp) =>
        groupChangedTimestamp is long changed && changed > 0 &&
        groupSensorCount >= MinGroupSensors && nowTimestamp >= changed &&
        Stopwatch.GetElapsedTime(changed, nowTimestamp) > GroupFrozenAfter;

    /// <summary>Temperatura que a supervisão pode usar: velha ou de
    /// grupo congelado conta como ausência (null), nunca como viva.</summary>
    internal static float? Effective(float? temp, long lastSeenTimestamp,
                                     long? groupChangedTimestamp, int groupSensorCount,
                                     long nowTimestamp) =>
        temp != null && IsFresh(lastSeenTimestamp, nowTimestamp) &&
        !GroupFrozen(groupChangedTimestamp, groupSensorCount, nowTimestamp)
            ? temp : null;

    /// <summary>Impressão digital dos valores do grupo (bits exatos;
    /// null tem marca própria). Ordem estável pela enumeração.</summary>
    internal static long Fingerprint(IEnumerable<float?> values)
    {
        unchecked
        {
            long hash = 1469598103934665603L;
            foreach (float? v in values)
            {
                long bits = v is float f && float.IsFinite(f)
                    ? BitConverter.SingleToInt32Bits(f) : long.MinValue;
                hash ^= bits;
                hash *= 1099511628211L;
            }
            return hash;
        }
    }
}

