using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura da aba RESET OC: estado da GPU, presets de clock,
/// erros recentes, entradas/status/veredito da verificação de estabilidade.
/// Sem UI e sem NVML; a contenção (aplicar/restaurar desativado) não muda.
/// </summary>
internal static class OcPresentation
{
    internal const string NoNvidiaText =
        "Ajustes disponíveis só para placas NVIDIA (via driver oficial).";
    internal const string ApplyBlockedText =
        "Ajuste de potência/clock desativado nesta fase de contenção. " +
        "O monitoramento e o verificador de estabilidade continuam disponíveis.";
    internal const string ResetBlockedText =
        "Nenhum ajuste é aplicado pelo RESET EXPLODE nesta fase; nada a restaurar por aqui.";

    /// <summary>Título da GPU na aba OC.</summary>
    internal static string GpuTitle(string? shortName) =>
        string.IsNullOrEmpty(shortName) ? "GPU" : $"GPU · {shortName.ToUpperInvariant()}";

    /// <summary>Presets de teto de clock a partir do máximo (sem transbordar).</summary>
    internal static List<(string Label, uint? Cap)> ClockPresets(uint maxMhz)
    {
        // Máximo implausível da NVML não vira preset: cai no padrão 3000.
        long max = GpuInfo.ClockPlausivel(maxMhz) ? maxMhz : 3000;
        return new()
        {
            ("Sem teto", null),
            ($"Leve · {Math.Max(0, max - 300)} MHz", (uint)Math.Max(0, max - 300)),
            ($"Equilibrado · {Math.Max(0, max - 500)} MHz", (uint)Math.Max(0, max - 500)),
            ($"Econômico · {Math.Max(0, max - 800)} MHz", (uint)Math.Max(0, max - 800)),
        };
    }

    /// <summary>Potência em mW formatada em W (— sem leitura).</summary>
    internal static string FormatWattsMw(uint? milliwatts, CultureInfo culture) =>
        milliwatts is uint mw && GpuInfo.PowerMwPlausivel(mw)
            ? $"{(mw / 1000.0).ToString("0", culture)} W" : "—";

    /// <summary>Estado da GPU: limite/padrão de energia, teto e clock atual.</summary>
    internal static string GpuStateText(
        uint? powerLimitMw, uint? powerDefaultMw, uint? clockCap, uint? clockMhz,
        CultureInfo culture) =>
        $"Limite de energia atual {FormatWattsMw(powerLimitMw, culture)} " +
        $"(padrão {FormatWattsMw(powerDefaultMw, culture)}) · teto de clock: " +
        (clockCap is uint cap && GpuInfo.ClockPlausivel(cap) ? $"{cap} MHz" : "nenhum") +
        " · clock máximo atual: " +
        (clockMhz is uint clock && GpuInfo.ClockPlausivel(clock) ? $"{clock} MHz" : "—");

    /// <summary>Valor do slider de potência.</summary>
    internal static string PowerValueText(double watts, CultureInfo culture) =>
        $"{watts.ToString("0", culture)} W";

    /// <summary>Rótulo do valor do slider de potência: com leitura
    /// real da placa, o limite lido em watts; sem leitura,
    /// "sem leitura" — o valor de nascença do controle (175 W) não
    /// é exibido como se fosse o limite atual da placa
    /// (revalidação de 2026-12-24: numa RX 570, sem NVML, a tela
    /// mostrava "175 W" com o pino encostado no mínimo, número que
    /// não era leitura de placa nenhuma).</summary>
    internal static string PowerValueDisplay(
        double watts, bool hasReading, CultureInfo culture) =>
        hasReading ? PowerValueText(watts, culture) : "sem leitura";

    /// <summary>Texto dos erros de hardware recentes (7 dias).</summary>
    internal static string RecentErrorsText(HardwareErrors errors) =>
        errors.Error != null
            ? $"Não foi possível ler o registro: {errors.Error}"
            : errors.Total == 0
            ? "Nenhum erro de hardware nem reinício do driver de vídeo nos últimos 7 dias."
            : $"Últimos 7 dias: {HardwareErrors.CountText(errors.Whea, errors.WheaCapped)} {PluralText.WordCapped(errors.Whea, errors.WheaCapped, "erro WHEA", "erros WHEA")} · {HardwareErrors.CountText(errors.GpuResets, errors.GpuCapped)} {PluralText.WordCapped(errors.GpuResets, errors.GpuCapped, "reinício", "reinícios")} do driver de vídeo.\n" +
              $"Último: {errors.LastDetail}";

    /// <summary>Sonda as duas cargas sempre: com && o curto-circuito
    /// nem sinalizava a parada do burn enquanto o stress de CPU/RAM
    /// ainda encerrava — a GPU seguia em carga total sem supervisão e,
    /// no teto da espera, o burn ficava órfão sem referência alcançável.</summary>
    internal static bool ProbeStopped(Func<bool> cpuStop, Func<bool> gpuStop)
    {
        bool cpuStopped = cpuStop();
        bool gpuStopped = gpuStop();
        return cpuStopped && gpuStopped;
    }

    /// <summary>Alvos da verificação a partir da tag (cpu/gpu/both).</summary>
    internal static (bool Cpu, bool Gpu) TargetSelection(string? tag) =>
        (tag is "cpu" or "both", tag is "gpu" or "both");

    /// <summary>Duração da verificação em minutos (padrão 15, tag inválida não quebra).</summary>
    internal static int DurationMinutes(string? tag) =>
        int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) && minutes > 0 ? minutes : 15;

    /// <summary>Rótulo da configuração (vazio vira "sem descrição").</summary>
    internal static string NormalizeLabel(string? text) =>
        !string.IsNullOrWhiteSpace(text) ? text.Trim() : "sem descrição";

    /// <summary>Status durante o stress da verificação.</summary>
    internal static string StressStatus(
        bool cpu, bool gpu, TimeSpan elapsed, TimeSpan duration,
        float maxCpu, float maxGpu, CultureInfo culture)
    {
        string Max(float v) => float.IsFinite(v) && v > 0 ? $"{v.ToString("0", culture)} °C" : "—";
        string target = cpu && gpu ? "CPU + RAM + GPU" : cpu ? "CPU + RAM" : "GPU";
        return $"Stress {target} · {FiniteText.MinutesSeconds(elapsed, padMinutes: true)} de " +
               $"{FiniteText.MinutesSeconds(duration, padMinutes: true)} · máx. CPU {Max(maxCpu)} · máx. GPU {Max(maxGpu)}";
    }

    /// <summary>Progresso da verificação (0–1).</summary>
    internal static double ProgressRatio(TimeSpan elapsed, TimeSpan duration) =>
        duration > TimeSpan.Zero ? Math.Clamp(elapsed / duration, 0, 1) : 0;

    /// <summary>Status de conclusão da verificação.</summary>
    internal static string CompletedText(TimeSpan elapsed, CultureInfo culture) =>
        $"Concluído em {FiniteText.MinutesSeconds(elapsed, padMinutes: true)}.";

    /// <summary>Título do veredito.</summary>
    internal static string VerdictTitle(bool stable) => stable ? "ESTÁVEL" : "INSTÁVEL";

    /// <summary>Explicação do veredito.</summary>
    internal static string VerdictWhy(bool stable, TimeSpan duration, string? fail, CultureInfo culture) =>
        stable
            ? $"Nenhum erro em {duration.TotalMinutes.ToString("0", culture)} min de stress. " +
              "Para Curve Optimizer, use o PC normalmente por um dia e confira os erros recentes."
            : $"Motivo: {fail}. Volte um passo no ajuste e teste de novo.";

    /// <summary>Linhas do resultado da verificação (só o que foi medido).</summary>
    internal static List<KeyValuePair<string, string>> ResultRows(
        string label, double? cpuScore, double? gpuScore,
        float maxCpu, float maxGpu, double? avgCpuW, double? avgGpuW,
        HardwareErrors errors, CultureInfo culture)
    {
        var rows = new List<KeyValuePair<string, string>> { new("Configuração", label) };
        if (cpuScore is double cs && double.IsFinite(cs) && cs >= 0) rows.Add(new("Nota CPU (render)", $"{cs.ToString("N0", culture)} pts"));
        if (gpuScore is double gs && double.IsFinite(gs) && gs >= 0) rows.Add(new("Nota GPU (cena)", $"{gs.ToString("N0", culture)} pts"));
        if (float.IsFinite(maxCpu) && maxCpu > 0) rows.Add(new("Temp. máx. CPU", $"{maxCpu.ToString("0", culture)} °C"));
        if (float.IsFinite(maxGpu) && maxGpu > 0) rows.Add(new("Temp. máx. GPU", $"{maxGpu.ToString("0", culture)} °C"));
        if (avgCpuW is double cw && double.IsFinite(cw) && cw >= 0) rows.Add(new("Consumo médio CPU", $"{cw.ToString("0", culture)} W"));
        if (avgGpuW is double gw && double.IsFinite(gw) && gw >= 0) rows.Add(new("Consumo médio GPU", $"{gw.ToString("0", culture)} W"));
        // Leitura que falhou não é "0 / 0" e contagem no teto leva "+".
        rows.Add(new("Erros WHEA / resets de vídeo", errors.Error != null
            ? "não lido"
            : $"{HardwareErrors.CountText(errors.Whea, errors.WheaCapped)} / " +
              HardwareErrors.CountText(errors.GpuResets, errors.GpuCapped)));
        return rows;
    }

    /// <summary>Resumo da verificação para o histórico.</summary>
    internal static string Summary(bool stable, string label, double? cpuScore, double? gpuScore,
        CultureInfo culture) =>
        (stable ? "estável" : "INSTÁVEL") + $" · {label}" +
        (cpuScore is double cs && double.IsFinite(cs) && cs >= 0 ? $" · CPU {cs.ToString("N0", culture)}" : "") +
        (gpuScore is double gs && double.IsFinite(gs) && gs >= 0 ? $" · GPU {gs.ToString("N0", culture)}" : "");

    /// <summary>Nota da verificação no histórico (barra).</summary>
    internal static double RecordScore(bool stable) => stable ? 1.0 : 0.15;

    /// <summary>Desfecho da verificação no histórico unificado.</summary>
    internal static string HistoryOutcome(bool stable) => stable ? "sucesso" : "aviso";
    /// <summary>Histórico da verificação: só registros de OC, na ordem guardada.</summary>
    internal static List<MeterItem> HistoryItems(
        IEnumerable<BenchRecord> records, CultureInfo culture) =>
        records.Where(r => r.Test == "oc")
            .Select(r => new MeterItem(
                r.Date.ToString("dd/MM HH:mm", culture), r.Summary, r.Score))
            .ToList();

    /// <summary>
    /// Erros de hardware só são lidos a cada 5 s (registro de eventos é
    /// caro): nos segundos inteiros múltiplos de 5 do tempo decorrido.
    /// </summary>
    internal static bool ShouldPollHardware(TimeSpan elapsed) =>
        (int)elapsed.TotalSeconds % 5 == 0;

    /// <summary>Falha da cena de GPU da verificação.</summary>
    internal static string GpuSceneFailure(string? error) =>
        "a cena de GPU falhou (" + error + ")";

    /// <summary>Nome do adaptador da GPU principal (vazio sem GPU detectada).</summary>
    internal static string AdapterName(string? firstGpuName) => firstGpuName ?? "";

}

/// <summary>
/// Acúmulo puro das amostras da verificação: máximas de temperatura sempre,
/// potência só do alvo testado (como antes).
/// </summary>
internal sealed class OcRunStats
{
    internal float MaxCpu { get; private set; }
    internal float MaxGpu { get; private set; }
    private double _sumCpuW, _sumGpuW;
    private int _nCpuW, _nGpuW;

    internal void Add(bool cpu, bool gpu, float? cpuTemp, float? gpuTemp,
        float? cpuPower, float? gpuPower)
    {
        // Amostra não finita é ignorada: Math.Max propaga NaN e a
        // máxima ficaria perdida para o resto da verificação.
        if (cpuTemp is float ct && float.IsFinite(ct)) MaxCpu = Math.Max(MaxCpu, ct);
        if (gpuTemp is float gt && float.IsFinite(gt)) MaxGpu = Math.Max(MaxGpu, gt);
        if (cpu && cpuPower is float cw && float.IsFinite(cw) && cw >= 0) { _sumCpuW += cw; _nCpuW++; }
        if (gpu && gpuPower is float gw && float.IsFinite(gw) && gw >= 0) { _sumGpuW += gw; _nGpuW++; }
    }

    internal double? AvgCpuW => _nCpuW > 0 ? _sumCpuW / _nCpuW : null;
    internal double? AvgGpuW => _nGpuW > 0 ? _sumGpuW / _nGpuW : null;
}
