using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Segurança da plataforma (TPM, Secure Boot e modo de firmware):
/// cada fato só sai no valor documentado, ausência nunca vira
/// "Não" nem estado inventado, e nenhum veredito único de aptidão
/// ao Windows 11 é montado. Sem WMI nem registro.
/// </summary>
public sealed class PlatformSecurityInfoTests
{
    [Theory]
    [InlineData("2.0", "TPM 2.0")]
    [InlineData("1.2", "TPM 1.2")]
    [InlineData("2.0, 0, 1.38", "TPM 2.0")]
    [InlineData(" 1.2 ", "TPM 1.2")]
    public void TpmVersionText_VersoesReais(string spec, string esperado)
    {
        Assert.Equal(esperado, PlatformSecurityInfo.TpmVersionText(spec));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("3.0")]
    [InlineData("TPM 2.0")]
    [InlineData("2")]
    public void TpmVersionText_ForaDoMapaViraAusencia(string? spec)
    {
        Assert.Null(PlatformSecurityInfo.TpmVersionText(spec));
    }

    [Fact]
    public void FlagText_SoBooleanoViraSimOuNao()
    {
        Assert.Equal("Sim", PlatformSecurityInfo.FlagText(true));
        Assert.Equal("Não", PlatformSecurityInfo.FlagText(false));
        Assert.Null(PlatformSecurityInfo.FlagText(null));
        Assert.Null(PlatformSecurityInfo.FlagText("Sim"));
        Assert.Null(PlatformSecurityInfo.FlagText(1));
    }

    [Fact]
    public void SecureBootText_LigadoEDesligadoSaoFato()
    {
        Assert.Equal("Ligado", PlatformSecurityInfo.SecureBootText(1));
        Assert.Equal("Desligado", PlatformSecurityInfo.SecureBootText(0));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(99)]
    public void SecureBootText_ForaDeZeroUmViraAusencia(int state)
    {
        Assert.Null(PlatformSecurityInfo.SecureBootText(state));
    }

    [Fact]
    public void SecureBootText_AusenteViraAusencia()
    {
        Assert.Null(PlatformSecurityInfo.SecureBootText(null));
    }

    [Fact]
    public void FirmwareModeText_UefiELegacy()
    {
        Assert.Equal("UEFI", PlatformSecurityInfo.FirmwareModeText(2));
        Assert.Equal("BIOS antiga (Legacy/CSM)",
            PlatformSecurityInfo.FirmwareModeText(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void FirmwareModeText_DesconhecidoViraAusencia(int type)
    {
        Assert.Null(PlatformSecurityInfo.FirmwareModeText(type));
    }

    [Fact]
    public void FirmwareModeText_AusenteViraAusencia()
    {
        Assert.Null(PlatformSecurityInfo.FirmwareModeText(null));
    }

    [Fact]
    public void ShouldShowAbsence_SoQuandoNadaColetado()
    {
        Assert.True(PlatformSecurityInfo.ShouldShowAbsence(0));
        Assert.True(PlatformSecurityInfo.ShouldShowAbsence(-1));
        Assert.False(PlatformSecurityInfo.ShouldShowAbsence(1));
    }

    [Fact]
    public void Fonte_SemVereditoDeAptidaoNemSerialDoTpm()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string src = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        // A seção não coleta identificador do TPM nem monta
        // veredito de aptidão: só fatos com a ressalva deles.
        Assert.DoesNotContain("EndorsementKey", src);
        Assert.DoesNotContain("apto ao Windows 11", src);
    }
}
