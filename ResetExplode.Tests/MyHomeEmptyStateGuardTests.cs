using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ESTADOS-VAZIO-PADRAO, fatia My Home: quando nenhuma peça tem
/// leitura (tudo carregando, sem leitura ou com erro), a página My
/// Home mostrava só o desenho com pontos ocos e a frase "Toque em um
/// ponto…" — sem nenhuma frase própria de estado vazio, e o formato
/// genérico já declara o formato em texto, então o vazio que faltava
/// é o de LEITURA, não o de formato. A guarda prende: (1) o cartão de
/// vazio no XAML da página, depois das linhas de legenda do cartão-
/// herói, com o texto inicial da fase de leitura; (2) a apresentação
/// pura decidindo visibilidade e texto pela presença das leituras;
/// (3) a página sincronizando o vazio a cada Apply.
/// </summary>
public sealed class MyHomeEmptyStateGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Ler(string nome) =>
        File.ReadAllText(Path.Combine(Raiz, nome));

    [Fact]
    public void Xaml_TemCartaoDeVazioDaMyHome()
    {
        string xaml = Ler("MyHomePage.xaml");
        Assert.Contains("x:Name=\"MyHomeEmpty\"", xaml);
        Assert.Contains("x:Name=\"MyHomeEmptyText\"", xaml);
        int legenda = xaml.IndexOf("x:Name=\"MyHomeLegendLines\"", StringComparison.Ordinal);
        int vazio = xaml.IndexOf("x:Name=\"MyHomeEmpty\"", StringComparison.Ordinal);
        Assert.True(legenda >= 0 && vazio > legenda,
            "o vazio da My Home fica depois das linhas de legenda do cartão-herói");
        Assert.Contains(
            "Lendo as peças deste computador. As leituras aparecem aqui assim que chegarem.",
            xaml);
    }

    [Fact]
    public void Apresentacao_DecideVisibilidadeETextoDoVazio()
    {
        string fonte = Ler("MyHomePagePresentation.cs");
        Assert.Contains("ShowMyHomeEmpty(MyHomeViewState state)", fonte);
        Assert.Contains("MyHomePointPresence.Leitura", fonte);
        Assert.Contains("MyHomeEmptyText(MyHomeViewState state)", fonte);
        Assert.Contains("MyHomePointPresence.Carregando", fonte);
        Assert.Contains("Nenhuma leitura das peças nesta abertura.", fonte);
    }

    [Fact]
    public void Pagina_SincronizaOVazioNoApply()
    {
        string fonte = Ler("MyHomePage.xaml.cs");
        Assert.Contains("MyHomePagePresentation.ShowMyHomeEmpty(state)", fonte);
        Assert.Contains("MyHomePagePresentation.MyHomeEmptyText(state)", fonte);
        Assert.Contains("MyHomeEmpty.Visibility", fonte);
    }
}
