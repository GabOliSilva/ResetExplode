using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Verificação Authenticode única: confiança do Windows e fabricante em
/// CN/O decidem antes de qualquer instalador abrir ou DLL carregar.
/// </summary>
public sealed class AuthenticodeSignerTests
{
    [Fact]
    public void Verify_AssinaturaValidaDoFabricante_Aceita()
    {
        var result = AuthenticodeSigner.Verify(
            "arquivo.exe", "NVIDIA",
            _ => 0,
            _ => "CN=NVIDIA Corporation, O=NVIDIA Corporation");

        Assert.True(result.IsValid);
        Assert.Null(result.Error);
        Assert.Contains("NVIDIA", result.Signer);
    }

    [Fact]
    public void Verify_ConfiancaInvalida_RecusaSemLerAssinante()
    {
        bool signerRead = false;
        var result = AuthenticodeSigner.Verify(
            "arquivo.exe", "NVIDIA",
            _ => unchecked((int)0x800B0100),
            _ => { signerRead = true; return "CN=NVIDIA Corporation"; });

        Assert.False(result.IsValid);
        Assert.False(signerRead);
        Assert.Contains("0x800B0100", result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("CN=Empresa Qualquer, OU=NVIDIA")]
    [InlineData("CN=NVIDIAFake Corporation")]
    public void Verify_AssinanteAusenteOuOutro_Recusa(string? signer)
    {
        var result = AuthenticodeSigner.Verify(
            "arquivo.exe", "NVIDIA", _ => 0, _ => signer);

        Assert.False(result.IsValid);
        Assert.Contains("outro fabricante", result.Error);
    }

    [Fact]
    public void Fonte_UmaUnicaLeituraDeCertificadoEDllSemNomeNu()
    {
        string root = GuardasContencaoTests.RaizPublica();
        string[] sources = Directory.GetFiles(root, "*.cs", SearchOption.TopDirectoryOnly);
        int certificateReads = sources.Sum(file =>
            CountOccurrences(File.ReadAllText(file), "CreateFromSignedFile"));
        Assert.Equal(1, certificateReads);

        string sdk = File.ReadAllText(Path.Combine(root, "CorsairSdk.cs"));
        Assert.DoesNotContain("NativeLibrary.TryLoad(DllFile", sdk);
        int verify = sdk.IndexOf("VerifyDllCandidate(p, stream)", StringComparison.Ordinal);
        int load = sdk.IndexOf("NativeLibrary.TryLoad(p", StringComparison.Ordinal);
        Assert.True(verify >= 0 && load > verify,
            "a DLL precisa ser verificada antes de NativeLibrary.TryLoad");
        Assert.Contains("AuthenticodeSigner.Verify(path, \"Corsair\"", sdk);
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}
