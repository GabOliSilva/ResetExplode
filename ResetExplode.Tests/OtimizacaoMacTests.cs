using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Recomposição da Otimização na pele Mac (composição aprovada por
/// Gabriel em 2026-12-19 — files/design-do-zero/mockups/
/// 05-otimizacao.html — sobre a fundação da pele congelada às 19:03):
/// cabeçalho com eyebrow e título da página, herói da limpeza de
/// memória com a barra em acento e a ação principal única, checagens
/// em cartão próprio com a nota de só leitura, e perfil, pesagem e
/// inicialização separados em cartões — nada de texto corrido fundido
/// (inventário da onda Interface do Zero, itens 3.4 e 3.5). A fiação
/// é a de sempre: mesmos nomes, mesmos handlers, mesmos bindings;
/// o que muda é a composição. Cada guarda aqui nasce vermelha na
/// main anterior a esta frente.
/// </summary>
public sealed class OtimizacaoMacTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageOptimize");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    [Fact]
    public void Cabecalho_TemEyebrowTituloDaPaginaEResumoHonesto()
    {
        var pagina = Pagina(Janela());
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "DESEMPENHO" &&
            (e.Attribute("Style")?.Value.Contains("Eyebrow") ?? false));
        var titulo = textos.Single(e => e.Attribute("Text")?.Value == "Otimização");
        Assert.Contains("H1", titulo.Attribute("Style")?.Value ?? "");
        // O resumo é o do desenho aprovado: blocos separados, sem
        // placar único somando efeitos diferentes.
        Assert.Contains(textos, e =>
            (e.Attribute("Text")?.Value.Contains("Sem placar único somando tudo") ?? false));
    }

    [Fact]
    public void Heroi_LimpezaDeMemoriaComBarraEmAcentoEResultadoSeparado()
    {
        var pagina = Pagina(Janela());
        var heroi = PorNome(pagina, "OptHeroCard");
        Assert.Contains("RadiusModal", heroi.Attribute("CornerRadius")?.Value ?? "");
        string texto = heroi.ToString();
        Assert.Contains("Limpeza de memória", texto);
        Assert.Contains("OptRamText", texto);
        Assert.Contains("OptResult", texto);
        // A barra da RAM é preenchida no acento da pele, não no Fg
        // claro da direção anterior.
        var barra = PorNome(heroi, "OptRamBar");
        var preenchimento = barra.Parent?.Parent;
        Assert.Equal("Border", preenchimento?.Name.LocalName);
        Assert.Contains("Accent", preenchimento?.Attribute("Background")?.Value ?? "");
    }

    [Fact]
    public void Pagina_TemUmUnicoBotaoPrimario_O_DaLimpeza()
    {
        var pagina = Pagina(Janela());
        var primarios = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style")?.Value.Contains("PrimaryButton") ?? false)
            .ToList();
        Assert.Single(primarios);
        Assert.Equal("BtnOptimize",
            primarios[0].Attribute(X + "Name")?.Value);
        // O perfil Antes de jogar é ação secundária de vidro
        // (inventário 3.5: dois primários apagavam a hierarquia).
        var perfil = PorNome(pagina, "BtnProfileGame");
        Assert.Contains("OutlineButton", perfil.Attribute("Style")?.Value ?? "");
    }

    [Fact]
    public void Blocos_ChecagensPesagemEInicializacaoEmCartoesProprios()
    {
        var pagina = Pagina(Janela());
        var checagens = PorNome(pagina, "OptChecksCard").ToString();
        Assert.Contains("OptChecksText", checagens);
        Assert.DoesNotContain("OptHeavyText", checagens);
        Assert.DoesNotContain("OptStartupText", checagens);
        Assert.Contains("OptHeavyText", PorNome(pagina, "OptHeavyCard").ToString());
        Assert.Contains("OptStartupText", PorNome(pagina, "OptStartupCard").ToString());
        var perfil = PorNome(pagina, "OptProfileCard").ToString();
        Assert.Contains("OptProfileText", perfil);
        Assert.Contains("OptProfileResult", perfil);
        Assert.Contains("BtnProfileGame", perfil);
        Assert.Contains("BtnProfileRestore", perfil);
        // A nota honesta do desenho: restaurar desfaz o perfil.
        Assert.Contains("Restaurar devolve tudo ao estado anterior.", perfil);
    }

    [Fact]
    public void Checagens_TemNotaDeSoLeituraAntesDaLista()
    {
        var pagina = Pagina(Janela());
        var cartao = PorNome(pagina, "OptChecksCard");
        Assert.Contains("(SÓ LEITURA) — nada é alterado", cartao.ToString());
        Assert.Contains("Checagens rápidas (só leitura)", cartao.ToString());
    }

    [Fact]
    public void ListasAgrupadas_DivisoriaRecuadaAlinhadaAoTexto()
    {
        var pagina = Pagina(Janela());
        foreach (string lista in new[] { "OptApps", "OptTweaks" })
        {
            var divisoria = PorNome(pagina, lista)
                .Descendants(Xaml + "Border")
                .Where(e => e.Attribute("Height")?.Value == "1")
                .ToList();
            Assert.True(divisoria.Count > 0, $"{lista} sem divisória de lista agrupada");
            Assert.All(divisoria, e =>
                Assert.Equal("56,0,0,0", e.Attribute("Margin")?.Value));
        }
    }

    [Fact]
    public void Interruptores_SemModeloLocal_UsamOPadraoVerdeDaPele()
    {
        var pagina = Pagina(Janela());
        // Ajustes: interruptor do estado real (OneWay + clique da
        // casa), sem Template nem Style locais — quem desenha é o
        // estilo implícito de CheckBox do tema (verde SwitchOn).
        var ajustes = PorNome(pagina, "OptTweaks")
            .Descendants(Xaml + "CheckBox").Single();
        Assert.Equal("{Binding IsOn, Mode=OneWay}",
            ajustes.Attribute("IsChecked")?.Value);
        Assert.Equal("Tweak_Click", ajustes.Attribute("Click")?.Value);
        Assert.Null(ajustes.Attribute("Style"));
        Assert.Null(ajustes.Attribute("Template"));
        // Programas: a marcação continua ligada à seleção do item.
        var programas = PorNome(pagina, "OptApps")
            .Descendants(Xaml + "CheckBox").Single();
        Assert.Equal("{Binding Selected}", programas.Attribute("IsChecked")?.Value);
        Assert.Null(programas.Attribute("Style"));
        Assert.Null(programas.Attribute("Template"));
    }

    [Fact]
    public void PaginaOtimizacao_NenhumBotaoSemEstiloExplicito()
    {
        var pagina = Pagina(Janela());
        var semEstilo = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style") is null)
            .Select(e => e.ToString())
            .ToList();
        Assert.True(semEstilo.Count == 0,
            "Button sem Style na PageOptimize: " + string.Join(" | ", semEstilo));
    }
}
