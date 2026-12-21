using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T5 (auditoria visual 2026-12-20, com os
/// ajustes obrigatórios da conferência contra o código real,
/// confere-t2-t5.md): o H1 de página é sempre o nome da página em caixa
/// normal e a marca RESET sai do H1 — as cinco páginas que traziam nome
/// de marca (RESET BENCH/DRIVER/JOGOS/INTEGRAÇÃO/OC) ganham o nome da
/// função como H1 e o grupo como eyebrow, no padrão das páginas que já
/// têm eyebrow (Minha máquina, Sensores, Componentes, FPS e gargalo,
/// Otimização). Registro da conferência: só 5 das 20 páginas tinham
/// eyebrow; adotar nas cinco de marca é extensão desse padrão de grupo,
/// não igualação a um padrão majoritário.
///
/// Escopo deliberado (ajustes R5/R6 da conferência): a guarda mira o
/// Text literal de TextBlock com Style={StaticResource H1} no
/// MainWindow.xaml — comentários de seção do XAML e
/// AutomationProperties.Name NÃO são título visual e ficam fora (são
/// contratos de automação/acessibilidade, intocados por esta frente).
/// O LTitle da Biblioteca também fica fora: não tem Text literal (é
/// preenchido em code-behind com o jogo selecionado).
///
/// A comparação de caixa é POR CARACTERE com noção de Unicode
/// (char.IsLetter/char.IsUpper): regex ASCII [A-Z] passaria vazia
/// diante de Ó/Ç/Ã (HISTÓRICO, INICIALIZAÇÃO) e a guarda nasceria verde
/// sem vigiar nada — o teste plantado abaixo prova a detecção com
/// acento.
/// </summary>
public sealed class TitulosPadraoTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() => XDocument.Load(
        Path.Combine(Raiz, "MainWindow.xaml"));

    /// <summary>
    /// Verdadeiro quando o texto tem ao menos uma letra e TODAS as
    /// letras são maiúsculas (Unicode). Espaços, dígitos e pontuação
    /// não contam nem isentam.
    /// </summary>
    internal static bool EhTodoEmMaiusculas(string texto)
    {
        bool temLetra = false;
        foreach (char c in texto)
        {
            if (!char.IsLetter(c))
                continue;
            temLetra = true;
            if (!char.IsUpper(c))
                return false;
        }
        return temLetra;
    }

    /// <summary>
    /// Textos literais de H1 todo em maiúsculas num documento XAML.
    /// TextBlock sem Text literal (binding ou code-behind, caso do
    /// LTitle) não entra — não há literal para vigiar.
    /// </summary>
    internal static List<string> H1EmMaiusculas(XDocument doc)
    {
        var ofensores = new List<string>();
        foreach (XElement bloco in doc.Descendants(XamlNs + "TextBlock"))
        {
            if (bloco.Attribute("Style")?.Value
                != "{StaticResource H1}")
                continue;
            string? texto = bloco.Attribute("Text")?.Value;
            if (texto is null)
                continue;
            if (EhTodoEmMaiusculas(texto))
                ofensores.Add(texto);
        }
        return ofensores;
    }

    [Fact]
    public void H1_NenhumLiteralTodoEmMaiusculas()
    {
        List<string> ofensores = H1EmMaiusculas(Janela());
        Assert.True(ofensores.Count == 0,
            "H1 literal todo em maiúsculas (o padrão é caixa normal): "
            + string.Join("; ", ofensores));
    }

    [Fact]
    public void H1_DeteccaoDeCaixaAlta_ComAcento_EhDetectada()
    {
        // Plantado em memória (nunca commitado no XAML real): um H1
        // recolocado em caixa alta COM ACENTO tem de nascer vermelho.
        // Com regex ASCII [A-Z] este documento passaria — é o furo R5
        // da conferência que esta guarda fecha por caractere.
        const string plantado = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <StackPanel>
                <TextBlock Text="OTIMIZAÇÃO" Style="{StaticResource H1}"/>
                <TextBlock Text="Histórico e recomendações" Style="{StaticResource H1}"/>
                <TextBlock x:Name="Dinamico" Style="{StaticResource H1}"/>
              </StackPanel>
            </Window>
            """;
        List<string> ofensores = H1EmMaiusculas(
            XDocument.Parse(plantado));
        Assert.Equal(new[] { "OTIMIZAÇÃO" }, ofensores);

        Assert.True(EhTodoEmMaiusculas("HISTÓRICO E RECOMENDAÇÕES"));
        Assert.True(EhTodoEmMaiusculas("INICIALIZAÇÃO"));
        Assert.True(EhTodoEmMaiusculas("PORTAS E DISPOSITIVOS SERIAIS"));
        Assert.False(EhTodoEmMaiusculas("Histórico e recomendações"));
        Assert.False(EhTodoEmMaiusculas("FPS e gargalo"));
        Assert.False(EhTodoEmMaiusculas("Visão geral"));
        Assert.False(EhTodoEmMaiusculas(""));
        Assert.False(EhTodoEmMaiusculas("123"));
    }

    [Theory]
    [InlineData("Histórico e recomendações")]
    [InlineData("Ajustes")]
    [InlineData("Relatório")]
    [InlineData("Inicialização")]
    [InlineData("Instalar apps")]
    [InlineData("Portas e dispositivos seriais")]
    // Emenda S7 (2026-12-21): "Benchmark" sai da lista — a frente
    // removeu o H1 interno da PageBench (título só na topbar, como
    // nas irmãs S1–S6); a guarda segue valendo para as demais.
    [InlineData("Drivers")]
    [InlineData("Biblioteca")]
    [InlineData("Integração")]
    [InlineData("Overclock")]
    public void H1_PaginasRenomeadas_ExibemONomeEmCaixaNormal(string nome)
    {
        XDocument janela = Janela();
        bool existe = janela.Descendants(XamlNs + "TextBlock").Any(e =>
            e.Attribute("Style")?.Value == "{StaticResource H1}"
            && e.Attribute("Text")?.Value == nome);
        Assert.True(existe, $"H1 \"{nome}\" não encontrado");
    }

    [Theory]
    // Emenda S7 (2026-12-21): idem — sem eyebrow interno na
    // PageBench, não há par eyebrow→H1 para conferir nela.
    [InlineData("Drivers", "CUIDADOS")]
    [InlineData("Biblioteca", "JOGOS")]
    [InlineData("Integração", "AVANÇADO")]
    [InlineData("Overclock", "DESEMPENHO")]
    public void Eyebrow_DoGrupo_PrecedeOH1DaPagina(string pagina, string grupo)
    {
        XDocument janela = Janela();
        XElement h1 = janela.Descendants(XamlNs + "TextBlock").Single(e =>
            e.Attribute("Style")?.Value == "{StaticResource H1}"
            && e.Attribute("Text")?.Value == pagina);
        var irmaos = h1.Parent!.Elements().ToList();
        int indice = irmaos.IndexOf(h1);
        Assert.True(indice > 0,
            $"H1 \"{pagina}\" não tem elemento anterior no cabeçalho");
        XElement anterior = irmaos[indice - 1];
        Assert.Equal("TextBlock", anterior.Name.LocalName);
        Assert.Equal("{StaticResource Eyebrow}",
            anterior.Attribute("Style")?.Value);
        Assert.Equal(grupo, anterior.Attribute("Text")?.Value);
    }

    [Fact]
    public void H1_LTitleDinamico_SegueSemLiteral()
    {
        // O LTitle (título do jogo selecionado na Biblioteca) é H1 sem
        // Text literal — preenchido em code-behind. Ele é a razão de a
        // guarda vigiar só literais; se um dia ganhar um literal, ele
        // entra na varredura automaticamente.
        XDocument janela = Janela();
        XElement ltitulo = janela.Descendants(XamlNs + "TextBlock")
            .Single(e => e.Attribute(XNs + "Name")?.Value == "LTitle");
        Assert.Equal("{StaticResource H1}",
            ltitulo.Attribute("Style")?.Value);
        Assert.Null(ltitulo.Attribute("Text"));
    }
}
