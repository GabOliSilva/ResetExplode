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
    public void Cabecalho_AbsorvidoPeloHeroi_SemH1Duplicado()
    {
        // Emenda S6 (ficha-otimiza-o, item 4): o mockup aprovado não
        // tem cabeçalho de página — o herói absorve o título. A guarda
        // antiga afirmava o cabeçalho que a ficha manda remover.
        var pagina = Pagina(Janela());
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.DoesNotContain(textos, e =>
            (e.Attribute("Style")?.Value.Contains("H1") ?? false));
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "DESEMPENHO · LIMPEZA DE MEMÓRIA" &&
            (e.Attribute("Style")?.Value.Contains("Eyebrow") ?? false));
        // O resumo honesto segue na página, no rodapé do herói:
        // blocos separados, sem placar único somando efeitos diferentes.
        Assert.Contains(textos, e =>
            (e.Attribute("Text")?.Value.Contains("Sem placar único") ?? false) &&
            (e.Attribute("Text")?.Value.Contains("nunca somam num número só") ?? false));
    }

    [Fact]
    public void Heroi_LimpezaDeMemoriaComBarraEmAcentoEResultadoSeparado()
    {
        var pagina = Pagina(Janela());
        var heroi = PorNome(pagina, "OptHeroCard");
        Assert.Contains("RadiusModal", heroi.Attribute("CornerRadius")?.Value ?? "");
        string texto = heroi.ToString();
        // Emenda S6 (item 8): o título interno "Limpeza de memória"
        // (H2) competia com a headline de estado e saiu; quem nomeia
        // o herói é o eyebrow da limpeza de memória.
        Assert.Contains("DESEMPENHO · LIMPEZA DE MEMÓRIA", texto);
        Assert.DoesNotContain(heroi.Descendants(), e =>
            (e.Attribute("Style")?.Value.Contains("H2") ?? false));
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
    public void Checagens_AvisoDeSoLeituraUmaVezNoCabecalhoDoCartao()
    {
        // Emenda S6 (ficha-otimiza-o, item 30): o aviso aparecia 3
        // vezes no mesmo cartão; a ficha manda 1 vez, no cabeçalho
        // (eyebrow + pílula). A caixa repetida antes da lista saiu.
        var pagina = Pagina(Janela());
        var cartao = PorNome(pagina, "OptChecksCard");
        string fatia = cartao.ToString();
        Assert.Contains("SÓ LEITURA · NADA É ALTERADO", fatia);
        Assert.DoesNotContain("(SÓ LEITURA) — nada é alterado", fatia);
        // Posição (restaurada na rodada 2 da S6): o aviso é do
        // cabeçalho do cartão, antes da lista de checagens.
        Assert.True(fatia.IndexOf("SÓ LEITURA · NADA É ALTERADO", StringComparison.Ordinal) <
                    fatia.IndexOf("OptChecksList", StringComparison.Ordinal),
            "o aviso de só leitura deve vir antes da lista, no cabeçalho do cartão");
        Assert.Contains("Checagens rápidas", cartao.ToString());
    }

    [Fact]
    public void ListasAgrupadas_DivisoriaRecuadaAlinhadaAoTexto()
    {
        var pagina = Pagina(Janela());
        // Emenda S6 (itens 32/34): a divisória recua até onde o texto
        // começa em cada lista — programas: caixa de marcação de 20px
        // + margem de 12 = 32; ajustes: o texto abre a linha (o
        // interruptor foi para a direita), recuo 0.
        foreach ((string lista, string recuo) in new[]
                 { ("OptApps", "32,0,0,0"), ("OptTweaks", "0") })
        {
            var divisoria = PorNome(pagina, lista)
                .Descendants(Xaml + "Border")
                .Where(e => e.Attribute("Height")?.Value == "1")
                .ToList();
            Assert.True(divisoria.Count > 0, $"{lista} sem divisória de lista agrupada");
            Assert.All(divisoria, e =>
                Assert.Equal(recuo, e.Attribute("Margin")?.Value));
        }
    }

    [Fact]
    public void GestosDaCasa_AjusteEhInterruptorEProgramaEhMarcacao()
    {
        // Emenda S6 (ficha-otimiza-o, itens 32/34): marcar-para-fechar
        // e ligar-ajuste eram o mesmo gesto visual (a cápsula
        // implícita). Agora cada gesto tem a peça nomeada da casa:
        // ajuste = SettingsSwitch 51×31 à direita; programa =
        // SquareCheckBox de marcação. Sem Template local em nenhum.
        var pagina = Pagina(Janela());
        var ajustes = PorNome(pagina, "OptTweaks")
            .Descendants(Xaml + "CheckBox").Single();
        Assert.Equal("{Binding IsOn, Mode=OneWay}",
            ajustes.Attribute("IsChecked")?.Value);
        Assert.Equal("Tweak_Click", ajustes.Attribute("Click")?.Value);
        Assert.Contains("SettingsSwitch",
            ajustes.Attribute("Style")?.Value ?? "");
        Assert.Equal("1", ajustes.Attribute("Grid.Column")?.Value);
        Assert.Null(ajustes.Attribute("Template"));
        var programas = PorNome(pagina, "OptApps")
            .Descendants(Xaml + "CheckBox").Single();
        Assert.Equal("{Binding Selected}", programas.Attribute("IsChecked")?.Value);
        Assert.Contains("SquareCheckBox",
            programas.Attribute("Style")?.Value ?? "");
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
