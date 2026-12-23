using System.Windows;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>Teste de setores defeituosos (leitura apenas) na página de discos.</summary>
public partial class MainWindow
{
    private int _diskScanMilestone;
    private async void BtnDiskScan_Click(object sender, RoutedEventArgs e)
    {
        var scanDecision = BenchGuardRules.DecideGameBench(GameBenchOwner.DiskScan, _gameBenchOwner, BenchRunning || _ocRunning || _netRunning, TestRunning);
        if (scanDecision == BenchStartDecision.CancelOwn) { _gameBenchCts?.Cancel(); AnnounceImmediate("Cancelando a verificação de superfície do disco…"); return; }
        if (scanDecision == BenchStartDecision.Blocked) { DiskStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(DiskStatus.Text); return; }

        var options = DiskScanPresentation.Options(
            CheckedTag(DiskDrivePanel), CheckedTag(DiskScanPanel));
        if (options.Error != null) { DiskStatus.Text = options.Error; AnnounceImmediate(options.Error); return; }
        string root = options.Root!;
        bool full = options.Full;

        var cts = _gameBenchCts = new CancellationTokenSource();
        var ct = cts.Token;
        SetGameBenchRunning(BtnDiskScan, true);
        AnnounceImmediate("Verificação de superfície do disco iniciada. O botão agora cancela o teste.");
        System.Windows.Automation.AutomationProperties.SetName(DiskProgress, AccessibleProgress.ProgressName("disco-superficie"));
        DisableKeepingFocus(BtnDiskBench);
        SetEnabledKeepingFocus(DiskDrivePanel, false); SetEnabledKeepingFocus(DiskSizePanel, false); SetEnabledKeepingFocus(DiskScanPanel, false);
        DiskResult.ItemsSource = null;
        var progress = new BenchProgress();
        _diskScanMilestone = 0;
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Normal, (_, _) =>
        {
            if (_closed) return; // janela fechada: o temporizador nao escreve em tela morta
            var snapshot = progress.Read();
            DiskStatus.Text = snapshot.Phase;
            DiskProgress.Value = AccessibleProgress.Percent(snapshot.Frac);
            AnnounceProgress("Verificação de superfície do disco", snapshot.Frac, ref _diskScanMilestone);
        }, Dispatcher);
        timer.Start();

        try
        {
            BeginSensorPause(); // pausa a leitura dos sensores de disco durante a varredura
            var r = await Task.Run(() => DiskSurfaceScan.Run(root, full, (t, f) => progress.Publish(t, f), ct), ct);
            if (_closed) return; // janela fechou durante a varredura: nada de tela
            string verdict = DiskScanPresentation.Verdict(r.BadSectors, r.SlowReads, r.Cancelled, full);
            DiskResult.ItemsSource = DiskScanPresentation.Rows(r, full)
                .Select(row => new MemRow(row.Label, row.Value, row.Hint)).ToList();
            DiskStatus.Text = DiskScanPresentation.FinalStatus(r.Cancelled, r.Drive, verdict);
            AnnounceTerminal(DiskStatus.Text);
        }
        catch (OperationCanceledException) { if (_closed) return; DiskStatus.Text = OperationOutcomeText.Describe(OperationOutcome.Cancelado, "verificação de superfície do disco"); AnnounceTerminal("Verificação de superfície do disco cancelada."); }
        catch (Exception ex)
        {
            AppLog.Warn("discos", "Falha na verificação de superfície do disco.", ex);
            if (_closed) return; // nada de tela com a janela fechada
            DiskStatus.Text = DiskScanPresentation.FailureStatus(ex);
            AnnounceTerminal(DiskStatus.Text);
        }
        finally
        {
            EndSensorPause();
            timer.Stop();
            cts.Dispose(); if (_gameBenchCts == cts) _gameBenchCts = null;
            if (!_closed)
            {
                DiskProgress.Value = AccessibleProgress.Percent(0);
                EnableRestoringFocus(BtnDiskBench);
                SetEnabledKeepingFocus(DiskDrivePanel, true); SetEnabledKeepingFocus(DiskSizePanel, true); SetEnabledKeepingFocus(DiskScanPanel, true);
                SetGameBenchRunning(BtnDiskScan, false);
            }
        }
    }
}

