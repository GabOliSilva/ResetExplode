using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura do RESET OTIMIZA.</summary>
public sealed class OptimizePresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const long Gb = 1073741824L;

    [Fact]
    public void RamStatus_ComESemLeitura()
    {
        Assert.Null(OptimizePresentation.RamStatus(0, 0, Inv));
        var status = OptimizePresentation.RamStatus(16 * Gb, 4 * Gb, Inv);
        Assert.NotNull(status);
        Assert.Equal("12.0 de 16.0 GB · 75 %", status!.Value.Text);
        Assert.Equal(0.75, status.Value.Fraction);
    }

    [Fact]
    public void RamStatus_LeituraImplausivelLimitada()
    {
        Assert.Null(OptimizePresentation.RamStatus(-16 * Gb, 0, Inv));
        var over = OptimizePresentation.RamStatus(16 * Gb, 20 * Gb, Inv);
        Assert.Equal(0, over!.Value.Fraction);
        Assert.Contains("0 %", over.Value.Text);
        var under = OptimizePresentation.RamStatus(16 * Gb, -1, Inv);
        Assert.Equal(1, under!.Value.Fraction);
        Assert.Contains("100 %", under.Value.Text);
    }

    [Fact]
    public void ConfirmText_ComESemProgramas()
    {
        Assert.Contains("nenhum programa marcado", OptimizePresentation.ConfirmText(null));
        string text = OptimizePresentation.ConfirmText(new[] { "Chrome", "Discord" });
        Assert.Contains("  • Chrome\n  • Discord", text);
        Assert.Contains("Continuar?", text);
    }

    [Fact]
    public void ResultText_Partes()
    {
        var ok = OptimizePresentation.ResultText(
            new CleanupResult(512L * 1048576, 3, true, null, 2),
            new CloseResult(new() { "Chrome" }, new()), Inv,
            256L * 1048576);
        Assert.Contains("Programas fechados: Chrome", ok);
        Assert.Contains("cerca de 256 MB", ok);
        Assert.Contains("volta quando reabrirem", ok);
        Assert.Contains("RAM disponível subiu 512 MB agora", ok);
        Assert.Contains("efeito temporário", ok);
        Assert.Contains("memória em espera limpa", ok);
        Assert.Contains("3 programas enxugados", ok);
        Assert.Contains("2 pulados (protegido ou em primeiro plano)", ok);
        // O texto antigo que misturava tudo num número só não pode voltar.
        Assert.DoesNotContain("Memória liberada:", ok);
        var parcial = OptimizePresentation.ResultText(
            new CleanupResult(0, 0, false, "sem privilégio"),
            new CloseResult(new(), new() { "Editor" }), Inv);
        Assert.Contains("não limpa (sem privilégio)", parcial);
        Assert.Contains("não fecharam", parcial);
        Assert.Contains("Editor", parcial);
        Assert.Contains("0 programas enxugados", parcial);
        Assert.DoesNotContain("pulados", parcial);
    }

    [Fact]
    public void ConfirmText_AvisaLimpezaTemporariaEQuemFicaDeFora()
    {
        string text = OptimizePresentation.ConfirmText(new[] { "Chrome" });
        Assert.Contains("ficam de fora", text);
        Assert.Contains("temporário", text);
    }

    [Fact]
    public void HistorySummary_SeparaTemporarioDeFechamento()
    {
        string s = OptimizePresentation.HistorySummary(
            new CleanupResult(100L * 1048576, 4, true, null, 1),
            new CloseResult(new() { "A", "B" }, new() { "C" }), Inv);
        Assert.Contains("subiu 100 MB na limpeza (efeito temporário)", s);
        Assert.Contains("2 programas fechados", s);
        Assert.Contains("4 programas enxugados", s);
        Assert.Contains("1 pulado", s);
        Assert.DoesNotContain("Memória liberada:", s);
    }

    [Fact]
    public void TweakStatus_Caminhos()
    {
        Assert.Equal("Aplicado.", OptimizePresentation.TweakStatus(true, true, false));
        Assert.Equal("Aplicado. Reinicie o PC para valer.",
            OptimizePresentation.TweakStatus(true, true, true));
        Assert.Equal("Desligado.", OptimizePresentation.TweakStatus(false, false, false));
        Assert.Contains("não aceitou", OptimizePresentation.TweakStatus(false, true, false));
    }

    [Theory]
    [InlineData(true, 0, "Lendo os programas abertos…")]
    [InlineData(true, 5, "Lendo os programas abertos…")]
    [InlineData(false, 0, "Nenhum programa aberto para fechar no momento.")]
    [InlineData(false, -1, "Nenhum programa aberto para fechar no momento.")]
    [InlineData(false, 3, "")]
    public void AppsStatus_LendoVazioOuComItens(bool loading, int count, string expected) =>
        Assert.Equal(expected, OptimizePresentation.AppsStatus(loading, count));

}
