using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Parsing puro do notebook (P-42): taxa do painel pelo racional do
/// EDID, DeviceID do caminho de associação WMI e texto de
/// propriedade. Antes esses métodos eram privados do
/// NotebookCollector, fora do alcance dos testes — a classe do
/// defeito da taxa de atualização (Q346). Sem WMI.
/// </summary>
public sealed class NotebookParsingTests
{
    [Fact]
    public void RefreshHz_RacionalTipico_ArredondaParaInteiro()
    {
        Assert.Equal(60, NotebookParsing.RefreshHz(60000, 1000));
        Assert.Equal(144, NotebookParsing.RefreshHz(144000, 1000));
        Assert.Equal(60, NotebookParsing.RefreshHz(59940, 1000));
    }

    [Fact]
    public void RefreshHz_MeioExato_UsaArredondamentoBancario()
    {
        // Math.Round padrão (ToEven): 59,5 → 60 e 60,5 → 60.
        Assert.Equal(60, NotebookParsing.RefreshHz(119, 2));
        Assert.Equal(60, NotebookParsing.RefreshHz(121, 2));
    }

    [Fact]
    public void RefreshHz_Ausente_ViraZero()
    {
        Assert.Equal(0, NotebookParsing.RefreshHz(null, null));
        Assert.Equal(0, NotebookParsing.RefreshHz(null, 1000));
        Assert.Equal(0, NotebookParsing.RefreshHz(60000, null));
    }

    [Fact]
    public void RefreshHz_DenominadorZeroOuNegativo_ViraZero()
    {
        Assert.Equal(0, NotebookParsing.RefreshHz(60000, 0));
        Assert.Equal(0, NotebookParsing.RefreshHz(60000, -1000));
        Assert.Equal(0, NotebookParsing.RefreshHz(0, 1000));
        Assert.Equal(0, NotebookParsing.RefreshHz(-60000, 1000));
    }

    [Fact]
    public void RefreshHz_FaixaPlausivel_UmAMil()
    {
        Assert.Equal(1, NotebookParsing.RefreshHz(1, 1));
        Assert.Equal(1000, NotebookParsing.RefreshHz(1000, 1));
        Assert.Equal(0, NotebookParsing.RefreshHz(1001, 1));
        Assert.Equal(0, NotebookParsing.RefreshHz(1, 3));
    }

    [Fact]
    public void RefreshHz_Overflow_NaoEstouraNemInventa()
    {
        Assert.Equal(0, NotebookParsing.RefreshHz(int.MaxValue, 1));
        Assert.Equal(0, NotebookParsing.RefreshHz(int.MaxValue, int.MinValue));
    }

    [Fact]
    public void DeviceIdFromPath_CaminhoTipico_ExtraiEDesescapa()
    {
        string path = @"\\PC\root\cimv2:Win32_USBController.DeviceID=""USB\\ROOT_HUB30\\4&123&0""";
        Assert.Equal(@"USB\ROOT_HUB30\4&123&0",
            NotebookParsing.DeviceIdFromPath(path));
    }

    [Fact]
    public void DeviceIdFromPath_AspasEscapadas_PreservaAspas()
    {
        string path = "DeviceID=" + '"' + @"USB\A\" + '"' + "B" + '"';
        Assert.Equal(@"USB\A""B", NotebookParsing.DeviceIdFromPath(path));
    }

    [Fact]
    public void DeviceIdFromPath_SemMatch_ViraAusencia()
    {
        Assert.Null(NotebookParsing.DeviceIdFromPath(null));
        Assert.Null(NotebookParsing.DeviceIdFromPath(""));
        Assert.Null(NotebookParsing.DeviceIdFromPath("caminho sem identificador"));
        Assert.Null(NotebookParsing.DeviceIdFromPath(@"DeviceID=USB\SEM_ASPAS"));
    }

    [Fact]
    public void DeviceIdFromPath_NomeDaPropriedadeEhSensivelACaixa()
    {
        // O regex casa "DeviceID" exatamente como o WMI escreve;
        // caixa diferente não é o caminho de associação esperado.
        Assert.Null(NotebookParsing.DeviceIdFromPath(@"deviceid=""USB\\X"""));
    }

    [Fact]
    public void PropertyText_ValorPresente_ViraTextoSemFormatar()
    {
        Assert.Equal("abc", NotebookParsing.PropertyText("abc"));
        Assert.Equal("42", NotebookParsing.PropertyText(42));
    }

    [Fact]
    public void PropertyText_Ausente_ContinuaAusencia()
    {
        Assert.Null(NotebookParsing.PropertyText(null));
    }
}
