namespace ResetExplode;

public enum Limiter { Gpu, Cpu, Vram, Ram, Thermal, Capped }

/// <summary>
/// Regras puras do diagnóstico de gargalo: sem leitura de sensores, sem UI.
/// A coleta (LibreHardwareMonitor + NVML) fica em <see cref="BottleneckAnalyzer"/>;
/// aqui só entra a decisão sobre uma amostra já coletada, o que permite testar
/// cada limiar e a ordem de prioridade sem hardware.
/// </summary>
public static class BottleneckRules
{
    /// <summary>VRAM a partir daqui (%) é tratada como cheia.</summary>
    public const double VramFullPct = 97;

    /// <summary>Percentual de VRAM só com leitura plausível: usado
    /// negativo ou acima do total é sensor divergente, não "VRAM
    /// cheia" — sem isto o gargalo classificava limitador por um
    /// percentual acima de 100% (mesma regra do RamLoadPct).</summary>
    public static double? VramPercent(double used, double total) =>
        double.IsFinite(used) && double.IsFinite(total)
        && total > 0 && used >= 0 && used <= total
            ? 100.0 * used / total
            : null;

    /// <summary>Temperatura da CPU a partir daqui (°C) é tratada como limite térmico.</summary>
    public const float CpuThermalTempC = 95;

    /// <summary>Uso da GPU a partir daqui (%) é o limite esperado em jogo pesado.</summary>
    public const float GpuSaturatedPct = 90;

    /// <summary>Uso de CPU (total ou núcleo mais ocupado) a partir daqui (%) indica gargalo de CPU.</summary>
    public const float CpuSaturatedPct = 85;

    /// <summary>Uso de RAM a partir daqui (%) é tratado como memória cheia.</summary>
    public const float RamFullPct = 92;

    public static string Title(Limiter l) => l switch
    {
        Limiter.Gpu => "GPU no limite",
        Limiter.Cpu => "Gargalo de CPU",
        Limiter.Vram => "Memória de vídeo cheia",
        Limiter.Ram => "Memória RAM cheia",
        Limiter.Thermal => "Limitado por temperatura",
        _ => "Nada no limite"
    };

    public static string Advice(Limiter l) => l switch
    {
        Limiter.Gpu => "Normal em jogos pesados: a placa de vídeo está sendo bem aproveitada. Para mais FPS, reduza " +
                       "resolução ou qualidade gráfica, ou ative DLSS/FSR.",
        Limiter.Cpu => "A CPU (ou um núcleo dela) não acompanha a GPU. Subir resolução/gráficos quase não custa FPS. " +
                       "Para ganhar FPS: reduza opções que pesam na CPU (distância de visão, multidões, física), feche " +
                       "programas em segundo plano e confira se o XMP/EXPO da RAM está ativo na BIOS.",
        Limiter.Vram => "A memória da placa de vídeo encheu, o que causa travadas. Reduza a qualidade das texturas " +
                        "ou a resolução.",
        Limiter.Ram => "Pouca RAM livre: o Windows passa a usar o disco e o jogo engasga. Feche navegadores e outros programas.",
        // MF-ANCORA-ROTULO-GENERICO (E1-03): a regua termica daqui
        // (CpuThermalTempC) e a faixa de referencia geral, nao o
        // limite oficial do modelo — o conselho diz isso.
        Limiter.Thermal => "Temperatura alta está derrubando o clock. Verifique ventilação do gabinete, poeira e pasta térmica. " +
                       "(A régua de temperatura é a faixa de referência geral, não o limite oficial do seu modelo.)",
        _ => "Nem CPU nem GPU estão no limite: provavelmente há trava de FPS, V-Sync/G-Sync limitando, ou o jogo " +
             "está em menu/pausa. Normal se o FPS já é o desejado."
    };

    /// <summary>Equilíbrio teórico pelo desempenho relativo (GPU: RTX 4070 = 100; CPU: Ryzen 7 7700X = 100).</summary>
    public static (double Ratio, string Text) Balance(double gpuIdx, double cpuIdx)
    {
        // Índice inválido não vira "GPU muito forte/fraca" por divisão por
        // zero ou NaN caindo no último ramo.
        if (!double.IsFinite(gpuIdx) || !double.IsFinite(cpuIdx) || gpuIdx <= 0 || cpuIdx <= 0)
            return (0, "Sem índice de desempenho para comparar CPU e GPU nesta máquina.");
        double ratio = gpuIdx / cpuIdx;
        string text = ratio switch
        {
            > 1.8 => "GPU muito mais forte que a CPU: em boa parte dos jogos a CPU vai limitar o FPS, principalmente em 1080p.",
            > 1.3 => "GPU um pouco à frente da CPU: jogos competitivos em 1080p tendem a ficar limitados pela CPU; " +
                     "em 1440p/4K a GPU volta a ser o limite.",
            >= 0.7 => "Hardware equilibrado: na maioria dos jogos a GPU será o limite, que é o cenário ideal.",
            > 0.4 => "CPU mais forte que a GPU: a placa de vídeo é o limite. Upgrade de GPU traria o maior ganho.",
            _ => "GPU muito fraca para esta CPU: a placa de vídeo limita quase tudo."
        };
        return (ratio, text);
    }
}

/// <summary>Uma leitura (1/s) de tudo que pode limitar o FPS.</summary>
public sealed record LoadSample(
    float? GpuLoad, float? CpuTotal, float? CpuMaxCore, string? BusiestCore,
    double? VramPct, float? RamPct, float? GpuTemp, float? CpuTemp, bool GpuThermalCap, double? Fps)
{
    /// <summary>
    /// Regras (na ordem): VRAM cheia → térmico → GPU ≥ 90% (normal em jogo pesado) → CPU/núcleo ≥ 85% com GPU sobrando →
    /// RAM cheia → nada no limite (trava de FPS, V-Sync ou menu).
    /// Leitura ausente (null) nunca dispara uma regra.
    /// </summary>
    /// <summary>Algum sensor respondeu? Sem nenhuma leitura finita,
    /// Classify cai em Capped por ausência de evidência — isso não é
    /// diagnóstico ("nada no limite") e quem apresenta precisa saber.</summary>
    public bool HasSensorData =>
        GpuThermalCap ||
        (GpuLoad is { } g && float.IsFinite(g)) ||
        (CpuTotal is { } ct && float.IsFinite(ct)) ||
        (CpuMaxCore is { } cm && float.IsFinite(cm)) ||
        (VramPct is { } v && double.IsFinite(v)) ||
        (RamPct is { } r && float.IsFinite(r)) ||
        (GpuTemp is { } gt && float.IsFinite(gt)) ||
        (CpuTemp is { } cput && float.IsFinite(cput));

    /// <summary>Evidência mínima para afirmar "nada no limite":
    /// carga de GPU E de CPU (total ou núcleo) lidas. Um sensor
    /// qualquer (ex.: só RAM) não prova que CPU/GPU estão livres.</summary>
    public bool HasLoadEvidence =>
        GpuLoad is { } g && float.IsFinite(g) &&
        ((CpuTotal is { } ct && float.IsFinite(ct)) ||
         (CpuMaxCore is { } cm && float.IsFinite(cm)));

    /// <summary>Amostra sustenta diagnóstico: limitador positivo vale
    /// com o sensor que disparou; Capped só com carga GPU+CPU lidas.</summary>
    public bool SupportsDiagnosis(Limiter limiter) =>
        limiter != Limiter.Capped || HasLoadEvidence;

    public Limiter Classify()
    {
        // Leitura não finita (NaN/infinito de sensor) nunca dispara regra.
        // Limiar pelo valor EXIBIDO nos medidores (inteiro): GPU a
        // 89,6% mostra "90 %" e o veredito precisa acompanhar a tela,
        // não dizer "nada no limite" (mesma régua do resto do app).
        static bool AtLeast(double? value, double threshold) =>
            value is { } v && double.IsFinite(v)
            && Math.Round(v, MidpointRounding.AwayFromZero) >= threshold;
        static bool AtLeastF(float? value, float threshold) =>
            value is { } v && float.IsFinite(v)
            && Math.Round(v, MidpointRounding.AwayFromZero) >= threshold;
        if (AtLeast(VramPct, BottleneckRules.VramFullPct)) return Limiter.Vram;
        if (GpuThermalCap || AtLeastF(CpuTemp, BottleneckRules.CpuThermalTempC)) return Limiter.Thermal;
        if (AtLeastF(GpuLoad, BottleneckRules.GpuSaturatedPct)) return Limiter.Gpu;
        // GPU saturada já saiu acima; GPU sem leitura não impede o diagnóstico de CPU.
        if (AtLeastF(CpuMaxCore, BottleneckRules.CpuSaturatedPct)
            || AtLeastF(CpuTotal, BottleneckRules.CpuSaturatedPct)) return Limiter.Cpu;
        if (AtLeastF(RamPct, BottleneckRules.RamFullPct)) return Limiter.Ram;
        return Limiter.Capped;
    }

}

/// <summary>Acumula amostras durante uma sessão de jogo e produz o relatório.</summary>
public sealed class BottleneckSession
{
    /// <summary>Teto de amostras guardadas (1/s: duas horas); sessão longa
    /// mantém as mais recentes em vez de crescer sem limite.</summary>
    internal const int MaxSamples = 7200;

    private readonly List<(LoadSample Sample, Limiter Limiter)> _samples = new();
    private readonly long _startTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
    public DateTime Start { get; } = DateTime.Now;
    public TimeSpan Duration { get; init; }
    public int Count => _samples.Count;
    /// <summary>Cópia somente-leitura das amostras para histórico/CSV.</summary>
    public IReadOnlyList<(LoadSample Sample, Limiter Limiter)> Samples => _samples.ToList();
    // Relógio monotônico: mudança de hora/fuso não encerra nem prorroga a sessão.
    public bool Done => Elapsed >= Duration;
    /// <summary>Decorrido monotônico: ajuste de relógio/fuso não
    /// exibe duração negativa nem prorroga/encerra a sessão.</summary>
    public TimeSpan Elapsed =>
        System.Diagnostics.Stopwatch.GetElapsedTime(_startTimestamp);

    public void Add(LoadSample? s)
    {
        if (s == null) return;
        if (_samples.Count >= MaxSamples) _samples.RemoveAt(0);
        _samples.Add((s, s.Classify()));
    }

    /// <summary>Amostra com jogo de verdade: FPS finito e positivo.
    /// Desktop/menu sem FPS não entra no diagnóstico da sessão.</summary>
    private static bool HasGame(LoadSample s) =>
        s.Fps is { } fps && double.IsFinite(fps) && fps > 0;

    private List<(LoadSample Sample, Limiter Limiter)> GameSamples =>
        _samples.Where(x => HasGame(x.Sample)).ToList();

    private List<(LoadSample Sample, Limiter Limiter)> DiagnosticSamples =>
        _samples.Where(x => HasGame(x.Sample) && x.Sample.SupportsDiagnosis(x.Limiter)).ToList();

    /// <summary>Amostras com FPS de jogo (o restante é desktop).</summary>
    public int GameCount => _samples.Count(x => HasGame(x.Sample));
    public bool SawGame => GameCount > 0;

    /// <summary>Mínimo de amostras com jogo E sensor para veredito:
    /// 1 s de jogo no fim da sessão não diagnostica nada.</summary>
    public const int MinDiagnosticSamples = 10;

    /// <summary>Amostras que sustentam diagnóstico: jogo + evidência
    /// do limitador (Capped exige carga de GPU e CPU lidas).</summary>
    public int DiagnosticCount =>
        _samples.Count(x => HasGame(x.Sample) && x.Sample.SupportsDiagnosis(x.Limiter));

    // Distribuição, limitador principal e médias/maximos são só das
    // amostras com jogo: 59 s de desktop + 1 s de jogo não podem gerar
    // veredito dominado pelo desktop. As amostras brutas (Samples/CSV)
    // continuam completas, segundo a segundo.
    public IReadOnlyList<(Limiter Limiter, double Pct)> Distribution()
    {
        var game = DiagnosticSamples;
        // Empate percentual desempata pela prioridade do Classify
        // (Vram > Thermal > Gpu > Cpu > Ram > Capped): sem isso o
        // limitador principal mudava conforme quem apareceu primeiro.
        static int Priority(Limiter l) => l switch
        {
            Limiter.Vram => 0,
            Limiter.Thermal => 1,
            Limiter.Gpu => 2,
            Limiter.Cpu => 3,
            Limiter.Ram => 4,
            _ => 5,
        };
        return game.GroupBy(x => x.Limiter)
                .Select(g => (g.Key, 100.0 * g.Count() / Math.Max(1, game.Count)))
                .OrderByDescending(x => x.Item2)
                .ThenBy(x => Priority(x.Key)).ToList();
    }

    public Limiter? Main => DiagnosticCount < MinDiagnosticSamples
        ? null : Distribution()[0].Limiter;

    public double? AvgFps
    {
        get
        {
            var f = _samples.Where(x => x.Sample.Fps is { } fps && double.IsFinite(fps) && fps > 0).Select(x => x.Sample.Fps!.Value).ToList();
            return f.Count > 0 ? f.Average() : null;
        }
    }

    public double? Avg(Func<LoadSample, float?> sel)
    {
        var v = GameSamples.Select(x => sel(x.Sample)).Where(x => x is { } f && float.IsFinite(f)).Select(x => (double)x!.Value).ToList();
        return v.Count > 0 ? v.Average() : null;
    }

    public double? Max(Func<LoadSample, double?> sel)
    {
        var v = GameSamples.Select(x => sel(x.Sample)).Where(x => x is { } d && double.IsFinite(d)).Select(x => x!.Value).ToList();
        return v.Count > 0 ? v.Max() : null;
    }
}
