using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Sessão de gargalo/jogo para histórico e CSV manual. Só números,
/// limitador e distribuição: nome de processo/jogo e núcleo textual não
/// entram. Cancelar a análise não chama este módulo nem grava evento.
/// </summary>
internal static class SessionExport
{
    internal sealed record Event(
        string Title,
        string Summary,
        string Severity,
        IReadOnlyDictionary<string, double> Metrics);

    internal static Event Build(BottleneckSession session, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var metrics = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string key, double? value)
        {
            if (value is { } number && double.IsFinite(number) && number >= 0)
                metrics[key] = number;
        }

        double durationMinutes = session.Duration.TotalMinutes > 0
            ? session.Duration.TotalMinutes
            : session.Count / 60.0;
        Add("jogo:duracaoMin", durationMinutes);
        Add("jogo:amostras", session.Count);
        Add("jogo:amostrasComJogo", session.GameCount);
        Add("jogo:fpsMedio", session.AvgFps);
        Add("jogo:usoGpuMedioPct", session.Avg(x => x.GpuLoad));
        Add("jogo:usoCpuMedioPct", session.Avg(x => x.CpuTotal));
        Add("jogo:nucleoMaxMedioPct", session.Avg(x => x.CpuMaxCore));
        Add("jogo:tempMaxGpuC", session.Max(x => x.GpuTemp is { } v ? v : null));
        Add("jogo:tempMaxCpuC", session.Max(x => x.CpuTemp is { } v ? v : null));
        Add("jogo:vramMaxPct", session.Max(x => x.VramPct));
        Add("jogo:ramMaxPct", session.Max(x => x.RamPct is { } v ? v : null));

        var fps = session.Samples
            .Select(x => x.Sample.Fps)
            .Where(x => x is { } value && double.IsFinite(value) && value > 0)
            .Select(x => x!.Value)
            .ToList();
        if (fps.Count > 0)
        {
            Add("jogo:fpsMinimo", fps.Min());
            Add("jogo:fpsMaximo", fps.Max());
        }

        var distribution = session.Main == null
            ? new List<(Limiter Limiter, double Pct)>()
            : session.Distribution();
        foreach ((Limiter limiter, double pct) in distribution)
            Add("jogo:tempo" + limiter + "Pct", pct);
        if (distribution.Count > 0)
            Add("jogo:limitadorPrincipalPct", distribution[0].Pct);

        Limiter? main = session.Main;
        string severity = session.Count == 0 ? "erro"
            : main == null ? "aviso"
            : main is Limiter.Thermal or Limiter.Vram or Limiter.Ram or Limiter.Cpu
                ? "aviso"
                : "sucesso";
        string summary = session.Count == 0
            ? "Sessão concluída sem amostras aproveitáveis."
            : !session.SawGame
            ? $"Sessão sem jogo detectado: {PluralText.Count(session.Count, "amostra", "amostras")} de desktop " +
              $"em {durationMinutes.ToString("0.#", culture)} min, sem diagnóstico de gargalo."
            : main == null
            ? $"Sessão com amostras de jogo insuficientes para diagnosticar: " +
              $"{session.DiagnosticCount} com jogo e sensor, {session.GameCount} de " +
              $"{session.Count} com jogo em {durationMinutes.ToString("0.#", culture)} min."
            : $"{BottleneckRules.Title(main.Value)} em " +
              $"{distribution[0].Pct.ToString("0", culture)}% do tempo com jogo" +
              (session.AvgFps is { } avgFps
                  ? $"; FPS médio {avgFps.ToString("0", culture)}"
                  : "; sem FPS medido") +
              $"; {session.GameCount} de {PluralText.Count(session.Count, "amostra", "amostras")} com jogo " +
              $"em {durationMinutes.ToString("0.#", culture)} min.";

        return new Event("Sessão de jogo (gargalo)", summary, severity, metrics);
    }

    /// <summary>CSV por amostra (a coluna é o índice da amostra,
    /// não o segundo real: ticks podem atrasar sob carga), números
    /// invariantes e campos ausentes vazios.</summary>
    internal static string Csv(BottleneckSession session)
    {
        static string Number(double? value) =>
            value is { } number && double.IsFinite(number)
                ? number.ToString("0.###", CultureInfo.InvariantCulture)
                : "";
        static string NumberF(float? value) =>
            value is { } number && float.IsFinite(number)
                ? number.ToString("0.###", CultureInfo.InvariantCulture)
                : "";

        var sb = new StringBuilder();
        sb.AppendLine(
            "amostra,limitador,fps,gpu_pct,cpu_pct,nucleo_max_pct,vram_pct,ram_pct," +
            "gpu_temp_c,cpu_temp_c,limite_termico_gpu");
        int second = 0;
        foreach ((LoadSample sample, Limiter limiter) in session.Samples)
        {
            // Sem FPS de jogo (ou sem sensor) não há limitador para
            // afirmar: validação real exportou 51 s de "Capped" sem
            // nenhum FPS medido. O veredito da sessão já exigia jogo;
            // o CSV agora rotula a ausência em vez de chutar limitador.
            bool hasGame = sample.Fps is { } fps && double.IsFinite(fps) && fps > 0;
            // C-22: "Capped" (nada no limite) exige carga de GPU e CPU
            // lidas (SupportsDiagnosis); com jogo e algum sensor, mas
            // sem essa evidência, o CSV diz LeituraParcial — a mesma
            // régua da tela e do veredito, sem afirmar limitador.
            string limiterText = !hasGame ? "SemJogo"
                : !sample.HasSensorData ? "SemSensor"
                : limiter == Limiter.Capped && !sample.SupportsDiagnosis(limiter)
                    ? "LeituraParcial"
                : limiter.ToString();
            sb.AppendLine(string.Join(",",
                second.ToString(CultureInfo.InvariantCulture),
                limiterText,
                Number(sample.Fps),
                NumberF(sample.GpuLoad),
                NumberF(sample.CpuTotal),
                NumberF(sample.CpuMaxCore),
                Number(sample.VramPct),
                NumberF(sample.RamPct),
                NumberF(sample.GpuTemp),
                NumberF(sample.CpuTemp),
                sample.GpuThermalCap ? "1" : "0"));
            second++;
        }
        return sb.ToString();
    }
}
