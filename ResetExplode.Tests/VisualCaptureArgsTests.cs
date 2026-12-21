using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Parse fechado do modo headless de captura visual
/// (--capturar-paginas &lt;pasta&gt;): só o par exato token+pasta
/// simples vira pedido; qualquer desvio abre a janela normal, como
/// nos demais modos de StartupArgs.
/// </summary>
public sealed class VisualCaptureArgsTests
{
    [Fact]
    public void AceitaTokenEPastaSimples()
    {
        Assert.True(StartupArgs.TryParseVisualCapture(
            ["--capturar-paginas", "capturas"], out string dir));
        Assert.Equal("capturas", dir);
    }

    [Fact]
    public void AceitaCaminhoComEspacosAposTrim()
    {
        Assert.True(StartupArgs.TryParseVisualCapture(
            ["--capturar-paginas", "  C:\\qa\\capturas de hoje  "], out string dir));
        Assert.Equal("C:\\qa\\capturas de hoje", dir);
    }

    [Theory]
    [InlineData(new string[] { "--capturar-paginas" })]
    [InlineData(new string[] { "--capturar-paginas", "a", "b" })]
    [InlineData(new string[] { "--capturar-paginas", "" })]
    [InlineData(new string[] { "--capturar-paginas", "   " })]
    [InlineData(new string[] { "--capturar-paginas", "cap*turas" })]
    [InlineData(new string[] { "--capturar-paginas", "cap?turas" })]
    [InlineData(new string[] { "--capturar-paginas", "--versao" })]
    [InlineData(new string[] { "--versao", "capturas" })]
    [InlineData(new string[] { })]
    public void RejeitaDesvios(string[] args)
    {
        Assert.False(StartupArgs.TryParseVisualCapture(args, out string dir));
        Assert.Equal("", dir);
    }
}
