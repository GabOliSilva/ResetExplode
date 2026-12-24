using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da HIERARQUIA DAS PÁGINAS DENSAS (camada de sofisticação
/// do rodízio de 2026-12-23, PR2): Componentes e Sensores liam
/// como um muro de cartões iguais — cabeçalho de grupo sem
/// tratamento próprio e valor principal e secundário no mesmo
/// peso. A direção aprovada: cabeçalhos de grupo/seção com
/// tratamento próprio (filete de acento da casa + título de
/// cartão) e diferenciação entre o valor principal e o
/// secundário, para a página ler em camadas.
/// Fatos amarrados:
/// - Sensores: o cabeçalho de grupo (GroupStyle) ganha o filete
///   de acento (Accent, raio da escala RadiusPeca2) ao lado do
///   nome do grupo; no cartão de sensor, a categoria desce um
///   degrau (Faint) em relação ao mín./máx. (Muted) — o rodapé
///   lê em duas camadas, sem mexer nos tamanhos da ficha 2
///   (13/13/12, travados pela DesignV2GuardTests);
/// - Componentes: os três cabeçalhos de seção (Placa de vídeo,
///   Armazenamento, Rede) ganham o mesmo filete de acento, e os
///   cabeçalhos internos de cartão (seções da GPU e o cartão de
///   sensores ao vivo) sobem do Label 12 Muted para o CardTitle
///   (15 SemiBold) — título de cartão com peso de título;
/// - regressões: o valor do campo da GPU segue em Mono
///   (especificação técnica), o HealthCard segue no GlassCard e
///   os pisos de fonte não se movem.
/// NÃO verificado aqui: o efeito visual real — revalidação de
/// Gabriel no pacote único do rodízio.
/// </summary>
public sealed class SofisticacaoHierarquiaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Janela() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XDocument JanelaXml() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Regiao(string janela, string inicio, string fim)
    {
        int a = janela.IndexOf($"x:Name=\"{inicio}\"", StringComparison.Ordinal);
        Assert.True(a >= 0, $"página {inicio} não encontrada");
        int b = janela.IndexOf($"x:Name=\"{fim}\"", a, StringComparison.Ordinal);
        Assert.True(b > a, $"fim da região de {inicio} não encontrado");
        return janela[a..b];
    }

    private static string Bloco(string texto, string chave, string fechamento)
    {
        int ini = texto.IndexOf($"x:Key=\"{chave}\"", StringComparison.Ordinal);
        Assert.True(ini >= 0, $"recurso {chave} não encontrado");
        int fim = texto.IndexOf(fechamento, ini, StringComparison.Ordinal);
        Assert.True(fim > ini, $"fim de {chave} não encontrado");
        return texto[ini..(fim + fechamento.Length)];
    }

    private static int Contar(string texto, string trecho) =>
        texto.Split(trecho).Length - 1;

    [Fact]
    public void Sensores_CabecalhoDeGrupoComFileteDeAcento()
    {
        string sensores = Regiao(Janela(), "PageSensors", "PageComponents");
        int ini = sensores.IndexOf("<GroupStyle.HeaderTemplate>",
            StringComparison.Ordinal);
        Assert.True(ini >= 0, "HeaderTemplate do grupo não encontrado");
        int fim = sensores.IndexOf("</GroupStyle.HeaderTemplate>",
            ini, StringComparison.Ordinal);
        string cabecalho = sensores[ini..fim];
        // O nome do grupo continua sendo o título do cabeçalho…
        Assert.Contains("{Binding Name}", cabecalho);
        // …agora com o filete de acento da casa ao lado.
        Assert.Contains("Background=\"{DynamicResource Accent}\"", cabecalho);
        Assert.Contains("{StaticResource RadiusPeca2}", cabecalho);
    }

    [Fact]
    public void Sensores_RodapeDoCartaoEmDuasCamadas()
    {
        var janela = JanelaXml();
        var cartao = janela.Descendants(XamlNs + "DataTemplate")
            .Single(e => e.Attribute(XNs + "Key")?.Value == "SensorCardTemplate");
        var categoria = cartao.Descendants(XamlNs + "TextBlock")
            .Single(e => e.Attribute(XNs + "Name")?.Value == "CategoryText");
        var faixa = cartao.Descendants(XamlNs + "TextBlock")
            .Single(e => e.Attribute(XNs + "Name")?.Value == "RangeText");
        // Categoria um degrau abaixo do mín./máx.: o rodapé lê em
        // camadas (valor principal > mín./máx. > categoria).
        Assert.Equal("{DynamicResource Faint}",
            categoria.Attribute("Foreground")?.Value);
        Assert.Equal("{DynamicResource Muted}",
            faixa.Attribute("Foreground")?.Value);
        // Tamanhos da ficha 2 intocados (a guarda-mãe é a
        // DesignV2GuardTests; aqui o pino é do par).
        Assert.Equal("13", categoria.Attribute("FontSize")?.Value);
        Assert.Equal("13", faixa.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Componentes_SecoesComFileteDeAcento()
    {
        string componentes = Regiao(Janela(), "PageComponents", "PageGames");
        // Um filete por seção: Placa de vídeo, Armazenamento, Rede.
        Assert.Equal(3, Contar(componentes,
            "Background=\"{DynamicResource Accent}\""));
        Assert.Equal(3, Contar(componentes,
            "Width=\"3\""));
    }

    [Fact]
    public void Componentes_CabecalhosInternosComPesoDeTitulo()
    {
        string janela = Janela();
        // Seções da GPU: o cabeçalho sobe do Label para o CardTitle.
        string secao = Bloco(janela, "GpuSection", "</DataTemplate>");
        Assert.Contains("{Binding Header}", secao);
        Assert.Contains("{StaticResource CardTitle}", secao);
        Assert.DoesNotContain("{StaticResource Label}", secao);
        // O cartão de sensores ao vivo da página idem: o estilo
        // mora no mesmo elemento, logo depois do texto.
        int ini = janela.IndexOf("SENSORES AO VIVO", StringComparison.Ordinal);
        Assert.True(ini >= 0, "cartão de sensores ao vivo não encontrado");
        string entorno = janela[ini..Math.Min(janela.Length, ini + 200)];
        Assert.Contains("{StaticResource CardTitle}", entorno);
    }

    [Fact]
    public void Regressao_ValorTecnicoEmMonoESaudeNoVidro()
    {
        string janela = Janela();
        string tile = Bloco(janela, "GpuTile", "</DataTemplate>");
        Assert.Contains("{StaticResource Mono}", tile);
        string saude = Bloco(janela, "HealthCard", "</DataTemplate>");
        Assert.Contains("{StaticResource GlassCard}", saude);
    }
}
