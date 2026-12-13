using System.Diagnostics;
using System.Windows;

namespace ResetExplode;

/// <summary>Aba RESET DRIVER: inventário, NVIDIA (verifica e instala), AMD/placa-mãe (página oficial), Windows Update e backup.</summary>
public partial class MainWindow
{
    private bool _drvInit, _drvBusy;
    private List<GpuDriverStatus> _drvGpus = new();
    private BoardInfo _drvBoardInfo = new();
    private List<WuDriver> _drvWu = new();
    private CancellationTokenSource? _drvCts;

    private void InitDriver()
    {
        if (_drvInit) return;
        _drvInit = true;
        BtnDrvScan_Click(this, new RoutedEventArgs());
    }

    private void DrvSet(string text, double? frac = null)
    {
        DrvStatus.Text = text;
        if (frac.HasValue) DrvProgress.Value = AccessibleProgress.Percent(DriverPresentation.ClampFraction(frac.Value));
    }

    private void DrvProgressName(string task) =>
        System.Windows.Automation.AutomationProperties.SetName(DrvProgress, AccessibleProgress.ProgressName(task));

    private void DrvBusy(bool busy)
    {
        _drvBusy = busy;
        var buttons = DriverPresentation.Buttons(
            busy, _drvGpus.Any(g => g.CanAutoInstall), _drvWu.Count);
        SetEnabledKeepingFocus(BtnDrvScan, buttons.Scan);
        SetEnabledKeepingFocus(BtnDrvBackup, buttons.Backup);
        SetEnabledKeepingFocus(BtnDrvWuSearch, buttons.WuSearch);
        SetEnabledKeepingFocus(BtnDrvInstall, buttons.Install);
        SetEnabledKeepingFocus(BtnDrvWuInstall, buttons.WuInstall);
    }

    private async void BtnDrvScan_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-verificar");
        _drvCts = new CancellationTokenSource();
        try
        {
            DrvSet("Lendo drivers instalados…", 0.1);
            var inv = await Task.Run(DriverManager.Inventory);
            DrvList.ItemsSource = inv;

            DrvSet("Lendo placa de vídeo e placa-mãe…", 0.3);
            _drvGpus = await Task.Run(DriverManager.ReadGpus);
            _drvBoardInfo = await Task.Run(DriverManager.ReadBoard);
            ShowBoard();

            bool studio = DrvStudio.IsChecked == true;
            int i = 0;
            foreach (var g in _drvGpus)
            {
                DrvSet($"Consultando {g.Vendor.ToUpperInvariant()} para {g.GpuName}…",
                       DriverPresentation.ScanFraction(i, _drvGpus.Count));
                switch (DriverPresentation.CheckFor(g.Vendor))
                {
                    case DriverPresentation.VendorCheck.Nvidia:
                        await DriverManager.CheckNvidiaAsync(g, studio, _drvCts.Token);
                        break;
                    case DriverPresentation.VendorCheck.Amd:
                        await DriverManager.CheckAmdAsync(g, _drvCts.Token);
                        break;
                    default:
                        g.Message = DriverPresentation.VendorMessage(g.Vendor, g.Installed) ?? g.Message;
                        break;
                }
                i++;
            }
            DrvGpus.ItemsSource = null;
            DrvGpus.ItemsSource = _drvGpus;
            DrvSet($"Pronto às {DateTime.Now:HH:mm:ss}.", 1);
            AnnounceTerminal("Verificação de drivers concluída.");
        }
        catch (Exception ex) { DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Verificação de drivers falhou: " + ex.Message); }
        finally { DrvBusy(false); }
    }

    private void ShowBoard()
    {
        var b = _drvBoardInfo;
        DrvBoard.Text = DriverPresentation.BoardText(b.Maker, b.Model, b.Bios, b.Brand);
        BtnDrvBoardPage.IsEnabled = b.SupportUrl.Length > 0;
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception ex) { AppLog.Warn("drivers", "Falha ao abrir página oficial no navegador.", ex); }
    }

    private void BtnDrvGpuPage_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl(DriverPresentation.GpuPageUrl(_drvGpus.Select(x => (x.Vendor, x.OfficialPage))));
    }

    private void BtnDrvBoardPage_Click(object sender, RoutedEventArgs e) => OpenUrl(_drvBoardInfo.SupportUrl);

    private async void BtnDrvInstall_Click(object sender, RoutedEventArgs e)
    {
        var g = _drvGpus.FirstOrDefault(x => x.CanAutoInstall);
        if (g == null || _drvBusy) return;
        string msg = DriverPresentation.InstallConfirm(
            g.Vendor, g.Latest, g.SizeText, g.Installed, g.UpdateAvailable);
        if (MessageBox.Show(this, msg, "RESET DRIVER", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        DrvBusy(true);
        DrvProgressName("drivers-instalar");
        _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.DownloadAndLaunchAsync(g, (t, f) => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, f))), _drvCts.Token);
            DrvSet(r, 1);
            AnnounceTerminal(r);
        }
        catch (Exception ex) { DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Instalação do driver falhou: " + ex.Message); }
        finally { DrvBusy(false); }
    }

    private async void BtnDrvWuSearch_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-wu-buscar");
        DrvSet("Procurando drivers no Windows Update (pode levar 1 minuto)…", 0.3);
        try
        {
            _drvWu = await DriverManager.SearchWindowsUpdateAsync();
            DrvWuList.Text = DriverPresentation.WuListText(
                _drvWu.Select(w => (w.Title, w.SizeBytes)),
                System.Globalization.CultureInfo.CurrentCulture);
            DrvSet(DriverPresentation.WuFoundText(_drvWu.Count), 1);
            AnnounceTerminal(DrvStatus.Text);
        }
        catch (Exception ex) { DrvWuList.Text = "Falhou: " + ex.Message; DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Busca no Windows Update falhou: " + ex.Message); }
        finally { DrvBusy(false); }
    }

    private async void BtnDrvWuInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy || _drvWu.Count == 0) return;
        if (MessageBox.Show(this, DriverPresentation.WuInstallConfirm(_drvWu.Count), "RESET DRIVER",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        DrvBusy(true);
        DrvProgressName("drivers-wu-instalar");
        try
        {
            string r = await DriverManager.InstallWindowsUpdateAsync(_drvWu, t => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, 0.5))));
            DrvSet(r, 1);
            _drvWu = new();
            DrvWuList.Text = r;
            AnnounceTerminal(r);
        }
        catch (Exception ex) { DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Instalação pelo Windows Update falhou: " + ex.Message); }
        finally { DrvBusy(false); }
    }

    private async void BtnDrvBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-backup");
        _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.BackupAsync(t => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, 0.5))), _drvCts.Token);
            DrvSet(r, 1);
            AnnounceTerminal(r);
        }
        catch (Exception ex) { DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Backup de drivers falhou: " + ex.Message); }
        finally { DrvBusy(false); }
    }
}
