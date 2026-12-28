using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T2 (auditoria visual 2026-12-20, com os
/// ajustes da conferência contra o código real em confere-t2-t5.md): os
/// anéis da Visão geral pintam com cor de DADO (recursos RingRam,
/// RingVram e RingDisk da pele), não com os pincéis de TEXTO Fg, Muted
/// e Faint — corrigir a paleta base estava fora de questão, porque ela
/// é a cor do texto do app inteiro. O escopo é a lista de anéis e o
/// item fantasma da legenda (VRAM sem leitura): o percentual central
/// do anel é TEXTO e permanece em Fg de propósito. O anel do disco da
/// Minha máquina usa o mesmo RingDisk, via DynamicResource para
/// acompanhar a troca de tema. Valores claros acompanham o parente de
/// cada cor (Accent, roxo de sistema, SwitchOn) e, no alto contraste,
/// os três seguem o texto do sistema, como Success e Warning.
/// Onda 0 Direção A (2026-12-28): os valores escuros acompanham o
/// acento e o verde de estado novos (#4F8CFF / #35C48D).
/// </summary>
public sealed class AneisPeleTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static string MetodoDash()
    {
        string dash = Ler("MainWindow.Dash.cs");
        int inicio = dash.IndexOf("private void UpdateDashRings()", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "UpdateDashRings não encontrado");
        int fim = dash.IndexOf("private static Geometry RingArc", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim de UpdateDashRings não encontrado");
        return dash[inicio..fim];
    }

    [Theory]
    [InlineData("RingRam", "#4F8CFF")]
    [InlineData("RingVram", "#BF5AF2")]
    [InlineData("RingDisk", "#35C48D")]
    public void Tema_DeclaraOsTresRecursosDeAnel(string chave, string cor)
    {
        Assert.Contains($"<SolidColorBrush x:Key=\"{chave}\" Color=\"{cor}\"/>", Ler("Theme.xaml"));
    }

    [Fact]
    public void Aneis_UsamCoresDeDado_NaoPinceisDeTexto()
    {
        string metodo = MetodoDash();
        Assert.Contains("FindResource(\"RingRam\")", metodo);
        Assert.Contains("FindResource(\"RingVram\")", metodo);
        Assert.Contains("FindResource(\"RingDisk\")", metodo);
        // A lista de anéis e o item fantasma da legenda não usam os
        // pincéis de texto como cor de dado.
        Assert.DoesNotContain("FindResource(\"Muted\")", metodo);
        Assert.DoesNotContain("FindResource(\"Faint\")", metodo);
        Assert.Contains("(ram, ringRam, \"RAM\")", metodo);
        Assert.Contains("(v, ringVram, \"VRAM\")", metodo);
        Assert.Contains("ringDisk, $\"Disco {c0.Letter}\"", metodo);
        Assert.Contains("new DashRingItem(ringVram, \"VRAM\", \"—\")", metodo);
    }

    [Fact]
    public void PercentualCentral_PermaneceTextoEmFg()
    {
        string metodo = MetodoDash();
        Assert.Contains("FindResource(\"Fg\")", metodo);
        Assert.Contains("Foreground = fg", metodo);
    }

    [Fact]
    public void MinhaMaquina_ArcoDoDiscoUsaRingDisk()
    {
        string janela = Ler("MainWindow.xaml");
        Assert.Contains("<Path Data=\"{Binding UsedArc}\" Stroke=\"{DynamicResource RingDisk}\"", janela);
        Assert.DoesNotContain("<Path Data=\"{Binding UsedArc}\" Stroke=\"{DynamicResource Fg}\"", janela);
    }

    [Fact]
    public void Paleta_EspelhaOsAneisNosDoisModosENoAltoContraste()
    {
        var byKey = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p);
        Assert.Equal("#4F8CFF", byKey["RingRam"].Dark, ignoreCase: true);
        Assert.Equal("#005FCC", byKey["RingRam"].Light, ignoreCase: true);
        Assert.Equal("#BF5AF2", byKey["RingVram"].Dark, ignoreCase: true);
        Assert.Equal("#8944AB", byKey["RingVram"].Light, ignoreCase: true);
        Assert.Equal("#35C48D", byKey["RingDisk"].Dark, ignoreCase: true);
        Assert.Equal("#1E8E3E", byKey["RingDisk"].Light, ignoreCase: true);

        var system = new ThemeManager.SystemPalette(
            "#FFFFFF", "#000000", "#000000", "#FFFFFF", "#000000", "#000000");
        var resolved = ThemeManager.Resolve(light: false, highContrast: true, system)
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Hex);
        Assert.Equal("#000000", resolved["RingRam"]);
        Assert.Equal("#000000", resolved["RingVram"]);
        Assert.Equal("#000000", resolved["RingDisk"]);
    }
}
