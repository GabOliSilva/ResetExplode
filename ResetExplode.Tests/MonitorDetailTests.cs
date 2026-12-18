using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Ficha detalhada do monitor (MonitorDetail, I-10): o modo
/// nativo é o maior modo declarado (desempate pela taxa),
/// tamanho só com os dois lados plausíveis do EDID e conexão
/// só nos valores documentados do VideoOutputTechnology —
/// campo sem prova vira ausência da linha, nunca valor
/// inventado. Sem WMI.
/// </summary>
public sealed class MonitorDetailTests
{
    private static MonitorDetail.SourceMode Mode(int w, int h, int hz) => new(w, h, hz);

    [Fact]
    public void NativeModeText_MaiorModoEhONativo()
    {
        var modes = new[]
        {
            Mode(1280, 720, 60), Mode(1920, 1080, 60), Mode(1024, 768, 75),
        };
        Assert.Equal("1920x1080 @ 60 Hz", MonitorDetail.NativeModeText(modes));
    }

    [Fact]
    public void NativeModeText_DoisMonitoresTaxasDiferentes()
    {
        // Caso da auditoria: cada monitor guarda a própria taxa —
        // o modo nativo é calculado por monitor, sem misturar.
        Assert.Equal("2560x1440 @ 165 Hz", MonitorDetail.NativeModeText(
            new[] { Mode(1920, 1080, 60), Mode(2560, 1440, 165) }));
        Assert.Equal("1920x1080 @ 60 Hz", MonitorDetail.NativeModeText(
            new[] { Mode(1920, 1080, 60), Mode(1280, 720, 60) }));
    }

    [Fact]
    public void NativeModeText_EmpateDeAreaMaiorTaxaVence()
    {
        var modes = new[] { Mode(1920, 1080, 60), Mode(1920, 1080, 144) };
        Assert.Equal("1920x1080 @ 144 Hz", MonitorDetail.NativeModeText(modes));
    }

    [Fact]
    public void NativeModeText_TaxaIlegivelSaiSemHz()
    {
        Assert.Equal("1920x1080", MonitorDetail.NativeModeText(
            new[] { Mode(1920, 1080, 0) }));
    }

    [Fact]
    public void NativeModeText_SemModosEhAusencia()
    {
        Assert.Null(MonitorDetail.NativeModeText(null));
        Assert.Null(MonitorDetail.NativeModeText(
            Array.Empty<MonitorDetail.SourceMode>()));
        // Modo implausível (lixo de EDID) não vira resolução.
        Assert.Null(MonitorDetail.NativeModeText(new[] { Mode(10, 10, 60) }));
        Assert.Null(MonitorDetail.NativeModeText(new[] { Mode(0, 0, 0) }));
    }

    [Theory]
    [InlineData(53, 30, "24,0 pol")]   // 24 pol classico 16:9
    [InlineData(48, 27, "21,7 pol")]
    [InlineData(34, 19, "15,3 pol")]   // painel de notebook 15,6 aprox.
    public void SizeText_DiagonalEmPolegadas(object h, object v, string esperado)
    {
        Assert.Equal(esperado, MonitorDetail.SizeText(h, v));
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(53, null)]
    [InlineData(0, 30)]
    [InlineData(53, 0)]
    [InlineData(999, 30)]
    [InlineData(2, 2)]                 // diagonal abaixo de 5 pol: lixo
    public void SizeText_LadoAusenteOuImplausivelEhAusencia(object? h, object? v)
    {
        Assert.Null(MonitorDetail.SizeText(h, v));
    }

    [Theory]
    [InlineData(5, "HDMI")]
    [InlineData(10, "DisplayPort")]
    [InlineData(4, "DVI")]
    [InlineData(0, "VGA")]
    [InlineData(15, "Miracast")]
    [InlineData(11, "DisplayPort embutido")]
    public void ConnectionText_ValoresDocumentados(object tech, string esperado)
    {
        Assert.Equal(esperado, MonitorDetail.ConnectionText(tech));
    }

    [Theory]
    [InlineData(-2147483648)]          // bandeira interna sozinha
    [InlineData(-2147483637)]          // bandeira + DisplayPort embutido (11)
    public void ConnectionText_BandeiraInternaEhPainelInterno(object tech)
    {
        Assert.Equal("Painel interno", MonitorDetail.ConnectionText(tech));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(7)]                    // valor sem nome documentado
    [InlineData(99)]
    [InlineData(-1)]                   // "outro" da enumeracao: nao afirma
    public void ConnectionText_ForaDoMapaEhAusencia(object? tech)
    {
        Assert.Null(MonitorDetail.ConnectionText(tech));
    }

    [Fact]
    public void Coleta_UsaAsTresClassesEFichaPorMonitor()
    {
        // Guarda de fonte: a ficha vem das tres classes do
        // root\wmi casadas pela chave de instancia, e o numero
        // de serie do monitor continua fora da coleta.
        string raiz = GuardasContencaoTests.RaizPublica();
        string src = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("WmiMonitorListedSupportedSourceModes", src);
        Assert.Contains("WmiMonitorBasicDisplayParams", src);
        Assert.Contains("WmiMonitorConnectionParams", src);
        Assert.Contains("MonitorDetail.NativeModeText", src);
        Assert.Contains("MonitorDetail.SizeText", src);
        Assert.Contains("MonitorDetail.ConnectionText", src);
        // A consulta do WmiMonitorID segue sem o numero de serie.
        Assert.Contains("YearOfManufacture, Active, InstanceName FROM WmiMonitorID", src);
    }
}
