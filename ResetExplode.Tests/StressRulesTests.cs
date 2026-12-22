using System.Diagnostics;
using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Segurança do teste de estresse: limites digitados e parada automática.</summary>
public sealed class StressRulesTests
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    [Fact]
    public void Validate_AceitaVirgulaDecimal()
    {
        var input = StressRules.Validate("92,5", "85", "1,5", gpuEnabled: true, PtBr);
        Assert.Null(input.Error);
        Assert.Equal(92.5, input.CpuLimit);
        Assert.Equal(85, input.GpuLimit);
        Assert.Equal(1.5, input.Minutes);
    }

    [Theory]
    [InlineData("39", "85", "10", true)]
    [InlineData("111", "85", "10", true)]
    [InlineData("abc", "85", "10", true)]
    [InlineData("NaN", "85", "10", true)]
    [InlineData("90", "101", "10", true)]
    [InlineData("90", "85", "-1", true)]
    [InlineData("90", "85", "NaN", true)]
    [InlineData("90", "85", "1441", true)]
    [InlineData("90", "85", "1440", true)]
    [InlineData("90", "85", "11", true)]
    [InlineData("90", "85", "0", true)]
    [InlineData("90", "85", "1e300", true)]
    [InlineData("90", "85", "99999999999", true)]
    [InlineData("", "85", "10", true)]
    public void Validate_RejeitaForaDaFaixa(string cpu, string gpu, string duration, bool gpuOn) =>
        Assert.NotNull(StressRules.Validate(cpu, gpu, duration, gpuOn, PtBr).Error);

    [Fact]
    public void Validate_SemGpuIgnoraLimiteDaGpu()
    {
        var input = StressRules.Validate("90", "lixo", "5", gpuEnabled: false, PtBr);
        Assert.Null(input.Error);
        Assert.Equal(5, input.Minutes);
    }

    private static string? Stop(bool cpuRunning = true, float? cpuTemp = 70, bool gpuRunning = false,
                                float? gpuTemp = null, long errors = 0, bool burnRunning = true,
                                string? burnError = null, double durationMin = 0, double elapsedMin = 0) =>
        StressRules.StopReason(cpuRunning, cpuTemp, 90, gpuRunning, gpuTemp, 85, errors,
                               burnRunning, burnError,
                               TimeSpan.FromMinutes(durationMin), TimeSpan.FromMinutes(elapsedMin));

    [Fact]
    public void StopReason_OrdemDePrioridade()
    {
        Assert.Null(Stop());
        Assert.Contains("CPU", Stop(cpuTemp: 90, errors: 5)); // temperatura antes dos erros
        Assert.Contains("GPU", Stop(gpuRunning: true, gpuTemp: 85, errors: 5));
        Assert.Contains("memória", Stop(errors: 2));
        Assert.Contains("fechada", Stop(gpuRunning: true, burnRunning: false));
        Assert.Contains("falha na GPU (x)", Stop(gpuRunning: true, burnRunning: false, burnError: "x"));
        Assert.Contains("tempo esgotado", Stop(durationMin: 10, elapsedMin: 10));
    }

    [Fact]
    public void StopReason_SoComTesteRodando()
    {
        Assert.Null(Stop(cpuRunning: false, cpuTemp: 120));
        Assert.Null(Stop(cpuTemp: null));
        Assert.Null(Stop(gpuRunning: false, gpuTemp: 120));
        Assert.Null(Stop(durationMin: 0, elapsedMin: 999)); // sem duração positiva, StopReason não para por tempo (a tela nunca entrega 0: Validate rejeita)
        Assert.Null(Stop(durationMin: 10, elapsedMin: 9.9));
    }

    [Fact]
    public void StopReason_SensorQueSumiuAlemDaCarenciaAborta()
    {
        // Dentro da carência continua; no limite aborta (CPU e GPU).
        Assert.Null(StressRules.StopReason(true, null, 90, false, null, 85, 0,
            true, null, TimeSpan.Zero, TimeSpan.FromMinutes(1),
            cpuSensorMissing: StressRules.SensorMissingGrace - TimeSpan.FromMilliseconds(1)));
        Assert.Contains("sensor de temperatura da CPU",
            StressRules.StopReason(true, null, 90, false, null, 85, 0,
                true, null, TimeSpan.Zero, TimeSpan.FromMinutes(1),
                cpuSensorMissing: StressRules.SensorMissingGrace));
        Assert.Contains("sensor de temperatura da GPU",
            StressRules.StopReason(false, null, 90, true, null, 85, 0,
                true, null, TimeSpan.Zero, TimeSpan.FromMinutes(1),
                gpuSensorMissing: StressRules.SensorMissingGrace));
        // Leitura presente zera o problema mesmo com ticks antigos, e
        // quem começou sem sensor (ticks 0) não é abortado por isso.
        Assert.Null(StressRules.StopReason(true, 70, 90, false, null, 85, 0,
            true, null, TimeSpan.Zero, TimeSpan.FromMinutes(1),
            cpuSensorMissing: TimeSpan.FromSeconds(99)));
        Assert.Null(Stop(cpuTemp: null));
    }

    [Fact]
    public void StopReason_RamQueNaoAlocouAborta()
    {
        Assert.Contains("não conseguiu alocar",
            StressRules.StopReason(true, 70, 90, false, null, 85, 0,
                true, null, TimeSpan.Zero, TimeSpan.FromMinutes(1),
                ramAllocationFailed: true));
        Assert.Null(StressRules.StopReason(true, 70, 90, false, null, 85, 0,
            true, null, TimeSpan.Zero, TimeSpan.FromMinutes(1),
            ramAllocationFailed: false));
    }

    [Fact]
    public void Validate_DuracaoNoTetoAceita()
    {
        // C-21 (decisão de Gabriel, 2026-12-21): stress com teto de
        // 10 minutos e parada automática avisada. O comportamento
        // anterior aceitava 0 ("sem limite", rodava até parada manual)
        // e até 1440 minutos — os testes antigos FIXAVAM esse erro e
        // foram emendados aqui com esta justificativa.
        Assert.Equal(10, StressRules.MaxMinutes);
        Assert.Null(StressRules.Validate("90", "85", "10", true, PtBr).Error);
        Assert.Null(StressRules.Validate("90", "85", "1", true, PtBr).Error);
        Assert.NotNull(StressRules.Validate("90", "85", "0", true, PtBr).Error);
        Assert.NotNull(StressRules.Validate("90", "85", "11", true, PtBr).Error);
        Assert.NotNull(StressRules.Validate("90", "85", "1440", true, PtBr).Error);
    }

    [Fact]
    public void Tela_DuracaoSemSemLimite_ComAjudaDoTeto()
    {
        // A tela não pode reoferecer o que a regra proíbe: nada de
        // "sem limite" nem do selo "0 = ∞" no campo da duração.
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.DoesNotContain("sem limite", xaml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0 = ∞", xaml, StringComparison.Ordinal);
        int campo = xaml.IndexOf("x:Name=\"TxtDuration\"", StringComparison.Ordinal);
        Assert.True(campo >= 0, "campo TxtDuration não localizado");
        int fim = xaml.IndexOf("/>", campo, StringComparison.Ordinal);
        string elemento = xaml[campo..(fim + 2)];
        Assert.Contains("1 a 10 minutos", elemento, StringComparison.Ordinal);
    }

    [Fact]
    public void EffectiveTemp_AtualizacaoFalhouContaComoAusencia()
    {
        Assert.Equal(70f, StressRules.EffectiveTemp(70f, refreshFailed: false));
        Assert.Null(StressRules.EffectiveTemp(70f, refreshFailed: true));
        Assert.Null(StressRules.EffectiveTemp(null, refreshFailed: false));
        // Sensor congelado abaixo do limite, com a carência vencida,
        // aborta como sensor que sumiu.
        Assert.NotNull(StressRules.StopReason(
            cpuRunning: true,
            StressRules.EffectiveTemp(70f, refreshFailed: true), 90,
            gpuRunning: false, null, 85, 0, false, null,
            TimeSpan.Zero, TimeSpan.FromMinutes(10),
            cpuSensorMissing: StressRules.SensorMissingGrace));
    }
}

public sealed class StressElapsedTests
{
    [Fact]
    public void ElapsedSince_MesmoCarimboZero_EUmSegundoExato()
    {
        long start = Stopwatch.GetTimestamp();
        Assert.Equal(TimeSpan.Zero, StressRules.ElapsedSince(start, start));
        Assert.Equal(TimeSpan.FromSeconds(1),
            StressRules.ElapsedSince(start, start + Stopwatch.Frequency));
    }

    [Fact]
    public void ElapsedSince_CarimboRegressivoViraZeroNuncaNegativo()
    {
        long start = Stopwatch.GetTimestamp();
        Assert.Equal(TimeSpan.Zero, StressRules.ElapsedSince(start, start - 1));
        Assert.Equal(TimeSpan.Zero,
            StressRules.ElapsedSince(start, start - Stopwatch.Frequency * 3600));
    }

    [Fact]
    public void ElapsedSince_SaltoDe24HorasSemEstouro()
    {
        long start = Stopwatch.GetTimestamp();
        Assert.Equal(TimeSpan.FromHours(24),
            StressRules.ElapsedSince(start, start + Stopwatch.Frequency * 86400));
    }

    [Fact]
    public void Janela_StressNaoUsaRelogioDeParedeParaDuracao()
    {
        // Regressão: DateTime.Now como início fazia salto de relógio
        // encerrar antes ou prorrogar a carga além do configurado.
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("_stressStartTimestamp = Stopwatch.GetTimestamp()", janela);
        Assert.DoesNotContain("DateTime _stressStart", janela);
        Assert.DoesNotContain("DateTime.Now - _stressStart", janela);
    }

    [Fact]
    public void ElapsedMonotonico_DecideOTempoEsgotadoNaFronteira()
    {
        long start = Stopwatch.GetTimestamp();
        var quase = StressRules.ElapsedSince(
            start, start + Stopwatch.Frequency * 599);
        var cheio = StressRules.ElapsedSince(
            start, start + Stopwatch.Frequency * 600);
        Assert.Null(StressRules.StopReason(true, 70, 90, false, null, 85, 0,
            true, null, TimeSpan.FromMinutes(10), quase));
        Assert.Contains("tempo esgotado",
            StressRules.StopReason(true, 70, 90, false, null, 85, 0,
                true, null, TimeSpan.FromMinutes(10), cheio));
    }
}

public sealed class StressSupervisorTests
{
    private static long T(double seconds) =>
        (long)(seconds * System.Diagnostics.Stopwatch.Frequency);

    [Fact]
    public void SensorVistoQueSome_AusenciaCresceERecuperacaoZera()
    {
        var sup = new StressSupervisor();
        sup.Reset(cpuSeen: true, gpuSeen: false);
        Assert.Equal(TimeSpan.Zero, sup.Observe(null, null, T(100)).CpuMissing);
        Assert.Equal(TimeSpan.FromSeconds(4.999),
            sup.Observe(null, null, T(100) + T(4.999)).CpuMissing);
        Assert.Equal(StressRules.SensorMissingGrace,
            sup.Observe(null, null, T(100) + T(5)).CpuMissing);
        // Leitura volta: zera; sumir de novo recomeça a carência.
        Assert.Equal(TimeSpan.Zero, sup.Observe(70, null, T(200)).CpuMissing);
        Assert.Equal(TimeSpan.Zero, sup.Observe(null, null, T(300)).CpuMissing);
        Assert.Equal(TimeSpan.FromSeconds(1),
            sup.Observe(null, null, T(301)).CpuMissing);
    }

    [Fact]
    public void QuemNuncaTeveSensor_NuncaContaAusencia()
    {
        var sup = new StressSupervisor();
        sup.Reset(cpuSeen: false, gpuSeen: false);
        var (cpu, gpu) = sup.Observe(null, null, T(10000));
        Assert.Equal(TimeSpan.Zero, cpu);
        Assert.Equal(TimeSpan.Zero, gpu);
    }

    [Fact]
    public void SensorQueApareceNoMeioEDepoisSome_ContaAusencia()
    {
        var sup = new StressSupervisor();
        sup.Reset(cpuSeen: false, gpuSeen: false);
        sup.Observe(65, 60, T(10));
        Assert.Equal(TimeSpan.Zero, sup.Observe(null, 60, T(20)).CpuMissing);
        Assert.Equal(StressRules.SensorMissingGrace,
            sup.Observe(null, 60, T(25)).CpuMissing);
        // GPU presente o tempo todo não conta ausência.
        Assert.Equal(TimeSpan.Zero, sup.Observe(null, 60, T(25)).GpuMissing);
    }

    [Fact]
    public void Janela_SupervisionaAntesDoPainelCosmetico()
    {
        // Regressão estrutural: a decisão térmica morava depois dos
        // textos do painel; exceção persistente no cosmético (NVML,
        // formatação) desligava a proteção sem sinal.
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int supervisiona = janela.IndexOf("SuperviseStressGuarded(sensorsPaused: false)", StringComparison.Ordinal);
        int painel = janela.IndexOf("UpdateStressPanel();", StringComparison.Ordinal);
        Assert.True(supervisiona >= 0 && painel > supervisiona,
            "tick precisa supervisionar antes de atualizar o painel");
        int metodoPainel = janela.IndexOf("private void UpdateStressPanel()", StringComparison.Ordinal);
        int fimPainel = janela.IndexOf("private void UpdateStressHardware()", StringComparison.Ordinal);
        Assert.True(metodoPainel >= 0 && fimPainel > metodoPainel);
        Assert.DoesNotContain("StopReason",
            janela[metodoPainel..fimPainel]);
        // Falha da própria supervisão aborta: carga sem supervisão
        // não continua em silêncio.
        Assert.Contains("supervisão do stress falhou", janela);
    }
}
