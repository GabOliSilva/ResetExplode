using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da aba RESET MAKER.</summary>
public sealed class MakerPresentationTests
{
    [Fact]
    public void ScanStatus_SemPlacasETodasBoasEComProblema()
    {
        Assert.Equal("Nenhuma placa conectada agora. Os drivers instalados aparecem abaixo.",
            MakerPresentation.ScanStatus(0, 0));
        Assert.Equal("1 conectado, funcionando.", MakerPresentation.ScanStatus(1, 0));
        Assert.Equal("3 conectados, todos funcionando.", MakerPresentation.ScanStatus(3, 0));
        Assert.Equal("1 de 3 com problema: veja a orientação em cada um.",
            MakerPresentation.ScanStatus(3, 1));
        // Contagem inconsistente não vaza para a tela.
        Assert.Equal("3 de 3 com problema: veja a orientação em cada um.",
            MakerPresentation.ScanStatus(3, 9));
        // Falha de leitura não vira ausência, nem com lista vazia.
        Assert.Contains("Não foi possível verificar tudo",
            MakerPresentation.ScanStatus(0, 0, readFailed: true));
        Assert.Contains("incompletas",
            MakerPresentation.ScanStatus(2, 0, readFailed: true));
    }

    [Fact]
    public void Ide_LinhaEBotao()
    {
        Assert.Equal("Arduino IDE não instalada.", MakerPresentation.IdeLine(null, false));
        Assert.Equal("Arduino IDE não instalada.", MakerPresentation.IdeLine("  ", true));
        Assert.Equal("Arduino IDE 2.3.4 instalada.", MakerPresentation.IdeLine("2.3.4", false));
        Assert.Equal("Arduino IDE 2.3.4 instalada · aberta agora.",
            MakerPresentation.IdeLine(" 2.3.4 ", true));
        Assert.Equal("INSTALAR A IDE", MakerPresentation.IdeButton(null));
        Assert.Equal("ATUALIZAR A IDE", MakerPresentation.IdeButton("2.3.4"));
    }

    [Fact]
    public void Holders_DistintosSemCaixaDuplicada()
    {
        Assert.Equal("Nenhum programa conhecido prendendo portas COM agora.",
            MakerPresentation.HoldersLine(null));
        Assert.Equal("Podem estar prendendo a porta: arduino, putty.",
            MakerPresentation.HoldersLine(new string?[] { "arduino", "Arduino", " putty ", "", null }));
        Assert.Equal("Fechar estes programas? Trabalho não salvo neles pode ser perdido.\n\n  • arduino\n  • putty",
            MakerPresentation.HoldersConfirm(new[] { "arduino", "putty", "arduino" }));
        Assert.Equal("1 programa fechado. Tente o upload de novo.", MakerPresentation.ClosedText(1));
        Assert.Equal("2 programas fechados. Tente o upload de novo.", MakerPresentation.ClosedText(2));
        Assert.Equal("0 programas fechados. Tente o upload de novo.", MakerPresentation.ClosedText(-1));
    }

    [Fact]
    public void BundledSummary_OmiteNaoIncluidosEVazios()
    {
        Assert.Equal("", MakerPresentation.BundledSummary(null));
        Assert.Equal("CH340 instalado. FTDI instalado.", MakerPresentation.BundledSummary(
            new string?[] { "CH340 instalado.", "CP210x não está incluído neste pacote.", "", null, " FTDI instalado. " }));
    }

    [Fact]
    public void RemovePackageConfirm_ComESemUso()
    {
        Assert.Contains("EM USO", MakerPresentation.RemovePackageConfirm("CH340 · WCH 3.8", "oem12.inf", true));
        string livre = MakerPresentation.RemovePackageConfirm("CH340 · WCH 3.8", "oem12.inf", false);
        Assert.DoesNotContain("EM USO", livre);
        Assert.Contains("oem12.inf", livre);
        Assert.Contains("Restaurar removidos", livre);
    }

    [Fact]
    public void Ide_ProgressoEResultado()
    {
        Assert.StartsWith("Instalando", MakerPresentation.IdeProgress(false));
        Assert.StartsWith("Atualizando", MakerPresentation.IdeProgress(true));
        Assert.Equal("A IDE já está na versão mais recente.",
            MakerPresentation.IdeInstallResult(true, true, "Nada para atualizar."));
        Assert.Equal("Instalado.", MakerPresentation.IdeInstallResult(true, true, "Instalado."));
        Assert.Equal("Instalado.", MakerPresentation.IdeInstallResult(false, true, "Instalado."));
        Assert.Equal("", MakerPresentation.IdeInstallResult(false, false, null));
    }

    [Fact]
    public void PortaoDaIde()
    {
        Assert.Equal(MakerPresentation.IdeGate.NoWinget,
            MakerPresentation.Gate(false, true, true));
        Assert.Equal(MakerPresentation.IdeGate.IdeRunning,
            MakerPresentation.Gate(true, true, false));
        Assert.Equal(MakerPresentation.IdeGate.Install,
            MakerPresentation.Gate(true, false, false));
        Assert.Equal(MakerPresentation.IdeGate.Upgrade,
            MakerPresentation.Gate(true, false, true));
        Assert.Contains("winget", MakerPresentation.IdeGateText(
            MakerPresentation.IdeGate.NoWinget));
        Assert.Contains("Feche a Arduino IDE", MakerPresentation.IdeGateText(
            MakerPresentation.IdeGate.IdeRunning));
        Assert.Equal("", MakerPresentation.IdeGateText(
            MakerPresentation.IdeGate.Install));
    }

    [Fact]
    public void DriverLine_SemDriverDifereDeIlegivel()
    {
        Assert.Equal("sem driver",
            MakerPresentation.DriverLine("", "", null, unreadable: false));
        Assert.Equal("driver não foi possível ler",
            MakerPresentation.DriverLine("", "", null, unreadable: true));
        Assert.Equal("FTDI 2.12.28.0 · oem12.inf",
            MakerPresentation.DriverLine("FTDI", "2.12.28.0", "oem12.inf", unreadable: false));
    }

    [Fact]
    public void FecharDetentor_ReconfereIdentidadeEAguardaSaida()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string maker = File.ReadAllText(Path.Combine(raiz, "MakerDrivers.cs"));
        Assert.Contains("Optimizer.MatchesIdentity", maker);
        Assert.Contains("WaitForExit(3000)", maker);
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.DoesNotContain("p.Kill(entireProcessTree: true)", janela);
    }

    [Fact]
    public void Cancelamento_AnunciaDesfecho()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Maker.cs"));
        Assert.Contains("SetEnabledKeepingFocus(BtnMakerRestore, !busy)", janela);
        Assert.Contains("SetEnabledKeepingFocus(MakerDevices, !busy)", janela);
        Assert.DoesNotContain("MakerStatus.Text = \"Cancelado.\"; }", janela);
    }

    [Fact]
    public void Maker_SemDispositivosNasceColapsadoAteLeituraTerminar()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int i = xaml.IndexOf("MakerNoDevices", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string trecho = xaml.Substring(i, Math.Min(400, xaml.Length - i));
        Assert.Contains("Visibility=\"Collapsed\"", trecho);
    }
}
