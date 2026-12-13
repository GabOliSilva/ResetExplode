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
        Assert.True(total <= 82, $"catch silencioso cresceu para {total} (teto 82)");
    }
}
