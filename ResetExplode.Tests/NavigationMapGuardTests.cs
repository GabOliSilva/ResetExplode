using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MAPA-ABERTURA-COMPLETO (reanalise fina de 2026-12-23, residuo
/// R-14): a correcao estrutural da navegacao e o mapa puro
/// NavigationRules.OnOpen, mas ele seguia sem braco para PageOverlay
/// e PageBench — os controles do overlay so sincronizavam na
/// construcao (importar preferencias com a pagina fechada mostrava o
/// valor velho) e os historicos do Bench nao recarregavam ao abrir
/// (o produtor cruzado do BtnOcCheck_Click grava BenchRecords fora da
/// pagina). PageReport nao carrega nada por desenho, mas agora tem
/// braco explicito: TODA pagina de Pages tem braco proprio no mapa,
/// e pagina nova sem braco reprova aqui.
/// </summary>
public sealed class NavigationMapGuardTests
{
    private static string Fonte(string arquivo) => File.ReadAllText(
        Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo));

    [Fact]
    public void TodaPaginaTemBracoExplicitoNoMapa()
    {
        string fonte = Fonte("NavigationRules.cs");
        foreach (string pagina in NavigationRules.Pages)
            Assert.Contains($"\"{pagina}\" =>", fonte);
    }

    [Fact]
    public void OverlayEbench_CarregamAoAbrir()
    {
        Assert.Equal(new[] { PageOpenAction.OverlaySync },
            NavigationRules.OnOpen("PageOverlay"));
        Assert.Equal(new[] { PageOpenAction.BenchHistory },
            NavigationRules.OnOpen("PageBench"));
        Assert.Empty(NavigationRules.OnOpen("PageReport"));
    }

    [Fact]
    public void JanelaExecutaAsAcoesNovas()
    {
        string janela = Fonte("MainWindow.xaml.cs");
        Assert.Contains(
            "case PageOpenAction.OverlaySync: SyncOverlayControls(); break;",
            janela);
        Assert.Contains(
            "case PageOpenAction.BenchHistory: UpdateGameBenchHistory(); break;",
            janela);
        // A sincronia mora num metodo so, chamado na construcao e na
        // abertura — nada de copia do laco de radios em dois lugares.
        Assert.Equal(2, Regex.Matches(janela,
            "SyncOverlayControls\\(\\);").Count);
        Assert.Contains("private void SyncOverlayControls()", janela);
    }
}
