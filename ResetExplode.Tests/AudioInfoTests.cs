using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Identidade do dispositivo de som (Win32_SoundDevice): nome e
/// fabricante pela régua de placeholder, estado relatado pelo
/// Windows e chave de deduplicação. Sem WMI.
/// </summary>
public sealed class AudioInfoTests
{
    [Fact]
    public void DisplayName_NomeRealPassaLimpo()
    {
        Assert.Equal("Realtek High Definition Audio",
            AudioInfo.DisplayName("Realtek High Definition Audio", "Realtek Semiconductor Corp."));
        Assert.Equal("NVIDIA High Definition Audio",
            AudioInfo.DisplayName("NVIDIA High Definition Audio", "NVIDIA"));
    }

    [Fact]
    public void DisplayName_SemNomeUsaFabricante()
    {
        Assert.Equal("Realtek",
            AudioInfo.DisplayName(null, "Realtek Semiconductor Corp."));
        Assert.Equal("Realtek", AudioInfo.DisplayName("  ", "Realtek Semiconductor Corp."));
    }

    [Fact]
    public void DisplayName_PlaceholderViraAusencia()
    {
        Assert.Null(AudioInfo.DisplayName("Unknown", "Unknown"));
        Assert.Null(AudioInfo.DisplayName(null, null));
        Assert.Null(AudioInfo.DisplayName("N/A", "N/A"));
    }

    [Fact]
    public void MakerLine_RedundanteQuandoNomeJaComecaComAMarca()
    {
        Assert.Null(AudioInfo.MakerLine(
            "Realtek High Definition Audio", "Realtek Semiconductor Corp."));
    }

    [Fact]
    public void MakerLine_ApareceQuandoNomeNaoTrazAMarca()
    {
        Assert.Equal("Realtek", AudioInfo.MakerLine(
            "High Definition Audio Device", "Realtek Semiconductor Corp."));
        Assert.Null(AudioInfo.MakerLine("High Definition Audio Device", null));
    }

    [Theory]
    [InlineData("OK", "Funcionando")]
    [InlineData("Error", "Com problema (o Windows relatou erro)")]
    [InlineData("Degraded", "Funcionando com limitações")]
    [InlineData("Pred Fail", "Com problema (o Windows relatou erro)")]
    public void StatusText_EstadosConhecidos(string status, string esperado)
    {
        Assert.Equal(esperado, AudioInfo.StatusText(status));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("Starting")]
    public void StatusText_DesconhecidoOuAusente_ViraAusencia(string? status)
    {
        Assert.Null(AudioInfo.StatusText(status));
    }

    [Fact]
    public void DedupeKey_PnpDistingueChipDeSomDaSaidaHdmi()
    {
        string? realtek = AudioInfo.DedupeKey(
            @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0887", "Realtek High Definition Audio");
        string? hdmi = AudioInfo.DedupeKey(
            @"HDAUDIO\FUNC_01&VEN_10DE&DEV_0014", "NVIDIA High Definition Audio");
        Assert.NotNull(realtek);
        Assert.NotNull(hdmi);
        Assert.NotEqual(realtek, hdmi);
    }

    [Fact]
    public void DedupeKey_MesmoPnpRepeteMesmoComCaixaDiferente()
    {
        Assert.Equal(
            AudioInfo.DedupeKey(@"hdaudio\func_01&ven_10ec", "Realtek"),
            AudioInfo.DedupeKey(@"HDAUDIO\FUNC_01&VEN_10EC", "Outro nome"));
    }

    [Fact]
    public void DedupeKey_SemPnpUsaNomeESemNadaViraNula()
    {
        Assert.Equal(
            AudioInfo.DedupeKey(null, "Realtek Audio"),
            AudioInfo.DedupeKey("", "realtek audio"));
        Assert.Null(AudioInfo.DedupeKey(null, null));
        Assert.Null(AudioInfo.DedupeKey("Unknown", "Unknown"));
    }

    [Fact]
    public void SecaoAudio_ColetaPeloWmiEDegradaParaAusenciaSemErro()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Win32_SoundDevice", cs);
        Assert.Contains("AudioInfo.ShouldShowAbsence(collected)", cs);
        Assert.Contains("n.Add(AudioInfo.AbsenceText)", cs);
    }

    [Fact]
    public void Ausencia_SoQuandoNadaColetado()
    {
        Assert.True(AudioInfo.ShouldShowAbsence(0));
        Assert.True(AudioInfo.ShouldShowAbsence(-1));
        Assert.False(AudioInfo.ShouldShowAbsence(1));
        Assert.Equal("Não identificado", AudioInfo.AbsenceText);
    }
}
