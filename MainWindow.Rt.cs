using System.Windows;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>RESET BENCH · Ray tracing (DXR 1.1): aquecimento + 3 passadas, nota pela mediana e variação entre passadas.</summary>
public partial class MainWindow
{
    private GpuRtBench? _rtBench;
    private int _rtMilestone;

    /// <summary>Histórico: cada barra compara com o melhor resultado do MESMO preset e resolução (só isso é comparável).</summary>
    private List<MeterItem> RtHistoryItems()
    {
        return BenchHistoryPresentation.RtHistory(_settings.BenchRecords, System.Globalization.CultureInfo.CurrentCulture);
    }

    private async void BtnRtBench_Click(object sender, RoutedEventArgs e)
    {
        var rtDecision = BenchGuardRules.DecideGameBench(GameBenchOwner.Rt, _gameBenchOwner, BenchRunning || _ocRunning || _netRunning, TestRunning);
        if (rtDecision == BenchStartDecision.CancelOwn) { _rtBench?.Cancel(); AnnounceImmediate("Cancelando o benchmark de ray tracing…"); return; }
        if (rtDecision == BenchStartDecision.Blocked) { RtStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(RtStatus.Text); return; }

        string adapterName = _gpus.Count > 0 ? _gpus[0].Name : "";
        RtStatus.Text = "Verificando suporte a ray tracing…";
        AnnounceImmediate(RtStatus.Text);
        // Reserva o estado ANTES do await: sem isso, um segundo clique
        // (RT ou outro bench) passava na guarda durante a verificação
        // e dois testes rodavam juntos, com o primeiro órfão.
        SetGameBenchRunning(BtnRtBench, true);
        string? why;
        try { why = await Task.Run(() => GpuRtBench.CheckSupport(adapterName)); }
        catch (Exception ex)
        {
            SetGameBenchRunning(BtnRtBench, false);
            AppLog.Warn("bench", "Verificação de suporte RT falhou.", ex);
            if (_closed) return;
            RtStatus.Text = "Não foi possível verificar o suporte a ray tracing.";
            AnnounceTerminal(RtStatus.Text);
            return;
        }
        if (why != null)
        {
            SetGameBenchRunning(BtnRtBench, false);
            RtStatus.Text = why; AnnounceImmediate(why); return;
        }
        // Fechar durante a verificação: o Closed cancelou um _rtBench ainda
        // nulo; sem esta guarda a cena inteira rodava com a janela fechada.
        if (_closed) { SetGameBenchRunning(BtnRtBench, false); return; }

        var size = UiTagParsing.Resolution(CheckedTag(RtResPanel), 2560, 1440);
        var config = RtPresentation.FromTags(CheckedTag(RtPresetPanel), CheckedTag(RtModePanel));
        string preset = config.Preset;
        _rtBench = new GpuRtBench
        {
            Width = size.Width, Height = size.Height, Preset = preset, AdapterName = adapterName,
            Passes = config.Passes, Warmup = config.Warmup, PassDuration = config.PassDuration,
        };
        var bench = _rtBench;
        AnnounceImmediate("Benchmark de ray tracing iniciado. O botão agora cancela o teste.");
        _rtMilestone = 0;
        RtResult.ItemsSource = null;
        RtVerdict.Text = "";
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Normal, (_, _) =>
        {
            if (_closed) return;
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            RtFpsNow.Text = RtPresentation.FpsNow(bench.CurrentFps, culture);
            RtPhase.Text = RtPresentation.PhaseText(bench.Phase);
            RtProgress.Value = AccessibleProgress.Percent(bench.Progress);
            AnnounceProgress("Benchmark de ray tracing", bench.Progress, ref _rtMilestone);
            RtStatus.Text = RtPresentation.RunningStatus(size.Width, size.Height, preset, bench.Progress, culture);
        }, Dispatcher);
        timer.Start();

        // Igual à cena de jogo: sensores e overlay pausados (consultas ao driver geram engasgos no frametime).
        BeginSensorPause();
        bool overlayWasOn = ChkOverlay.IsChecked == true;
        if (overlayWasOn) ChkOverlay.IsChecked = false;
        GpuRtResult? r = null;
        try
        {
            r = await Task.Factory.StartNew(bench.Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch (Exception ex)
        {
            // Sem contenção, exceção aqui deixava timer rodando, sensores
            // pausados e botão preso em CANCELAR.
            AppLog.Warn("bench", "Benchmark de ray tracing falhou fora do tratamento interno.", ex);
            if (_closed) return;
            RtStatus.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal("Benchmark de ray tracing falhou: " + UserErrorText.From(ex));
            return;
        }
        finally
        {
            timer.Stop();
            EndSensorPause();
            if (overlayWasOn && !_closed) ChkOverlay.IsChecked = true;
            SetGameBenchRunning(BtnRtBench, false);
            if (!_closed)
            {
                RtProgress.Value = AccessibleProgress.Percent(0);
                RtFpsNow.Text = "—";
                RtPhase.Text = "—";
            }
        }

        if (_closed) return;
        if (r == null)
        {
            RtStatus.Text = RtPresentation.FailureText(bench.Cancelled, bench.Error);
            AnnounceTerminal(RtStatus.Text);
            return;
        }
        string driver = await Task.Run(() => DriverVersionOf(r.Adapter));
        if (_closed) return;
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        RtStatus.Text = RtPresentation.CompletedText(r.Adapter, driver);
        RtVerdict.Text = RtPresentation.Verdict(r, culture);
        AnnounceTerminal("Benchmark de ray tracing concluído. " + RtVerdict.Text);
        RtResult.ItemsSource = RtPresentation.Rows(r, culture);
        SaveBenchRecord(RtPresentation.HistoryKey(r), r.Score, RtPresentation.HistorySummary(r, culture));
    }

    private static string DriverVersionOf(string adapter)
    {
        try
        {
            using var s = new System.Management.ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController");
            foreach (System.Management.ManagementObject mo in WmiQuery.Objects(s))
                if (mo["Name"] is string n && UiTagParsing.AdapterNameMatches(adapter, n))
                    return mo["DriverVersion"]?.ToString() ?? "";
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao ler a versão do driver para o benchmark RT.", ex); }
        return "";
    }
}

