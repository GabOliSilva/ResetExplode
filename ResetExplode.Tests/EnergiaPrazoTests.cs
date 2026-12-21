using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P0 Energia: decisões puras do prazo total da leitura. O prazo tem
/// de ficar ACIMA do pior caso real da leitura corrigida (consulta
/// WMI mais lenta = teto de 10 s do WmiQuery, mais o resgate do plano
/// por powercfg = 2 × 5 s) e MUITO abaixo da soma sequencial antiga
/// (~80 s) que travava a página no relato de Gabriel.
/// </summary>
public sealed class EnergiaPrazoTests
{
    [Fact]
    public void Prazo_AcimaDoPiorCasoRealDaLeitura()
    {
        Assert.True(EnergyNetPresentation.ReadTimeout >= TimeSpan.FromSeconds(20),
            "prazo deve cobrir 10 s de WMI + 10 s de powercfg da leitura corrigida");
    }

    [Fact]
    public void Prazo_MuitoAbaixoDaSomaSequencialAntiga()
    {
        Assert.True(EnergyNetPresentation.ReadTimeout <= TimeSpan.FromSeconds(30),
            "prazo perto da soma antiga não corrige a página travada");
    }

    [Fact]
    public void TextoDePrazo_DizOPrazoEASaida()
    {
        string texto = EnergyNetPresentation.EnergyTimeoutStatus();
        Assert.Contains("25 s", texto);
        Assert.Contains("ATUALIZAR", texto);
        Assert.Contains("interrompida nesta tela", texto);
    }
}
