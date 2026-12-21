using System.Text.RegularExpressions;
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
///
/// ATUALIZAÇÃO da Frente 0 (fila D4 §4.8, 2026-12-21 — spec mais nova
/// que a T3, sobre o mesmo ponto): a superfície do campo sobe para o
/// branco .13 do token de campo SearchFieldBg e o raio passa ao
/// recurso RadiusInput (10). As asserções abaixo foram atualizadas no
/// mesmo PR, com a forma preservada ou mais forte: fundo segue por
/// RECURSO nomeado (nunca o Bg da janela) e o raio segue amarrado ao
/// recurso, não ao número — literal com o valor do recurso reprova
/// igual (plantado C-P3). A fonte 13,5 é amarrada no
/// Frente0FundacaoTests e no TypographyScaleTests.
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
        Assert.Contains("<Setter Property=\"Background\" Value=\"{DynamicResource SearchFieldBg}\"/>", bloco);
        Assert.Contains("<Setter Property=\"BorderBrush\" Value=\"{DynamicResource GlassLine}\"/>", bloco);
        Assert.DoesNotContain("{DynamicResource Bg}", bloco);
        Assert.DoesNotContain("{DynamicResource LineStrong}", bloco);
    }

    // ---------- Predicados (arquivo real e plantados usam os mesmos) ----------

    /// <summary>Trecho de um trigger do template dentro do bloco do
    /// estilo: da abertura <Trigger Property="X" Value="True"> ao
    /// primeiro </Trigger>. Vazio quando o trigger não existe — é o
    /// escopo que a asserção de foco ampla demais não tinha: um setter
    /// em qualquer outro trigger (ou solto no bloco) não conta.</summary>
    private static string TrechoDoTrigger(string bloco, string propriedade)
    {
        var abertura = $"<Trigger Property=\"{propriedade}\" Value=\"True\">";
        var inicio = bloco.IndexOf(abertura, StringComparison.Ordinal);
        if (inicio < 0) return "";
        var fim = bloco.IndexOf("</Trigger>", inicio, StringComparison.Ordinal);
        return fim > inicio
            ? bloco[inicio..(fim + "</Trigger>".Length)]
            : "";
    }

    /// <summary>Espessura e raio da spec T3 item 1: o setter
    /// BorderThickness vale exatamente 1 e o Border "b" do template —
    /// a casca que pinta o campo — usa CornerRadius RadiusInput. O
    /// regex ancora o CornerRadius na MESMA tag do Border "b"
    /// ([^>]* não atravessa o fim da tag): um RadiusInput em outro
    /// elemento do bloco não salva um "b" com raio trocado, e um
    /// literal 10 (o valor de hoje do RadiusInput) também reprova —
    /// o que a spec nomeia é o recurso, não o número.</summary>
    private static bool BordaERaioConfere(string bloco)
    {
        if (!bloco.Contains("<Setter Property=\"BorderThickness\" Value=\"1\"/>"))
            return false;
        return Regex.IsMatch(bloco,
            "<Border\\s+x:Name=\"b\"[^>]*CornerRadius=\"\\{StaticResource RadiusInput\\}\"");
    }

    /// <summary>O foco se anuncia DENTRO do trigger IsKeyboardFocused:
    /// o setter Accent em TargetName="b" está no trecho desse trigger
    /// e nenhum setter Fg volta a esse trecho.</summary>
    private static bool FocoConfere(string bloco)
    {
        var trecho = TrechoDoTrigger(bloco, "IsKeyboardFocused");
        if (trecho.Length == 0) return false;
        if (!trecho.Contains("<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"{DynamicResource Accent}\"/>"))
            return false;
        if (trecho.Contains("<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"{DynamicResource Fg}\"/>"))
            return false;
        return true;
    }

    [Theory]
    [InlineData("TextBox")]
    [InlineData("PasswordBox")]
    public void CampoImplicito_BordaDeUmPixelERaioDoPainel(string alvo)
    {
        var bloco = BlocoEstiloImplicito(Tema(), alvo);
        Assert.True(BordaERaioConfere(bloco),
            $"{alvo}: BorderThickness=1 e CornerRadius=RadiusInput no Border do template são a spec vigente (T3, raio atualizado pela Frente 0)");
    }

    [Theory]
    [InlineData("TextBox")]
    [InlineData("PasswordBox")]
    public void CampoImplicito_FocoAnunciaPelaBordaAccent(string alvo)
    {
        var bloco = BlocoEstiloImplicito(Tema(), alvo);
        Assert.True(FocoConfere(bloco),
            $"{alvo}: o setter Accent precisa estar dentro do trigger IsKeyboardFocused");
    }

    // ---------- Plantados: a guarda nasce vermelha na regressão ----------

    [Fact]
    public void Guarda_ReprovaPlantados()
    {
        foreach (string alvo in new[] { "TextBox", "PasswordBox" })
        {
            var bloco = BlocoEstiloImplicito(Tema(), alvo);
            Assert.True(BordaERaioConfere(bloco), $"{alvo} real precisa nascer verde (borda/raio)");
            Assert.True(FocoConfere(bloco), $"{alvo} real precisa nascer verde (foco)");

            // C-P1: espessura zerada — o campo perde a borda visível.
            var semEspessura = bloco.Replace(
                "<Setter Property=\"BorderThickness\" Value=\"1\"/>",
                "<Setter Property=\"BorderThickness\" Value=\"0\"/>");
            Assert.False(BordaERaioConfere(semEspessura), $"{alvo}: BorderThickness=0 precisa reprovar");

            // C-P2: raio do Border "b" trocado pelo da pílula.
            var raioPilula = bloco.Replace(
                "CornerRadius=\"{StaticResource RadiusInput}\"",
                "CornerRadius=\"{StaticResource RadiusPill}\"");
            Assert.False(BordaERaioConfere(raioPilula), $"{alvo}: CornerRadius=RadiusPill precisa reprovar");

            // C-P3: raio virando literal com o valor de hoje (10, o
            // do RadiusInput): visual igual, recurso perdido — a
            // guarda reprova igual.
            var raioLiteral = bloco.Replace(
                "CornerRadius=\"{StaticResource RadiusInput}\"",
                "CornerRadius=\"10\"");
            Assert.False(BordaERaioConfere(raioLiteral), $"{alvo}: CornerRadius literal precisa reprovar");

            // C-P4: os rótulos dos triggers trocam de lugar — o setter
            // Accent vai parar no trigger IsEnabled (no PasswordBox,
            // que não tem IsEnabled, o trigger de foco simplesmente
            // muda de nome). A asserção antiga, de bloco inteiro,
            // passava verde aqui; a escopada reprova.
            var focoForaDoTrigger = bloco
                .Replace("Property=\"IsKeyboardFocused\"", "Property=\"__FocoTemporario\"")
                .Replace("Property=\"IsEnabled\"", "Property=\"IsKeyboardFocused\"")
                .Replace("Property=\"__FocoTemporario\"", "Property=\"IsEnabled\"");
            Assert.False(FocoConfere(focoForaDoTrigger), $"{alvo}: Accent fora do IsKeyboardFocused precisa reprovar");

            // C-P5: dentro do trigger certo, a borda de foco volta a Fg.
            var focoFg = bloco.Replace(
                "<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"{DynamicResource Accent}\"/>",
                "<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"{DynamicResource Fg}\"/>");
            Assert.False(FocoConfere(focoFg), $"{alvo}: foco em Fg precisa reprovar");
        }
    }

    [Fact]
    public void SearchBoxNomeado_SegueComCascaPropria()
    {
        var tema = Tema();
        var inicio = tema.IndexOf("<Style x:Key=\"SearchBox\"", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "estilo SearchBox não encontrado no Theme.xaml");
        var fim = tema.IndexOf("</Style>", inicio, StringComparison.Ordinal);
        var bloco = tema[inicio..(fim + "</Style>".Length)];
        // D3c (ficha 1 §1): o fundo da busca do topo é o de 13% da
        // referência (token SearchFieldBg), não mais o degrau de 3%.
        Assert.Contains("<Setter Property=\"Background\" Value=\"{DynamicResource SearchFieldBg}\"/>", bloco);
        Assert.Contains("<Setter Property=\"BorderBrush\" Value=\"{DynamicResource GlassLine}\"/>", bloco);
    }
}
