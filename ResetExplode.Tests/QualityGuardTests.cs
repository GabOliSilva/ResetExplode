using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas de qualidade: async void só em manipulador de evento (exceção
/// fora dele derrubava o programa) e teto de catch silencioso, que só pode
/// diminuir — falha nova precisa de log ou tratamento.
/// </summary>
public sealed class QualityGuardTests
{
    private static IEnumerable<string> Fontes() =>
        Directory.GetFiles(GuardasContencaoTests.RaizPublica(), "*.cs");

    [Fact]
    public void AsyncVoid_SoEmManipuladorDeEvento()
    {
        foreach (string file in Fontes())
            foreach (string line in File.ReadLines(file))
                if (line.Contains("async void"))
                    Assert.Contains("object sender", line);
    }

    [Fact]
    public void CatchSilencioso_NaoCresce()
    {
        // Conta toda grafia de silêncio: catch nu, tipado vazio e só com
        // comentário. O restante é sonda/dispose/cancelamento legítimo e
        // documentado no código; falha nova precisa de log ou tratamento.
        int total = Fontes().Sum(f =>
            Regex.Matches(File.ReadAllText(f),
                @"catch\s*(\([^)]*\))?(\s*when\s*\([^)]*\))?\s*\{\s*(//[^\n]*|/\*.*?\*/)?\s*\}",
                RegexOptions.Singleline).Count);
        Assert.True(total <= 21, $"catch silencioso cresceu para {total} (teto 21)");
    }

    [Fact]
    public void FalhaRealMascarada_DeixaRegistro()
    {
        // Falhas que antes sumiam sem pista (cache corrompido, JSON da
        // release, fluxo de rede morto, sessão de iluminação, winget órfão
        // após cancelamento) precisam continuar deixando registro.
        (string Arquivo, string Trecho)[] esperados =
        {
            ("HowManyFpsClient.cs", "Cache de FPS ilegível"),
            ("CorsairSdkInstaller.cs", "release do SDK Corsair ilegível"),
            ("NetworkTest.cs", "Um fluxo do teste de velocidade falhou"),
            ("LightBackends.cs", "Falha ao assumir dispositivo no OpenRGB"),
            ("LightBackends.cs", "Falha ao enviar cores ao OpenRGB"),
            ("LightBackends.cs", "Falha ao abrir sessão Razer Chroma"),
            ("AppInstaller.cs", "encerrar o winget após o cancelamento"),
            ("DiskBench.cs", "Nenhuma unidade pôde ser lida"),
            ("DiskBench.cs", "apagar o arquivo de teste do benchmark de disco"),
            ("MemoryBench.cs", "apagar a pasta de teste do benchmark de memória"),
            ("MakerDrivers.cs", "apagar os drivers temporários após o pnputil"),
            ("CorsairSdkInstaller.cs", "apagar a pasta temporária do SDK Corsair"),
            ("LightBackends.cs", "Falha ao encerrar a sessão Razer Chroma"),
            ("CorsairSdk.cs", "Falha ao desconectar do iCUE"),
            ("GpuRtBench.cs", "drenar a fila da GPU no benchmark RT"),
            ("MainWindow.Integ.cs", "parar a iluminação no fechamento"),
        };
        foreach (var (arquivo, trecho) in esperados)
            Assert.Contains(trecho, File.ReadAllText(
                Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo)));
    }

    [Fact]
    public void BenchmarkEOtimizar_ContemFalhaERestauraEstado()
    {
        // Handler async void de benchmark/otimização sem contenção deixava
        // timer rodando, sensores pausados, overlay desligado e botão
        // preso: cada um precisa de catch com log/anúncio e restauração
        // em finally (ou catch que não relança, no bench de CPU).
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        string rt = File.ReadAllText(Path.Combine(raiz, "MainWindow.Rt.cs"));
        foreach (string trecho in new[]
        {
            "Benchmark de GPU falhou fora do tratamento interno",
            "Simulação de jogo falhou.",
            "Benchmark de CPU falhou.",
            "Otimização falhou.",
        })
            Assert.Contains(trecho, janela);
        Assert.Contains("Benchmark de ray tracing falhou fora do tratamento interno", rt);
        Assert.True(Regex.Matches(janela, @"finally\s*\{").Count >= 3,
            "restauração em finally sumiu de benchmark/otimização");
        Assert.Contains("finally", rt);
    }
}
