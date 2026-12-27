using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Revalidação de 2026-12-24, defeito 7: no Benchmark de memória, o
/// cartão RESULTADOS abria quase vazio — só o rótulo, a barra de
/// progresso zerada e "Pronto", sem nenhuma explicação do que falta
/// fazer. O cartão HISTÓRICO da mesma página já tinha o texto de
/// estado vazio; o de resultados, não.
/// Correção: o cartão de resultados ganha o texto de estado vazio
/// (MemResultEmpty), no mesmo padrão visual do histórico — some
/// quando o teste começa e volta se o teste termina sem nenhuma
/// linha (cancelado ou falho antes da primeira medição).
/// </summary>
public sealed class RevalidacaoMemBenchVazioGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement TextoVazio()
    {
        XDocument doc = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        XElement painel = doc.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "BenchPanelMem");
        return painel.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute(X + "Name")?.Value == "MemResultEmpty");
    }

    private static string CorpoDoManipulador()
    {
        string cs = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        int inicio = cs.IndexOf("BtnMemBench_Click", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "BtnMemBench_Click não encontrado");
        int fim = cs.IndexOf("// ---------------- Overlay", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim do manipulador de memória não encontrado");
        return cs[inicio..fim];
    }

    [Fact]
    public void ResultadosDaMemoria_TemTextoDeEstadoVazioQueMandaIniciar()
    {
        XElement vazio = TextoVazio();
        string texto = vazio.Attribute("Text")?.Value ?? "";
        Assert.Contains("Nenhum resultado ainda", texto);
        Assert.Contains("Iniciar", texto);
    }

    [Fact]
    public void EstadoVazio_SomeAoComecarEVoltaSeNadaFoiMedido()
    {
        string corpo = CorpoDoManipulador();
        Assert.Contains("MemResultEmpty.Visibility = Visibility.Collapsed", corpo);
        Assert.Contains("MemResultEmpty.Visibility = Visibility.Visible", corpo);
    }
}
