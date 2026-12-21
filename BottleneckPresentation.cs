using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Apresentação pura da página de gargalo: medidores ao vivo, marcador de
/// equilíbrio GPU/CPU, resumo e distribuição da sessão. Sem UI: a janela
/// coleta a amostra e atribui as listas aos controles.
/// </summary>
internal static class BottleneckPresentation
{
    /// <summary>
    /// Posição do marcador de equilíbrio: escala logarítmica da razão
    /// GPU/CPU de 0,4× a 2,5×, centro (0,5) = equilibrado. Razão inválida
    /// (zero, negativa ou não finita) é ausência de índice: null, e o
    /// ponto some — centro afirmaria equilíbrio não medido.
    /// </summary>
    internal static double? BalanceFraction(double ratio)
    {
        if (!double.IsFinite(ratio) || ratio <= 0) return null;
        return Math.Clamp((Math.Log(ratio) - Math.Log(0.4)) / (Math.Log(2.5) - Math.Log(0.4)), 0, 1);
    }

    /// <summary>
    /// Tom do marcador de equilíbrio para a cor do ponto: perto do
    /// centro da escala (fração 0,4–0,6) é "Equilibrado"; fora dele,
    /// "Desbalanceado"; sem índice válido, "SemLeitura" (o ponto some).
    /// </summary>
    internal static string BalanceTone(double ratio)
    {
        double? f = BalanceFraction(ratio);
        if (f is not double v) return "SemLeitura";
        return v is >= 0.4 and <= 0.6 ? "Equilibrado" : "Desbalanceado";
    }

    /// <summary>Medidor percentual: "—" sem leitura, barra limitada a 0..1.</summary>
    internal static MeterItem Meter(string label, double? pct, string? suffix = null)
    {
        bool valid = pct is double p && double.IsFinite(p);
        return new MeterItem(
            label,
            valid ? $"{Math.Clamp(pct!.Value, 0, 100):0} %{suffix}" : "—",
            valid ? Math.Clamp(pct!.Value / 100, 0, 1) : 0);
    }

    /// <summary>Medidor de temperaturas GPU/CPU; barra pela maior das duas.</summary>
    internal static MeterItem Temperatures(float? gpuTemp, float? cpuTemp)
    {
        string G(float? v) => v is float x && float.IsFinite(x) ? $"{x:0} °C" : "—";
        double hottest = Math.Max(Finite(gpuTemp), Finite(cpuTemp));
        return new MeterItem("Temperaturas (GPU / CPU)",
                             $"{G(gpuTemp)} / {G(cpuTemp)}",
                             Math.Clamp(hottest / 100.0, 0, 1));
    }

    /// <summary>Medidores ao vivo a partir de uma amostra de carga.</summary>
    internal static MeterItem[] LiveMeters(LoadSample s) => new[]
    {
        Meter("Carga da GPU", s.GpuLoad),
        Meter("Carga total da CPU", s.CpuTotal),
        Meter(s.BusiestCore != null ? $"Núcleo mais ocupado ({s.BusiestCore})" : "Núcleo mais ocupado",
              s.CpuMaxCore),
        Meter("VRAM em uso", s.VramPct),
        Meter("RAM em uso", s.RamPct),
        Temperatures(s.GpuTemp, s.CpuTemp),
    };

    /// <summary>Distribuição da sessão: % do tempo em cada limitador.</summary>
    internal static List<MeterItem> DistributionMeters(
        IReadOnlyList<(Limiter Limiter, double Pct)> distribution) =>
        distribution.Select(d => new MeterItem(
            $"{BottleneckRules.Title(d.Limiter)} — % do tempo",
            double.IsFinite(d.Pct) ? $"{Math.Clamp(d.Pct, 0, 100):0} %" : "—",
            double.IsFinite(d.Pct) ? Math.Clamp(d.Pct / 100, 0, 1) : 0)).ToList();

    /// <summary>
    /// Resumo da sessão com o que foi medido; parte sem leitura fica de fora.
    /// </summary>
    internal static string SessionSummary(
        double? avgFps, double? avgGpu, double? avgCpu,
        double? avgBusiestCore, double? maxVram, double? maxGpuTemp)
    {
        var parts = new List<string>();
        static bool Ok(double? v) => v is double x && double.IsFinite(x);
        static double Pct(double v) => Math.Clamp(v, 0, 100);
        if (Ok(avgFps) && avgFps!.Value >= 0) parts.Add($"FPS médio {avgFps:0}");
        if (Ok(avgGpu)) parts.Add($"GPU média {Pct(avgGpu!.Value):0} %");
        if (Ok(avgCpu)) parts.Add($"CPU média {Pct(avgCpu!.Value):0} %");
        if (Ok(avgBusiestCore)) parts.Add($"núcleo mais ocupado {Pct(avgBusiestCore!.Value):0} %");
        if (Ok(maxVram)) parts.Add($"VRAM máx. {Pct(maxVram!.Value):0} %");
        if (Ok(maxGpuTemp)) parts.Add($"GPU máx. {maxGpuTemp:0} °C");
        return string.Join(" · ", parts);
    }

    /// <summary>Limitador que merece destaque visual (alerta) no cartão ao vivo.</summary>
    internal static bool IsAlert(Limiter limiter) =>
        limiter is Limiter.Cpu or Limiter.Vram or Limiter.Ram or Limiter.Thermal;

    /// <summary>Linha do jogo ao vivo (processo, FPS e 1% low) ou aviso sem jogo.</summary>
    internal static string LiveGameText(
        string? processName, double? fps, double? low1, CultureInfo culture)
    {
        // 0 não é leitura: FPS/1% low zerados viram "sem leitura",
        // nunca "1% low 0" como se fosse medição.
        if (processName == null || fps is not double f ||
            !double.IsFinite(f) || f <= 0)
            return "Nenhum jogo em primeiro plano (o FPS aparece quando o jogo estiver na tela)";
        return low1 is double l && double.IsFinite(l) && l > 0
            ? $"{processName} · {f.ToString("0", culture)} FPS · mínimos {l.ToString("0", culture)}"
            : $"{processName} · {f.ToString("0", culture)} FPS · mínimos sem leitura";
    }

    /// <summary>Status da coleta da sessão de análise.</summary>
    internal static string SessionStatus(
        TimeSpan elapsed, TimeSpan duration, int count, string? processName,
        CultureInfo culture) =>
        $"Coletando… {FiniteText.MinutesSeconds(elapsed)} de {FiniteText.MinutesSeconds(duration)} · {PluralText.Count(count, "amostra", "amostras")} · " +
        (processName != null ? $"jogo detectado: {processName}" : "abra o jogo agora");

    /// <summary>Status de conclusão da sessão.</summary>
    internal static string SessionDoneText(DateTime when, int count, CultureInfo culture) =>
        $"Análise concluída às {when.ToString("HH:mm", culture)} ({PluralText.Count(count, "amostra", "amostras")}).";

    /// <summary>Título do resultado da sessão.</summary>
    internal static string ResultTitle(Limiter main) =>
        $"Resultado: {BottleneckRules.Title(main)}";

    /// <summary>
    /// Cartão ao vivo: sem jogo em primeiro plano não há diagnóstico de
    /// gargalo — as leituras são do desktop. Com jogo, vale o limitador.
    /// </summary>
    internal static (string Title, string Advice) LiveVerdict(
        bool gameDetected, bool hasSensorData, Limiter limiter,
        bool hasLoadEvidence = true) =>
        !gameDetected
            ? ("Aguardando jogo",
               "Abra o jogo e volte aqui: o diagnóstico vale com o jogo em primeiro plano. " +
               "As leituras abaixo são do desktop agora, sem jogo rodando.")
            : !hasSensorData
            ? ("Sem leitura de sensores",
               "O jogo está em primeiro plano, mas nenhum sensor respondeu " +
               "(sem permissão ou sem suporte nesta máquina), então não há " +
               "diagnóstico de gargalo para dar agora.")
            : limiter == Limiter.Capped && !hasLoadEvidence
            ? ("Leitura parcial de sensores",
               "O jogo está em primeiro plano, mas a carga de CPU e/ou GPU " +
               "não foi lida (sem permissão ou sem suporte), então não dá " +
               "para afirmar que nada está no limite agora.")
            : (BottleneckRules.Title(limiter), BottleneckRules.Advice(limiter));

    /// <summary>
    /// Resultado da sessão: sem nenhuma amostra com FPS de jogo, não há
    /// veredito de gargalo para dar.
    /// </summary>
    internal static (string Title, string Advice) SessionVerdict(
        bool sawGame, int diagnosticCount, Limiter main) =>
        !sawGame
            ? ("Resultado: nenhum jogo detectado nesta sessão",
               "A coleta não viu FPS de jogo em primeiro plano, então não há gargalo para diagnosticar. " +
               "Inicie a análise com o jogo aberto na tela.")
            : diagnosticCount < BottleneckSession.MinDiagnosticSamples
            ? ("Resultado: amostras de jogo insuficientes",
               $"Só {PluralText.Count(diagnosticCount, "amostra", "amostras")} com jogo e sensor nesta sessão " +
               $"(mínimo {BottleneckSession.MinDiagnosticSamples} para diagnosticar). " +
               "Inicie a análise com o jogo aberto e jogue durante a coleta.")
            : (ResultTitle(main), BottleneckRules.Advice(main));

    /// <summary>
    /// Assistente de upgrade v1: título do conselho + passos numerados,
    /// um por linha, prontos para o TextBlock do resultado. A decisão é
    /// do <see cref="UpgradeAdvisor"/> (pura); aqui só monta o texto.
    /// </summary>
    internal static string UpgradeText(
        bool sawGame, int diagnosticCount,
        IReadOnlyList<(Limiter Limiter, double Pct)> distribution,
        double balanceRatio, bool? ramSingleChannel, bool? ramBelowProfile)
    {
        var advice = UpgradeAdvisor.Advise(new UpgradeFacts(
            sawGame, diagnosticCount, distribution, balanceRatio,
            ramSingleChannel, ramBelowProfile));
        var builder = new StringBuilder(advice.Title);
        for (int i = 0; i < advice.Steps.Count; i++)
            builder.Append('\n').Append(i + 1).Append(". ").Append(advice.Steps[i]);
        return builder.ToString();
    }

    /// <summary>Rótulos CPU/GPU do equilíbrio.</summary>
    internal static (string Cpu, string Gpu) BalanceNames(string cpuShort, string gpuShort) =>
        ($"CPU · {cpuShort}", $"GPU · {gpuShort}");

    private static double Finite(float? v) => v is float x && float.IsFinite(x) ? x : 0;
}

/// <summary>
/// Filtro de busca puro (sensores e jogos): categoria exata e texto contido
/// sem diferenciar caixa nem acento ("nucleo" acha "Núcleo", "núcleo" acha
/// "Nucleo"). Campo nulo nunca casa nem quebra.
/// </summary>
internal static class SearchFilter
{
    /// <summary>Há algum filtro ativo (categoria ou texto)?</summary>
    internal static bool IsActive(string? category, string? search) =>
        category != null || !string.IsNullOrEmpty(search);

    /// <summary>
    /// Remove os sinais diacríticos (acentos, cedilha, til) decompondo em
    /// FormD e descartando as marcas combinantes. Nulo vira vazio; o resto
    /// do texto (caixa, dígitos, símbolos) fica como está.
    /// </summary>
    internal static string WithoutAccents(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        return builder.ToString();
    }

    /// <summary>
    /// Texto contido em algum dos campos, sem caixa nem acento; busca vazia
    /// casa tudo. Busca só com sinais combinantes (sem letra base) não casa
    /// nada: mostrar tudo fingiria que o termo foi encontrado.
    /// </summary>
    internal static bool TextMatches(string? search, params string?[] fields)
    {
        if (string.IsNullOrEmpty(search)) return true;
        string needle = WithoutAccents(search);
        if (needle.Length == 0) return false;
        return fields.Any(f => f != null &&
                               WithoutAccents(f).Contains(needle, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Mensagem do estado vazio da busca de sensores.</summary>
    internal static string EmptySensorsText(string? category, string? search) =>
        !string.IsNullOrEmpty(search)
            ? $"Nenhum sensor encontrado para \"{search}\". Apague a busca ou escolha outra categoria."
            : category != null
                ? $"Nenhum sensor na categoria \"{category}\" neste hardware."
                : "Nenhum sensor encontrado.";

    /// <summary>
    /// Sensor visível: categoria escolhida no chip (se houver) e texto em
    /// nome, hardware ou categoria — os nomes vêm em inglês do monitor,
    /// mas a categoria é em português ("Tensão", "Frequência"), então
    /// digitar "tensao" precisa achar sem depender do chip. Os campos
    /// de exibição (nome traduzido e grupo de exibição) SOMAM aos crus,
    /// nunca substituem: buscar "memória ram" acha o cartão que a tela
    /// mostra, e o nome cru do fabricante continua achável.
    /// </summary>
    internal static bool SensorMatches(
        string? category, string? search, string? rowCategory, string? name, string? hardware,
        string? displayName = null, string? hardwareDisplayName = null) =>
        (category == null || rowCategory == category) &&
        TextMatches(search, name, hardware, rowCategory, displayName, hardwareDisplayName);
}

