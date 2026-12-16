using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Download que vira execução (instalador de driver, DLL do SDK) só aceita
/// host oficial do fabricante em HTTPS; qualquer outra origem é recusada
/// antes de baixar. Assinante é conferido por palavra, não por substring.
/// </summary>
public sealed class DownloadSecurityTests
{
    [Theory]
    [InlineData("NVIDIA", "https://us.download.nvidia.com/Windows/551.23/551.23-desktop-win10-win11-64bit-international-dch-whql.exe")]
    [InlineData("NVIDIA", "https://download.nvidia.com/Windows/driver.exe")]
    [InlineData("NVIDIA", "https://international.download.nvidia.com/Windows/driver.EXE")]
    [InlineData("AMD", "https://drivers.amd.com/drivers/amd-software-adrenalin-edition-24.10.1-win11.exe")]
    public void Driver_HostOficialHttpsExe_Aceito(string vendor, string url) =>
        Assert.True(DriverManager.IsAllowedDownloadUrl(vendor, url));

    [Theory]
    [InlineData("NVIDIA", "http://us.download.nvidia.com/Windows/driver.exe")]
    [InlineData("NVIDIA", "https://us.download.nvidia.com.exemplo.com/driver.exe")]
    [InlineData("NVIDIA", "https://download-nvidia.com/driver.exe")]
    [InlineData("NVIDIA", "https://www.nvidia.com/driver.exe")]
    [InlineData("NVIDIA", "https://usuario@us.download.nvidia.com/driver.exe")]
    [InlineData("NVIDIA", "https://us.download.nvidia.com:8443/driver.exe")]
    [InlineData("NVIDIA", "https://us.download.nvidia.com/driver.zip")]
    [InlineData("AMD", "https://www.amd.com/drivers/driver.exe")]
    [InlineData("AMD", "https://drivers.amd.com.exemplo.com/driver.exe")]
    [InlineData("AMD", "https://us.download.nvidia.com/driver.exe")]
    [InlineData("Intel", "https://download.nvidia.com/driver.exe")]
    [InlineData(null, "https://download.nvidia.com/driver.exe")]
    [InlineData("NVIDIA", null)]
    [InlineData("NVIDIA", "não é url")]
    [InlineData("NVIDIA", "/Windows/driver.exe")]
    public void Driver_OrigemForaDaLista_Recusado(string? vendor, string? url) =>
        Assert.False(DriverManager.IsAllowedDownloadUrl(vendor, url));

    [Theory]
    [InlineData("https://github.com/CorsairOfficial/cue-sdk/releases/download/v4.0/sdk.zip", true)]
    [InlineData("https://github.com/CorsairOfficial/cue-sdk/zipball/v4.0", true)]
    [InlineData("http://github.com/CorsairOfficial/cue-sdk/releases/download/v4.0/sdk.zip", false)]
    [InlineData("https://github.com.exemplo.com/sdk.zip", false)]
    [InlineData("https://objects.githubusercontent.com/sdk.zip", false)]
    [InlineData("https://usuario@github.com/sdk.zip", false)]
    [InlineData("https://github.com/OutroDono/cue-sdk/releases/download/v4.0/sdk.zip", false)]
    [InlineData("https://github.com/CorsairOfficial/outro-repo/releases/download/v4.0/sdk.zip", false)]
    [InlineData("https://api.github.com/repos/CorsairOfficial/cue-sdk/zipball/v4.0", true)]
    [InlineData("https://api.github.com/repos/OutroDono/cue-sdk/zipball/v4.0", false)]
    [InlineData(null, false)]
    public void Corsair_SoHostInicialDoGitHub(string? url, bool expected) =>
        Assert.Equal(expected, CorsairSdkInstaller.IsAllowedDownloadUrl(url));

    [Fact]
    public void Assinante_PalavraInteiraNaoSubstring()
    {
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=NVIDIA Corporation, O=NVIDIA Corporation", "NVIDIA"));
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=NVIDIAFake Corporation", "NVIDIA"));
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=Advanced Micro Devices, Inc., O=Advanced Micro Devices", "Advanced Micro Devices"));
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=Advanced Micro DevicesFake", "Advanced Micro Devices"));
        // Nome do fabricante fora de CN/O não prova o assinante.
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=Empresa Qualquer, OU=NVIDIA, L=NVIDIA", "NVIDIA"));
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=\"Corsair Memory, Inc.\", O=Corsair", "Corsair"));
    }

    [Fact]
    public void Assinante_NomeLegalInteiroNaoPalavraSolta()
    {
        // Fabricante como palavra no meio de outro nome não prova nada.
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=NVIDIA Fans LLC", "NVIDIA"));
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=Not NVIDIA Ltd", "NVIDIA"));
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=Corsair Fans, Inc.", "Corsair"));
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=Wagnardsoft", "Wagnard"));
        // Nome legal inteiro e sufixo societário conhecido passam.
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=NVIDIA", "NVIDIA"));
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=NVIDIA Corp.", "NVIDIA"));
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=\"Advanced Micro Devices, Inc.\"", "Advanced Micro Devices"));
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=Corsair Memory, Inc., O=Outra", "Corsair"));
        Assert.True(AuthenticodeSigner.SignerMatches(
            "CN=Ghislain Harvey", "Ghislain Harvey"));
        Assert.False(AuthenticodeSigner.SignerMatches(
            "CN=Ghislain Harvey Junior", "Ghislain Harvey"));
    }

    [Theory]
    [InlineData("https://objects.githubusercontent.com/github-production-release-asset/sdk.zip", true)]
    [InlineData("https://release-assets.githubusercontent.com/sdk.zip", true)]
    [InlineData("https://codeload.github.com/CorsairOfficial/cue-sdk/zip/v4.0", true)]
    [InlineData("https://exemplo.com/sdk.zip", false)]
    [InlineData("http://objects.githubusercontent.com/sdk.zip", false)]
    public void Corsair_UrlFinalAposRedirect(string url, bool expected) =>
        Assert.Equal(expected, CorsairSdkInstaller.IsAllowedFinalUrl(url));
}
