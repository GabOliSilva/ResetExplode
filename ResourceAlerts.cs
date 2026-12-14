namespace ResetExplode;

/// <summary>Alerta de recurso (RAM sustentada ou disco quase cheio).</summary>
internal sealed record ResourceAlert(string Kind, string Title, string Text, double Value);

/// <summary>Espaço de uma unidade para o alerta de disco cheio (sem rótulo nem série).</summary>
internal sealed record DiskSpaceSnapshot(string Letter, long TotalBytes, long FreeBytes, bool Removable);

/// <summary>
/// Alertas de recurso sem spam, no mesmo espírito dos térmicos/de bateria:
/// RAM acima de 92% por pelo menos 60 segundos avisa uma vez por episódio
/// (rearma abaixo de 85%, no máximo uma vez a cada 30 minutos); disco fixo
/// com até 5% livres ou até 2 GB livres avisa uma vez por unidade a cada
/// 24 horas e só rearma ao passar de 8% e de 4 GB livres. Unidade
/// removível nunca alerta (pendrive cheio é esperado). Leitura ausente ou
/// implausível zera a contagem da RAM e ignora a unidade. Sem UI e sem
/// hardware: recebe as leituras já feitas e o instante atual.
/// </summary>
internal sealed class ResourceAlertTracker
{
    internal const double RamThresholdPercent = 92;
    internal const double RamRearmPercent = 85;
    internal static readonly TimeSpan RamSustainedFor = TimeSpan.FromSeconds(60);
    internal static readonly TimeSpan RamCooldown = TimeSpan.FromMinutes(30);

    internal const double DiskCriticalFreeFraction = 0.05;
    internal const long DiskCriticalFreeBytes = 2L * 1024 * 1024 * 1024;
    internal const double DiskRearmFreeFraction = 0.08;
    internal const long DiskRearmFreeBytes = 4L * 1024 * 1024 * 1024;
    internal static readonly TimeSpan DiskCooldown = TimeSpan.FromHours(24);

    private DateTimeOffset? _ramSince;
    private bool _ramAlerted;
    private DateTimeOffset? _ramLastAlert;

    private sealed class DiskState
    {
        public bool Alerted;
        public DateTimeOffset? LastAlert;
    }

    private readonly Dictionary<string, DiskState> _disks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Zera episódios (ex.: alerta desligado nas configurações).</summary>
    internal void Reset()
    {
        _ramSince = null;
        _ramAlerted = false;
        _disks.Clear();
    }

    /// <summary>Alerta de RAM sustentada neste instante, ou null.</summary>
    internal ResourceAlert? EvaluateRam(long totalBytes, long availableBytes, DateTimeOffset now)
    {
        if (totalBytes <= 0 || availableBytes < 0 || availableBytes > totalBytes)
        {
            _ramSince = null;
            return null;
        }
        double usedPercent = 100.0 * (totalBytes - availableBytes) / totalBytes;
        if (usedPercent < RamRearmPercent)
        {
            _ramSince = null;
            _ramAlerted = false;
            return null;
        }
        if (usedPercent < RamThresholdPercent)
        {
            // Aliviou abaixo do limiar, mas ainda não rearmou: a contagem
            // de sustentação recomeça se voltar a subir.
            _ramSince = null;
            return null;
        }
        _ramSince ??= now;
        if (_ramAlerted || now - _ramSince.Value < RamSustainedFor) return null;
        if (_ramLastAlert is { } last && now - last < RamCooldown) return null;
        _ramAlerted = true;
        _ramLastAlert = now;
        return new ResourceAlert("ram", "Memória RAM quase cheia",
            $"A RAM ficou acima de {RamThresholdPercent:0}% por pelo menos " +
            $"{RamSustainedFor.TotalSeconds:0} s (agora {usedPercent:0}%). " +
            "Feche programas pesados ou verifique vazamento de memória se isso se repetir.",
            Math.Round(usedPercent, 1));
    }

    /// <summary>Alertas de disco quase cheio neste instante (um por unidade).</summary>
    internal IReadOnlyList<ResourceAlert> EvaluateDisks(
        IReadOnlyList<DiskSpaceSnapshot> disks, DateTimeOffset now)
    {
        var alerts = new List<ResourceAlert>();
        foreach (DiskSpaceSnapshot disk in disks)
        {
            string letter = NormalizeLetter(disk.Letter);
            if (letter.Length == 0 || disk.Removable
                || disk.TotalBytes <= 0 || disk.FreeBytes < 0 || disk.FreeBytes > disk.TotalBytes)
                continue;
            if (!_disks.TryGetValue(letter, out DiskState? state))
            {
                state = new DiskState();
                _disks[letter] = state;
            }
            double freeFraction = (double)disk.FreeBytes / disk.TotalBytes;
            if (freeFraction > DiskRearmFreeFraction && disk.FreeBytes > DiskRearmFreeBytes)
            {
                state.Alerted = false;
                continue;
            }
            bool critical = freeFraction <= DiskCriticalFreeFraction
                || disk.FreeBytes <= DiskCriticalFreeBytes;
            if (!critical || state.Alerted) continue;
            if (state.LastAlert is { } last && now - last < DiskCooldown) continue;
            state.Alerted = true;
            state.LastAlert = now;
            double freeGb = disk.FreeBytes / 1073741824.0;
            alerts.Add(new ResourceAlert("disco", $"Disco {letter} quase cheio",
                $"A unidade {letter} está com {freeGb:0.0} GB livres " +
                $"({freeFraction * 100:0}% do total). Libere espaço para o Windows " +
                "e os programas continuarem funcionando bem.",
                Math.Round(freeGb, 1)));
        }
        return alerts;
    }

    /// <summary>"c", "C:" ou " C:\\ " viram "C:"; qualquer outra coisa vira vazio.</summary>
    internal static string NormalizeLetter(string? letter)
    {
        if (string.IsNullOrWhiteSpace(letter)) return "";
        char first = char.ToUpperInvariant(letter.Trim()[0]);
        return first is >= 'A' and <= 'Z' ? first + ":" : "";
    }
}
