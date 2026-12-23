using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>Saúde dos discos, benchmark de disco (RESET BENCH) e exportação de relatório.</summary>
public partial class MainWindow
{
    // ================= Saúde dos discos =================

    private bool _diskHealthBusy;
    private DateTimeOffset? _diskHealthReadAt;
    private int _diskBenchMilestone;

    private async Task RefreshDiskHealthAsync(bool anunciar = false)
    {
        if (_diskHealthBusy) return;
        // Página quase estática (O-4): reabrir dentro da validade
        // mostra a leitura já feita, sem repetir a consulta lenta de
        // confiabilidade dos discos. O botão ATUALIZAR (anunciar)
        // força a releitura. O relatório exportado não usa este
        // cache: ele lê os discos na hora, como antes.
        if (StaticPageCache.IsFresh(_diskHealthReadAt, anunciar, DateTimeOffset.Now))
            return;
        _diskHealthBusy = true;
        DisableKeepingFocus(BtnDiskRefresh);
        DiskHealthStatus.Text = "Lendo os discos…";
        try
        {
            var sensors = SensorSnapshot.SnapshotOf(_monitor.Rows);
            var cards = await Task.Run(() => DiskHealth.Read(sensors));
            if (_closed) return;
            _diskHealthReadAt = DateTimeOffset.Now;
            DiskCards.ItemsSource = cards;
            int bad = DiskPresentation.BadCount(cards.Select(c => c.Verdict));
            DiskHealthStatus.Text = DiskPresentation.HealthStatus(
                cards.Count, bad, DateTime.Now, System.Globalization.CultureInfo.CurrentCulture);
            DiskAlerts.RecordCritical(cards, History.QuerySafe(take: HistoryStore.MaxEvents),
                DateTimeOffset.UtcNow,
                (title, summary) => History.RecordSafe("diagnostico", title, summary, "erro"));
            if (anunciar) AnnounceTerminal(DiskHealthStatus.Text);
        }
        catch (Exception ex) { AppLog.Warn("discos", "Falha ao ler a saúde dos discos na página.", ex); if (_closed) return; DiskHealthStatus.Text = "Falhou: " + UserErrorText.From(ex); if (anunciar) AnnounceTerminal(DiskHealthStatus.Text); }
        finally
        {
            _diskHealthBusy = false;
            if (!_closed) EnableRestoringFocus(BtnDiskRefresh);
        }
    }

    private void BtnDiskRefresh_Click(object sender, RoutedEventArgs e) => _ = RefreshDiskHealthAsync(anunciar: true);

    // ================= Benchmark de disco =================

    private int _diskDriveEnumGeneration;

    private void InitDiskBench()
    {
        if (_gameBenchRunning) return; // não mexe nos botões durante um teste
        _ = InitDiskBenchAsync();
    }

    private async Task InitDiskBenchAsync()
    {
        // Enumeração FORA da thread da janela: Drives() pode prender
        // em unidade lenta/indisponível e a navegação para a página
        // congelava junto. O resultado só é aplicado se ainda for o
        // mais novo e nada tiver mudado enquanto ele era lido.
        int generation = ++_diskDriveEnumGeneration;
        string? keep = CheckedTag(DiskDrivePanel);
        DiskDrivePanel.Children.Clear();
        var drives = await Task.Run(() => DiskBench.Drives());
        if (_closed || _gameBenchRunning || generation != _diskDriveEnumGeneration) return;
        if (drives.Count == 0)
        {
            DiskStatus.Text = "Nenhuma unidade com espaço livre suficiente (1,5 GB).";
            DisableKeepingFocus(BtnDiskBench);
            return;
        }
        EnableRestoringFocus(BtnDiskBench);
        string pick = DiskPresentation.PickDrive(keep, drives.Select(d => d.Root)) ?? drives[0].Root;
        foreach (var (root, text) in drives)
        {
            var chip = new RadioButton
            {
                Content = text, Tag = root, GroupName = "DiskDrive",
                Style = (Style)FindResource("Chip"), IsChecked = root == pick,
            };
            System.Windows.Automation.AutomationProperties.SetName(
                chip, $"{text} (unidade do benchmark de disco)");
            DiskDrivePanel.Children.Add(chip);
        }
    }

    private async void BtnDiskBench_Click(object sender, RoutedEventArgs e)
    {
        var diskDecision = BenchGuardRules.DecideGameBench(GameBenchOwner.Disk, _gameBenchOwner, BenchRunning || _ocRunning || _netRunning, TestRunning);
        if (diskDecision == BenchStartDecision.CancelOwn) { _gameBenchCts?.Cancel(); AnnounceImmediate("Cancelando o benchmark de disco…"); return; }
        if (diskDecision == BenchStartDecision.Blocked) { DiskStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(DiskStatus.Text); return; }

        var request = DiskPresentation.RequestBench(
            CheckedTag(DiskDrivePanel), CheckedTag(DiskSizePanel));
        if (request.Error != null) { DiskStatus.Text = request.Error; AnnounceImmediate(request.Error); return; }
        string root = request.Root;
        long fileMb = request.FileMb;

        var cts = _gameBenchCts = new CancellationTokenSource();
        var ct = cts.Token;
        SetGameBenchRunning(BtnDiskBench, true);
        AnnounceImmediate("Benchmark de disco iniciado. O botão agora cancela o teste.");
        _diskBenchMilestone = 0;
        System.Windows.Automation.AutomationProperties.SetName(DiskProgress, AccessibleProgress.ProgressName("disco-benchmark"));
        DisableKeepingFocus(BtnDiskScan);
        SetEnabledKeepingFocus(DiskDrivePanel, false); SetEnabledKeepingFocus(DiskSizePanel, false);
        DiskResult.ItemsSource = null;
        var progress = new BenchProgress();
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Normal, (_, _) =>
        {
            if (_closed) return;
            var snapshot = progress.Read();
            DiskStatus.Text = snapshot.Phase;
            DiskProgress.Value = AccessibleProgress.Percent(snapshot.Frac);
            AnnounceProgress("Benchmark de disco", snapshot.Frac, ref _diskBenchMilestone);
        }, Dispatcher);
        timer.Start();

        try
        {
            // Os sensores consultam o driver do disco: pausa durante o teste para não atrapalhar a medição.
            BeginSensorPause();
            var r = await Task.Run(() => DiskBench.Run(root, fileMb, (phase, f) => progress.Publish(phase, f), ct), ct);
            ct.ThrowIfCancellationRequested();
            if (_closed) return;

            var culture = System.Globalization.CultureInfo.CurrentCulture;
            var rows = DiskPresentation.BenchRows(r, culture)
                .Select(row => new MemRow(row.Label, row.Value, row.Hint)).ToList();
            DiskResult.ItemsSource = rows;
            DiskStatus.Text = DiskPresentation.BenchCompleted(r);
            AnnounceTerminal(DiskStatus.Text);
            SaveBenchRecord("disk", r.Score, DiskPresentation.BenchSummary(r, culture),
                DiskPresentation.BenchMetrics(r), DiskPresentation.BenchHistoryKey(r));
        }
        catch (OperationCanceledException) { if (_closed) return; DiskStatus.Text = "Cancelado."; AnnounceTerminal("Benchmark de disco cancelado."); }
        catch (Exception ex)
        {
            AppLog.Warn("discos", "Falha no benchmark de disco.", ex);
            if (_closed) return;
            DiskStatus.Text = $"Falhou: {DiskPresentation.InnerMessage(ex)}";
            AnnounceTerminal("Benchmark de disco falhou: " + DiskPresentation.InnerMessage(ex));
        }
        finally
        {
            EndSensorPause();
            timer.Stop();
            cts.Dispose(); if (_gameBenchCts == cts) _gameBenchCts = null;
            if (!_closed)
            {
                DiskProgress.Value = AccessibleProgress.Percent(0);
                SetEnabledKeepingFocus(DiskDrivePanel, true); SetEnabledKeepingFocus(DiskSizePanel, true);
                EnableRestoringFocus(BtnDiskScan);
                SetGameBenchRunning(BtnDiskBench, false);
            }
        }
    }

    // ================= Relatório exportável =================

    private async void BtnReport_Click(object sender, RoutedEventArgs e) =>
        await ExportMainReportAsync(BtnReport);

    /// <summary>Núcleo do exportar relatório, compartilhado pelo botão
    /// da página Sistema e pelo botão principal da página Relatório:
    /// devolve o caminho salvo, ou null se cancelou, falhou ou a
    /// janela fechou no meio.</summary>
    private async Task<string?> ExportMainReportAsync(Button button)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar relatório",
            Filter = "Relatório HTML (*.html)|*.html|Dados JSON (*.json)|*.json|Sensores e benchmarks CSV (*.csv)|*.csv",
            DefaultExt = ".html",
            FileName = DiskPresentation.ReportFileName(
                DateTime.Now, System.Globalization.CultureInfo.CurrentCulture),
        };
        if (dlg.ShowDialog(this) != true) return null;
        string path = dlg.FileName;
        string ext = Path.GetExtension(path);
        string format = DiskPresentation.ReportFormat(ext);

        DisableKeepingFocus(button);
        object conteudoOriginal = button.Content;
        button.Content = "Gerando…";
        AnnounceImmediate("Gerando o relatório…");
        try
        {
            var data = await BuildReportDataAsync();

            // Fechar a janela no meio cancela o restante: nada de
            // gravar/abrir relatório nem registrar histórico depois.
            if (_closed) return null;
            string text = ReportBuilder.Render(format, data);
            await Task.Run(() => AtomicFile.WriteText(path, text, new UTF8Encoding(true)));

            // Item 14 da rodada 2: a janela pode ter fechado DURANTE a
            // gravação acima — reverificar antes de registrar no
            // histórico, mexer na tela e abrir o arquivo.
            if (_closed) return null;
            History.RecordSafe("relatorio", "Relatório exportado",
                DiskPresentation.ReportHistoryDetail(ext), "sucesso");
            SystemSub.Text = $"Relatório salvo em {path}";
            AnnounceTerminal(SystemSub.Text);
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { AppLog.Warn("discos", "Falha ao abrir o relatório exportado.", ex); }
            return path;
        }
        catch (Exception ex)
        {
            AppLog.Warn("relatorio", "Falha ao gerar o relatório exportado.", ex);
            MessageBox.Show(this, "Não foi possível gerar o relatório:\n" + UserErrorText.From(ex), "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        finally
        {
            button.Content = conteudoOriginal;
            EnableRestoringFocus(button);
        }
    }

    /// <summary>Monta os dados do relatório (usado pelo exportar
    /// simples e pelo pacote "tudo de uma vez" da página Relatório):
    /// o que vive na interface é copiado aqui, na thread da tela; a
    /// leitura dos discos e da bateria roda em segundo plano.</summary>
    private async Task<ReportData> BuildReportDataAsync()
    {
        // MF-SNAPSHOT-IMUTAVEL (C8): fotografia imutável na thread da
        // tela — Rows.ToList() copiava a lista, mas as linhas seguiam
        // vivas e os Task.Run abaixo liam valores de instantes
        // diferentes no meio da leitura.
        var sensorsSnapshot = SensorSnapshot.SnapshotOf(_monitor.Rows);
        var data = new ReportData
        {
            Date = DateTime.Now,
            Machine = "Computador",
            AppVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "",
            LogoBase64 = LoadLogoBase64(),
            System = (InfoCategories.ItemsSource as IEnumerable<InfoNode> ?? Enumerable.Empty<InfoNode>())
                     .Select(ReportBuilder.ToNode).Where(n => n != null).Cast<ReportNode>().ToList(),
            Gpus = _gpus.Select(g => new ReportGpu(g.Name, g.Subtitle,
                     g.Sections.Select(ReportBuilder.ToNode).Where(n => n != null).Cast<ReportNode>().ToList())).ToList(),
            Sensors = sensorsSnapshot.Select(s => new ReportSensor(s.Hardware, s.Category, s.Name, s.Value, s.Min, s.Max)).ToList(),
            Benchmarks = BuildBenchList(),
            Comparisons = HistoryComparison.CompareAll(
                History.QuerySafe(take: HistoryStore.MaxEvents),
                DateTimeOffset.UtcNow).ToList(),
        };
        var disks = await Task.Run(() => DiskHealth.Read(sensorsSnapshot));
        data.Disks.AddRange(disks.Select(d => new ReportDisk(d.Title, d.Meta, d.VerdictText, d.Reasons, d.Metrics)));
        var (power, _) = await BatteryInfo.ReadAsync(sensorsSnapshot);
        data.Power.AddRange(power.Select(d => new ReportDisk(d.Title, d.Meta, d.VerdictText, d.Reasons, d.Metrics)));
        if (_lastNet != null)
            data.Network.AddRange(_lastNet.Select(d => new ReportDisk(d.Title, d.Meta, d.VerdictText, d.Reasons, d.Metrics)));
        return data;
    }

    private List<ReportBench> BuildBenchList() =>
        ReportBenchPresentation.Build(_settings.BenchRecords, _settings.BenchRuns,
                                      System.Globalization.CultureInfo.CurrentCulture);

    private static string? LoadLogoBase64()
    {
        try
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/logo-badge.png"));
            // C11: o stream de origem também é descartado (antes só o
            // MemoryStream era); recurso ausente devolve null, não lança.
            using var origin = info?.Stream;
            if (origin == null) return null;
            using var ms = new MemoryStream();
            origin.CopyTo(ms);
            return Convert.ToBase64String(ms.ToArray());
        }
        catch (Exception ex) { AppLog.WarnOnce("relatorio", "Falha ao carregar o logo para o relatório.", ex); return null; }
    }
}



