using System.Windows.Media;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-CONTRASTE-PERIGO-CARTAO (E2-06 da Etapa 2): o DangerText (#FF453A)
/// foi calibrado para o fundo escuro (5,58:1), mas o texto de perigo
/// mora sobre cartao (4,20:1) e sobre a pilula de erro (~3,57:1) —
/// reprova no AA (4,5:1) justamente no texto pequeno das pilulas.
/// A correcao e o token contextual DangerCardText (#FF7166 no escuro),
/// usado por TODO texto de perigo; o DangerText segue para o fundo e
/// para os pontos de estado (fundo, nao texto — regra de 3:1, cumprida).
/// Estas guardas refazem a conta WCAG sobre a paleta real e varrem os
/// XAML atras de texto de perigo com o token errado.
/// </summary>
public sealed class DangerContrastGuardTests
{
    private static readonly Dictionary<string, (string Dark, string Light)> Paleta =
        ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => (p.Dark, p.Light));

    private static Color Parse(string hex) =>
        (Color)ColorConverter.ConvertFromString(hex);

    private static double Luminancia(Color c)
    {
        static double F(double v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B);
    }

    private static double Contraste(string a, string b)
    {
        double la = Luminancia(Parse(a)), lb = Luminancia(Parse(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Fundo real da pilula de erro: PillErrorSoft (#26FF453A,
    /// o mesmo nos dois modos — ver ThemeManager.Apply) composto sobre
    /// a superficie onde a pilula mora.</summary>
    private static string PilulaSobre(string superficie)
    {
        Color fg = Parse("#FF453A"), bg = Parse(superficie);
        double a = 0x26 / 255.0;
        static int Mistura(byte f, byte b, double a) =>
            (int)Math.Round(a * f + (1 - a) * b);
        return $"#{Mistura(fg.R, bg.R, a):X2}{Mistura(fg.G, bg.G, a):X2}{Mistura(fg.B, bg.B, a):X2}";
    }

    [Fact]
    public void PerigoSobreCartaoEPilula_PassaNoAA_NosDoisModos()
    {
        (string cartaoEscuro, string cartaoClaro) = Paleta["Card"];
        (string perigoEscuro, string perigoClaro) = Paleta["DangerCardText"];
        Assert.True(Contraste(perigoEscuro, cartaoEscuro) >= 4.5,
            $"escuro sobre cartao: {Contraste(perigoEscuro, cartaoEscuro):F2}");
        Assert.True(Contraste(perigoEscuro, PilulaSobre(cartaoEscuro)) >= 4.5,
            $"escuro sobre pilula: {Contraste(perigoEscuro, PilulaSobre(cartaoEscuro)):F2}");
        Assert.True(Contraste(perigoClaro, cartaoClaro) >= 4.5,
            $"claro sobre cartao: {Contraste(perigoClaro, cartaoClaro):F2}");
        Assert.True(Contraste(perigoClaro, PilulaSobre(cartaoClaro)) >= 4.5,
            $"claro sobre pilula: {Contraste(perigoClaro, PilulaSobre(cartaoClaro)):F2}");
    }

    [Fact]
    public void PerigoSobreOFundo_SeguePassandoNoAA()
    {
        (string fundoEscuro, string fundoClaro) = Paleta["Bg"];
        (string perigoEscuro, string perigoClaro) = Paleta["DangerText"];
        Assert.True(Contraste(perigoEscuro, fundoEscuro) >= 4.5);
        Assert.True(Contraste(perigoClaro, fundoClaro) >= 4.5);
    }

    [Fact]
    public void NenhumTextoDePerigo_UsaOTokenDoFundo()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.EnumerateFiles(raiz, "*.xaml"))
        {
            string texto = File.ReadAllText(arquivo);
            string nome = Path.GetFileName(arquivo);
            Assert.DoesNotContain(
                "Foreground=\"{DynamicResource DangerText}\"", texto);
            Assert.DoesNotContain(
                "Property=\"Foreground\" Value=\"{DynamicResource DangerText}\"",
                texto);
            Assert.DoesNotContain(
                "Property=\"TextElement.Foreground\" Value=\"{DynamicResource DangerText}\"",
                texto);
            _ = nome;
        }
    }

    [Fact]
    public void TokenContextual_ExisteNoTemaComOValorDaPaleta()
    {
        string tema = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "Theme.xaml"));
        Assert.Contains(
            "<SolidColorBrush x:Key=\"DangerCardText\" Color=\"#FF7166\"/>",
            tema);
    }
}
