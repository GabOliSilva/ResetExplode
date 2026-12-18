using System.Text;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Ponte com o iCUE SDK: textos de estado/erro, tipo do dispositivo, leitura
/// de texto da estrutura, normalização das posições e empacotamento de cores.
/// </summary>
public sealed class CorsairSdkTests
{
    [Theory]
    [InlineData(1, "fechada")]
    [InlineData(6, "conectado")]
    [InlineData(0, "desconhecido")]
    [InlineData(99, "desconhecido")]
    public void StateText_Tabela(int state, string expected) =>
        Assert.Equal(expected, CorsairSdk.StateText(state));

    [Theory]
    [InlineData(0, "sem erro")]
    [InlineData(1, "não conectado ao iCUE")]
    [InlineData(42, "erro 42")]
    public void ErrorText_Tabela(int error, string expected) =>
        Assert.Equal(expected, CorsairSdk.ErrorText(error));

    [Theory]
    [InlineData(1, "Teclado")]
    [InlineData(256, "Cooler")]
    [InlineData(3, "Dispositivo")] // bits combinados não decompõem
    [InlineData(0, "Dispositivo")]
    public void TypeName_Tabela(int type, string expected) =>
        Assert.Equal(expected, new CorsairDevice { Type = type }.TypeName);

    [Fact]
    public void LedCount_ToleraAusente()
    {
        Assert.Equal(0, new CorsairDevice().LedCount);
        Assert.Equal(0, new CorsairDevice { LedIds = null! }.LedCount);
        Assert.Equal(2, new CorsairDevice { LedIds = new uint[] { 1, 2 } }.LedCount);
    }

    [Fact]
    public void AnsiString_AteZeroOuCampoInteiro()
    {
        Assert.Equal("abc", CorsairSdk.AnsiString(new byte[] { (byte)'a', (byte)'b', (byte)'c', 0, (byte)'x' }));
        Assert.Equal("abc", CorsairSdk.AnsiString(Encoding.UTF8.GetBytes("abc")));
        Assert.Equal("", CorsairSdk.AnsiString(ReadOnlySpan<byte>.Empty));
        Assert.Equal("ação", CorsairSdk.AnsiString(Encoding.UTF8.GetBytes("ação\0resto")));
    }

    [Theory]
    [InlineData("K70 RGB", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("ação", false)] // fora do ASCII imprimível
    [InlineData("a\tb", false)]
    public void Printable_AsciiImprimivel(string? s, bool expected) =>
        Assert.Equal(expected, CorsairSdk.Printable(s));

    [Fact]
    public void NormalizeLedX_ParaZeroUm()
    {
        double[] xs = { 10, 20, 30 };
        CorsairSdk.NormalizeLedX(xs);
        Assert.Equal(new[] { 0.0, 0.5, 1.0 }, xs);
        double[] equal = { 5, 5, 5 };
        CorsairSdk.NormalizeLedX(equal);
        Assert.Equal(new[] { 0.0, 0.5, 1.0 }, equal); // sem amplitude: distribui por índice
        double[] single = { 7 };
        CorsairSdk.NormalizeLedX(single);
        Assert.Equal(new[] { 0.0 }, single);
        double[] bad = { double.NaN, double.PositiveInfinity, 10 };
        CorsairSdk.NormalizeLedX(bad);
        Assert.All(bad, x => Assert.True(double.IsFinite(x)));
        CorsairSdk.NormalizeLedX(Array.Empty<double>()); // não lança
    }

    [Fact]
    public void PackColors_LayoutPorLed()
    {
        var destination = new byte[24];
        int n = CorsairSdk.PackColors(new uint[] { 0x11223344, 7, 9 },
                                      new (byte, byte, byte)[] { (1, 2, 3), (4, 5, 6) },
                                      destination);
        Assert.Equal(2, n); // limitado às cores
        Assert.Equal(new byte[] { 0x44, 0x33, 0x22, 0x11, 1, 2, 3, 255 }, destination[..8]);
        Assert.Equal(new byte[] { 7, 0, 0, 0, 4, 5, 6, 255 }, destination[8..16]);
        Assert.Equal(1, CorsairSdk.PackColors(new uint[] { 1, 2 },
                                              new (byte, byte, byte)[] { (9, 9, 9), (9, 9, 9) },
                                              new byte[8])); // limitado ao destino
    }

    [Fact]
    public void Fonte_DelegateDeEstadoUnicoECallbackContido()
    {
        // O SDK guarda o ponteiro nativo do delegate: recriar a cada
        // Connect soltaria o anterior para o GC com o SDK ainda
        // chamando por ele. Uma atribuição só (no construtor), e o
        // callback contém exceção antes da fronteira nativa.
        string sdk = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "CorsairSdk.cs"));
        Assert.Equal(1, sdk.Split("_cb =").Length - 1);
        Assert.Contains("private readonly StateCb _cb;", sdk);
        Assert.Contains("public CorsairSdk() => _cb = OnState;", sdk);
        int onState = sdk.IndexOf("private void OnState", StringComparison.Ordinal);
        int connect = sdk.IndexOf("public int Connect()", StringComparison.Ordinal);
        Assert.True(onState >= 0 && connect > onState);
        Assert.Contains("catch (Exception ex)", sdk[onState..connect]);
    }
}
