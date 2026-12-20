using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação de Integração — PARTE INDEPENDENTE (spec executável §3 do
/// batedor de Inicialização/Drivers/Integração): nasce o contêiner
/// nomeado LightControls reunindo exatamente os itens 1–8 do cartão
/// EFEITO/COR (incluindo o texto explicativo) e a linha de estado
/// LightNoDeviceHint no topo do cartão, reavaliada no fim de
/// RebuildLightList() com a soma de LedCount que o método já calcula.
/// As duas réguas são propositalmente DIFERENTES: a do clique de ativar
/// (BtnLightRun_Click) exige Selected &amp;&amp; LedCount &gt; 0; a da
/// linha de estado é só LedCount &gt; 0, sem Selected (configurar ≠
/// ativar).
///
/// BLOQUEIO REGISTRADO: o comportamento dos controles sem dispositivo
/// depende da decisão de Gabriel entre o ramo A (desabilitar o
/// contêiner sem dispositivo) e o ramo B (manter a pré-configuração).
/// Esta PR NÃO decide o ramo: nenhuma guarda G-INT-4A nem G-INT-4B
/// entra aqui, e o contêiner não recebe IsEnabled nem no XAML nem no
/// código. Quando Gabriel decidir, a guarda do ramo escolhido entra
/// em PR própria.
/// </summary>
public sealed class IntegracaoRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageInteg");
    }

    private static XElement Nomeado(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int profundidade = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') profundidade++;
            else if (fonte[j] == '}' && --profundidade == 0)
                return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    // ---------- G-INT-1: fronteira do contêiner ----------

    [Fact]
    public void Container_ReuneItens1a8IncluindoTextoExplicativo()
    {
        var controles = Nomeado(Pagina(), "LightControls");
        foreach (string dentro in new[]
                 {
                     "LightFxPanel", "LightPreview", "LightSwatches",
                     "LightR", "LightG", "LightB",
                     "LightBright", "LightBrightText",
                     "LightSpeed", "LightSpeedText",
                 })
            _ = Nomeado(controles, dentro);
        // Item 3 da tabela da spec: o texto explicativo sob os chips
        // vive DENTRO do contêiner (correção do risco R3 do batedor).
        Assert.Contains(controles.Descendants(Xaml + "TextBlock"),
            e => ((string?)e.Value)?.Contains(
                "Temperatura e carga mudam a cor sozinhas",
                StringComparison.Ordinal) == true);
        // Rótulos EFEITO e COR também estão dentro.
        Assert.Contains(controles.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == "EFEITO");
        Assert.Contains(controles.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == "COR");
    }

    [Fact]
    public void Container_DeixaForaAtivarExclusivoLiveEDica()
    {
        var pagina = Pagina();
        var controles = Nomeado(pagina, "LightControls");
        foreach (string fora in new[]
                 {
                     "LightExclusive", "BtnLightRun", "LightLive", "LightRunHint",
                     // A linha de estado nunca fica dentro: não pode ser
                     // esmaecida junto com o bloco que ela explica.
                     "LightNoDeviceHint",
                 })
        {
            _ = Nomeado(pagina, fora);
            Assert.DoesNotContain(controles.Descendants(),
                e => e.Attribute(X + "Name")?.Value == fora);
        }
        // E o contêiner não nasce com IsEnabled fixo no XAML: fixar aqui
        // prejulgaria o ramo A×B, que é decisão pendente de Gabriel.
        Assert.Null(controles.Attribute("IsEnabled"));
    }

    // ---------- G-INT-5: linha de estado ----------

    [Fact]
    public void LinhaDeEstado_TextoIntegralDaSpecENasceEscondida()
    {
        var dica = Nomeado(Pagina(), "LightNoDeviceHint");
        Assert.Equal(
            "Nenhum dispositivo de iluminação conectado. Conecte um teclado, mouse ou fita compatível para configurar efeito e cor.",
            (string?)dica.Attribute("Text"));
        Assert.Equal("Collapsed", (string?)dica.Attribute("Visibility"));
        Assert.Equal("Wrap", (string?)dica.Attribute("TextWrapping"));
        Assert.Equal("14", (string?)dica.Attribute("FontSize"));
    }

    // ---------- G-INT-2: ponto único de reavaliação ----------

    [Fact]
    public void Reavaliacao_SoNoFimDeRebuildLightList()
    {
        string fonte = Fonte("MainWindow.Integ.cs");
        string corpo = Corpo(fonte, "private void RebuildLightList()");
        Assert.Contains("LightNoDeviceHint.Visibility", corpo);
        // Fora de RebuildLightList, nenhuma referência à linha de estado
        // e nenhuma atribuição a LightControls.IsEnabled: pendurar a
        // reavaliação em ConnectAllAsync ou num clique criaria um
        // segundo ponto de atualização da lista.
        string fora = fonte.Replace(corpo, "", StringComparison.Ordinal);
        Assert.DoesNotContain("LightNoDeviceHint", fora);
        Assert.DoesNotContain("LightControls.IsEnabled", fora);
    }

    // ---------- G-INT-3: réguas propositalmente diferentes ----------

    [Fact]
    public void Reguas_DiferentesDeProposito()
    {
        string fonte = Fonte("MainWindow.Integ.cs");
        // Régua do clique de ativar: NÃO muda (configurar ≠ ativar).
        string clique = Corpo(fonte,
            "private async void BtnLightRun_Click(object sender, RoutedEventArgs e)");
        Assert.Contains("v.Selected && v.Device.LedCount > 0", clique);

        // Régua da linha de estado: soma de LedCount, SEM Selected nas
        // linhas que calculam o total e decidem a visibilidade.
        string rebuild = Corpo(fonte, "private void RebuildLightList()");
        Assert.Contains("Sum(v => v.Device.LedCount)", rebuild);
        foreach (string linha in rebuild.Split('\n'))
        {
            if (linha.Contains("totalLeds", StringComparison.Ordinal)
                || linha.Contains("LightNoDeviceHint.Visibility", StringComparison.Ordinal))
                Assert.DoesNotContain("Selected", linha);
        }
        Assert.Contains("totalLeds == 0", rebuild);
        Assert.Contains("Visibility.Visible", rebuild);
        Assert.Contains("Visibility.Collapsed", rebuild);
    }

    // ---------- Sliders por canal (T4): nada a refazer, só preservar ----------

    [Fact]
    public void SlidersPorCanal_Preservados()
    {
        var pagina = Pagina();
        Assert.Equal("{StaticResource SliderR}",
            (string?)Nomeado(pagina, "LightR").Attribute("Style"));
        Assert.Equal("{StaticResource SliderG}",
            (string?)Nomeado(pagina, "LightG").Attribute("Style"));
        Assert.Equal("{StaticResource SliderB}",
            (string?)Nomeado(pagina, "LightB").Attribute("Style"));
    }
}
