using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 1, PR1 (Visão geral na Direção A "Instrumento" — mockup
/// visao-geral-A do estudo de design 2026-12-24): a página herói
/// consome a escala tipográfica da fundação em vez de derrotá-la
/// com overrides locais. No mockup, cartão é raio 14, valor de
/// estatística é 34 na família do corpo com algarismos tabulares,
/// e a manchete do veredito é a frase-display da escala. Aqui:
/// veredito com RadiusCard (não RadiusModal), manchete no estilo
/// Hero puro (34 SemiBold, sem FontSize 30/Bold soltos) e os cinco
/// valores-herói (GPU, CPU, RAM, disco e o herói de memória) sem o
/// FontSize 28 e sem a família Mono dos metadados.
/// </summary>
public sealed class Onda1DashGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Janela() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string LinhaDo(string janela, string nome)
    {
        foreach (string linha in janela.Split('\n'))
            if (linha.Contains($"x:Name=\"{nome}\"", StringComparison.Ordinal))
                return linha;
        throw new InvalidOperationException($"elemento {nome} não encontrado");
    }

    [Fact]
    public void Veredito_RaioDeCartaoDaEscala()
    {
        string janela = Janela();
        Assert.Contains("RadiusCard", LinhaDo(janela, "DashVerdictCard"));
        Assert.Contains("RadiusCard", LinhaDo(janela, "DashVerdictCardShadow"));
        Assert.DoesNotContain("RadiusModal", LinhaDo(janela, "DashVerdictCard"));
        Assert.DoesNotContain("RadiusModal", LinhaDo(janela, "DashVerdictCardShadow"));
    }

    [Fact]
    public void Veredito_MancheteNoHeroPuro()
    {
        string linha = LinhaDo(Janela(), "DashVerdictHeadline");
        Assert.Contains("{StaticResource Hero}", linha);
        Assert.DoesNotContain("FontSize=", linha);
        Assert.DoesNotContain("FontWeight=\"Bold\"", linha);
    }

    [Theory]
    [InlineData("DashLiveGpuTemp")]
    [InlineData("DashLiveCpuLoad")]
    [InlineData("DashLiveRam")]
    [InlineData("DashLiveDisk")]
    [InlineData("DashMemHero")]
    public void ValoresHeroi_SemOverrideENaFamiliaDoCorpo(string nome)
    {
        // Só a tag de abertura do TextBlock: a linha também carrega
        // os Run filhos (a unidade tem FontSize 15 por desenho).
        string linha = LinhaDo(Janela(), nome);
        string tag = linha[..(linha.IndexOf('>') + 1)];
        Assert.Contains("{StaticResource Hero}", tag);
        Assert.DoesNotContain("FontSize=", tag);
        Assert.Contains("FontFamily=\"{StaticResource Text}\"", tag);
        Assert.DoesNotContain("Mono", tag);
    }
}
