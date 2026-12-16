namespace ResetExplode;

/// <summary>Leitura resumida da bateria para alertas (sem identificação).</summary>
internal sealed record BatterySnapshot(double? WearPercent, long? ChargePercent, bool OnAc);

/// <summary>
/// Alerta de bateria sem spam: carga baixa (≤ 15%) fora da tomada avisa uma
/// vez por episódio e só rearma ao voltar à tomada ou passar de 25%.
/// Desgaste crítico (≥ 50%) entra no histórico no máximo uma vez por
/// semana. Sem UI e sem hardware: recebe a leitura já feita.
/// </summary>
internal sealed class BatteryAlertTracker
{
    internal const long LowChargePercent = 15;
    internal const long RearmChargePercent = 25;
    internal const double CriticalWearPercent = 50;

    private bool _lowAlerted;

    /// <summary>Texto do alerta de carga baixa, ou null se não é hora de avisar.</summary>
    internal string? EvaluateLowCharge(BatterySnapshot snapshot)
    {
        if (snapshot.OnAc || snapshot.ChargePercent is not long charge
            || charge < 0 || charge > 100)
        {
            if (snapshot.OnAc) _lowAlerted = false;
            return null;
        }
        if (charge >= RearmChargePercent) { _lowAlerted = false; return null; }
        if (charge > LowChargePercent || _lowAlerted) return null;
        _lowAlerted = true;
        return $"Bateria em {charge}% e fora da tomada. Conecte o carregador para não ficar sem energia.";
    }

    internal void Reset() => _lowAlerted = false;

    /// <summary>Desgaste crítico ainda não registrado na última semana?</summary>
    internal static bool ShouldRecordWear(
        IReadOnlyList<HistoryEvent> events, BatterySnapshot snapshot, DateTimeOffset nowUtc) =>
        snapshot.WearPercent is double wear && double.IsFinite(wear)
        // Pelo exibido, como a página: 49,6% mostra 50%/DESGASTADA
        // e precisa entrar no histórico na mesma régua.
        && Math.Round(wear, MidpointRounding.AwayFromZero) >= CriticalWearPercent
        && wear <= 100
        && !events.Any(e =>
            string.Equals(e.Title, WearTitle, StringComparison.OrdinalIgnoreCase)
            && e.TimestampUtc >= nowUtc.AddDays(-7)
            && e.TimestampUtc <= nowUtc.AddMinutes(5));

    internal const string WearTitle = "Bateria desgastada";

    internal static string WearSummary(double wearPercent)
    {
        double wear = double.IsFinite(wearPercent)
            ? Math.Clamp(wearPercent, 0, 100) : 0;
        return Math.Round(wear, MidpointRounding.AwayFromZero) >= 90
            ? $"A bateria perdeu {wear:0}% da capacidade original: quase não segura carga. Vale trocar a bateria."
            : $"A bateria perdeu {wear:0}% da capacidade original: a autonomia é metade do que era. Vale trocar a bateria.";
    }
}
