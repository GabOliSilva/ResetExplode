using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da reorganização visual da página Portas e dispositivos
/// seriais contra o mockup aprovado por Gabriel em 2026-12-20 14:23
/// (mockup-portas.html / mockup-portas-notas.md, spec §5):
/// um primário só (Verificar), par título + Verificar dentro do cartão
/// de drivers seriais, Remover selecionados em contorno e desabilitado
/// de nascença (régua funcional da PR #1239, preservada), caixa-sentença
/// nos botões, estado vazio desenhado e Prolific FORA dos drivers
/// incluídos (Bundle = null no catálogo real — nada de driver inventado).
/// Exceção nomeada RESOLVIDA na frente S11: BtnMakerRestore tinha
/// "RESTAURAR REMOVIDOS" — conteúdo duplicado com a página
/// Inicialização, travado pela guarda preexistente de acessibilidade
/// (nomes distintos por contexto); a caixa dele só podia mudar junto
/// com a da Inicialização, e mudou: os dois estão em caixa-sentença
/// desde a S11, vigiados por InicializacaoPaginaGuardTests.
/// Emenda declarada da frente S12: a pílula de estado passa a usar
/// o estilo StatePillText da casa (12/600, piso estrutural nomeado
/// em DesignV2GuardTests), seguindo o precedente da S11 — o
/// comentário anterior, que travava a pílula em fonte 14, fica
/// superado por esta emenda registrada no PR da S12.
/// </summary>
public sealed class PortasVisualGuardTests
{
    private static string Pagina()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("x:Name=\"PageMakerPorts\"", StringComparison.Ordinal);
        int fim = xaml.IndexOf("x:Name=\"PageOc\"", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "fatia da página de Portas localizada");
        return xaml.Substring(ini, fim - ini);
    }

    [Fact]
    public void PrimarioUnico_VerificarAzulCheio()
    {
        string pg = Pagina();
        Assert.Equal(1, pg.Split(new[] { "PrimaryButton" }, StringSplitOptions.None).Length - 1);
        int i = pg.IndexOf("x:Name=\"BtnMakerScan\"", StringComparison.Ordinal);
        string bloco = pg.Substring(i, pg.IndexOf("/>", i, StringComparison.Ordinal) - i);
        Assert.Contains("PrimaryButton", bloco, StringComparison.Ordinal);
        Assert.Contains("Content=\"Verificar\"", bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void Remover_ContornoDesabilitadoCaixaSentenca()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"BtnUsbRemove\"", StringComparison.Ordinal);
        string bloco = pg.Substring(i, pg.IndexOf("/>", i, StringComparison.Ordinal) - i);
        Assert.Contains("OutlineButton", bloco, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"False\"", bloco, StringComparison.Ordinal);
        Assert.Contains("Content=\"Remover selecionados\"", bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void ParTituloVerificar_DentroDoCartaoDeDriversSeriais()
    {
        string pg = Pagina();
        int titulo = pg.IndexOf("Placas e conversores conectados", StringComparison.Ordinal);
        int verificar = pg.IndexOf("x:Name=\"BtnMakerScan\"", StringComparison.Ordinal);
        int status = pg.IndexOf("x:Name=\"MakerStatus\"", StringComparison.Ordinal);
        int lista = pg.IndexOf("x:Name=\"MakerDevices\"", StringComparison.Ordinal);
        Assert.True(titulo >= 0 && verificar > titulo && status > verificar && lista > status,
            "título, Verificar, status e lista moram no mesmo cartão, nesta ordem");
    }

    [Fact]
    public void CabecalhosDosCincoCartoes_DoMockup()
    {
        string pg = Pagina();
        Assert.Contains("Text=\"SISTEMA\"", pg, StringComparison.Ordinal);
        Assert.Contains("Registros de dispositivos e números COM", pg, StringComparison.Ordinal);
        Assert.Contains("Placas e conversores conectados", pg, StringComparison.Ordinal);
        Assert.Contains("Drivers oficiais dentro do app", pg, StringComparison.Ordinal);
        Assert.Contains("Versões guardadas de cada chip", pg, StringComparison.Ordinal);
        Assert.Contains("IDE e porta ocupada", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void CaixaSentenca_NenhumBotaoEmMaiusculasNaPagina()
    {
        string pg = Pagina();
        foreach (string maiusculo in new[]
        {
            "REMOVER SELECIONADOS", "VERIFICAR", "PROCURAR",
            "LIBERAR NÚMEROS COM PRESOS", "DESFAZER LIBERAÇÃO",
            "INSTALAR TODOS", "REINSTALAR",
            "PÁGINA OFICIAL", "FECHAR PROGRAMAS QUE PRENDEM A PORTA",
            "LIMPAR CACHE DA IDE", "INSTALAR / ATUALIZAR A IDE",
        })
            Assert.DoesNotContain($"Content=\"{maiusculo}\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void EstadoVazio_DesenhadoComLadrilhoTituloETexto()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"MakerNoDevices\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string trecho = pg.Substring(i, Math.Min(1400, pg.Length - i));
        Assert.Contains("Visibility=\"Collapsed\"", trecho, StringComparison.Ordinal);
        Assert.Contains("NavTilePorts", trecho, StringComparison.Ordinal);
        Assert.Contains("Nenhuma placa ou conversor serial conectado", trecho, StringComparison.Ordinal);
        Assert.Contains("Plugue a placa e clique em Verificar.", trecho, StringComparison.Ordinal);
    }

    [Fact]
    public void Prolific_ForaDosDriversIncluidos()
    {
        var prolific = MakerDrivers.Chips.Single(c => c.Name.Contains("Prolific"));
        Assert.Null(prolific.Bundle);
        Assert.Equal(
            new[] { "Arduino", "CH340/CH341", "CP210x", "FTDI" },
            MakerDrivers.Chips.Where(c => c.Bundle != null)
                .Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }
}
