using Xunit;

namespace ResetExplode.Tests;

public sealed class BottleneckRulesTests
{
    private static LoadSample Sample(
        float? gpuLoad = null, float? cpuTotal = null, float? cpuMaxCore = null,
        double? vramPct = null, float? ramPct = null, float? cpuTemp = null,
        bool gpuThermalCap = false, double? fps = null) =>
        new(gpuLoad, cpuTotal, cpuMaxCore, null, vramPct, ramPct, null, cpuTemp, gpuThermalCap, fps);

    [Fact]
    public void Classify_SemLeituras_NadaNoLimite()
    {
        Assert.Equal(Limiter.Capped, Sample().Classify());
    }

    [Theory]
    [InlineData(97.0, Limiter.Vram)]
    [InlineData(96.6, Limiter.Vram)]
    [InlineData(96.4, Limiter.Capped)]
    public void Classify_LimiarDeVram(double vramPct, Limiter expected)
    {
        Assert.Equal(expected, Sample(vramPct: vramPct).Classify());
    }

    [Fact]
    public void Classify_VramCheia_TemPrioridadeSobreTodoOResto()
    {
        var s = Sample(gpuLoad: 99, cpuMaxCore: 99, vramPct: 99, ramPct: 99, cpuTemp: 100, gpuThermalCap: true);
        Assert.Equal(Limiter.Vram, s.Classify());
    }

    [Theory]
    [InlineData(95f, false, Limiter.Thermal)]
    [InlineData(94.6f, false, Limiter.Thermal)]
    [InlineData(94.4f, false, Limiter.Capped)]
    [InlineData(null, true, Limiter.Thermal)]
    public void Classify_LimiteTermico(float? cpuTemp, bool gpuThermalCap, Limiter expected)
    {
        Assert.Equal(expected, Sample(cpuTemp: cpuTemp, gpuThermalCap: gpuThermalCap).Classify());
    }

    [Fact]
    public void Classify_Termico_TemPrioridadeSobreGpuECpu()
    {
        Assert.Equal(Limiter.Thermal, Sample(gpuLoad: 99, cpuMaxCore: 99, cpuTemp: 96).Classify());
    }

    [Theory]
    [InlineData(90f, Limiter.Gpu)]
    [InlineData(89.6f, Limiter.Gpu)]
    [InlineData(89.4f, Limiter.Capped)]
    public void Classify_LimiarDeGpu(float gpuLoad, Limiter expected)
    {
        Assert.Equal(expected, Sample(gpuLoad: gpuLoad).Classify());
    }

    [Fact]
    public void Classify_GpuSaturada_TemPrioridadeSobreCpu()
    {
        Assert.Equal(Limiter.Gpu, Sample(gpuLoad: 95, cpuMaxCore: 99).Classify());
    }

    [Theory]
    [InlineData(null, 85f, Limiter.Cpu)]
    [InlineData(85f, null, Limiter.Cpu)]
    [InlineData(84.6f, null, Limiter.Cpu)]
    [InlineData(84.4f, 84.4f, Limiter.Capped)]
    public void Classify_LimiarDeCpu(float? cpuTotal, float? cpuMaxCore, Limiter expected)
    {
        Assert.Equal(expected, Sample(cpuTotal: cpuTotal, cpuMaxCore: cpuMaxCore).Classify());
    }

    [Theory]
    [InlineData(92f, Limiter.Ram)]
    [InlineData(91.6f, Limiter.Ram)]
    [InlineData(91.4f, Limiter.Capped)]
    public void Classify_LimiarDeRam(float ramPct, Limiter expected)
    {
        Assert.Equal(expected, Sample(ramPct: ramPct).Classify());
    }

    [Fact]
    public void Classify_Cpu_TemPrioridadeSobreRam()
    {
        Assert.Equal(Limiter.Cpu, Sample(cpuMaxCore: 90, ramPct: 99).Classify());
    }

    [Fact]
    [Fact]
    public void Advice_Termico_RotulaAReferenciaGeral()
    {
        // MF-ANCORA-ROTULO-GENERICO (E1-03): a regua de 95 °C do
        // gargalo termico e generica e o conselho diz isso.
        string advice = BottleneckRules.Advice(Limiter.Thermal);
        Assert.Contains("faixa de referência geral", advice);
        Assert.Contains("não o limite oficial do seu modelo", advice);
    }

    [Fact]
    public void TitleEAdvice_TodosOsLimitadores_TemTextoProprio()
    {
        var limiters = Enum.GetValues<Limiter>();
        Assert.Equal(limiters.Length, limiters.Select(BottleneckRules.Title).Distinct().Count());
        Assert.All(limiters, l =>
        {
            Assert.False(string.IsNullOrWhiteSpace(BottleneckRules.Title(l)));
            Assert.False(string.IsNullOrWhiteSpace(BottleneckRules.Advice(l)));
            // A fachada antiga continua valendo para os chamadores atuais.
            Assert.Equal(BottleneckRules.Title(l), BottleneckAnalyzer.Title(l));
            Assert.Equal(BottleneckRules.Advice(l), BottleneckAnalyzer.Advice(l));
        });
    }

    [Theory]
    [InlineData(200.0, 100.0, "muito mais forte")]
    [InlineData(180.0, 100.0, "um pouco à frente")] // 1.8 não é > 1.8
    [InlineData(131.0, 100.0, "um pouco à frente")]
    [InlineData(130.0, 100.0, "equilibrado")] // 1.3 não é > 1.3
    [InlineData(70.0, 100.0, "equilibrado")] // 0.7 entra no >= 0.7
    [InlineData(69.0, 100.0, "CPU mais forte")]
    [InlineData(41.0, 100.0, "CPU mais forte")]
    [InlineData(40.0, 100.0, "muito fraca")] // 0.4 não é > 0.4
    public void Balance_FaixasNosLimiares(double gpuIdx, double cpuIdx, string trecho)
    {
        var (ratio, text) = BottleneckRules.Balance(gpuIdx, cpuIdx);
        Assert.Equal(gpuIdx / cpuIdx, ratio, precision: 10);
        Assert.Contains(trecho, text);
        Assert.Equal(text, BottleneckAnalyzer.Balance(gpuIdx, cpuIdx).Text);
    }

    [Fact]
    public void Session_Vazia_SemPrincipalNemMedias()
    {
        var session = new BottleneckSession();
        Assert.Equal(0, session.Count);
        Assert.Null(session.Main);
        Assert.Empty(session.Distribution());
        Assert.Null(session.AvgFps);
        Assert.Null(session.Avg(s => s.GpuLoad));
        Assert.Null(session.Max(s => s.VramPct));
    }

    [Fact]
    public void Session_DistribuicaoPrincipalEMedias()
    {
        var session = new BottleneckSession();
        session.Add(Sample(gpuLoad: 95, vramPct: 50, fps: 60));
        session.Add(Sample(gpuLoad: 96, vramPct: 60, fps: 90));
        session.Add(Sample(cpuMaxCore: 95, vramPct: 55, fps: 30));
        session.Add(Sample(fps: 0)); // FPS zero = desktop, fora do diagnóstico

        Assert.Equal(4, session.Count);
        Assert.Equal(3, session.GameCount);
        Assert.True(session.SawGame);
        // 3 amostras de jogo: distribuição existe, veredito ainda não.
        Assert.Null(session.Main);
        var dist = session.Distribution();
        Assert.Equal(Limiter.Gpu, dist[0].Limiter);
        Assert.Equal(100.0 * 2 / 3, dist[0].Pct, precision: 6);
        Assert.Equal(100, dist.Sum(d => d.Pct), precision: 6);
        Assert.Equal(60, session.AvgFps!.Value, precision: 6);
        Assert.Equal(95.5, session.Avg(s => s.GpuLoad)!.Value, precision: 6);
        Assert.Equal(60, session.Max(s => s.VramPct)!.Value, precision: 6);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(0, 100)]
    [InlineData(double.NaN, 100)]
    [InlineData(100, double.PositiveInfinity)]
    public void Balance_IndiceInvalidoNaoInventaVeredito(double gpuIdx, double cpuIdx)
    {
        var (ratio, text) = BottleneckRules.Balance(gpuIdx, cpuIdx);
        Assert.Equal(0, ratio);
        Assert.Contains("Sem índice", text);
    }

    [Fact]
    public void Classify_LeituraNaoFinitaNuncaDispara()
    {
        Assert.Equal(Limiter.Capped, Sample(
            gpuLoad: float.NaN, cpuMaxCore: float.PositiveInfinity,
            vramPct: double.NaN, ramPct: float.NaN, cpuTemp: float.NaN).Classify());
    }

    [Fact]
    public void Session_Empate_DesempataPorSeveridadeNaoPorOrdem()
    {
        static BottleneckSession Sessao(bool gpuPrimeiro)
        {
            var s = new BottleneckSession();
            for (int i = 0; i < 5; i++)
                s.Add(gpuPrimeiro
                    ? Sample(gpuLoad: 95, fps: 60)
                    : Sample(cpuTemp: 96, fps: 60));
            for (int i = 0; i < 5; i++)
                s.Add(gpuPrimeiro
                    ? Sample(cpuTemp: 96, fps: 60)
                    : Sample(gpuLoad: 95, fps: 60));
            return s;
        }
        // 50% GPU x 50% térmico nas duas ordens: principal é o térmico
        // (prioridade do Classify), não quem apareceu primeiro.
        Assert.Equal(Limiter.Thermal, Sessao(gpuPrimeiro: true).Main);
        Assert.Equal(Limiter.Thermal, Sessao(gpuPrimeiro: false).Main);
        Assert.Equal(
            Sessao(gpuPrimeiro: true).Distribution().Select(d => d.Limiter),
            Sessao(gpuPrimeiro: false).Distribution().Select(d => d.Limiter));
    }

    [Fact]
    public void Session_DesktopNaoDominaVereditoDoJogo()
    {
        var session = new BottleneckSession();
        for (int i = 0; i < 59; i++)
            session.Add(Sample(cpuMaxCore: 100, gpuLoad: 5)); // desktop, sem FPS
        session.Add(Sample(gpuLoad: 95, fps: 60)); // 1 s de jogo
        Assert.Equal(60, session.Count);
        Assert.Equal(1, session.GameCount);
        Assert.Null(session.Main); // 1 s de jogo não diagnostica
        var dist = session.Distribution();
        Assert.Single(dist);
        Assert.Equal(100, dist[0].Pct, precision: 6);
        Assert.Equal(95, session.Avg(s => s.GpuLoad)!.Value, precision: 6);
    }

    [Fact]
    public void Session_TetoDeAmostrasEMediasSemNaN()
    {
        var session = new BottleneckSession();
        for (int i = 0; i < BottleneckSession.MaxSamples + 5; i++)
            session.Add(Sample(gpuLoad: 95, fps: double.NaN));
        session.Add(null);
        Assert.Equal(BottleneckSession.MaxSamples, session.Count);
        Assert.Null(session.AvgFps);
        // Sem FPS de jogo não há média de diagnóstico (era média de desktop).
        Assert.False(session.SawGame);
        Assert.Null(session.Avg(s => s.GpuLoad));
        Assert.Null(session.Main);
        Assert.Empty(session.Distribution());
    }

    [Fact]
    public void SemSensor_NaoEDiagnosticoNemNaSessao()
    {
        var semSensor = new LoadSample(null, null, null, null, null, null,
            null, null, false, 60);
        Assert.False(semSensor.HasSensorData);
        var session = new BottleneckSession();
        for (int i = 0; i < 30; i++) session.Add(semSensor);
        Assert.Equal(30, session.GameCount);
        Assert.Equal(0, session.DiagnosticCount);
        Assert.Null(session.Main);
        Assert.Empty(session.Distribution());
    }

    [Theory]
    [InlineData(0, 8, 0)]
    [InlineData(4, 8, 50)]
    [InlineData(8, 8, 100)]
    public void VramPercent_LeituraPlausivel(double used, double total, double expected) =>
        Assert.Equal(expected, BottleneckRules.VramPercent(used, total));

    [Theory]
    [InlineData(9, 8)]      // usado acima do total: sensor divergente
    [InlineData(-1, 8)]
    [InlineData(4, 0)]
    [InlineData(4, -8)]
    [InlineData(double.NaN, 8)]
    [InlineData(4, double.PositiveInfinity)]
    public void VramPercent_ImplausivelViraSemLeitura(double used, double total) =>
        Assert.Null(BottleneckRules.VramPercent(used, total));

    [Fact]
    public void Sessao_ComAmostrasSuficientes_DaVeredito()
    {
        var session = new BottleneckSession();
        for (int i = 0; i < BottleneckSession.MinDiagnosticSamples; i++)
            session.Add(Sample(gpuLoad: 95, fps: 60));
        Assert.Equal(Limiter.Gpu, session.Main);
    }
}

public sealed class BottleneckLoadEvidenceTests
{
    [Fact]
    public void SessaoSoComRam_NaoDiagnosticaNadaNoLimite()
    {
        var session = new BottleneckSession { Duration = TimeSpan.FromMinutes(1) };
        for (int i = 0; i < 15; i++)
            session.Add(new LoadSample(
                GpuLoad: null, CpuTotal: null, CpuMaxCore: null, BusiestCore: null,
                VramPct: null, RamPct: 50, GpuTemp: null, CpuTemp: null,
                GpuThermalCap: false, Fps: 120));
        Assert.Equal(0, session.DiagnosticCount);
        Assert.Null(session.Main);
    }

    [Fact]
    public void CappedComCargaGpuECpu_Diagnostica()
    {
        var s = new LoadSample(40, 30, null, null, null, 50, null, null, false, 120);
        Assert.True(s.HasLoadEvidence);
        Assert.True(s.SupportsDiagnosis(Limiter.Capped));
        var parcial = new LoadSample(null, 30, null, null, null, 50, null, null, false, 120);
        Assert.False(parcial.SupportsDiagnosis(Limiter.Capped));
        // Limitador positivo continua valendo com o sensor que disparou.
        Assert.True(parcial.SupportsDiagnosis(Limiter.Cpu));
    }
}
