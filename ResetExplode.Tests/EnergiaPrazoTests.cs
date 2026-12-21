using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P0 Energia: decisões puras do prazo total da leitura. A conta usa
/// os tetos REAIS de cada peça (veto 1001 D2 na PR #1274): consultas
/// WMI em paralelo = 10 s (teto de uma, WmiQuery); resgate do plano
/// por powercfg com orçamento = até 23 s (1ª chamada rápida ≤5 s +
/// 2ª no teto real dela: prazo de 3 s + 15 s de kill/drenos do
/// ExternalProcess; ou a 1ª sozinha no teto, 18 s). Pior caso da
/// leitura corrigida = 33 s. O prazo fica acima disso e bem abaixo
/// da soma sequencial antiga (nominal ~70 s).
/// </summary>
public sealed class EnergiaPrazoTests
{
    [Fact]
    public void Prazo_AcimaDoPiorCasoRealDaLeitura()
    {
        Assert.True(EnergyNetPresentation.ReadTimeout >= TimeSpan.FromSeconds(33),
            "prazo deve cobrir 10 s de WMI + 23 s do resgate por powercfg, com os tetos reais do ExternalProcess");
    }

    [Fact]
    public void Prazo_BemAbaixoDaSomaSequencialAntiga()
    {
        Assert.True(EnergyNetPresentation.ReadTimeout <= TimeSpan.FromSeconds(40),
            "prazo perto da soma antiga (~70 s) não corrige a página travada");
    }

    [Fact]
    public void TextoDePrazo_DizOPrazoEASaida()
    {
        string texto = EnergyNetPresentation.EnergyTimeoutStatus();
        Assert.Contains("35 s", texto);
        Assert.Contains("ATUALIZAR", texto);
        Assert.Contains("interrompida nesta tela", texto);
    }
}
