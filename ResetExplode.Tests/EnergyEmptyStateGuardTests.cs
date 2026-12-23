using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ESTADOS-VAZIO-PADRAO, fatia Energia: a página Energia abria só
/// com subtítulo e rodapé quando nenhum cartão existia — sem frase
/// própria de estado vazio. A guarda prende: (1) o cartão de vazio no
/// XAML, colado nos EnergyCards, com o texto inicial da fase parada;
/// (2) a apresentação pura decidindo visibilidade e texto por fase;
/// (3) a fiação da janela sincronizando o vazio no começo da leitura
/// e em cada desfecho (sucesso, prazo esgotado e falha).
/// </summary>
public sealed class EnergyEmptyStateGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Ler(string nome) =>
        File.ReadAllText(Path.Combine(Raiz, nome));

    [Fact]
    public void Xaml_TemCartaoDeVazioDaEnergia()
    {
        string xaml = Ler("MainWindow.xaml");
        Assert.Contains("x:Name=\"EnergyEmpty\"", xaml);
        Assert.Contains("x:Name=\"EnergyEmptyText\"", xaml);
        int cards = xaml.IndexOf("x:Name=\"EnergyCards\"", StringComparison.Ordinal);
        int vazio = xaml.IndexOf("x:Name=\"EnergyEmpty\"", StringComparison.Ordinal);
        int rodape = xaml.IndexOf("x:Name=\"EnergyFootnote\"", StringComparison.Ordinal);
        Assert.True(cards >= 0 && vazio > cards && rodape > vazio,
            "o vazio da Energia fica entre os cartões e o rodapé");
        Assert.Contains(
            "Nenhum cartão de energia para mostrar nesta abertura. Toque em ATUALIZAR para ler de novo.",
            xaml);
    }

    [Fact]
    public void Apresentacao_DecideVisibilidadeETextoDoVazio()
    {
        string fonte = Ler("EnergyNetPresentation.cs");
        Assert.Contains("ShowEnergyEmpty(int cardCount) => cardCount <= 0", fonte);
        Assert.Contains("EnergyEmptyText(bool reading)", fonte);
        Assert.Contains("Os cartões aparecem aqui quando a leitura terminar.", fonte);
        Assert.Contains("Toque em ATUALIZAR para ler de novo.", fonte);
    }

    [Fact]
    public void Janela_SincronizaOVazioEmTodosOsDesfechos()
    {
        string fonte = Ler("MainWindow.Net.cs");
        Assert.Contains("private void SyncEnergyEmpty(bool reading)", fonte);
        Assert.Contains("EnergyNetPresentation.ShowEnergyEmpty(count)", fonte);
        Assert.Contains("SyncEnergyEmpty(reading: true);", fonte);
        int sucessos = fonte.Split("SyncEnergyEmpty(reading: false);").Length - 1;
        Assert.True(sucessos >= 3,
            $"sucesso, prazo e falha sincronizam o vazio (achados: {sucessos})");
    }
}
