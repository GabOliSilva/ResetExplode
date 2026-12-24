using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Recomposição de Componentes na pele Mac (composição aprovada —
/// files/design-do-zero/mockups/08-minha-maquina.html e o mapa de
/// recomposição 05 — sobre a fundação da pele congelada por Gabriel
/// em 2026-12-19 19:03): cabeçalho com eyebrow do grupo, placa de
/// vídeo sem o teto de 560 px e sem as duas rolagens aninhadas,
/// sensores ao vivo da GPU na grade de mini-cartões que Sensores
/// estreou (#1218) — nome, valor grande em mono, mín./máx. e a
/// palavra SEM LEITURA quando o valor é o "—" da casa —, a marca do
/// fabricante como metadado comum (nada de 30 px Black decorativo) e
/// disco e rede num cartão de saúde único (HealthCard), com o selo
/// em pílula sobre o mesmo gatilho IsAlert de sempre. A fiação é a
/// de sempre: mesmos nomes, mesmos handlers, mesmos bindings, mesma
/// coleta (ShowGpu/GpuInfo/DiskHealth) — muda a apresentação, não o
/// dado; a VRAM continua vindo das mesmas seções de sempre. Cada
/// guarda de composição aqui nasce vermelha na main anterior a esta
/// frente; as de preservação nascem verdes e não podem ficar
/// vermelhas.
/// </summary>
public sealed class ComponentesMacTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageComponents");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static XElement Modelo(XDocument janela, string chave) =>
        janela.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == chave);

    [Fact]
    public void Cabecalho_TemEyebrowDoGrupoTituloESubtitulo()
    {
        var pagina = Pagina(Janela());
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "MEU PC" &&
            (e.Attribute("Style")?.Value.Contains("Eyebrow") ?? false));
        var titulo = textos.Single(e => e.Attribute("Text")?.Value == "Componentes");
        Assert.Contains("H1", titulo.Attribute("Style")?.Value ?? "");
        // O subtítulo continua dizendo o que a fusão juntou.
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value.Contains("Placa de vídeo, armazenamento e rede") ?? false);
    }

    [Fact]
    public void Gpu_SemTetoNemRolagemAninhada_UmaRolagemSo()
    {
        var pagina = Pagina(Janela());
        // A raiz da página é o ScrollViewer dela; rolagem interna em
        // cartão ou lista é a aninhada que a composição nova remove
        // (inventário da onda, item 3.2 do relatório 03).
        Assert.Empty(pagina.Descendants(Xaml + "ScrollViewer"));
        // E some o teto fixo de 560 px que espremia as seções da GPU.
        Assert.DoesNotContain("MaxHeight", pagina.ToString());
    }

    [Fact]
    public void GpuAoVivo_EmMiniCartoesComoSensores()
    {
        var janela = Janela();
        var pagina = Pagina(janela);
        var aoVivo = PorNome(pagina, "GpuLive");
        Assert.Equal("ItemsControl", aoVivo.Name.LocalName);
        // Desde a frente de Sensores do zero, o cartão é o recurso
        // ÚNICO SensorCardTemplate (spec §3) e a grade é a uniforme —
        // some o modelo duplicado que morava dentro do GpuLive.
        Assert.Contains("SensorCardTemplate",
            aoVivo.Attribute("ItemTemplate")?.Value ?? "");
        Assert.Contains("UniformGrid", aoVivo.ToString());
        // Nome, valor, categoria e a faixa compacta mín./máx. da
        // mesma linha de sensor, no modelo compartilhado.
        string modelo = Modelo(janela, "SensorCardTemplate").ToString();
        Assert.Contains("Binding DisplayName", modelo);
        Assert.Contains("Binding Value", modelo);
        Assert.Contains("Binding Category", modelo);
        Assert.Contains("Binding MinText", modelo);
        Assert.Contains("Binding MaxText", modelo);
        var valor = Modelo(janela, "SensorCardTemplate")
            .Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Equal("28", valor.Attribute("FontSize")?.Value);
        // Rodízio de 2026-12-23, defeito 2: o valor-herói saiu da
        // fonte Mono (JetBrains Mono) para a Text (Inter). Na
        // mono, todo glifo tem o mesmo avanço e a vírgula decimal
        // flutua destacada na célula — nas capturas do Gabriel
        // lia-se "7 ,9%". A spec do cartão mudou neste ponto; a
        // guarda dedicada é RodizioFonteValorGuardTests.
        Assert.Contains("Text",
            valor.Attribute("FontFamily")?.Value ?? "");
        Assert.DoesNotContain("Mono",
            valor.Attribute("FontFamily")?.Value ?? "");
        // Nome acessível congelado das leituras ao vivo.
        Assert.Equal("Leituras ao vivo da placa de vídeo",
            aoVivo.Attribute("AutomationProperties.Name")?.Value);
    }

    [Fact]
    public void SemLeitura_ViraPilulaEmPalavra_NuncaNumero()
    {
        var janela = Janela();
        // A pílula mora no modelo único do cartão, nasce escondida e
        // só aparece quando o valor exibido é a ausência da casa ("—",
        // o Format de SensorRow para leitura nula/implausível).
        string modelo = Modelo(janela, "SensorCardTemplate").ToString();
        Assert.Contains("SEM LEITURA", modelo);
        var gatilhos = Modelo(janela, "SensorCardTemplate")
            .Descendants(Xaml + "DataTrigger")
            .Where(e => e.Attribute("Binding")?.Value == "{Binding Value}"
                     && e.Attribute("Value")?.Value == "—")
            .ToList();
        Assert.True(gatilhos.Count >= 1,
            "cartão sem o gatilho de ausência (pílula e faixa)");
    }

    [Fact]
    public void Gpu_DestaqueSemMarcaDecorativaGigante()
    {
        var pagina = Pagina(Janela());
        // A marca do fabricante vira a pílula da casa à direita do
        // destaque (ficha 2 §3.1/§3.3.1, T4): texto no estilo
        // StatePillText (12/600) — nada de 30 px em peso Black
        // esmaecido, que era o defeito original desta guarda.
        var marca = PorNome(pagina, "GpuVendor");
        Assert.Contains("StatePillText",
            marca.Attribute("Style")?.Value ?? "");
        Assert.DoesNotContain("Black",
            marca.Attribute("FontWeight")?.Value ?? "");
        // E o nome da placa sobe ao degrau do herói (30).
        var nome = PorNome(pagina, "GpuName");
        Assert.Equal("30", nome.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void EspecificacoesDaGpu_ValorEmMono()
    {
        // Especificação técnica (clock, memória, barramento) é
        // leitura técnica: o valor do campo sai em fonte mono.
        var campo = Modelo(Janela(), "GpuTile");
        var valor = campo.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Contains("Mono",
            valor.Attribute("FontFamily")?.Value ?? "");
    }

    [Fact]
    public void Saude_DiscoERedeNoMesmoCartaoComSeloEmPilula()
    {
        var janela = Janela();
        var pagina = Pagina(janela);
        // Um cartão de saúde só para os dois assuntos da página.
        var discos = PorNome(pagina, "DiskCards");
        Assert.Contains("HealthCard",
            discos.Attribute("ItemTemplate")?.Value ?? "");
        var rede = PorNome(pagina, "NetCards");
        Assert.Contains("HealthCard",
            rede.Attribute("ItemTemplate")?.Value ?? "");
        // O cartão do tema continua existindo para a Energia, mas
        // não é mais o desta página. A checagem é pela referência
        // exata do recurso: o SensorCardTemplate do GpuLive (frente
        // de Sensores do zero) contém "CardTemplate" no nome e não é
        // o cartão do tema.
        Assert.DoesNotContain("{StaticResource CardTemplate}", pagina.ToString());
        // O selo é pílula com a palavra do veredito e o alerta no
        // mesmo gatilho IsAlert de sempre, em Warning.
        string cartao = Modelo(janela, "HealthCard").ToString();
        Assert.Contains("GlassCard", cartao);
        Assert.Contains("RadiusPill", cartao);
        Assert.Contains("Binding VerdictText", cartao);
        Assert.Contains("Binding IsAlert", cartao);
        Assert.Contains("Warning", cartao);
        Assert.Contains("Binding Metrics", cartao);
    }

    [Fact]
    public void NomesCongeladosDaPagina_ExistemUmaUnicaVez()
    {
        var pagina = Pagina(Janela());
        foreach (string nome in new[]
                 {
                     "GpuChips", "GpuName", "GpuSubtitle", "GpuVendor",
                     "GpuEmpty", "GpuSections", "GpuExtras", "GpuLive",
                     "DiskHealthStatus", "BtnDiskRefresh", "DiskCards",
                     "BtnNetTest", "NetProgress", "NetStatus", "NetCards",
                 })
        {
            int vezes = pagina.Descendants()
                .Count(e => e.Attribute(X + "Name")?.Value == nome);
            Assert.True(vezes == 1, $"{nome}: {vezes} ocorrências na página");
        }
    }

    [Fact]
    public void CoberturaN2_NenhumBotaoSemEstilo()
    {
        var pagina = Pagina(Janela());
        // Botão sem Style na página: nenhum (era a origem dos
        // cartões brancos dos prints de 2026-12-19).
        var botoesSemEstilo = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style") is null)
            .ToList();
        Assert.True(botoesSemEstilo.Count == 0,
            "botão sem Style na PageComponents");
    }

    [Fact]
    public void OrdemDaFusao_PreservadaNaPagina()
    {
        // Fusão aprovada: placa de vídeo, armazenamento e rede, um
        // destino só e nesta ordem dentro da página.
        string texto = Pagina(Janela()).ToString();
        int gpu = texto.IndexOf("x:Name=\"GpuSections\"", StringComparison.Ordinal);
        int discos = texto.IndexOf("x:Name=\"DiskCards\"", StringComparison.Ordinal);
        int rede = texto.IndexOf("x:Name=\"NetCards\"", StringComparison.Ordinal);
        Assert.True(gpu >= 0 && discos > gpu && rede > discos,
            "placa de vídeo, armazenamento e rede na mesma página, nesta ordem");
    }
}
