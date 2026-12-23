using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MAKER-REINSTALAR-CONFIRMA (achado E1-02/L2 da Etapa 1,
/// prioridade 2 do Gabriel em 2026-12-23 03:15): o REINSTALAR de
/// dispositivo serial era o unico fluxo destrutivo da casa sem
/// confirmacao — com o app ja elevado, um clique rodava o
/// pnputil /remove-device. A confirmacao segue o padrao dos irmaos
/// (RemovePackageConfirm): texto puro em MakerPresentation,
/// MessageBox Sim/Nao com padrao Nao, e o Nao devolve sem tocar
/// em nada.
/// </summary>
public sealed class MakerReinstalarConfirmaTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string CorpoDoHandler()
    {
        string fonte = File.ReadAllText(
            Path.Combine(Raiz, "MainWindow.Maker.cs"));
        int inicio = fonte.IndexOf("MakerReinstall_Click", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "handler MakerReinstall_Click nao encontrado");
        int fim = fonte.IndexOf("MakerOfficial_Click", StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim do handler nao encontrado");
        return fonte[inicio..fim];
    }

    [Fact]
    public void Handler_ConfirmaAntesDeReinstalarComPadraoNao()
    {
        string corpo = CorpoDoHandler();
        int confirma = corpo.IndexOf("MakerPresentation.ReinstallConfirm(row.Name)", StringComparison.Ordinal);
        int reinstala = corpo.IndexOf("MakerDrivers.ReinstallAsync", StringComparison.Ordinal);
        Assert.True(confirma >= 0, "handler nao chama a confirmacao");
        Assert.True(reinstala > confirma,
            "a confirmacao precisa vir ANTES do ReinstallAsync");
        Assert.Contains("MessageBoxResult.No", corpo);
        Assert.Contains("if (r != MessageBoxResult.Yes) return;", corpo);
    }

    [Fact]
    public void Handler_PadraoNaoDevolveSemBusyNemStatus()
    {
        string corpo = CorpoDoHandler();
        int confirma = corpo.IndexOf("if (r != MessageBoxResult.Yes) return;", StringComparison.Ordinal);
        int busy = corpo.IndexOf("MakerBusy(true", StringComparison.Ordinal);
        Assert.True(confirma >= 0 && busy > confirma,
            "o Nao precisa devolver antes de ocupar a pagina");
    }
}

/// <summary>Texto puro da confirmacao (MakerPresentation).</summary>
public sealed class MakerReinstalarConfirmaTextoTests
{
    [Fact]
    public void Texto_NomeiaDispositivoERemocao()
    {
        string texto = MakerPresentation.ReinstallConfirm("CH340 (COM3)");
        Assert.Contains("CH340 (COM3)", texto);
        Assert.Contains("remove o dispositivo", texto);
        Assert.Contains("Feche os programas", texto);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Texto_SemNome_UsaGenericoSemEspacoDuplo(string? nome)
    {
        string texto = MakerPresentation.ReinstallConfirm(nome);
        Assert.Contains("este dispositivo", texto);
        Assert.DoesNotContain("  ", texto.Split('\n')[0]);
    }

    [Fact]
    public void Texto_NomeComEspacos_VaiAparado()
    {
        string texto = MakerPresentation.ReinstallConfirm("  CP2102 (COM5)  ");
        Assert.Contains("Reinstalar CP2102 (COM5)?", texto);
    }
}
