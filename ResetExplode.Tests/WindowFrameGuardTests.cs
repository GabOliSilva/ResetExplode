using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 0, PR2 (moldura da janela, Direção A — estudo de design
/// 2026-12-24, ficha 06): a janela pede ao DWM os cantos arredondados
/// do Windows 11 e o modo escuro imersivo, com degradação silenciosa
/// em build sem suporte. O backdrop Mica fica fora desta frente de
/// propósito (a casca é sólida; ele entra com a onda da casca) — o
/// portão de build dele, porém, já nasce decidido e vigiado.
/// </summary>
public sealed class WindowFrameGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Theory]
    [InlineData(21999, false, false)]  // Windows 10: nada de DWM novo
    [InlineData(22000, true, false)]   // Windows 11 inicial: cantos
    [InlineData(22522, true, false)]
    [InlineData(22523, true, true)]    // backdrop liberado
    [InlineData(26100, true, true)]
    public void Decide_PortoesDeBuildDaMoldura(int build, bool cantos, bool backdrop)
    {
        var (c, b) = WindowFrame.Decide(build);
        Assert.Equal(cantos, c);
        Assert.Equal(backdrop, b);
    }

    [Fact]
    public void Moldura_UsaOsAtributosCertosDoDwm()
    {
        string fonte = Ler("WindowFrame.cs");
        Assert.Contains("DwmSetWindowAttribute", fonte);
        Assert.Contains("DWMWA_USE_IMMERSIVE_DARK_MODE = 20", fonte);
        Assert.Contains("DWMWA_WINDOW_CORNER_PREFERENCE = 33", fonte);
        Assert.Contains("DWMWCP_ROUND = 2", fonte);
    }

    [Fact]
    public void Janela_AplicaAMolduraAoNascer()
    {
        Assert.Contains("WindowFrame.Apply(hwnd)", Ler("MainWindow.xaml.cs"));
    }

    [Fact]
    public void Chrome_AcompanhaOCantoDoSistema()
    {
        string xaml = Ler("MainWindow.xaml");
        int chrome = xaml.IndexOf("<WindowChrome", StringComparison.Ordinal);
        Assert.True(chrome >= 0, "WindowChrome não encontrado");
        string bloco = xaml[chrome..xaml.IndexOf("/>", chrome, StringComparison.Ordinal)];
        // Raio pelo recurso da casa (RadiusPanel), nunca literal:
        // a guarda PeleConsumoTokens proíbe raio pequeno solto no XAML.
        Assert.Contains("CornerRadius=\"{StaticResource RadiusPanel}\"", bloco);
    }
}
