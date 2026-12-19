using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Banco de especificações de GPU (GpuSpecDb): a busca nunca chuta.
/// ID único sem variante devolve a ficha; ID compartilhado só devolve
/// a variante cujo modelo aparece no nome por tokens inteiros; a
/// variante 2048SP fica fora do banco de propósito; fabricante do
/// cartão (subvendor) desconhecido vira "Desconhecido".
/// </summary>
public sealed class GpuSpecDbTests
{
    [Fact]
    public void Busca_IdUnicoSemVariante_DevolveFichaSemPrecisarDoNome()
    {
        // RTX 3080 (10DE:2206): entrada única, sem NameMatch.
        var spec = GpuSpecDb.Find("10DE", "2206", null);
        Assert.NotNull(spec);
        Assert.Equal("GA102", spec!.Chip);
        Assert.Equal(8704, spec.Shaders);
    }

    [Fact]
    public void Busca_ChaveIgnoraCaixa()
    {
        Assert.NotNull(GpuSpecDb.Find("10de", "2206", "qualquer"));
    }

    [Fact]
    public void Busca_IdDesconhecido_DevolveNulo()
    {
        Assert.Null(GpuSpecDb.Find("10DE", "FFFF", "RTX desconhecida"));
        Assert.Null(GpuSpecDb.Find("FFFF", "2206", null));
    }

    [Theory]
    // RX 570 do 67DF: 2048 shaders, Polaris 20 (a placa do PC de Gabriel).
    [InlineData("Radeon RX 570", 2048, "570")]
    [InlineData("Radeon RX 580", 2304, "580")]
    [InlineData("Radeon RX 590", 2304, "590")]
    [InlineData("Radeon RX 470", 2048, "470")]
    public void Busca_IdCompartilhado_DevolveAVarianteDoNome(
        string nome, int shaders, string modelo)
    {
        var spec = GpuSpecDb.Find("1002", "67DF", nome);
        Assert.NotNull(spec);
        Assert.Equal(shaders, spec!.Shaders);
        Assert.Equal(modelo, spec.NameMatch);
    }

    [Fact]
    public void Busca_IdCompartilhadoSemNome_DevolveNuloEmVezDeChutar()
    {
        Assert.Null(GpuSpecDb.Find("1002", "67DF", null));
        Assert.Null(GpuSpecDb.Find("1002", "67DF", ""));
        Assert.Null(GpuSpecDb.Find("1002", "67DF", "Radeon RX"));
    }

    [Fact]
    public void Busca_Rx580_2048SP_FicaForaDoBanco()
    {
        // Variante distinta com o mesmo Device ID: sem entrada própria
        // confirmada, o banco recusa em vez de mostrar a ficha da 580.
        Assert.Null(GpuSpecDb.Find("1002", "67DF", "Radeon RX 580 2048SP"));
    }

    [Fact]
    public void Busca_ModeloComposto_NaoConfunde6600Com6600XT()
    {
        var xt = GpuSpecDb.Find("1002", "73FF", "Radeon RX 6600 XT");
        Assert.NotNull(xt);
        Assert.Equal(2048, xt!.Shaders);

        var comum = GpuSpecDb.Find("1002", "73FF", "Radeon RX 6600");
        Assert.NotNull(comum);
        Assert.Equal(1792, comum!.Shaders);
    }

    [Theory]
    [InlineData("Radeon RX 570", "570", true)]
    [InlineData("Radeon RX 5700", "570", false)] // token inteiro: 570 != 5700
    [InlineData("radeon rx 570", "570", true)]   // sem caixa
    [InlineData("RX-570", "570", true)]          // hífen separa token
    [InlineData("RX 6600 XT", "6600 XT", true)] // modelo composto
    [InlineData("RX 6600", "6600 XT", false)]    // falta o segundo token
    [InlineData(null, "570", false)]
    [InlineData("", "570", false)]
    [InlineData("Radeon RX 570", "", false)]
    public void NomeCasa_ModeloPorTokensInteiros(
        string? nome, string modelo, bool esperado) =>
        Assert.Equal(esperado, GpuSpecDb.NameMatches(nome, modelo));

    [Theory]
    [InlineData("1043", "ASUS")]
    [InlineData("1002", "AMD")]
    [InlineData("10de", "NVIDIA")] // entrada em minúsculas normaliza
    [InlineData("FFFF", "Desconhecido")]
    [InlineData("", "Desconhecido")]
    public void FabricanteDoCartao_NomeOuDesconhecido(string id, string esperado) =>
        Assert.Equal(esperado, GpuSpecDb.SubvendorName(id));
}
