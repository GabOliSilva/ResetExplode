using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P-33 da auditoria de 2026-12-18: os seis históricos de benchmark
/// (processador, placa de vídeo, ray tracing, simulação, memória e
/// disco) mostravam o mesmo "Nenhum resultado ainda.", sem dizer qual
/// ação cria o primeiro resultado — o padrão bom já existia no mesmo
/// XAML (OcHistoryEmpty e ComparisonEmpty). Cada texto agora nomeia o
/// teste da própria página e o botão Iniciar dela.
/// </summary>
public sealed class HistoryEmptyTextsTests
{
    private static string Xaml() =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));

    private static string TextoDe(string xaml, string nome)
    {
        int i = xaml.IndexOf($"x:Name=\"{nome}\"", StringComparison.Ordinal);
        Assert.True(i >= 0, $"{nome} não encontrado no XAML");
        int fim = xaml.IndexOf("/>", i, StringComparison.Ordinal);
        string bloco = xaml[i..fim];
        const string marca = "Text=\"";
        int t = bloco.IndexOf(marca, StringComparison.Ordinal);
        Assert.True(t >= 0, $"{nome} sem Text");
        int abre = t + marca.Length;
        int fecha = bloco.IndexOf('"', abre);
        return bloco[abre..fecha];
    }

    [Theory]
    [InlineData("BenchHistoryEmpty", "processador")]
    [InlineData("GbHistoryEmpty", "placa de vídeo")]
    [InlineData("RtHistoryEmpty", "ray tracing")]
    [InlineData("SimHistoryEmpty", "simulação de jogo")]
    [InlineData("MemHistoryEmpty", "memória")]
    [InlineData("DiskHistoryEmpty", "disco")]
    public void HistoricoVazio_NomeiaOTesteEOPrimeiroPasso(string nome, string termo)
    {
        string texto = TextoDe(Xaml(), nome);
        Assert.Contains(termo, texto);
        Assert.Contains("Iniciar", texto);
        // Emenda S7 (2026-12-21): o botão da página virou sentence
        // case ("Iniciar"); o invariante é o texto nomear o botão
        // real da página, então a expectativa acompanha o rótulo.
        Assert.Contains("primeiro resultado", texto);
    }

    [Fact]
    public void HistoricoVazio_TextoGenericoNaoVolta()
    {
        Assert.DoesNotContain("Text=\"Nenhum resultado ainda.\"", Xaml());
    }
}
