namespace ResetExplode;

/// <summary>Estatísticas de frames de um processo (FPS, frametime, 1% low e frametimes recentes).</summary>
public sealed record FrameStats(int ProcessId, string ProcessName, double Fps, double FrameTimeMs, double Low1Fps,
                                IReadOnlyList<double> RecentFrameTimes);

/// <summary>
/// Cálculo puro das estatísticas de frames a partir dos instantes (ms) em que cada
/// frame foi apresentado. Separado da coleta ETW (<see cref="FrameMonitor"/>) para
/// poder ser testado sem sessão do Windows: mesma entrada, mesmo resultado.
/// </summary>
public static class FrameStatistics
{
    /// <summary>Quantos frametimes recentes acompanham o resultado (gráfico do overlay).</summary>
    public const int RecentCount = 120;

    /// <summary>Teto de plausibilidade do FPS ao vivo (mesmo da API de
    /// FPS estimado): rajada de presents com instantes quase iguais
    /// (carregamento/menu) não é dezenas de milhares de FPS no overlay
    /// nem no gargalo; acima do teto é sem leitura (0).</summary>
    public const double MaxPlausibleFps = 10_000;

    /// <summary>
    /// Calcula FPS do último segundo, frametime médio desse FPS e 1% low
    /// (média dos piores 1% de frametimes da janela recebida, que o
    /// coletor mantém em 10 s; o FPS é que olha só o último segundo).
    /// Retorna null com menos de 3 apresentações: sem base para estatística.
    /// Os instantes devem vir em ordem crescente, como o ETW os entrega.
    /// </summary>
    public static FrameStats? Compute(int processId, string? processName, IReadOnlyList<double>? presentTimestampsMs)
    {
        // Saneamento: instante não finito ou fora de ordem é descartado;
        // sem isto FPS/frametime viravam NaN ou negativo e contaminavam o gráfico.
        var clean = new List<double>(presentTimestampsMs?.Count ?? 0);
        foreach (double t in presentTimestampsMs ?? Array.Empty<double>())
            if (double.IsFinite(t) && (clean.Count == 0 || t >= clean[^1]))
                clean.Add(t);
        presentTimestampsMs = clean;
        if (presentTimestampsMs.Count < MinPresentsForStats) return null;

        var frameTimes = new List<double>(presentTimestampsMs.Count - 1);
        for (int i = 1; i < presentTimestampsMs.Count; i++)
            frameTimes.Add(presentTimestampsMs[i] - presentTimestampsMs[i - 1]);

        // FPS do último segundo (pelo relógio dos eventos, imune ao atraso de entrega do ETW).
        double last = presentTimestampsMs[^1];
        int first = 0;
        while (presentTimestampsMs[first] < last - 1000) first++;
        double span = last - presentTimestampsMs[first];
        int frames = presentTimestampsMs.Count - 1 - first;
        double fps = span > 0 ? frames * 1000 / span : 0;
        if (!double.IsFinite(fps) || fps > MaxPlausibleFps) fps = 0;

        // 1% low: definição única do programa (média dos piores 1%);
        // frametime zero de instantes iguais não entra na conta. Ao vivo,
        // só publica com pelo menos 100 frametimes válidos: antes disso
        // o "1% low" seria só a pior travada de carregamento. Zero aqui
        // é o marcador de sem leitura que a apresentação já traduz.
        int validFrameTimes = frameTimes.Count(t => double.IsFinite(t) && t > 0);
        // Sem FPS no último segundo (rajada implausível, pausa), o 1% low
        // da janela antiga também é sem leitura: overlay não mostra
        // "FPS —" ao lado de um 1% low velho como se fosse atual.
        double low1 = fps > 0 && validFrameTimes >= 100
            ? GpuBenchStatistics.Low1Fps(frameTimes) : 0;
        if (!double.IsFinite(low1) || low1 > MaxPlausibleFps) low1 = 0;

        var recent = frameTimes.Skip(Math.Max(0, frameTimes.Count - RecentCount)).ToList();
        return new FrameStats(processId, processName ?? "", fps, fps > 0 ? 1000 / fps : 0, low1, recent);
    }

    /// <summary>Teto de instantes guardados por processo: 2.000 FPS
    /// sustentados na janela de 10 s. Rajada acima disso descarta o mais
    /// antigo; a estatística segue da parte recente, sem fila sem fim.</summary>
    public const int MaxPresentsPerPid = 20_000;

    /// <summary>Enfileira um instante mantendo janela e teto: poda o que
    /// saiu da janela e, persistindo excesso, o mais antigo. Instante não
    /// finito não entra.</summary>
    internal static void EnqueueCapped(Queue<double> queue, double t, double windowMs, int maxCount)
    {
        if (!double.IsFinite(t) || maxCount <= 0) return;
        queue.Enqueue(t);
        while (queue.Count > 0 && queue.Peek() < t - windowMs) queue.Dequeue();
        while (queue.Count > maxCount) queue.Dequeue();
    }

    /// <summary>PIDs sem evento há mais que o limite: a coleta poda essas
    /// filas para sessão longa de overlay não acumular processo morto
    /// (nem misturar janela antiga em reuso de PID).</summary>
    internal static List<int> StalePids(
        IReadOnlyDictionary<int, long> lastSeen, Func<long, double> elapsedSeconds, double maxAgeSeconds) =>
        lastSeen.Where(kv => elapsedSeconds(kv.Value) > maxAgeSeconds)
                .Select(kv => kv.Key).ToList();

    /// <summary>Mínimo de apresentações para publicar estatística de um
    /// processo: abaixo disso é sem leitura, não número inventado.</summary>
    internal const int MinPresentsForStats = 3;

    /// <summary>Idade máxima (s) do último frame para a estatística ser
    /// atual: processo que parou de apresentar é sem leitura, mesmo com
    /// fila cheia de frames antigos.</summary>
    internal const double FreshStatsMaxAgeSeconds = 2;

    /// <summary>A estatística de um processo só é atual com base mínima
    /// de apresentações e frame recente. Idade não finita (relógio
    /// ilegível) é sem leitura: falha fechada, nunca número velho.</summary>
    internal static bool HasFreshStats(int presentCount, double secondsSinceLastPresent) =>
        presentCount >= MinPresentsForStats
        && double.IsFinite(secondsSinceLastPresent)
        && secondsSinceLastPresent <= FreshStatsMaxAgeSeconds;

    /// <summary>O que fazer quando um processo novo apresenta frame e o
    /// rastreio já está no teto: admitir direto, podar os mortos antes ou
    /// recusar o novo (sessão longa não cresce sem fim).</summary>
    internal enum NewPidDecision { Admit, PruneThenAdmit, Reject }

    /// <summary>Decisão de admissão de processo novo no rastreio de
    /// frames. Teto inválido (zero/negativo) recusa: falha fechada.
    /// Contagem de mortos negativa é tratada como zero.</summary>
    internal static NewPidDecision DecideNewPid(int trackedCount, int staleCount, int maxTracked)
    {
        if (maxTracked <= 0) return NewPidDecision.Reject;
        if (trackedCount < maxTracked) return NewPidDecision.Admit;
        return trackedCount - Math.Max(0, staleCount) < maxTracked
            ? NewPidDecision.PruneThenAdmit
            : NewPidDecision.Reject;
    }
}
