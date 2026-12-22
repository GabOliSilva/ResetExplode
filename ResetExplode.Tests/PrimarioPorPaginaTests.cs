using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T6 (auditoria visual 2026-12-20, com as
/// decisões da Coordenação da Onda Força Total, que prevalecem sobre a
/// leitura literal da spec): no máximo UM botão primário visível por
/// página — o primário é o PrimaryButton, e botão sem Style também
/// conta, porque o estilo implícito de Button é BasedOn PrimaryButton
/// (quem não declara estilo nasce azul).
///
/// Escopo declarado: a contagem estática não sabe o que está visível ao
/// mesmo tempo, então a guarda vigia SOMENTE as páginas auditadas
/// pelas frentes — Visão geral (PageDash), Histórico
/// (PageHistory), Ajustes (PageSettings), Portas (PageMakerPorts),
/// Drivers (PageDriver, frente S5), Inicialização (PageStartup,
/// frente S11) e Teste de estresse (PageStress, frente S13) —
/// com teto 1. Benchmark e Overclock ficam FORA como pendência
/// nomeada de auditoria de vista própria (quantos primários o usuário
/// vê de uma vez em cada estado), registrada no corpo da PR da frente;
/// não é exceção silenciosa: página nova auditada entra nesta lista.
///
/// EXCEÇÃO NOMEADA (decisão da Coordenação): o botão "Modo simples
/// (Low)" do cartão LowChoiceCard, na Visão geral, NÃO conta. Motivo:
/// ele é o seletor de modo da primeira abertura (o cartão nasce
/// Collapsed e só aparece enquanto a escolha de modo não foi feita;
/// some para sempre depois da escolha) — não é ação concorrente da
/// página, é a pergunta que decide como a página se apresenta. Sem
/// esta exceção a guarda nasceria vermelha mesmo com todas as
/// correções da frente aplicadas. Qualquer outro botão dentro do
/// LowChoiceCard continua contando normalmente se um dia virar
/// primário além deste.
///
/// Primário desabilitado desenhado: a segunda metade da frente vigia o
/// tema — o estado desabilitado do PrimaryButton não pode ser só
/// Opacity 0.3 sobre o fundo Accent (azul esmaecido ainda parece
/// clicável, achado do APLICAR do Overclock): a trigger
/// IsEnabled=False do template precisa pintar o fundo do Border com
/// GlassSurface2 e o texto com Muted.
/// </summary>
public sealed class PrimarioPorPaginaTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>As páginas auditadas: x:Name do bloco → nome legível.</summary>
    private static readonly (string Bloco, string Pagina)[] PaginasAuditadas =
    {
        ("PageDash", "Visão geral"),
        ("PageHistory", "Histórico"),
        ("PageSettings", "Ajustes"),
        ("PageMakerPorts", "Portas"),
        ("PageDriver", "Drivers"),
        ("PageStartup", "Inicialização"),
        ("PageStress", "Teste de estresse"),
        ("PageApps", "Instalar apps"),
    };

    private static XDocument Janela() => XDocument.Load(
        Path.Combine(Raiz, "MainWindow.xaml"));

    private static XDocument Tema() => XDocument.Load(
        Path.Combine(Raiz, "Theme.xaml"));

    private static bool EhPrimario(XElement botao)
    {
        string? estilo = botao.Attribute("Style")?.Value;
        // Sem Style explícito, o implícito BasedOn PrimaryButton pinta
        // de azul: conta como primário do mesmo jeito. O primário
        // do herói da Visão geral (DashHeroPrimary, BasedOn
        // PrimaryButton com chave própria, refação Mac fatia
        // PageDash) também é azul cheio: conta — sem ele nesta
        // lista, a guarda ficaria verde com dois azuis na página.
        return estilo is null
            || estilo == "{StaticResource PrimaryButton}"
            || estilo == "{StaticResource DashHeroPrimary}";
    }

    private static bool DentroDoLowChoiceCard(XElement botao) =>
        botao.Ancestors().Any(a =>
            a.Attribute(XNs + "Name")?.Value == "LowChoiceCard");

    /// <summary>
    /// Botões primários de um bloco de página, já fora a exceção
    /// nomeada do LowChoiceCard. Devolve descrições legíveis para a
    /// mensagem de falha dizer exatamente quem estourou o teto.
    /// </summary>
    internal static List<string> PrimariosDoBloco(XElement bloco)
    {
        var primarios = new List<string>();
        foreach (XElement botao in bloco.Descendants(XamlNs + "Button"))
        {
            if (!EhPrimario(botao))
                continue;
            string nome = botao.Attribute(XNs + "Name")?.Value
                ?? botao.Attribute("Content")?.Value ?? "(sem nome)";
            // Exceção nomeada da Coordenação: só o seletor de modo da
            // primeira abertura, identificado por nome E conteúdo —
            // outro primário que apareça no cartão conta normalmente.
            if (DentroDoLowChoiceCard(botao)
                && botao.Attribute("Content")?.Value == "Modo simples (Low)")
                continue;
            primarios.Add(nome);
        }
        return primarios;
    }

    internal static XElement BlocoDaPagina(XDocument doc, string bloco) =>
        doc.Descendants().Single(e =>
            e.Attribute(XNs + "Name")?.Value == bloco);

    [Fact]
    public void PaginasAuditadas_NoMaximoUmPrimarioPorPagina()
    {
        XDocument janela = Janela();
        var ofensas = new List<string>();
        foreach ((string bloco, string pagina) in PaginasAuditadas)
        {
            List<string> primarios = PrimariosDoBloco(
                BlocoDaPagina(janela, bloco));
            if (primarios.Count > 1)
                ofensas.Add($"{pagina} ({bloco}): {primarios.Count} "
                    + $"primários [{string.Join(", ", primarios)}]");
        }
        Assert.True(ofensas.Count == 0,
            "Mais de um primário azul na mesma página: "
            + string.Join("; ", ofensas));
    }

    [Theory]
    [InlineData("PageDash", "BtnDashElevate")]
    [InlineData("PageSettings", "EXPORTAR PREFERÊNCIAS")]
    [InlineData("PageMakerPorts", "BtnMakerScan")]
    [InlineData("PageDriver", "BtnDrvScan")]
    [InlineData("PageApps", "BtnAppsInstall")]
    public void PrimarioSobrevivente_EhOEsperado(string bloco, string esperado)
    {
        // Teto 1 sozinho aceitaria a página perder o primário errado:
        // quem sobrevive em cada página é parte da decisão da frente.
        List<string> primarios = PrimariosDoBloco(
            BlocoDaPagina(Janela(), bloco));
        Assert.Equal(new[] { esperado }, primarios);
    }

    [Fact]
    public void Historico_SemPrimarioFixo()
    {
        // Página de consulta: ATUALIZAR e o botão do template de
        // recomendação saíram de primário; zero primário é o correto.
        List<string> primarios = PrimariosDoBloco(
            BlocoDaPagina(Janela(), "PageHistory"));
        Assert.Empty(primarios);
    }

    [Fact]
    public void Contagem_DetectaPrimarioExplicito_SemEstilo_EIgnoraOutline()
    {
        // Plantado em memória (nunca commitado no XAML real): a
        // contagem tem de acusar o explícito E o botão sem Style
        // (implícito azul), ignorar o OutlineButton e aplicar a
        // exceção nomeada só ao seletor do LowChoiceCard.
        const string plantado = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <StackPanel x:Name="PageDash">
                <Border x:Name="LowChoiceCard">
                  <Button Style="{StaticResource PrimaryButton}" Content="Modo simples (Low)"/>
                </Border>
                <Button Style="{StaticResource PrimaryButton}" Content="EXPLÍCITO"/>
                <Button Content="SEM ESTILO"/>
                <Button Style="{StaticResource OutlineButton}" Content="CONTORNO"/>
              </StackPanel>
            </Window>
            """;
        List<string> primarios = PrimariosDoBloco(
            BlocoDaPagina(XDocument.Parse(plantado), "PageDash"));
        Assert.Equal(new[] { "EXPLÍCITO", "SEM ESTILO" }, primarios);
    }

    [Fact]
    public void Contagem_SegundoPrimarioNoLowChoiceCard_NaoEhExcecao()
    {
        // A exceção é do seletor de modo, não do cartão: um segundo
        // primário dentro do LowChoiceCard conta e estoura o teto.
        const string plantado = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <StackPanel x:Name="PageDash">
                <Border x:Name="LowChoiceCard">
                  <Button Style="{StaticResource PrimaryButton}" Content="Modo simples (Low)"/>
                  <Button Style="{StaticResource PrimaryButton}" Content="OUTRA AÇÃO"/>
                </Border>
                <Button Style="{StaticResource PrimaryButton}" Content="AÇÃO DA PÁGINA"/>
              </StackPanel>
            </Window>
            """;
        List<string> primarios = PrimariosDoBloco(
            BlocoDaPagina(XDocument.Parse(plantado), "PageDash"));
        Assert.Equal(new[] { "OUTRA AÇÃO", "AÇÃO DA PÁGINA" }, primarios);
    }

    /// <summary>
    /// Verdadeiro quando a trigger IsEnabled=False do template do
    /// PrimaryButton pinta fundo GlassSurface2 no Border e texto Muted.
    /// </summary>
    internal static bool PrimarioDesabilitadoDesenhado(XDocument tema)
    {
        XElement estilo = tema.Descendants(XamlNs + "Style").Single(e =>
            e.Attribute(XNs + "Key")?.Value == "PrimaryButton");
        XElement? trigger = estilo.Descendants(XamlNs + "Trigger")
            .FirstOrDefault(t =>
                t.Attribute("Property")?.Value == "IsEnabled"
                && t.Attribute("Value")?.Value == "False");
        if (trigger is null)
            return false;
        bool fundoVidro = trigger.Descendants(XamlNs + "Setter").Any(s =>
            s.Attribute("TargetName")?.Value == "b"
            && s.Attribute("Property")?.Value == "Background"
            && (s.Attribute("Value")?.Value ?? "")
                .Contains("GlassSurface2"));
        bool textoApagado = trigger.Descendants(XamlNs + "Setter").Any(s =>
            s.Attribute("Property")?.Value == "Foreground"
            && (s.Attribute("Value")?.Value ?? "").Contains("Muted"));
        return fundoVidro && textoApagado;
    }

    [Fact]
    public void Contagem_EstiloDoHeroiContaComoPrimario()
    {
        // Plantado em memória: DashHeroPrimary + PrimaryButton
        // na mesma página são DOIS primários — a contagem tem
        // de enxergar o estilo do herói, senão nasce verde
        // com dois azuis (o defeito exato que o T6 vigia).
        const string plantado = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <StackPanel x:Name="PageDash">
                <Button x:Name="BtnDashElevate" Style="{StaticResource DashHeroPrimary}" Content="Elevar e ler os sensores"/>
                <Button Style="{StaticResource PrimaryButton}" Content="OUTRO AZUL"/>
              </StackPanel>
            </Window>
            """;
        List<string> primarios = PrimariosDoBloco(
            BlocoDaPagina(XDocument.Parse(plantado), "PageDash"));
        Assert.Equal(new[] { "BtnDashElevate", "OUTRO AZUL" }, primarios);
    }

    [Fact]
    public void Tema_PrimarioDesabilitado_FundoGlassSurface2ETextoMuted()
    {
        Assert.True(PrimarioDesabilitadoDesenhado(Tema()),
            "O estado desabilitado do PrimaryButton precisa de fundo "
            + "GlassSurface2 e texto Muted na trigger IsEnabled=False "
            + "do template (só Opacity sobre o Accent parece clicável).");
    }

    [Fact]
    public void Tema_DeteccaoDoDesabilitado_SoOpacidade_NaoPassa()
    {
        // Plantado em memória: o template antigo (só Opacity 0.3) tem
        // de nascer vermelho nesta checagem.
        const string plantado = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="PrimaryButton" TargetType="Button">
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="Button">
                      <Border x:Name="b"/>
                      <ControlTemplate.Triggers>
                        <Trigger Property="IsEnabled" Value="False">
                          <Setter TargetName="b" Property="Opacity" Value="0.3"/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
            </ResourceDictionary>
            """;
        Assert.False(PrimarioDesabilitadoDesenhado(
            XDocument.Parse(plantado)));
    }

    [Fact]
    public void Tema_EstiloImplicitoDeButton_Intocado()
    {
        // A frente NÃO altera o implícito (mudar quebraria dezenas de
        // botões que dependem dele): ele segue BasedOn PrimaryButton.
        XDocument tema = Tema();
        XElement implicito = tema.Descendants(XamlNs + "Style").Single(e =>
            e.Attribute(XNs + "Key") is null
            && e.Attribute("TargetType")?.Value == "Button");
        Assert.Equal("{StaticResource PrimaryButton}",
            implicito.Attribute("BasedOn")?.Value);
    }
}
