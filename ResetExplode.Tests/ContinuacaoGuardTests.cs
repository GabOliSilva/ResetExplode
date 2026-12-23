using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-GUARDA-CONTINUACAO (frente 1 da fila do estudo de codigo de
/// 2026-12-23; auditoria UI-1, checklist R-05): a classe "continuacao
/// pos-await que escreve na UI sem reverificar _closed" era corrigida
/// metodo a metodo, e os irmaos dos metodos corrigidos ficaram de fora
/// (BtnNetTest_Click e RefreshDiskHealthAsync sao a prova). Esta guarda
/// e o ratchet da classe:
/// 1) Pendentes: metodos nomeados da auditoria que ainda NAO contem
///    nenhuma reverificacao — se um deles ganhar a reverificacao, este
///    teste cai e o nome sai da lista (a frente MF-FECHAMENTO-* dele).
/// 2) Parciais: metodos com reverificacao so em parte dos awaits — a
///    lacuna conhecida de cada um segue assinada; fechar a lacuna
///    tambem derruba o teste para a lista encolher.
/// 3) Guardados: metodos ja corrigidos que NAO podem perder a
///    reverificacao (mutante: remover o _closed de um deles derruba
///    este teste).
/// 4) Contagem de metodos async por arquivo: metodo async novo em
///    MainWindow*.cs muda a contagem e obriga a classificar o nome
///    numa das tres listas antes de integrar.
/// </summary>
public sealed class ContinuacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static string Corpo(string fonte, string metodo)
    {
        var rx = new Regex(
            @"async\s+(?:void|Task(?:<[^>]+>)?)\s+"
            + Regex.Escape(metodo) + @"\s*\(");
        Match m = rx.Match(fonte);
        Assert.True(m.Success, "metodo nao encontrado: " + metodo);
        int abre = fonte.IndexOf('{', m.Index);
        Assert.True(abre >= 0, metodo);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0)
                return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(metodo);
    }

    private static bool Reverifica(string corpo) =>
        corpo.Contains("_closed", StringComparison.Ordinal)
        || corpo.Contains("_lightShutdown", StringComparison.Ordinal);

    // (arquivo, metodo) — auditoria UI-1 de 2026-12-23, sem nenhuma
    // reverificacao no corpo hoje.
    public static IEnumerable<object[]> Pendentes()
    {
        yield return new object[] { "MainWindow.xaml.cs", "BtnBench_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "BtnSimBench_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "BtnMemBench_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "RefreshAppsAsync" };
        yield return new object[] { "MainWindow.xaml.cs", "RefreshDrivesAsync" };
    }

    [Theory]
    [MemberData(nameof(Pendentes))]
    public void Pendente_ContinuaSemReverificacao(string arquivo, string metodo)
    {
        string corpo = Corpo(Fonte(arquivo), metodo);
        Assert.Contains("await ", corpo, StringComparison.Ordinal);
        Assert.False(Reverifica(corpo),
            metodo + " ganhou reverificacao de fechamento: remova-o da "
            + "lista de pendentes da MF-GUARDA-CONTINUACAO.");
    }

    // Parciais: ha reverificacao, mas nao cobre todos os awaits.
    // A lacuna assinada de cada um precisa continuar verdadeira;
    // quando a frente dele fechar a lacuna, o nome sai daqui.
    [Theory]
    [InlineData("MainWindow.Rt.cs", "BtnRtBench_Click")]
    [InlineData("MainWindow.Maker.cs", "BtnMakerRestore_Click")]
    public void Parcial_SemReverificacaoAposOUltimoAwait(
        string arquivo, string metodo)
    {
        string corpo = Corpo(Fonte(arquivo), metodo);
        int ultimo = corpo.LastIndexOf("await ", StringComparison.Ordinal);
        Assert.True(ultimo >= 0, metodo);
        Assert.False(Reverifica(corpo[(ultimo + 1)..]),
            metodo + " passou a reverificar apos o ultimo await: "
            + "remova-o dos parciais da MF-GUARDA-CONTINUACAO.");
    }

    [Fact]
    public void Parcial_MakerPackages_EscreveAntesDaReverificacao()
    {
        string corpo = Corpo(
            Fonte("MainWindow.Maker.cs"), "RefreshMakerPackagesAsync");
        int escrita = corpo.IndexOf(
            "MakerPackages.ItemsSource", StringComparison.Ordinal);
        int guarda = corpo.IndexOf("if (_closed", StringComparison.Ordinal);
        Assert.True(escrita >= 0 && guarda > escrita,
            "RefreshMakerPackagesAsync mudou: a escrita de "
            + "MakerPackages.ItemsSource nao precede mais a "
            + "reverificacao — reavalie o parcial na "
            + "MF-GUARDA-CONTINUACAO.");
    }

    // Ja corrigidos: perder a reverificacao e regressao da classe.
    public static IEnumerable<object[]> Guardados()
    {
        yield return new object[] { "MainWindow.Apps.cs", "InitApps" };
        yield return new object[] { "MainWindow.Apps.cs", "BtnAppsInstall_Click" };
        yield return new object[] { "MainWindow.DiskScan.cs", "BtnDiskScan_Click" };
        yield return new object[] { "MainWindow.Dash.cs", "UpdateDashHealthAsync" };
        yield return new object[] { "MainWindow.Dash.cs", "LoadMyHomeKindContidoAsync" };
        yield return new object[] { "MainWindow.Disks.cs", "InitDiskBenchAsync" };
        yield return new object[] { "MainWindow.Disks.cs", "RefreshDiskHealthAsync" };
        yield return new object[] { "MainWindow.Disks.cs", "BtnDiskBench_Click" };
        yield return new object[] { "MainWindow.Disks.cs", "BtnReport_Click" };
        yield return new object[] { "MainWindow.Disks.cs", "ExportMainReportAsync" };
        yield return new object[] { "MainWindow.Driver.cs", "BtnDrvScan_Click" };
        yield return new object[] { "MainWindow.Driver.cs", "BtnDrvInstall_Click" };
        yield return new object[] { "MainWindow.Driver.cs", "BtnDrvBackup_Click" };
        yield return new object[] { "MainWindow.Driver.cs", "BtnDrvWuSearch_Click" };
        yield return new object[] { "MainWindow.Driver.cs", "BtnDrvWuInstall_Click" };
        yield return new object[] { "MainWindow.History.cs", "LoadBatteryPresenceAsync" };
        yield return new object[] { "MainWindow.Integ.cs", "BtnLightSdk_Click" };
        yield return new object[] { "MainWindow.Integ.cs", "StopLightingAsync" };
        yield return new object[] { "MainWindow.Integ.cs", "ConnectAllAsync" };
        yield return new object[] { "MainWindow.Integ.cs", "BtnLightRun_Click" };
        yield return new object[] { "MainWindow.Maker.cs", "RefreshMakerDevicesAsync" };
        yield return new object[] { "MainWindow.Maker.cs", "RefreshMakerIdeAsync" };
        yield return new object[] { "MainWindow.Maker.cs", "MakerReinstall_Click" };
        yield return new object[] { "MainWindow.Maker.cs", "InstallBundledAsync" };
        yield return new object[] { "MainWindow.Maker.cs", "MakerRemovePackage_Click" };
        yield return new object[] { "MainWindow.Maker.cs", "BtnMakerIde_Click" };
        yield return new object[] { "MainWindow.Maker.cs", "BtnMakerHolders_Click" };
        yield return new object[] { "MainWindow.Launcher.cs", "ScanGamesAsync" };
        yield return new object[] { "MainWindow.Launcher.cs", "RefreshSteamNowAsync" };
        yield return new object[] { "MainWindow.Launcher.cs", "ShowExeAsync" };
        yield return new object[] { "MainWindow.Launcher.cs", "BtnSteamApply_Click" };
        yield return new object[] { "MainWindow.Launcher.cs", "BtnPlay_Click" };
        yield return new object[] { "MainWindow.Maker.cs", "BtnMakerScan_Click" };
        yield return new object[] { "MainWindow.Net.cs", "RefreshEnergyAsync" };
        yield return new object[] { "MainWindow.Net.cs", "BtnNetTest_Click" };
        yield return new object[] { "MainWindow.Report.cs", "BtnReportMain_Click" };
        yield return new object[] { "MainWindow.Report.cs", "BtnReportBundle_Click" };
        yield return new object[] { "MainWindow.MyHome.cs", "LoadMyHomeBatteryAsync" };
        yield return new object[] { "MainWindow.Notebook.cs", "RefreshNotebookAsync" };
        yield return new object[] { "MainWindow.Oc.cs", "UpdateRecentErrorsAsync" };
        yield return new object[] { "MainWindow.Oc.cs", "BtnOcCheck_Click" };
        yield return new object[] { "MainWindow.Oc.cs", "BtnGuidedDiagnosis_Click" };
        yield return new object[] { "MainWindow.Oc.cs", "BtnPowerAudit_Click" };
        yield return new object[] { "MainWindow.Oc.cs", "BtnCrashEvidence_Click" };
        yield return new object[] { "MainWindow.Oc.cs", "BtnEpisodePack_Click" };
        yield return new object[] { "MainWindow.Oc.cs", "RecordPowerExperimentCoreAsync" };
        yield return new object[] { "MainWindow.Startup.cs", "ScanStartupAsync" };
        yield return new object[] { "MainWindow.Update.cs", "CheckForUpdateAsync" };
        yield return new object[] { "MainWindow.xaml.cs", "LoadHardwareAsync" };
        yield return new object[] { "MainWindow.xaml.cs", "RefreshChecksAsync" };
        yield return new object[] { "MainWindow.xaml.cs", "Tweak_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "BtnProfileGame_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "ScanUsbAsync" };
        yield return new object[] { "MainWindow.xaml.cs", "BtnUsbRemove_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "BtnRestoreTweaks_Click" };
        yield return new object[] { "MainWindow.xaml.cs", "BtnGpuBench_Click" };
    }

    [Theory]
    [MemberData(nameof(Guardados))]
    public void Guardado_MantemReverificacao(string arquivo, string metodo)
    {
        string corpo = Corpo(Fonte(arquivo), metodo);
        Assert.True(Reverifica(corpo),
            metodo + " perdeu a reverificacao de fechamento "
            + "(_closed/_lightShutdown): regressao da classe R-05.");
    }

    // Linha de base de 2026-12-23 (main 24984db): metodo async novo
    // num destes arquivos muda a contagem e exige classificacao.
    public static IEnumerable<object[]> Contagens()
    {
        yield return new object[] { "MainWindow.Apps.cs", 3 };
        yield return new object[] { "MainWindow.Dash.cs", 3 };
        yield return new object[] { "MainWindow.DiskScan.cs", 1 };
        yield return new object[] { "MainWindow.Disks.cs", 6 };
        yield return new object[] { "MainWindow.Driver.cs", 5 };
        yield return new object[] { "MainWindow.History.cs", 2 };
        yield return new object[] { "MainWindow.Integ.cs", 10 };
        yield return new object[] { "MainWindow.Launcher.cs", 9 };
        yield return new object[] { "MainWindow.Maker.cs", 15 };
        yield return new object[] { "MainWindow.MyHome.cs", 1 };
        yield return new object[] { "MainWindow.Net.cs", 2 };
        yield return new object[] { "MainWindow.Notebook.cs", 1 };
        yield return new object[] { "MainWindow.Oc.cs", 15 };
        yield return new object[] { "MainWindow.Overlay.cs", 0 };
        yield return new object[] { "MainWindow.Report.cs", 2 };
        yield return new object[] { "MainWindow.Rt.cs", 1 };
        yield return new object[] { "MainWindow.Search.cs", 0 };
        yield return new object[] { "MainWindow.Startup.cs", 2 };
        yield return new object[] { "MainWindow.Update.cs", 1 };
        yield return new object[] { "MainWindow.VisualCapture.cs", 0 };
        yield return new object[] { "MainWindow.Wheel.cs", 0 };
        yield return new object[] { "MainWindow.xaml.cs", 32 };
    }

    [Theory]
    [MemberData(nameof(Contagens))]
    public void ContagemDeAsyncs_NaoMudaSemClassificacao(
        string arquivo, int esperado)
    {
        int atual = Regex.Matches(
            Fonte(arquivo), @"\basync\s+(?:void|Task)").Count;
        Assert.True(atual == esperado,
            arquivo + ": " + atual + " metodos async, esperado "
            + esperado + " — classifique o metodo novo (pendente, "
            + "parcial ou guardado) na MF-GUARDA-CONTINUACAO e "
            + "atualize a linha de base.");
    }
}
