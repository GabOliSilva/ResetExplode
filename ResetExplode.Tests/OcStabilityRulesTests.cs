using Xunit;

namespace ResetExplode.Tests;

/// <summary>Regras de falha do verificador de estabilidade OC.</summary>
public sealed class OcStabilityRulesTests
{
    private static string? Eval(
        bool cpu = true, bool gpu = true, float? cpuTemp = 70, float? gpuTemp = 65,
        int memoryErrors = 0, bool burnRunning = true, string? burnError = null,
        HardwareErrors? hw = null) =>
        OcStabilityRules.EvaluateFailure(cpu, gpu, cpuTemp, gpuTemp, memoryErrors,
                                         burnRunning, burnError, hw);

    [Fact]
    public void SemFalha_Continua()
    {
        Assert.Null(Eval());
        Assert.Null(Eval(hw: new HardwareErrors(0, 0, null, null)));
        Assert.Null(Eval(cpuTemp: null, gpuTemp: null));
        Assert.Null(Eval(cpuTemp: float.NaN, gpuTemp: float.NaN));
    }

    [Fact]
    public void LimitesDeTemperatura_Inclusivos()
    {
        Assert.Contains("CPU chegou a 95 °C", Eval(cpuTemp: 95));
        Assert.Null(Eval(cpuTemp: 94.9f));
        Assert.Contains("GPU chegou a 88 °C", Eval(gpuTemp: 88));
        Assert.Null(Eval(gpuTemp: 87.9f));
    }

    [Fact]
    public void AlvoDesligado_IgnoraLeitura()
    {
        Assert.Null(Eval(cpu: false, cpuTemp: 110, memoryErrors: 5));
        Assert.Null(Eval(gpu: false, gpuTemp: 110, burnRunning: false, burnError: "x"));
    }

    [Fact]
    public void RamQueNaoAlocou_InconclusivoNuncaEstavel()
    {
        Assert.Contains("inconclusivo",
            OcStabilityRules.EvaluateFailure(true, false, 70, null, 0,
                true, null, null, ramAllocationFailed: true));
        Assert.Null(OcStabilityRules.EvaluateFailure(true, false, 70, null, 0,
            true, null, null, ramAllocationFailed: false));
        Assert.Null(OcStabilityRules.EvaluateFailure(false, false, 70, null, 0,
            true, null, null, ramAllocationFailed: true));
    }

    [Fact]
    public void Prioridade_CpuGpuMemoriaBurnHardware()
    {
        var hw = new HardwareErrors(1, 0, null, null);
        Assert.Contains("CPU", Eval(cpuTemp: 99, gpuTemp: 99, memoryErrors: 1,
                                    burnRunning: false, hw: hw));
        Assert.Contains("GPU chegou", Eval(gpuTemp: 99, memoryErrors: 1,
                                           burnRunning: false, hw: hw));
        Assert.Contains("erros de memória", Eval(memoryErrors: 2, burnRunning: false, hw: hw));
        Assert.Contains("janela do teste", Eval(burnRunning: false, hw: hw));
        Assert.Contains("WHEA", Eval(hw: hw));
    }

    [Fact]
    public void BurnParado_ComESemErro()
    {
        Assert.Equal("a GPU falhou (dispositivo removido)",
                     Eval(burnRunning: false, burnError: "dispositivo removido"));
        Assert.Equal("a janela do teste de GPU foi fechada", Eval(burnRunning: false));
    }

    [Fact]
    public void HardwareFailure_TextoENulo()
    {
        Assert.Equal("o Windows registrou 2 erros WHEA e 1 reinícios do driver de vídeo",
                     OcStabilityRules.HardwareFailure(new HardwareErrors(2, 1, null, null)));
        Assert.Null(OcStabilityRules.HardwareFailure(new HardwareErrors(0, 0, null, null)));
    }

    [Fact]
    public void RegistroIlegivel_NaoViraEstavel()
    {
        string? failure = OcStabilityRules.HardwareFailure(
            new HardwareErrors(0, 0, null, "acesso negado"));
        Assert.NotNull(failure);
        Assert.Contains("inconclusivo", failure);
        Assert.Equal(failure, Eval(hw: new HardwareErrors(0, 0, null, "acesso negado")));
    }
}

public sealed class OcSensorMissingTests
{
    [Fact]
    public void SensorQueSumiuAlemDaCarencia_InconclusivoNuncaEstavel()
    {
        Assert.Null(OcStabilityRules.EvaluateFailure(true, false, null, null, 0,
            true, null, null,
            cpuSensorMissing: StressRules.SensorMissingGrace - TimeSpan.FromMilliseconds(1)));
        Assert.Contains("sensor de temperatura da CPU",
            OcStabilityRules.EvaluateFailure(true, false, null, null, 0,
                true, null, null,
                cpuSensorMissing: StressRules.SensorMissingGrace));
        Assert.Contains("sensor de temperatura da GPU",
            OcStabilityRules.EvaluateFailure(false, true, null, null, 0,
                true, null, null,
                gpuSensorMissing: StressRules.SensorMissingGrace));
        // Leitura presente ou alvo desligado não falha por ausência.
        Assert.Null(OcStabilityRules.EvaluateFailure(true, false, 70, null, 0,
            true, null, null, cpuSensorMissing: TimeSpan.FromSeconds(99)));
        Assert.Null(OcStabilityRules.EvaluateFailure(false, false, null, null, 0,
            true, null, null,
            cpuSensorMissing: TimeSpan.FromSeconds(99),
            gpuSensorMissing: TimeSpan.FromSeconds(99)));
    }

    [Fact]
    public void Janela_OcUsaLeituraEfetivaEDecideAntesDoCosmetico()
    {
        string oc = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Oc.cs"));
        Assert.Contains("StressRules.EffectiveTemp(SupervisedCpuTemp(ocNow), stale)", oc);
        Assert.Contains("new StressSupervisor()", oc);
        int decide = oc.IndexOf("OcStabilityRules.EvaluateFailure(", StringComparison.Ordinal);
        int cosmetico = oc.IndexOf("OcProgress.Value", decide, StringComparison.Ordinal);
        Assert.True(decide >= 0 && cosmetico > decide,
            "avaliação de falha do OC precisa vir antes do progresso cosmético");
    }
}
