using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Verificação de OC: consultas puras ao registro de eventos (WHEA e reinício
/// do driver de vídeo) e resumo do erro mais recente. Não lê o registro.
/// </summary>
public sealed class OcCheckTests
{
    private static readonly DateTime Since =
        new(2026, 12, 13, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void WheaQuery_ProviderEInstanteUtc()
    {
        var query = OcCheck.WheaQuery(Since);
        Assert.Contains("Microsoft-Windows-WHEA-Logger", query);
        Assert.Contains("2026-12-13T08:00:00.0000000Z", query);
        Assert.StartsWith("*[System[", query);
    }

    [Fact]
    public void GpuQuery_CobreNvidiaDisplayEAmd()
    {
        var query = OcCheck.GpuQuery(Since);
        Assert.Contains("nvlddmkm", query);
        Assert.Contains("EventID=13", query);
        Assert.Contains("EventID=153", query);
        Assert.Contains("Display", query);
        Assert.Contains("EventID=4101", query);
        Assert.Contains("amdkmdag", query);
        Assert.Contains("2026-12-13T08:00:00.0000000Z", query);
    }

    [Fact]
    public void FormatLast_ComDescricaoUsaSoPrimeiraLinha()
    {
        var text = OcCheck.FormatLast(new DateTime(2026, 12, 13, 5, 30, 0),
            "Microsoft-Windows-WHEA-Logger", 18, "Erro de hardware corrigido.\nDetalhes técnicos");
        Assert.Equal("13/12 05:30 · Microsoft-Windows-WHEA-Logger 18 · Erro de hardware corrigido.", text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \nsegunda linha")]
    public void FormatLast_SemDescricaoUtilOmiteSeparador(string? description)
    {
        var text = OcCheck.FormatLast(new DateTime(2026, 12, 13, 5, 30, 0), "Display", 4101, description);
        Assert.Equal("13/12 05:30 · Display 4101", text);
    }

    [Fact]
    public void ProbeStopped_SondaGpuMesmoComCpuAindaParando()
    {
        int gpuProbes = 0;
        bool stopped = OcPresentation.ProbeStopped(
            () => false, () => { gpuProbes++; return true; });
        Assert.False(stopped);
        Assert.Equal(1, gpuProbes);
        Assert.True(OcPresentation.ProbeStopped(() => true, () => true));
    }

    [Fact]
    public void TrioDiagnostico_TravaCruzadaNoMesmoResumo()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Oc.cs"));
        Assert.Contains("if (DiagnosisTrioBusy) return;", janela);
        Assert.Equal(3, janela.Split("SetDiagnosisTrioEnabled(false)").Length - 1);
        Assert.Contains("ShutdownEventsCapped", janela);
    }

    [Fact]
    public void CapCount_ExatamenteNoTetoNaoEhPiso()
    {
        Assert.Equal((1000, false), OcCheck.CapCount(1000));
        Assert.Equal((1000, true), OcCheck.CapCount(1001));
        Assert.Equal((0, false), OcCheck.CapCount(-1));
    }
}
