using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ResetExplode;

/// <summary>Aba RESET OC: ajustes da GPU (NVML), verificador de estabilidade e guia de overclock na BIOS.</summary>
public partial class MainWindow
{

    private CancellationTokenSource? _ocCts;

    // O rótulo do slider de potência só mostra número quando ele
    // veio de leitura real da placa (NVML). Sem leitura, vale o
    // valor de nascença do controle (175 W), que não é o limite da
    // placa de ninguém — revalidação de 2026-12-24.
    private bool _ocPowerHasReading;
    private bool _diagnosisRunning;
    private int _recentErrorsGen;

    // Os três escrevem no mesmo resumo: sem trava cruzada, quem
    // terminava por último vencia e a lista velha ficava embaixo do
    // texto novo, parecendo parte dele.
    private bool DiagnosisTrioBusy =>
        _diagnosisRunning || _powerAuditBusy || _crashEvidenceBusy;

    private void SetDiagnosisTrioEnabled(bool enabled)
    {
        SetEnabledKeepingFocus(BtnGuidedDiagnosis, enabled);
        SetEnabledKeepingFocus(BtnPowerAudit, enabled);
        SetEnabledKeepingFocus(BtnCrashEvidence, enabled);
    }

    private async void BtnGuidedDiagnosis_Click(object sender, RoutedEventArgs e)
    {
        if (DiagnosisTrioBusy) return;
        _diagnosisRunning = true;
        SetDiagnosisTrioEnabled(false);
        GuidedDiagnosisSummary.Text = "Lendo o registro do Windows…";
        AnnounceImmediate(GuidedDiagnosisSummary.Text);
        try
        {
            var (findings, pattern, verdict, contextText) = await Task.Run(() =>
            {
                var (events, criticalCapped, noisyCapped) =
                    OcCheck.ShutdownEventsCapped(
                        DateTime.Now.AddDays(-GuidedDiagnosis.DefaultWindowDays));
                DateTimeOffset now = DateTimeOffset.Now;
                var found = GuidedDiagnosis.Analyze(events, now,
                    criticalCapped: criticalCapped,
                    noisyCapped: noisyCapped);
                ShutdownPatternResult pat = ShutdownPattern.Analyze(events, now);
                PowerExperimentRun? lastRun = _settings.PowerExperiments
                    .Where(r => r.Outcome is ExperimentOutcome.Estavel
                        or ExperimentOutcome.Cortou or ExperimentOutcome.Inconclusivo)
                    .OrderByDescending(r => r.StartedAt)
                    .FirstOrDefault();
                string? text = lastRun == null ? null
                    : ExperimentOutcomeEvaluator.Evaluate(lastRun, events, now).Text;
                string context = ShutdownContext.Describe(
                    ShutdownContext.Analyze(events, now));
                return (found, pat, text, context);
            });
            if (_closed) return; // janela fechou durante a leitura
            GuidedDiagnosisList.ItemsSource = findings;
            GuidedDiagnosisSummary.Text = (findings.Count == 0
                ? GuidedDiagnosis.NoEvidenceText()
                : $"{PluralText.Count(findings.Count, "indício encontrado", "indícios encontrados")}, do mais importante para o menos. " +
                  "Comece pelo primeiro e mude uma coisa de cada vez.")
                + (contextText.Length == 0 ? "" : " " + contextText)
                + (verdict == null ? "" : " Pós-intervenção: " + verdict);
            string historySummary = GuidedDiagnosis.HistorySummary(findings, pattern);
            if (GuidedDiagnosis.ShouldRecordHistory(
                    History.QuerySafe(take: HistoryStore.MaxEvents),
                    historySummary, DateTimeOffset.UtcNow))
                History.RecordSafe("diagnostico", GuidedDiagnosis.HistoryTitle,
                    historySummary,
                    findings.Count > 0 && findings[0].Priority <= 1 ? "aviso" : "info",
                    new Dictionary<string, double>
                    {
                        ["episodios"] = pattern.EpisodeCount,
                        ["max24h"] = pattern.MaxIn24Hours,
                        ["ultimos7d"] = pattern.Last7Days,
                    });
            AnnounceTerminal(GuidedDiagnosisSummary.Text);
        }
        catch (Exception ex)
        {
            AppLog.Warn("diagnostico", "Falha no diagnóstico guiado.", ex);
            if (_closed) return;
            GuidedDiagnosisSummary.Text = "Não foi possível ler o registro do Windows agora.";
            AnnounceTerminal(GuidedDiagnosisSummary.Text);
        }
        finally
        {
            _diagnosisRunning = false;
            if (!_closed)
            {
                SetDiagnosisTrioEnabled(true);
                EnableRestoringFocus(BtnGuidedDiagnosis);
            }
        }
    }

    private bool _powerAuditBusy;

    private async void BtnPowerAudit_Click(object sender, RoutedEventArgs e)
    {
        if (DiagnosisTrioBusy) return;
        _powerAuditBusy = true;
        SetDiagnosisTrioEnabled(false);
        GuidedDiagnosisList.ItemsSource = null;
        GuidedDiagnosisSummary.Text = "Auditando a energia (somente leitura)…";
        AnnounceImmediate(GuidedDiagnosisSummary.Text);
        try
        {
            string text = await Task.Run(
                () => PowerAudit.DescribeText(PowerAudit.Read()));
            if (_closed) return; // janela fechou durante a auditoria
            GuidedDiagnosisSummary.Text = text;
            AnnounceTerminal("Auditoria de energia concluída, somente leitura.");
        }
        catch (Exception ex)
        {
            AppLog.Warn("energia", "Falha na auditoria de energia.", ex);
            if (_closed) return;
            GuidedDiagnosisSummary.Text =
                "Não foi possível auditar a energia agora; nada foi alterado.";
            AnnounceTerminal(GuidedDiagnosisSummary.Text);
        }
        finally
        {
            _powerAuditBusy = false;
            if (!_closed)
            {
                SetDiagnosisTrioEnabled(true);
                EnableRestoringFocus(BtnPowerAudit);
            }
        }
    }

    private bool _crashEvidenceBusy;

    private async void BtnCrashEvidence_Click(object sender, RoutedEventArgs e)
    {
        if (DiagnosisTrioBusy) return;
        _crashEvidenceBusy = true;
        SetDiagnosisTrioEnabled(false);
        GuidedDiagnosisList.ItemsSource = null;
        GuidedDiagnosisSummary.Text =
            "Verificando a prontidão de evidência de tela azul (somente leitura)…";
        AnnounceImmediate(GuidedDiagnosisSummary.Text);
        try
        {
            string text = await Task.Run(
                () => CrashEvidenceAudit.DescribeText(CrashEvidenceAudit.Read()));
            if (_closed) return; // janela fechou durante a verificacao
            GuidedDiagnosisSummary.Text = text;
            AnnounceTerminal(
                "Prontidão de evidência de tela azul verificada, somente leitura.");
        }
        catch (Exception ex)
        {
            AppLog.Warn("evidencia", "Falha na auditoria de evidência.", ex);
            if (_closed) return;
            GuidedDiagnosisSummary.Text =
                "Não foi possível verificar a evidência de tela azul agora; nada foi alterado.";
            AnnounceTerminal(GuidedDiagnosisSummary.Text);
        }
        finally
        {
            _crashEvidenceBusy = false;
            if (!_closed)
            {
                SetDiagnosisTrioEnabled(true);
                EnableRestoringFocus(BtnCrashEvidence);
            }
        }
    }

    private bool _powerBusy;
    private bool _episodePackBusy;

    private void RefreshPowerExperiment()
    {
        PowerExperimentList.ItemsSource =
            PowerExperimentPresentation.Rows(_settings.PowerExperiments);
        PowerExperimentSummary.Text =
            PowerExperimentPresentation.Summary(_settings.PowerExperiments);
        bool hasNext = PowerExperiment.NextStep(_settings.PowerExperiments) != null
            && !_powerBusy;
        // SetEnabledKeepingFocus: desabilitar direto o botão focado
        // (último passo ou bloqueio) perdia o foco de teclado.
        var powerButtons = new[]
        {
            BtnPowerStart, BtnPowerCut, BtnPowerStable,
            BtnPowerInconclusive, BtnPowerBlocked,
        };
        foreach (var button in powerButtons)
            SetEnabledKeepingFocus(button, hasNext);
        if (!hasNext && !_powerBusy
            && powerButtons.Any(b => _focusToRestore.Contains(b)))
        {
            // Checklist terminado/bloqueado: os cinco botões ficam
            // desabilitados de vez e o foco do botão clicado não
            // tinha destino. Vai para a nota, sempre editável.
            foreach (var button in powerButtons)
                _focusToRestore.Remove(button);
            PowerExperimentNote.Focus();
        }
    }

    private async void BtnPowerStart_Click(object sender, RoutedEventArgs e) => await RecordPowerExperimentAsync(ExperimentOutcome.EmTeste);

    private async void BtnPowerCut_Click(object sender, RoutedEventArgs e) => await RecordPowerExperimentAsync(ExperimentOutcome.Cortou);

    private async void BtnPowerStable_Click(object sender, RoutedEventArgs e) => await RecordPowerExperimentAsync(ExperimentOutcome.Estavel);

    private async void BtnPowerInconclusive_Click(object sender, RoutedEventArgs e) => await RecordPowerExperimentAsync(ExperimentOutcome.Inconclusivo);

    private async void BtnPowerBlocked_Click(object sender, RoutedEventArgs e) => await RecordPowerExperimentAsync(ExperimentOutcome.BloqueadoSeguranca);

    private async Task RecordPowerExperimentAsync(ExperimentOutcome outcome)
    {
        // Guarda de ocupação: clique/Enter repetido durante a leitura
        // do registro duplicava o desfecho e podia sobrepor um bloqueio
        // de segurança com o segundo clique.
        if (_powerBusy) return;
        PowerExperimentStep? step = PowerExperiment.NextStep(_settings.PowerExperiments);
        if (step == null) return;
        _powerBusy = true;
        RefreshPowerExperiment();
        try
        {
            await RecordPowerExperimentCoreAsync(step, outcome);
        }
        catch (Exception ex)
        {
            // Os 5 handlers delegam para cá: sem esta contenção, falha fora
            // dos catches internos caía no handler global e o usuário não
            // recebia retorno nenhum do clique.
            AppLog.Warn("diagnostico", "Falha ao registrar o checklist de energia.", ex);
            AnnounceTerminal(
                "Não foi possível registrar o checklist de energia. " +
                "Confira e tente de novo.");
        }
        finally
        {
            _powerBusy = false;
            RefreshPowerExperiment();
        }
    }

    private async Task RecordPowerExperimentCoreAsync(
        PowerExperimentStep step, ExperimentOutcome outcome)
    {
        DateTimeOffset now = DateTimeOffset.Now;
        // Início do teste em andamento é preservado ao registrar o desfecho.
        DateTimeOffset started = PowerExperiment.LatestByStep(_settings.PowerExperiments)
            .TryGetValue(step.Id, out PowerExperimentRun? current)
            && current.Outcome == ExperimentOutcome.EmTeste
            ? current.StartedAt : now;
        // -1 = desconhecido: falha de leitura nunca vira zero episódio.
        int episodes = -1;
        try
        {
            episodes = await Task.Run(() => ShutdownPattern.Analyze(
                OcCheck.ShutdownEvents(DateTime.Now.AddDays(-GuidedDiagnosis.DefaultWindowDays)),
                DateTimeOffset.Now).EpisodeCount);
        }
        catch (Exception ex)
        {
            AppLog.Warn("diagnostico",
                "Não foi possível contar episódios para o checklist de energia.", ex);
        }
        if (_closed) return; // janela fechou durante a contagem: nada de Save nem de tela
        var run = new PowerExperimentRun(step.Id, started,
            outcome == ExperimentOutcome.EmTeste ? null : now,
            outcome, PowerExperiment.SanitizeNote(PowerExperimentNote.Text), episodes);
        var previous = _settings.PowerExperiments;
        _settings.PowerExperiments = PowerExperiment.Sanitize(
            _settings.PowerExperiments.Append(run), now);
        try { _settings.Save(); }
        catch (Exception ex)
        {
            // Salvamento falho não é sucesso: reverte a memória, mantém
            // a nota digitada e não grava histórico de registro que
            // sumiria ao fechar.
            AppLog.Warn("config", "Não foi possível salvar o checklist de energia.", ex);
            _settings.PowerExperiments = previous;
            RefreshPowerExperiment();
            AnnounceTerminal(
                "Não foi possível salvar o checklist de energia. " +
                "O registro não foi gravado; a nota foi mantida para tentar de novo.");
            return;
        }
        PowerExperimentNote.Text = "";
        RefreshPowerExperiment();
        string severity = outcome switch
        {
            ExperimentOutcome.Cortou or ExperimentOutcome.BloqueadoSeguranca => "aviso",
            ExperimentOutcome.Estavel => "sucesso",
            _ => "info",
        };
        History.RecordSafe("diagnostico", $"Experimento de energia: {step.Title}",
            PowerExperimentPresentation.HistorySummary(step, run), severity,
            episodes >= 0
                ? new Dictionary<string, double> { ["episodiosAntes"] = episodes }
                : null);
        AnnounceTerminal(
            $"Checklist de energia: {step.Title}, {PowerExperiment.OutcomeText(outcome)}.");
    }


    private async void BtnEpisodePack_Click(object sender, RoutedEventArgs e)
    {
        if (_episodePackBusy) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Texto (*.txt)|*.txt",
            FileName = "resumo-episodio-reset-explode.txt",
        };
        if (dlg.ShowDialog(this) != true) return;
        _episodePackBusy = true;
        DisableKeepingFocus(BtnEpisodePack);
        try
        {
            string pack = await BuildEpisodePackAsync();
            if (_closed) return; // janela fechou durante a montagem: exportacao abandonada
            await Task.Run(() => AtomicFile.WriteText(dlg.FileName, pack));
            if (_closed) return;
            History.RecordSafe("relatorio", "Resumo do episódio exportado",
                "Pacote de suporte anonimizado do episódio de desligamento exportado.",
                "info");
            AnnounceTerminal("Resumo do episódio exportado.");
        }
        catch (Exception ex)
        {
            AppLog.Warn("diagnostico", "Falha ao exportar resumo do episódio.", ex);
            if (_closed) return;
            AnnounceTerminal("Não foi possível exportar o resumo do episódio.");
        }
        finally
        {
            _episodePackBusy = false;
            if (!_closed) EnableRestoringFocus(BtnEpisodePack);
        }
    }

    /// <summary>Monta o pacote de suporte do episódio (usado pelo
    /// botão da página de overclock e pelo pacote "tudo de uma vez"
    /// da página Relatório). Snapshot das listas vivas aqui, na
    /// thread da tela; a montagem roda em segundo plano.</summary>
    private async Task<string> BuildEpisodePackAsync()
    {
        SensorSample[] sessionSamples = _session.Samples.ToArray();
        SessionMarker[] sessionMarkers = _session.Markers.ToArray();
        return await Task.Run(() =>
        {
            var events = OcCheck.ShutdownEvents(
                DateTime.Now.AddDays(-GuidedDiagnosis.DefaultWindowDays));
            DateTimeOffset now = DateTimeOffset.Now;
            return EpisodeSupportPack.Build(
                GuidedDiagnosis.Analyze(events, now),
                ShutdownPattern.Analyze(events, now),
                _settings.PowerExperiments,
                sessionSamples.Length > 0
                    ? SessionEpisodeAnalysis.Analyze(sessionSamples) : null,
                now,
                SessionMarkerCorrelation.Correlate(
                    sessionSamples, sessionMarkers),
                EpisodeTimeline.Build(events,
                    _settings.PowerExperiments, sessionMarkers, now),
                ShutdownContext.Analyze(events, now),
                PowerAudit.Read(),
                CrashEvidenceAudit.Read());
        });
    }

    private bool _ocRunning;
    private bool _ocLoadOrphan;
    private int _ocMilestone;

    private nint OcGpu
    {
        get
        {
            if (_gpus.Count <= 0)
            {
                return IntPtr.Zero;
            }
            return _gpus[0].NvmlHandle;
        }
    }

    private void InitOc()
    {
        // Contenção: monitoramento e verificação permanecem; aplicar/restaurar
        // potência e clock fica desativado até existir arquitetura segura própria.
        OcPower.IsEnabled = false;
        BtnOcApply.IsEnabled = false;
        DisableKeepingFocus(BtnOcReset);
        SetEnabledKeepingFocus(OcClockPanel, false);
        nint ocGpu = OcGpu;
        OcGpuTitle.Text = OcPresentation.GpuTitle(
            _gpus.Count > 0 ? GameCatalog.ShortGpuName(_gpus[0].Name) : null);
        if (ocGpu == IntPtr.Zero)
        {
            OcGpuState.Text = OcPresentation.NoNvidiaText;
            // #7 DIVERGENTE NOMEADO (especificação remedida; veto do
            // Fiscal 1001 à PR #1266, rodada 2): recolher os controles
            // por fabricante é comportamento, decisão separada — NÃO
            // implementado. Aqui só o texto da linha de estado (a
            // pílula OcGpuState) muda; o painel inteiro segue
            // desenhado, como na base. (O estado exibido depende do
            // handle NVML: PickNvmlHandle devolve Zero também em
            // ambiguidade/falha de enumeração, mesmo com NVIDIA.)
            BtnOcApply.IsEnabled = false;
            OcPower.IsEnabled = false;
        }
        else
        {
            // Controles contidos/desabilitados explicam o porquê já na
            // abertura: o texto só existia no clique de botão desabilitado,
            // que nunca dispara — a página parecia quebrada sem explicação.
            OcGpuResult.Text = OcPresentation.ApplyBlockedText;
            if (Nvml.PowerConstraintsMw(ocGpu) is { } limits
                && GpuInfo.PowerMwPlausivel(limits.Item1) && GpuInfo.PowerMwPlausivel(limits.Item2)
                && limits.Item1 <= limits.Item2)
            {
                OcPower.Minimum = limits.Item1 / 1000.0;
                OcPower.Maximum = limits.Item2 / 1000.0;
            }
            if (Nvml.PowerLimitMw(ocGpu) is { } powerLimit && GpuInfo.PowerMwPlausivel(powerLimit))
            {
                _ocPowerHasReading = true;
                OcPower.Value = Math.Clamp(powerLimit / 1000.0, OcPower.Minimum, OcPower.Maximum);
            }
            uint maxClock = Nvml.MaxClock(ocGpu, 0).GetValueOrDefault(3000u);
            foreach (var (label, cap) in OcPresentation.ClockPresets(maxClock))
                Chip(label, on: cap == null);
            UpdateOcGpuState();
        }
        RefreshPowerExperiment();
        BuildOcGuide();
        UpdateOcHistory();
        _ = UpdateRecentErrorsAsync();
        void Chip(string label, bool on)
        {
            RadioButton radioButton = new RadioButton
            {
                Content = label,
                GroupName = "OcClock",
                Style = (Style)FindResource("Chip"),
                IsChecked = on
            };
            // Painel contido/desativado: chip é só seleção visual até existir
            // arquitetura segura de aplicação; nenhum teto pendente é guardado.
            System.Windows.Automation.AutomationProperties.SetName(
                radioButton, $"{label} (teto de clock)");
            OcClockPanel.Children.Add(radioButton);
        }
    }

    private void UpdateOcGpuState()
    {
        nint ocGpu = OcGpu;
        if (ocGpu == IntPtr.Zero) return;
        OcGpuState.Text = OcPresentation.GpuStateText(
            Nvml.PowerLimitMw(ocGpu), Nvml.PowerDefaultMw(ocGpu),
            null, Nvml.Clock(ocGpu, 0), // teto contido/desativado: nenhum aplicado
            System.Globalization.CultureInfo.CurrentCulture);
    }

    private void OcPower_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OcPowerValue != null)
        {
            OcPowerValue.Text = OcPresentation.PowerValueDisplay(
                OcPower.Value, _ocPowerHasReading,
                System.Globalization.CultureInfo.CurrentCulture);
        }
    }

    private void BtnOcApply_Click(object sender, RoutedEventArgs e) =>
        OcGpuResult.Text = OcPresentation.ApplyBlockedText;

    private void BtnOcReset_Click(object sender, RoutedEventArgs e) =>
        OcGpuResult.Text = OcPresentation.ResetBlockedText;

    private async Task UpdateRecentErrorsAsync()
    {
        // ErrorsSince varre o registro de eventos do Windows: fora
        // da UI — a leitura síncrona travava a janela na abertura
        // da aba e ao fim da verificação (mesmo perfil do P0).
        // Geração (D4 da #1280): chamadas sobrepostas (abertura da
        // aba × fim da verificação) podem terminar fora de ordem;
        // só a mais nova escreve — a antiga não sobrescreve o texto
        // com uma leitura mais velha.
        int gen = ++_recentErrorsGen;
        HardwareErrors errs;
        try { errs = await Task.Run(() => OcCheck.ErrorsSince(DateTime.Now.AddDays(-7.0))); }
        catch (Exception ex)
        {
            AppLog.Warn("oc", "Falha ao ler os erros recentes de hardware.", ex);
            return;
        }
        if (_closed || gen != _recentErrorsGen) return;
        OcRecentErrors.Text = OcPresentation.RecentErrorsText(errs);
    }

    private void UpdateOcHistory()
    {
        var items = OcPresentation.HistoryItems(
            _settings.BenchRecords, System.Globalization.CultureInfo.CurrentCulture);
        OcHistory.ItemsSource = items;
        OcHistoryEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Espera (sem bloquear a janela) as cargas da
    /// verificação encerrarem, sondando a cada 200 ms até 30 s.</summary>
    private static async Task<bool> WaitStoppedAsync(StressTester stress, GpuBurn burn)
    {
        for (int i = 0; i < 150; i++)
        {
            if (OcPresentation.ProbeStopped(stress.Stop, burn.Stop)) return true;
            await Task.Delay(200);
        }
        return OcPresentation.ProbeStopped(stress.Stop, burn.Stop);
    }

    private async void BtnOcCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_ocLoadOrphan)
        {
            OcStatus.Text = "A carga da verificação anterior não encerrou; feche e reabra o programa antes de outro teste.";
            AnnounceImmediate(OcStatus.Text);
            return;
        }
        var ocDecision = BenchGuardRules.Decide(_ocRunning, AnyBenchRunning || _netRunning, TestRunning);
        if (ocDecision == BenchStartDecision.CancelOwn)
        {
            _ocCts?.Cancel();
            AnnounceImmediate("Cancelando a verificação de estabilidade…");
            return;
        }
        if (ocDecision == BenchStartDecision.Blocked)
        {
            OcStatus.Text = "Termine o outro teste antes.";
            AnnounceImmediate(OcStatus.Text);
            return;
        }
        var (cpu, gpu) = OcPresentation.TargetSelection(CheckedTag(OcTargetPanel) ?? "cpu");
        TimeSpan duration = TimeSpan.FromMinutes(
            OcPresentation.DurationMinutes(CheckedTag(OcDurPanel)));
        string label = OcPresentation.NormalizeLabel(OcLabel.Text);
        var cts = _ocCts = new CancellationTokenSource();
        CancellationToken ct = cts.Token;
        _ocRunning = true;
        bool gpuScenePaused = false;
        _ocMilestone = 0;
        SetActionState(BtnOcCheck, true, "Iniciar verificação", "Iniciar verificação de estabilidade", "Cancelar", "Cancelar verificação de estabilidade");
        AnnounceImmediate("Verificação de estabilidade iniciada. O botão agora cancela a verificação.");
        BtnOcCheck.Style = (Style)FindResource("OutlineButton");
        OcVerdictCard.Visibility = Visibility.Collapsed;
        SetEnabledKeepingFocus(OcTargetPanel, false); SetEnabledKeepingFocus(OcDurPanel, false);
        DateTime start = DateTime.Now; // janela dos erros de hardware
        long startTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        double? cpuScore = null;
        double? gpuScore = null;
        var stats = new OcRunStats();
        string? fail = null;
        StressTester stress = new StressTester();
        GpuBurn burn = new GpuBurn();
        try
        {
            if (cpu)
            {
                OcStatus.Text = "Medindo a nota da CPU (render multi-core)…";
                BenchResult benchResult = await Task.Run(() => _bench.Run(Environment.ProcessorCount, TimeSpan.Zero, ct), ct);
                if (!ct.IsCancellationRequested)
                {
                    cpuScore = benchResult.Score;
                }
            }
            if (gpu && !ct.IsCancellationRequested)
            {
                OcStatus.Text = "Medindo a nota da GPU (cena de jogo, 30 s)…";
                GpuGameBench gb = new GpuGameBench
                {
                    Duration = TimeSpan.FromSeconds(30.0),
                    AdapterName = OcPresentation.AdapterName(_gpus.Count > 0 ? _gpus[0].Name : null)
                };
                BeginSensorPause();
                gpuScenePaused = true;
                using (ct.Register(gb.Cancel))
                {
                    GpuGameResult? gpuGameResult = await Task.Factory.StartNew((Func<GpuGameResult?>)gb.Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                    if (gpuGameResult != null)
                    {
                        gpuScore = gpuGameResult.Score;
                    }
                    else if (!gb.Cancelled)
                    {
                        fail = OcPresentation.GpuSceneFailure(gb.Error);
                    }
                }
                EndSensorPause();
                gpuScenePaused = false;
            }
            if (fail == null && !ct.IsCancellationRequested)
            {
                if (cpu)
                {
                    stress.Start(cpu: true, ram: true);
                }
                if (gpu)
                {
                    burn.Start(new GpuBurnSettings
                    {
                        Width = 1920,
                        Height = 1080,
                        Msaa = 4,
                        Shells = 128,
                        Iterations = 48,
                        AdapterName = OcPresentation.AdapterName(_gpus.Count > 0 ? _gpus[0].Name : null)
                    });
                }
                // Mesma supervisão do stress: leitura velha (atualização
                // dos sensores falhou) conta como ausência, e sensor que
                // existia e sumiu além da carência torna o veredito
                // inconclusivo em vez de "estável" com sensor congelado.
                // Watchdog fora da janela, como no stress: UI travada
                // não deixa a carga da verificação sem supervisão.
                using var ocWatchdog = new StressWatchdog();
                ocWatchdog.Arm(() => { stress.SignalStop(); burn.SignalStop(); });
                var supervisor = new StressSupervisor();
                long ocStartNow = Stopwatch.GetTimestamp();
                supervisor.Reset(cpu && SupervisedCpuTemp(ocStartNow) != null,
                                 gpu && SupervisedGpuTemp(ocStartNow) != null);
                Stopwatch sw = Stopwatch.StartNew();
                while (sw.Elapsed < duration && !ct.IsCancellationRequested)
                {
                    await Task.Delay(1000);
                    bool stale = _sensorRefreshFailed;
                    long ocNow = Stopwatch.GetTimestamp();
                    float? cpuTemperature = StressRules.EffectiveTemp(SupervisedCpuTemp(ocNow), stale);
                    float? num = StressRules.EffectiveTemp(SupervisedGpuTemp(ocNow), stale);
                    var (cpuMissing, gpuMissing) = supervisor.Observe(
                        cpuTemperature, num, Stopwatch.GetTimestamp());
                    stats.Add(cpu, gpu, cpuTemperature, num,
                              stale ? null : _monitor.CpuPower,
                              stale ? null : MainGpuPower());
                    // Erros de hardware só são lidos a cada 5 s (registro de eventos é caro).
                    HardwareErrors? hardwareErrors = OcPresentation.ShouldPollHardware(sw.Elapsed)
                        ? await Task.Run(() => OcCheck.ErrorsSince(start)) : null;
                    // Decisão antes do cosmético: exceção no texto de
                    // progresso não pode pular a avaliação de falha.
                    fail = OcStabilityRules.EvaluateFailure(
                        cpu, gpu, cpuTemperature, num, stress.MemoryErrors,
                        burn.Running, burn.Error, hardwareErrors,
                        stress.RamAllocationFailed, cpuMissing, gpuMissing);
                    ocWatchdog.Heartbeat();
                    string? ocWatchdogReason = ocWatchdog.TakePendingReason();
                    if (ocWatchdogReason != null) fail ??= ocWatchdogReason;
                    if (fail != null) break;
                    OcProgress.Value = AccessibleProgress.Percent(OcPresentation.ProgressRatio(sw.Elapsed, duration));
                    AnnounceProgress("Verificação de estabilidade", OcPresentation.ProgressRatio(sw.Elapsed, duration), ref _ocMilestone);
                    OcStatus.Text = OcPresentation.StressStatus(cpu, gpu, sw.Elapsed, duration,
                        stats.MaxCpu, stats.MaxGpu,
                        System.Globalization.CultureInfo.CurrentCulture);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            // Sem catch genérico, a exceção escapava do manipulador e a
            // frente ficava presa (botão em CANCELAR, painéis travados).
            AppLog.Warn("oc", "Verificação de estabilidade falhou.", ex);
            fail ??= UserErrorText.From(ex);
        }
        finally
        {
            if (gpuScenePaused) EndSensorPause();
        }
        // Parada aguardada sem travar a janela e ANTES do veredito:
        // ignorar o retorno liberava os controles (e outro teste)
        // com carga órfã ainda rodando. Stop() só sonda; aqui espera.
        bool ocStopped = await WaitStoppedAsync(stress, burn);
        if (!ocStopped)
        {
            AppLog.Warn("oc", "Carga da verificação de estabilidade não encerrou no prazo de espera.");
            fail ??= "A carga da verificação não encerrou no prazo; feche e reabra o programa antes de outro teste.";
        }
        if (_closed) return; // janela fechou: a carga ja foi parada e aguardada; nada de veredito nem de tela
        bool ocCancelled = ct.IsCancellationRequested;
        cts.Dispose(); if (_ocCts == cts) _ocCts = null;
        _ocLoadOrphan = BenchGuardRules.OcStillRunningAfterStop(ocStopped);
        _ocRunning = _ocLoadOrphan;
        SetActionState(BtnOcCheck, false, "Iniciar verificação", "Iniciar verificação de estabilidade", "Cancelar", "Cancelar verificação de estabilidade");
        BtnOcCheck.Style = (Style)FindResource("PrimaryButton");
        SetEnabledKeepingFocus(OcTargetPanel, !_ocLoadOrphan); SetEnabledKeepingFocus(OcDurPanel, !_ocLoadOrphan);
        OcProgress.Value = AccessibleProgress.Percent(0.0);
        if (ocCancelled && fail == null)
        {
            OcStatus.Text = "Verificação cancelada.";
            AnnounceTerminal("Verificação de estabilidade cancelada.");
            return;
        }
        HardwareErrors hardwareErrors2;
        try { hardwareErrors2 = await Task.Run(() => OcCheck.ErrorsSince(start)); }
        catch (Exception ex)
        {
            AppLog.Warn("oc", "Falha ao ler erros de hardware após a verificação.", ex);
            hardwareErrors2 = new HardwareErrors(0, 0, null, UserErrorText.From(ex));
        }
        if (_closed) return; // janela fechou durante a leitura final de erros
        if (fail == null)
            fail = OcStabilityRules.HardwareFailure(hardwareErrors2);
        bool flag4 = fail == null;
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        OcStatus.Text = OcPresentation.CompletedText(
            System.Diagnostics.Stopwatch.GetElapsedTime(startTimestamp), culture);
        OcVerdict.Text = OcPresentation.VerdictTitle(flag4);
        // Pílula do veredito tingida pelo desfecho (apresentação):
        // estável = ok; instável = erro desenhado, não texto puro.
        OcVerdictPill.Style = (Style)FindResource(flag4 ? "StatePillOk" : "StatePillError");
        OcVerdictDot.Style = (Style)FindResource(flag4 ? "StatePillDotOk" : "StatePillDotError");
        OcVerdictPillText.Text = flag4 ? "Estável" : "Instável";
        OcVerdictWhy.Text = OcPresentation.VerdictWhy(flag4, duration, fail, culture);
        // Aprovado: vidro do estilo (limpa o fundo local); reprovado:
        // cartão invertido, como antes.
        if (flag4) OcVerdictCard.ClearValue(Border.BackgroundProperty);
        else OcVerdictCard.Background = Fg;
        TextBlock ocVerdict = OcVerdict;
        Brush foreground = (OcVerdictWhy.Foreground = (flag4 ? Fg : Ink));
        ocVerdict.Foreground = foreground;
        OcResult.ItemsSource = OcPresentation.ResultRows(label, cpuScore, gpuScore,
            stats.MaxCpu, stats.MaxGpu, stats.AvgCpuW, stats.AvgGpuW,
            hardwareErrors2, culture);
        OcResult.Foreground = (flag4 ? Fg : Ink);
        OcVerdictCard.Visibility = Visibility.Visible;
        AnnounceTerminal(OcVerdict.Text + " " + OcVerdictWhy.Text);
        string summary = OcPresentation.Summary(flag4, label, cpuScore, gpuScore, culture);
        _settings.BenchRecords.Insert(0, new BenchRecord(
            DateTime.Now, "oc", OcPresentation.RecordScore(flag4), summary));
        History.RecordSafe("diagnostico", "Verificador de estabilidade", summary,
                           OcPresentation.HistoryOutcome(flag4));
        _settings.Save();
        UpdateOcHistory();
        _ = UpdateRecentErrorsAsync();
    }

    private void BuildOcGuide()
    {
        var (maker, model) = OcCheck.Motherboard();
        var guide = OcGuideBuilder.Build(maker, model, _cpuName, GameCatalog.ShortCpuName(_cpuName));
        OcGuideTitle.Text = guide.Title;
        OcGuideIntro.Text = guide.Intro;
        OcGuide.ItemsSource = guide.Steps;
    }
}


