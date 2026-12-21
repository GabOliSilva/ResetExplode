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
    [InlineData("--capturar-paginas")]
    [InlineData("--capturar-paginas", "a", "b")]
    [InlineData("--capturar-paginas", "")]
    [InlineData("--capturar-paginas", "   ")]
    [InlineData("--capturar-paginas", "cap*turas")]
    [InlineData("--capturar-paginas", "cap?turas")]
    [InlineData("--capturar-paginas", "--versao")]
    [InlineData("--versao", "capturas")]
    [InlineData]
    public void RejeitaDesvios(params string[] args)
    {
        Assert.False(StartupArgs.TryParseVisualCapture(args, out string dir));
        Assert.Equal("", dir);
    }
}
