using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Identidade do nobreak (Win32_UninterruptiblePowerSupply):
/// nome pela régua de placeholder, estado relatado, carga e
/// autonomia só dentro da faixa plausível e a seção que só
/// existe com nobreak de verdade. Sem WMI.
/// </summary>
public sealed class UpsInfoTests
{
    [Fact]
    public void Secao_SoExisteComNobreakColetado()
    {
        Assert.False(UpsInfo.ShouldShowSection(0));
        Assert.False(UpsInfo.ShouldShowSection(-1));
        Assert.True(UpsInfo.ShouldShowSection(1));
        Assert.Equal("Nobreak (UPS)", UpsInfo.SectionTitle);
    }

    [Fact]
    public void DisplayName_NomeRealPassaLimpo()
    {
        Assert.Equal("APC Back-UPS 600",
            UpsInfo.DisplayName("APC Back-UPS 600", "Nobreak"));
        Assert.Equal("Nobreak genérico",
            UpsInfo.DisplayName(null, "Nobreak genérico"));
    }

    [Fact]
    public void DisplayName_PlaceholderViraAusencia()
    {
        Assert.Null(UpsInfo.DisplayName("Unknown", "Unknown"));
        Assert.Null(UpsInfo.DisplayName(null, null));
        Assert.Null(UpsInfo.DisplayName("N/A", ""));
    }

    [Theory]
    [InlineData("OK", "Funcionando")]
    [InlineData("Error", "Com problema (o Windows relatou erro)")]
    [InlineData("Degraded", "Funcionando com limitações")]
    public void StatusText_EstadosConhecidos(string status, string esperado)
    {
        Assert.Equal(esperado, UpsInfo.StatusText(status));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("Starting")]
    public void StatusText_DesconhecidoOuAusente_ViraAusencia(string? status)
    {
        Assert.Null(UpsInfo.StatusText(status));
    }

    [Theory]
    [InlineData(3, "Funcionando")]
    [InlineData(7, "Desligado")]
    [InlineData(11, "Não instalado")]
    public void AvailabilityText_ValoresDocumentados(int availability, string esperado)
    {
        Assert.Equal(esperado, UpsInfo.AvailabilityText(availability));
    }

    [Fact]
    public void AvailabilityText_OffLine8_DitoSemChuteDeCausa()
    {
        Assert.Equal("Fora de linha (o Windows relatou Off Line)",
            UpsInfo.AvailabilityText(8));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    [InlineData(99)]
    public void AvailabilityText_SemLeituraSegura_ViraAusencia(int? availability)
    {
        Assert.Null(UpsInfo.AvailabilityText(availability));
    }

    [Theory]
    [InlineData(0, "0 %")]
    [InlineData(85, "85 %")]
    [InlineData(100, "100 %")]
    public void ChargeText_DentroDaFaixa(int percent, string esperado)
    {
        Assert.Equal(esperado, UpsInfo.ChargeText(percent));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(255)]
    public void ChargeText_ForaDaFaixaOuSentinela_ViraAusencia(int? percent)
    {
        Assert.Null(UpsInfo.ChargeText(percent));
    }

    [Theory]
    [InlineData(45, "45 min")]
    [InlineData(120, "2 h")]
    [InlineData(125, "2 h 05 min")]
    public void RuntimeText_DuracaoLegivel(int minutes, string esperado)
    {
        Assert.Equal(esperado, UpsInfo.RuntimeText(minutes));
    }

    [Fact]
    public void RuntimeText_SentinelaDeDesconhecido_ViraAusencia()
    {
        Assert.Null(UpsInfo.RuntimeText(null));
        Assert.Null(UpsInfo.RuntimeText(-1));
        Assert.Null(UpsInfo.RuntimeText(int.MaxValue));
        Assert.Null(UpsInfo.RuntimeText(10081));
    }

    [Fact]
    public void OnBackupText_ZeroEhRedeEletricaENaoViraLinha()
    {
        Assert.Null(UpsInfo.OnBackupText(0));
        Assert.Null(UpsInfo.OnBackupText(null));
        Assert.Null(UpsInfo.OnBackupText(int.MaxValue));
        Assert.Equal("menos de 1 min", UpsInfo.OnBackupText(30));
        Assert.Equal("3 min", UpsInfo.OnBackupText(180));
        Assert.Equal("1 h 05 min", UpsInfo.OnBackupText(3900));
    }

    [Fact]
    public void DedupeKey_PnpDistingueESemNadaViraNula()
    {
        Assert.NotEqual(
            UpsInfo.DedupeKey(@"USB\VID_051D&PID_0002", "APC Back-UPS"),
            UpsInfo.DedupeKey(@"USB\VID_0764&PID_0501", "CyberPower"));
        Assert.Equal(
            UpsInfo.DedupeKey(null, "APC Back-UPS"),
            UpsInfo.DedupeKey("", "apc back-ups"));
        Assert.Null(UpsInfo.DedupeKey(null, null));
        Assert.Null(UpsInfo.DedupeKey("Unknown", "Unknown"));
    }

    [Fact]
    public void SecaoUps_ColetaPeloWmiESoEntraComNobreak()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Win32_UninterruptiblePowerSupply", cs);
        Assert.Contains("UpsInfo.ShouldShowSection(collected)", cs);
        Assert.Contains("UpsInfo.SectionTitle", cs);
        Assert.Contains("RawInt(mo, \"EstimatedChargeRemaining\")", cs);
        Assert.Contains("RawInt(mo, \"EstimatedRunTime\")", cs);
        Assert.Contains("RawInt(mo, \"TimeOnBackup\")", cs);
        Assert.Contains("RawInt(mo, \"Availability\")", cs);
    }
}
