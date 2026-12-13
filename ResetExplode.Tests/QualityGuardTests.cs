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
        int total = Fontes().Sum(f =>
            Regex.Matches(File.ReadAllText(f), @"catch\s*\{\s*\}").Count);
        Assert.True(total <= 26, $"catch silencioso cresceu para {total} (teto 26)");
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
        };
        foreach (var (arquivo, trecho) in esperados)
            Assert.Contains(trecho, File.ReadAllText(
                Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo)));
    }
}
