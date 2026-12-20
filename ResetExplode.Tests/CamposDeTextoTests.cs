using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T3 (auditoria visual 2026-12-20): os
/// estilos implícitos de TextBox e PasswordBox no Theme.xaml desenham o
/// campo como poço da gramática Mac — fundo GlassSurface2 e borda
/// GlassLine, com o foco anunciado pela borda Accent — e nunca voltam ao
/// fundo Bg da janela, que sobre o cartão quente lia como retângulo
/// preto (chave da API, busca da Biblioteca, rótulo do Overclock e busca
/// de Sensores). A correção é do tema, um ponto só: nenhum campo
/// individual é tocado, e o SearchBox nomeado (BasedOn no TextBox, com
/// fundo e borda próprios) segue intacto.
/// </summary>
public sealed class CamposDeTextoTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string BlocoEstiloImplicito(string tema, string alvo)
    {
        var inicio = tema.IndexOf($"<Style TargetType=\"{alvo}\">", StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"estilo implícito de {alvo} não encontrado no Theme.xaml");
        var fim = tema.IndexOf("</Style>", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, $"fim do estilo implícito de {alvo} não encontrado");
        return tema[inicio..(fim + "</Style>".Length)];
    }

    [Theory]
    [InlineData("TextBox")]
    [InlineData("PasswordBox")]
    public void CampoImplicito_UsaPocoDeVidroENaoOFundoDaJanela(string alvo)
    {
        var bloco = BlocoEstiloImplicito(Tema(), alvo);
        Assert.Contains("<Setter Property=\"Background\" Value=\"{DynamicResource GlassSurface2}\"/>", bloco);
        Assert.Contains("<Setter Property=\"BorderBrush\" Value=\"{DynamicResource GlassLine}\"/>", bloco);
        Assert.DoesNotContain("{DynamicResource Bg}", bloco);
        Assert.DoesNotContain("{DynamicResource LineStrong}", bloco);
    }

    [Theory]
    [InlineData("TextBox")]
    [InlineData("PasswordBox")]
    public void CampoImplicito_FocoAnunciaPelaBordaAccent(string alvo)
    {
        var bloco = BlocoEstiloImplicito(Tema(), alvo);
        Assert.Contains("<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"{DynamicResource Accent}\"/>", bloco);
        Assert.DoesNotContain("<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"{DynamicResource Fg}\"/>", bloco);
    }

    [Fact]
    public void SearchBoxNomeado_SegueComCascaPropria()
    {
        var tema = Tema();
        var inicio = tema.IndexOf("<Style x:Key=\"SearchBox\"", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "estilo SearchBox não encontrado no Theme.xaml");
        var fim = tema.IndexOf("</Style>", inicio, StringComparison.Ordinal);
        var bloco = tema[inicio..(fim + "</Style>".Length)];
        Assert.Contains("<Setter Property=\"Background\" Value=\"{DynamicResource GlassSurface1}\"/>", bloco);
        Assert.Contains("<Setter Property=\"BorderBrush\" Value=\"{DynamicResource GlassLine}\"/>", bloco);
    }
}
