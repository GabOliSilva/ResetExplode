using Xunit;

namespace ResetExplode.Tests;

/// <summary>Guia de overclock na BIOS por fabricante e processador.</summary>
public sealed class OcGuideTests
{
    [Fact]
    public void GigabyteRyzen_CaminhosEPassos()
    {
        var guide = OcGuideBuilder.Build("Gigabyte Technology Co., Ltd.", "B650 AORUS ELITE",
                                  "AMD Ryzen 7 7700X", "Ryzen 7 7700X");
        Assert.Equal("GUIA: OVERCLOCK NA BIOS · GIGABYTE B650 AORUS ELITE · RYZEN 7 7700X",
                     guide.Title);
        Assert.Equal(6, guide.Steps.Count);
        Assert.Equal("Save & Exit → Save Profiles", guide.Steps[0].Where);
        Assert.Equal("Tweaker → Extreme Memory Profile (X.M.P.) → EXPO1", guide.Steps[1].Where);
        Assert.StartsWith("Tweaker → Advanced CPU Settings", guide.Steps[2].Where);
        Assert.EndsWith("→ Curve Optimizer", guide.Steps[3].Where);
        Assert.Contains("No Ryzen 7 7700X costuma ficar", guide.Steps[3].Text);
        // Passo do PBO avisa do VRM fraco de placa de entrada (a placa do
        // próprio Gabriel, A320M-K/BR, é esse caso).
        Assert.Contains("VRM", guide.Steps[2].Text, StringComparison.Ordinal);
        Assert.Contains("Eco Mode", guide.Steps[2].Text, StringComparison.Ordinal);
        Assert.Equal("5", guide.Steps[5].Number);
    }

    [Fact]
    public void AsusE_Msi_Caminhos()
    {
        var asus = OcGuideBuilder.Build("ASUSTeK COMPUTER INC.", "ROG STRIX B650E-F",
                                 "AMD Ryzen 5 7600", "Ryzen 5 7600");
        Assert.Equal("AI Tweaker → Ai Overclock Tuner → EXPO I", asus.Steps[1].Where);
        Assert.StartsWith("Advanced → AMD Overclocking", asus.Steps[2].Where);

        var msi = OcGuideBuilder.Build("Micro-Star International Co., Ltd.", "MAG B650 TOMAHAWK",
                                "AMD Ryzen 5 7600", "Ryzen 5 7600");
        Assert.Equal("OC → A-XMP/EXPO → Profile 1", msi.Steps[1].Where);
        Assert.StartsWith("OC → Advanced CPU Configuration", msi.Steps[2].Where);
    }

    [Fact]
    public void Intel_PassoUnicoDeCpu()
    {
        var guide = OcGuideBuilder.Build("ASUSTeK COMPUTER INC.", "PRIME Z790-P",
                                  "Intel Core i7-13700K", "Core i7-13700K");
        Assert.Equal(3, guide.Steps.Count);
        Assert.Equal("Processador Intel", guide.Steps[2].Title);
        Assert.Contains("undervolt", guide.Steps[2].Text);
    }

    [Fact]
    public void GenericoENulos_NaoQuebra()
    {
        var guide = OcGuideBuilder.Build("Outra Marca", "Modelo X", "AMD Ryzen 5 5600", "Ryzen 5 5600");
        Assert.Equal("procure EXPO / XMP no menu de memória", guide.Steps[1].Where);
        Assert.StartsWith("GUIA: OVERCLOCK NA BIOS · OUTRA MODELO X", guide.Title);

        var empty = OcGuideBuilder.Build(null, null, null, null);
        Assert.Equal(3, empty.Steps.Count); // sem Ryzen detectado: caminho Intel
        Assert.Contains("GUIA: OVERCLOCK NA BIOS", empty.Title);
    }
}
