using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Catálogo de códigos de tela azul: tradução honesta, agrupamento
/// determinístico e nenhuma causa afirmada; WER sem código não inventa.
/// </summary>
public sealed class BugcheckCatalogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CodigoConhecido_TraduzAreaEProximoPasso()
    {
        BugcheckInfo? info = BugcheckCatalog.Find(0x124);
        Assert.NotNull(info);
        Assert.Equal("WHEA_UNCORRECTABLE_ERROR", info!.Name);
        Assert.Contains("hardware", info.Area);
        Assert.Contains("padrão", info.NextStep);
    }

    [Fact]
    public void CodigoDesconhecidoOuZero_NaoInventa()
    {
        Assert.Null(BugcheckCatalog.Find(0x999));
        Assert.Null(BugcheckCatalog.Find(0));
        Assert.Null(BugcheckCatalog.Find(null));
        Assert.Equal("0x999", BugcheckCatalog.Format(0x999));
        Assert.Contains("fora do catálogo", BugcheckCatalog.Describe(new long?[] { 0x999 }));
    }

    [Fact]
    public void Agrupamento_DominantePrimeiroDesempateDeterministico()
    {
        var groups = BugcheckCatalog.Group(new long?[] { 0x116, 0x124, 0x116, null, 0, 0x133 });
        Assert.Equal(new[] { (0x116L, 2), (0x124L, 1), (0x133L, 1) }, groups.ToArray());
    }

    [Fact]
    public void SemCodigo_DescricaoVaziaESemPasso()
    {
        Assert.Equal("", BugcheckCatalog.Describe(new long?[] { null, 0 }));
        Assert.Null(BugcheckCatalog.DominantNextStep(new long?[] { null }));
    }

    [Fact]
    public void Diagnostico_TelaAzulMostraCodigoDominanteSemAfirmarCausa()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-2),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-3),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
        };
        var finding = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.Equal("Telas azuis registradas", finding.Title);
        Assert.Contains("0x124", finding.Evidence);
        Assert.Contains("não prova a causa", finding.Evidence);
        Assert.Contains("padrão", finding.NextStep);
        Assert.DoesNotContain("a causa é", finding.Evidence + finding.NextStep);
    }

    [Fact]
    public void Diagnostico_SoWer_MantemTextoGenerico()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
        };
        var finding = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.DoesNotContain("0x", finding.Evidence);
        Assert.Contains("Minidump", finding.NextStep);
    }
}
