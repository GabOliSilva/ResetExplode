using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 1, PR4 (My Home "Explodida", fatia 2: linha-guia da
/// etiqueta — Direção A): ao passar o mouse num ponto, a etiqueta
/// ganha a linha-guia que a liga ao ponto, no traço LineStrong,
/// montada na mesma camada não interativa da etiqueta; ao sair, a
/// linha some junto com a etiqueta. A composição cena + inspetor
/// já existia (MyHomeStageDetailGrid com o painel de detalhe ao
/// lado do palco) e não muda.
/// </summary>
public sealed class Onda1Explodida2GuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    [Fact]
    public void Pagina_LinhaGuiaNaCamadaDaEtiqueta()
    {
        string pagina = File.ReadAllText(Path.Combine(Raiz, "MyHomePage.xaml"));
        int linha = pagina.IndexOf("x:Name=\"MyHomeHoverLeader\"", StringComparison.Ordinal);
        int etiqueta = pagina.IndexOf("x:Name=\"MyHomeHoverTag\"", StringComparison.Ordinal);
        Assert.True(linha >= 0 && etiqueta > linha,
            "a linha-guia mora na camada da etiqueta, antes dela");
        string trecho = pagina[linha..etiqueta];
        Assert.Contains("Stroke=\"{DynamicResource LineStrong}\"", trecho);
        Assert.Contains("Visibility=\"Collapsed\"", trecho);
    }

    [Fact]
    public void Codigo_LinhaGuiaMostraESomeComAEtiqueta()
    {
        string codigo = File.ReadAllText(Path.Combine(Raiz, "MyHomePage.xaml.cs"));
        Assert.Contains("MyHomeHoverLeader.Visibility = Visibility.Visible", codigo);
        Assert.Contains("MyHomeHoverLeader.Visibility = Visibility.Collapsed", codigo);
        Assert.Contains("MyHomeHoverLeader.X1", codigo);
        Assert.Contains("MyHomeHoverLeader.X2", codigo);
    }
}
