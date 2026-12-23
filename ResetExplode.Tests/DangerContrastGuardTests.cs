using System.Text.RegularExpressions;
using System.Windows.Media;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-CONTRASTE-PERIGO-CARTAO (E2-06 da Etapa 2): o DangerText original
/// (#FF453A) foi calibrado para o fundo escuro (5,58:1), mas o texto de
/// perigo mora sobre cartao (4,20:1) e sobre a pilula de erro
/// PillErrorSoft composta sobre o cartao (~3,57:1) — reprovava no AA
/// (4,5:1) justamente no texto pequeno das pilulas. A correcao calibra
/// o proprio token: #FF7166 no escuro passa sobre fundo (7,06:1),
/// cartao (5,31:1) e pilula (~4,57:1, com o fundo suave da pilula um
/// pouco mais discreto, #1AFF7166). O pareamento da casa fica intacto:
/// ponto, texto e fundo da pilula seguem a mesma familia de tokens.
/// Estas guardas refazem a conta WCAG sobre a paleta e os espelhos
/// reais (Theme.xaml e o Apply do ThemeManager).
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

    private static string Tema() => File.ReadAllText(Path.Combine(
        GuardasContencaoTests.RaizPublica(), "Theme.xaml"));

    /// <summary>Cor declarada de um pincel solido do Theme.xaml.</summary>
    private static string CorDoPincel(string tema, string chave)
    {
        Match m = Regex.Match(tema,
            "<SolidColorBrush x:Key=\"" + chave + "\" Color=\"(#[0-9A-Fa-f]{6,8})\"");
        Assert.True(m.Success, "pincel nao encontrado: " + chave);
        return m.Groups[1].Value;
    }

    /// <summary>Fundo real da pilula de erro: a cor (com alfa) do
    /// PillErrorSoft composta sobre a superficie onde a pilula mora.</summary>
    private static string PilulaSobre(string suave, string superficie)
    {
        Color fg = Parse(suave), bg = Parse(superficie);
        double a = fg.A / 255.0;
        static int Mistura(byte f, byte b, double a) =>
            (int)Math.Round(a * f + (1 - a) * b);
        return $"#{Mistura(fg.R, bg.R, a):X2}{Mistura(fg.G, bg.G, a):X2}{Mistura(fg.B, bg.B, a):X2}";
    }

    [Fact]
    public void Perigo_PassaNoAA_SobreFundoCartaoEPilula_NosDoisModos()
    {
        string tema = Tema();
        string suave = CorDoPincel(tema, "PillErrorSoft");
        (string fundoE, string fundoC) = Paleta["Bg"];
        (string cartaoE, string cartaoC) = Paleta["Card"];
        (string perigoE, string perigoC) = Paleta["DangerText"];
        foreach ((string perigo, string fundo, string cartao, string modo) in new[]
                 {
                     (perigoE, fundoE, cartaoE, "escuro"),
                     (perigoC, fundoC, cartaoC, "claro"),
                 })
        {
            Assert.True(Contraste(perigo, fundo) >= 4.5,
                $"{modo} sobre fundo: {Contraste(perigo, fundo):F2}");
            Assert.True(Contraste(perigo, cartao) >= 4.5,
                $"{modo} sobre cartao: {Contraste(perigo, cartao):F2}");
            string pilula = PilulaSobre(suave, cartao);
            Assert.True(Contraste(perigo, pilula) >= 4.5,
                $"{modo} sobre pilula: {Contraste(perigo, pilula):F2}");
        }
    }

    [Fact]
    public void EspelhosDoPerigoEdaPilula_Concordam()
    {
        string tema = Tema();
        // Theme.xaml carrega o padrao escuro da paleta.
        Assert.Equal(Paleta["DangerText"].Dark,
            CorDoPincel(tema, "DangerText"), ignoreCase: true);
        // O Apply do ThemeManager recria o PillErrorSoft por string:
        // a mesma cor precisa viver nos dois lugares.
        string manager = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "ThemeManager.cs"));
        Assert.Contains("\"" + CorDoPincel(tema, "PillErrorSoft") + "\"",
            manager);
    }
}
