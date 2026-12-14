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
    private int _drvMilestone;
    private string _drvTask = "Drivers";

    private void InitDriver()
    {
        if (_drvInit) return;
        _drvInit = true;
        BtnDrvScan_Click(this, new RoutedEventArgs());
    }

    private void DrvSet(string text, double? frac = null)
    {
        DrvStatus.Text = text;
        if (frac.HasValue)
        {
            double f = DriverPresentation.ClampFraction(frac.Value);
            DrvProgress.Value = AccessibleProgress.Percent(f);
            AnnounceProgress(_drvTask, f, ref _drvMilestone);
        }
    }

    private void DrvProgressName(string task)
    {
        _drvMilestone = 0;
        _drvTask = task switch
        {
            "drivers-verificar" => "Verificação de drivers",
            "drivers-instalar" => "Instalação do driver",
            "drivers-wu-buscar" => "Busca no Windows Update",
            "drivers-wu-instalar" => "Instalação pelo Windows Update",
            "drivers-backup" => "Backup de drivers",
            _ => "Drivers",
        };
        System.Windows.Automation.AutomationProperties.SetName(DrvProgress, AccessibleProgress.ProgressName(task));
    }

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
        if (busy) BtnDrvStop.Visibility = Visibility.Visible;
        else HideKeepingFocus(BtnDrvStop, BtnDrvScan);
        if (busy) EnableRestoringFocus(BtnDrvStop);
    }

    private void BtnDrvStop_Click(object sender, RoutedEventArgs e)
    {
        if (_drvCts == null) return;
        _drvCts.Cancel();
        DisableKeepingFocus(BtnDrvStop);
        DrvSet("Cancelando…");
        AnnounceImmediate("Cancelando a tarefa de drivers…");
    }

    private async void BtnDrvScan_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-verificar");
        // A primeira abertura da aba chama sem botão: não anuncia o início.
        if (sender is System.Windows.Controls.Button) AnnounceImmediate("Verificação de drivers iniciada.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            DrvSet("Lendo drivers instalados…", 0.1);
            var inv = await Task.Run(DriverManager.Inventory, cts.Token);
            DrvList.ItemsSource = inv;

            cts.Token.ThrowIfCancellationRequested();
            DrvSet("Lendo placa de vídeo e placa-mãe…", 0.3);
            _drvGpus = await Task.Run(DriverManager.ReadGpus, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            _drvBoardInfo = await Task.Run(DriverManager.ReadBoard, cts.Token);
            ShowBoard();

            bool studio = DrvStudio.IsChecked == true;
            int i = 0;
            foreach (var g in _drvGpus)
            {
                cts.Token.ThrowIfCancellationRequested();
                DrvSet($"Consultando {g.Vendor.ToUpperInvariant()} para {g.GpuName}…",
                       DriverPresentation.ScanFraction(i, _drvGpus.Count));
                switch (DriverPresentation.CheckFor(g.Vendor))
                {
                    case DriverPresentation.VendorCheck.Nvidia:
                        await DriverManager.CheckNvidiaAsync(g, studio, cts.Token);
                        break;
                    case DriverPresentation.VendorCheck.Amd:
                        await DriverManager.CheckAmdAsync(g, cts.Token);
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
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao verificar drivers de GPU.", ex); DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Verificação de drivers falhou: " + ex.Message); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    private void ShowBoard()
    {
        var b = _drvBoardInfo;
        DrvBoard.Text = DriverPresentation.BoardText(b.Maker, b.Model, b.Bios, b.Brand);
        SetEnabledKeepingFocus(BtnDrvBoardPage, b.SupportUrl.Length > 0);
    }

    private void OpenUrl(string url)
    {
        if (!OfficialUrl.IsAllowed(url))
        {
            DrvSet("Página oficial indisponível para este item.", 0);
            AnnounceTerminal("Página oficial indisponível para este item.");
            return;
        }
        try { Process.Start(new ProcessStartInfo(url.Trim()) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            AppLog.Warn("drivers", "Falha ao abrir página oficial no navegador.", ex);
            DrvSet("Não foi possível abrir o navegador.", 0);
            AnnounceTerminal("Não foi possível abrir o navegador.");
        }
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
        if (MessageBox.Show(this, msg, "RESET DRIVER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        DrvBusy(true);
        DrvProgressName("drivers-instalar");
        AnnounceImmediate("Instalação do driver iniciada.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.DownloadAndLaunchAsync(g, (t, f) => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, f))), cts.Token);
            DrvSet(r, 1);
            AnnounceTerminal(r);
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao baixar/instalar driver de GPU.", ex); DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Instalação do driver falhou: " + ex.Message); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    private async void BtnDrvWuSearch_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-wu-buscar");
        DrvSet("Procurando drivers no Windows Update (pode levar 1 minuto)…", 0.3);
        AnnounceImmediate(DrvStatus.Text);
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            _drvWu = await DriverManager.SearchWindowsUpdateAsync(cts.Token);
            DrvWuList.Text = DriverPresentation.WuListText(
                _drvWu.Select(w => (w.Title, w.SizeBytes)),
                System.Globalization.CultureInfo.CurrentCulture);
            DrvSet(DriverPresentation.WuFoundText(_drvWu.Count), 1);
            AnnounceTerminal(DrvStatus.Text);
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao buscar drivers no Windows Update.", ex); DrvWuList.Text = "Falhou: " + ex.Message; DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Busca no Windows Update falhou: " + ex.Message); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    private async void BtnDrvWuInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy || _drvWu.Count == 0) return;
        if (MessageBox.Show(this, DriverPresentation.WuInstallConfirm(_drvWu.Count), "RESET DRIVER",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        DrvBusy(true);
        DrvProgressName("drivers-wu-instalar");
        AnnounceImmediate("Instalação pelo Windows Update iniciada.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.InstallWindowsUpdateAsync(_drvWu,
                (t, f) => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, f))), cts.Token);
            DrvSet(r, 1);
            _drvWu = new();
            DrvWuList.Text = r;
            AnnounceTerminal(r);
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao instalar drivers pelo Windows Update.", ex); DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Instalação pelo Windows Update falhou: " + ex.Message); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    private async void BtnDrvBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-backup");
        AnnounceImmediate("Backup de drivers iniciado.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.BackupAsync(t => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, 0.5))), cts.Token);
            DrvSet(r, 1);
            AnnounceTerminal(r);
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha no backup de drivers.", ex); DrvSet("Falhou: " + ex.Message, 0); AnnounceTerminal("Backup de drivers falhou: " + ex.Message); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }
}
