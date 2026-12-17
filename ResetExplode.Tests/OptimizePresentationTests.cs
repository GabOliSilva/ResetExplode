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
            new CleanupResult(512L * 1048576, 3, true, null),
            new CloseResult(new() { "Chrome" }, new()), Inv);
        Assert.Equal("Memória liberada: 512 MB · memória em espera limpa · fechados: Chrome.", ok);
        var parcial = OptimizePresentation.ResultText(
            new CleanupResult(0, 0, false, "sem privilégio"),
            new CloseResult(new(), new() { "Editor" }), Inv);
        Assert.Contains("não limpa (sem privilégio)", parcial);
        Assert.Contains("não fecharam", parcial);
        Assert.Contains("Editor", parcial);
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
