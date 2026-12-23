using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Histórico unificado e central de recomendações baseados em eventos locais.</summary>
public partial class MainWindow
{
    private string? _historyCategory;
    private int _journalSequence;
    private Task _journalQueue = Task.CompletedTask;
    private bool _journalCloseReady;
    private bool _journalCloseInProgress;
    private bool _recoveredChecked;
    private volatile bool _journalFailed;

    /// <summary>Sessão recuperada do diário aguardando exportação:
    /// alimenta o estado curto do expansor (SessionPresentation) —
    /// some quando uma gravação nova começa ou a exportação sai.</summary>
    private bool _sessionRecoveredPending;

    private static string JournalPath =>
        Path.Combine(AppSettings.Folder, "sessao-sensores.diario");
    private static string RecoveredJournalPath =>
        Path.Combine(AppSettings.Folder, "sessao-sensores-recuperada.diario");

    private void RefreshHistory(bool anunciar = false)
    {
        IReadOnlyList<HistoryEvent> all = History.QuerySafe(take: HistoryStore.MaxEvents);
        IReadOnlyList<HistoryEvent> shown = HistoryPresentation.Filter(all, _historyCategory);

        CheckRecoveredSession();
        SyncSettingsControls();
        // S4 (item 38 da ficha): o aviso de leitura sai do fim do
        // resumo e ganha bloco desenhado proprio (HistoryWarning);
        // a funcao pura Summary nao muda, so o destino do aviso.
        string? loadWarning = History.LoadWarningSafe;
        HistorySummary.Text = HistoryPresentation.Summary(
            all.Count, shown.Count, _historyCategory, null);
        HistoryWarningText.Text = loadWarning ?? "";
        HistoryWarning.Visibility = loadWarning is { Length: > 0 }
            ? Visibility.Visible : Visibility.Collapsed;
        // So filtro/atualizar explicitos anunciam: abrir a pagina e o
        // meio de uma importacao nao enfileiram resumo obsoleto.
        // O anuncio inclui o aviso de leitura (correcao C3 do Fiscal
        // 1001): na tela o aviso mora no bloco HistoryWarning, mas o
        // texto anunciado preserva a paridade com o comportamento
        // anterior, em que o aviso ia anexado ao resumo.
        if (anunciar) AnnounceTerminal(loadWarning is { Length: > 0 }
            ? HistorySummary.Text + " " + loadWarning
            : HistorySummary.Text);
        HealthTrendResult trend = HealthTrend.Build(all, DateTimeOffset.UtcNow);
        HealthTrendText.Text = trend.Text;
        // S4 (item 16 da ficha): pilula da tendencia tingida pelo tom
        // puro da direcao ja calculada; direcao fora do mapa fica
        // neutra, nunca ganha cor inventada.
        HistoryPillTone trendTone = HistoryPillPresentation.TrendTone(trend.Direction);
        HealthTrendPill.Style = (Style)FindResource(trendTone switch
        {
            HistoryPillTone.Ok => "StatePillOk",
            HistoryPillTone.Warn => "StatePillWarn",
            _ => "StatePillNeutral",
        });
        HealthTrendDot.Style = (Style)FindResource(trendTone switch
        {
            HistoryPillTone.Ok => "StatePillDotOk",
            HistoryPillTone.Warn => "StatePillDotWarn",
            _ => "StatePillDotNeutral",
        });
        HealthTrendPillText.Text = trend.Direction;
        var historyRows = HistoryPresentation.Rows(shown);
        HistoryList.ItemsSource = historyRows;
        // S4 (item 37 da ficha): lista vazia tem estado desenhado,
        // nao fundo vazio sem explicacao.
        HistoryEmpty.Visibility = historyRows.Count == 0
            ? Visibility.Visible : Visibility.Collapsed;
        // Texto por estado (correcao C1 do Fiscal 1001): historico
        // vazio de verdade e filtro sem eventos sao estados
        // diferentes; o bloco nao afirma "nenhum evento registrado"
        // quando so a categoria filtrada esta vazia.
        HistoryEmptyText.Text = all.Count == 0
            ? "Nenhum evento registrado ainda. Benchmarks, relatórios, diagnósticos e verificações passarão a aparecer aqui."
            : "Nenhum evento nesta categoria ainda. Troque o filtro acima para ver os demais eventos do histórico.";
        var recomendacoes = RecommendationEngine.Build(
            all, powerRuns: _settings.PowerExperiments);
        RecommendationList.ItemsSource = recomendacoes;
        RecommendationEmpty.Visibility = recomendacoes.Count == 0
            ? Visibility.Visible : Visibility.Collapsed;
        var comparacoes = HistoryPresentation.ComparisonRows(
            HistoryComparison.CompareAll(all, DateTimeOffset.UtcNow));
        ComparisonList.ItemsSource = comparacoes;
        ComparisonEmpty.Visibility = comparacoes.Count == 0
            ? Visibility.Visible : Visibility.Collapsed;
        RefreshSessionStatus();
    }

    /// <summary>
    /// Estado da sessão relido ao abrir Sensores (onde a gravação
    /// mora desde a Interface 19) e junto do Histórico: abrir a
    /// página com a Sentinela gravando mostrava "Nenhuma sessão
    /// gravada ainda." até o próximo tick de sensores — ausência
    /// afirmada antes da leitura do estado real. Os botões também
    /// se acertam aqui, não só no tick.
    /// </summary>
    private void RefreshSessionStatus()
    {
        UpdateSessionButtons();
        if (_session.IsRecording) UpdateSessionStatus();
        else if (_session.Samples.Count > 0)
            SessionStatus.Text =
                $"Sessão parada: {PluralText.Count(_session.Samples.Count, "amostra", "amostras")}, " +
                $"{PluralText.Count(_session.Markers.Count, "marcador", "marcadores")} — exporte o CSV ou grave outra.";
        else
            SessionStatus.Text = "Nenhuma sessão gravada ainda.";
        UpdateSessionShortStatus();
    }

    /// <summary>
    /// Estado curto do cabeçalho do expansor da sessão (spec de
    /// Sensores do zero, §6): a função pura SessionPresentation sobre o
    /// estado real, relida nos mesmos pontos que acertam o texto longo
    /// e os botões — o cabeçalho nunca afirma um estado que o corpo
    /// desmente.
    /// </summary>
    private void UpdateSessionShortStatus()
    {
        TimeSpan elapsed = _session.StartedAt is { } started
            ? DateTimeOffset.Now - started
            : TimeSpan.Zero;
        SessionShortStatus.Text = SessionPresentation.ShortText(
            _session.IsRecording, elapsed, _sessionRecoveredPending,
            _session.Samples.Count);
    }

    /// <summary>Abrir/fechar o expansor reacerta o botão GRAVAR: ele
    /// só é o primário com o expansor aberto (spec §6).</summary>
    private void SessionExpander_Click(object sender, RoutedEventArgs e) =>
        UpdateSessionButtons();

    private void HistoryFilter_Checked(object sender, RoutedEventArgs e)
    {
        string? tag = (sender as FrameworkElement)?.Tag as string;
        _historyCategory = string.IsNullOrWhiteSpace(tag) ? null : tag;
        // O item "Todos" nasce marcado no segmentado e o Checked
        // dispara ainda durante o InitializeComponent, antes de a
        // pagina existir inteira: nesse disparo so a categoria fica
        // registrada e a atualizacao visual acontece na abertura da
        // pagina (RefreshHistory pelo PageOpenAction.History).
        if (IsLoaded) RefreshHistory(anunciar: true);
    }

    private void BtnHistoryRefresh_Click(object sender, RoutedEventArgs e) => RefreshHistory(anunciar: true);

    private void BtnHistoryExport_Click(object sender, RoutedEventArgs e)
    {
        string? json = History.ExportJsonSafe();
        if (json == null)
        {
            HistorySummary.Text = "Não foi possível exportar o histórico.";
            AnnounceTerminal(HistorySummary.Text);
            return;
        }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar histórico",
            Filter = "Histórico JSON (*.json)|*.json",
            DefaultExt = ".json",
            FileName = "reset-explode-historico.json",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            AtomicFile.WriteText(dlg.FileName, json);
            HistorySummary.Text = "Histórico exportado para o arquivo escolhido.";
            AnnounceTerminal(HistorySummary.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("historico", "Falha ao exportar o histórico.", ex);
            HistorySummary.Text = "Não foi possível gravar o arquivo do histórico: " + UserErrorText.From(ex);
            AnnounceTerminal(HistorySummary.Text);
        }
    }

    private void BtnHistoryImport_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importar histórico",
            Filter = "Histórico JSON (*.json)|*.json",
            DefaultExt = ".json",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != true) return;

        HistoryStore.ImportPreview? preview;
        try
        {
            var info = new FileInfo(dlg.FileName);
            if (info.Length > HistoryStore.MaxImportChars)
            {
                HistorySummary.Text = "O arquivo de histórico é grande demais.";
                AnnounceTerminal(HistorySummary.Text);
                return;
            }
            if (!History.TryPreviewImportSafe(
                    File.ReadAllText(dlg.FileName), out preview, out string error) ||
                preview == null)
            {
                HistorySummary.Text = error;
                AnnounceTerminal(HistorySummary.Text);
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("historico", "Não foi possível ler o arquivo de histórico.", ex);
            HistorySummary.Text = "Não foi possível ler o arquivo de histórico: " + UserErrorText.From(ex);
            AnnounceTerminal(HistorySummary.Text);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(this,
            $"Mesclar este histórico com o atual?\n\n" +
            $"{PluralText.Count(preview.NewCount, "evento novo", "eventos novos")}, {PluralText.Count(preview.DuplicateCount, "duplicado", "duplicados")} " +
            $"e {PluralText.Count(preview.RejectedCount, "rejeitado", "rejeitados")}." +
            (preview.NotRetainedCount > 0
                ? $"\n{PluralText.Count(preview.NotRetainedCount, "evento novo não entra", "eventos novos não entram")} pelo teto de 1.000 (são mais antigos que os locais)."
                : "") +
            (preview.EvictedLocalCount > 0
                ? $"\n{PluralText.Count(preview.EvictedLocalCount, "evento local mais antigo sai", "eventos locais mais antigos saem")} pelo teto de 1.000."
                : "") +
            "\n\n" +
            "Eventos locais existentes vencem duplicados. O histórico mantém " +
            "no máximo 1.000 eventos, os mais recentes.",
            "RESET EXPLODE · Importar histórico",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes) return;

        if (!History.ApplyImportSafe(preview, out var result, out string applyError) ||
            result == null)
        {
            HistorySummary.Text = applyError;
            AnnounceTerminal(HistorySummary.Text);
            return;
        }
        RefreshHistory();
        HistorySummary.Text =
            $"Histórico importado: {PluralText.Count(result.Added, "evento novo", "eventos novos")}, " +
            $"{PluralText.Count(result.Duplicates, "duplicado", "duplicados")}, {PluralText.Count(result.Rejected, "rejeitado", "rejeitados")}" +
            (result.NotRetained > 0
                ? $", {PluralText.Count(result.NotRetained, "novo fora do teto", "novos fora do teto")}" : "") +
            (result.EvictedLocal > 0
                ? $", {PluralText.Count(result.EvictedLocal, "local antigo removido pelo teto", "locais antigos removidos pelo teto")}" : "") +
            $". Total local: {result.Total}.";
        AnnounceTerminal(HistorySummary.Text);
    }

    private void BtnReportCompare_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Comparar com relatório de outro PC",
            Filter = "Relatório JSON (*.json)|*.json",
            DefaultExt = ".json",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dlg.FileName).Length > ReportComparison.MaxJsonChars)
            {
                ReportCompareSummary.Text = "O arquivo é grande demais para um relatório.";
                AnnounceTerminal(ReportCompareSummary.Text);
                return;
            }
            ImportedReport? other = ReportComparison.Parse(
                File.ReadAllText(dlg.FileName), out string error);
            if (other == null)
            {
                ReportCompareSummary.Text = error;
                AnnounceTerminal(ReportCompareSummary.Text);
                return;
            }
            IReadOnlyList<HistoryEvent> all = History.QuerySafe(take: HistoryStore.MaxEvents);
            var rows = ReportComparison.Compare(
                HistoryComparison.LatestByKey(all, DateTimeOffset.UtcNow), other);
            ReportCompareList.ItemsSource = ReportComparison.Rows(rows);
            int paired = rows.Count(r => r.Local != null && r.Other != null);
            ReportCompareSummary.Text =
                $"{ReportComparison.OriginText(other)}: " +
                $"{PluralText.Count(paired, "métrica comparada", "métricas comparadas")} com este PC, " +
                $"{rows.Count - paired} sem par. Nada foi mesclado no seu histórico.";
            AnnounceTerminal(ReportCompareSummary.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("historico", "Não foi possível ler o relatório para comparar.", ex);
            ReportCompareSummary.Text = "Não foi possível ler o arquivo do relatório: " + UserErrorText.From(ex);
            AnnounceTerminal(ReportCompareSummary.Text);
        }
    }

    private void BtnSettingsExport_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar preferências",
            Filter = "Preferências JSON (*.json)|*.json",
            DefaultExt = ".json",
            FileName = "reset-explode-preferencias.json",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            AtomicFile.WriteText(dlg.FileName,
                SettingsTransfer.Export(_settings, out int omittedProfiles));
            SettingsTransferStatus.Visibility = Visibility.Visible;
            SettingsTransferStatus.Text =
                "Preferências exportadas sem chave da API, backups, caminhos ou comandos." +
                (omittedProfiles > 0
                    ? $" Atenção: {PluralText.Count(omittedProfiles, "perfil de jogo ficou", "perfis de jogo ficaram")} fora do arquivo pelo limite de {SettingsTransfer.MaxProfiles} perfis por exportação."
                    : "");
            AnnounceTerminal(SettingsTransferStatus.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("config", "Não foi possível exportar as preferências.", ex);
            SettingsTransferStatus.Visibility = Visibility.Visible;
            SettingsTransferStatus.Text = "Não foi possível gravar o arquivo de preferências: " + UserErrorText.From(ex);
            AnnounceTerminal(SettingsTransferStatus.Text);
        }
    }

    private void BtnSettingsImport_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importar preferências",
            Filter = "Preferências JSON (*.json)|*.json",
            DefaultExt = ".json",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != true) return;

        SettingsTransfer.Parsed? parsed;
        try
        {
            var info = new FileInfo(dlg.FileName);
            if (info.Length > SettingsTransfer.MaxJsonChars)
            {
                SettingsTransferStatus.Visibility = Visibility.Visible;
                SettingsTransferStatus.Text = "O arquivo de preferências é grande demais.";
                AnnounceTerminal(SettingsTransferStatus.Text);
                return;
            }
            if (!SettingsTransfer.TryParse(File.ReadAllText(dlg.FileName), out parsed, out string error) ||
                parsed == null)
            {
                SettingsTransferStatus.Visibility = Visibility.Visible;
                SettingsTransferStatus.Text = error;
                AnnounceTerminal(SettingsTransferStatus.Text);
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("config", "Não foi possível ler o arquivo de preferências.", ex);
            SettingsTransferStatus.Visibility = Visibility.Visible;
            SettingsTransferStatus.Text = "Não foi possível ler o arquivo de preferências: " + UserErrorText.From(ex);
            AnnounceTerminal(SettingsTransferStatus.Text);
            return;
        }

        MessageBoxResult choice = MessageBox.Show(this,
            $"Importar tema, alertas, overlay e {PluralText.Count(parsed.ProfileCount, "perfil", "perfis")} de jogo?\n\n" +
            "SIM: mesclar com os perfis atuais.\n" +
            "NÃO: substituir os perfis de lojas atuais pelos do arquivo.\n" +
            "CANCELAR: não importar.\n\n" +
            "A chave da API, backups, jogos manuais, executáveis, programas auxiliares " +
            "e argumentos extras locais serão preservados.",
            "RESET EXPLODE · Importar preferências",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (choice == MessageBoxResult.Cancel) return;

        Action undo = parsed.ApplyTo(_settings, replaceProfiles: choice == MessageBoxResult.No,
            out int omittedProfiles);
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            undo();
            AppLog.Warn("config", "Não foi possível salvar as preferências importadas.", ex);
            RefreshImportedSettings();
            SettingsTransferStatus.Visibility = Visibility.Visible;
            SettingsTransferStatus.Text =
                "Não foi possível salvar as preferências importadas; nada foi alterado: " + UserErrorText.From(ex);
            AnnounceTerminal(SettingsTransferStatus.Text);
            return;
        }

        RefreshImportedSettings();
        SettingsTransferStatus.Visibility = Visibility.Visible;
        SettingsTransferStatus.Text =
            $"Preferências importadas ({PluralText.Count(parsed.ProfileCount, "perfil", "perfis")} de jogo). " +
            (omittedProfiles > 0
                ? $"Atenção: {PluralText.Count(omittedProfiles, "perfil ficou", "perfis ficaram")} " +
                  "de fora pelo limite de 1.000 perfis. "
                : "") +
            "Segredos, backups e campos locais de execução foram preservados.";
        AnnounceTerminal(SettingsTransferStatus.Text);
    }

    /// <summary>Reaplica tema, alertas, overlay e perfil aberto após importar/desfazer.</summary>
    private void RefreshImportedSettings()
    {
        ThemeManager.Apply(_settings.LightTheme);
        UpdateThemeButton();
        _ovShow = null;
        if (_overlayReady)
        {
            foreach (var rb in OvCornerPanel.Children.OfType<RadioButton>())
                rb.IsChecked = (string)rb.Tag == _settings.OverlayCorner;
            foreach (var rb in OvScalePanel.Children.OfType<RadioButton>())
                rb.IsChecked = Math.Abs(
                    UiTagParsing.DoubleOr(rb.Tag as string, -1) - _settings.OverlayScale) < 0.01;
            BuildOverlayPicker();
            ApplyOverlayOptions();
            UpdateOverlay();
        }
        if (_launcherInited && _lg != null)
            LGameList_Changed(LGameList, null!);
        RefreshHistory();
    }

    private void BtnHistoryClear_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(this,
            "Apagar todo o histórico local e as recomendações derivadas dele? " +
            "Isso não apaga configurações nem relatórios já exportados, e não pode ser desfeito.",
            "RESET EXPLODE · Limpar histórico", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes) return;
        bool ok = History.ClearSafe();
        RefreshHistory();
        if (!ok) { HistorySummary.Text = "Não foi possível limpar o histórico."; AnnounceTerminal(HistorySummary.Text); }
    }

    private void ThermalAlerts_Changed(object sender, RoutedEventArgs e)
    {
        _settings.ThermalAlertsEnabled = ChkThermalAlerts.IsChecked == true;
        _settings.MarkUserSet(nameof(AppSettings.ThermalAlertsEnabled));
        _settings.SaveQueued();
        if (!_settings.ThermalAlertsEnabled) { _thermalAlerts.Reset(); _fanAlerts.Reset(); _boardFanAlerts.Reset(); }
        RefreshSettingsPills();
    }

    private void BatteryAlerts_Changed(object sender, RoutedEventArgs e)
    {
        _settings.BatteryAlertsEnabled = ChkBatteryAlerts.IsChecked == true;
        _settings.MarkUserSet(nameof(AppSettings.BatteryAlertsEnabled));
        _settings.SaveQueued();
        if (!_settings.BatteryAlertsEnabled) _batteryAlerts.Reset();
        RefreshSettingsPills();
    }

    private void ResourceAlerts_Changed(object sender, RoutedEventArgs e)
    {
        _settings.ResourceAlertsEnabled = ChkResourceAlerts.IsChecked == true;
        _settings.MarkUserSet(nameof(AppSettings.ResourceAlertsEnabled));
        _settings.SaveQueued();
        if (!_settings.ResourceAlertsEnabled) _resourceAlerts.Reset();
        RefreshSettingsPills();
    }

    private void Sentinel_Changed(object sender, RoutedEventArgs e)
    {
        _settings.SentinelEnabled = ChkSentinel.IsChecked == true;
        _settings.MarkUserSet(nameof(AppSettings.SentinelEnabled));
        _settings.SaveQueued();
        if (_settings.SentinelEnabled) TryAutoArmSentinel();
        else if (_session.IsRecording)
            { SessionStatus.Text = "Sentinela desligada; a gravação atual segue até parar ou encher."; AnnounceTerminal(SessionStatus.Text); }
        RefreshSettingsPills();
    }

    /// <summary>Sincroniza os interruptores dos Ajustes com as
    /// preferências salvas e repinta as pílulas. Antes da
    /// MF-AJUSTES-SINCRONIA, esta sincronização só acontecia dentro
    /// de RefreshHistory: abrir os Ajustes antes do Histórico (ou
    /// sem nunca abrir o Histórico) mostrava os padrões do XAML —
    /// interruptores desligados ao lado das pílulas "Ativo", como no
    /// print do rodízio de 2026-12-22 23:57. Agora a abertura da
    /// página (PageOpenAction.Settings) sincroniza, e o Histórico
    /// reaproveita o mesmo caminho. Atribuir IsChecked por código
    /// não dispara os handlers de Click: nada é salvo nem alternado
    /// aqui, é só leitura das preferências para a tela.</summary>
    private void SyncSettingsControls()
    {
        ChkThermalAlerts.IsChecked = _settings.ThermalAlertsEnabled;
        ChkBatteryAlerts.IsChecked = _settings.BatteryAlertsEnabled;
        ChkResourceAlerts.IsChecked = _settings.ResourceAlertsEnabled;
        ChkSentinel.IsChecked = _settings.SentinelEnabled;
        ChkAutoUpdate.IsChecked = _settings.AutoUpdateEnabled;
        ChkLowMode.IsChecked = _settings.LowModeEnabled;
        RefreshSettingsPills();
    }

    /// <summary>Pílulas de estado das linhas de Ajustes (spec-ajustes-mac
    /// §3/§5.6): "Ativo" de Temperatura/Recursos só aparece com a função
    /// ligada; Sentinela e Modo Low nomeiam o estado atual nos dois
    /// sentidos (verde quando a função está ativa, cinza quando não).
    /// A pílula de bateria do §5.2 (S15 #31 / D-S15-1) lê o sinal
    /// rigoroso cacheado de BatteryInfo: só o desktop PROVADO (0
    /// baterias e sem falha nas duas fontes) mostra "Sem bateria";
    /// desconhecido ou com bateria, fica recolhida — e sem sinal a
    /// primeira chamada dispara a leitura fora da UI, uma vez.</summary>
    private void RefreshSettingsPills()
    {
        PillThermal.Visibility = ChkThermalAlerts.IsChecked == true
            ? Visibility.Visible : Visibility.Collapsed;
        PillResource.Visibility = ChkResourceAlerts.IsChecked == true
            ? Visibility.Visible : Visibility.Collapsed;
        bool sentinel = ChkSentinel.IsChecked == true;
        PillSentinelText.Text = sentinel ? "Ativa" : "Desligada";
        PillSentinel.Style = (Style)FindResource(sentinel ? "StatePillOk" : "StatePillNeutral");
        PillSentinelDot.Style = (Style)FindResource(sentinel ? "StatePillDotOk" : "StatePillDotNeutral");
        bool low = ChkLowMode.IsChecked == true;
        PillLowText.Text = low ? "Modo Low ativo" : "Modo completo ativo";
        PillLow.Style = (Style)FindResource(low ? "StatePillOk" : "StatePillNeutral");
        PillLowDot.Style = (Style)FindResource(low ? "StatePillDotOk" : "StatePillDotNeutral");
        string? batteryPill = BatteryInfo.SettingsBatteryPillText(BatteryInfo.Presence);
        PillBattery.Visibility = batteryPill != null ? Visibility.Visible : Visibility.Collapsed;
        if (batteryPill != null) PillBatteryText.Text = batteryPill;
        if (BatteryInfo.Presence == BatteryPresence.Unknown && !_batteryPresenceLoadStarted)
        {
            _batteryPresenceLoadStarted = true;
            _ = LoadBatteryPresenceAsync();
        }
    }

    /// <summary>Leitura de presença de bateria fora da UI para a
    /// pílula dos Ajustes (S15 #31): BatteryInfo.ReadAsync alimenta o
    /// cache compartilhado; ao concluir, as pílulas repintam. Falha
    /// deixa o sinal desconhecido e a pílula recolhida, sem nova
    /// tentativa nesta sessão.</summary>
    private async Task LoadBatteryPresenceAsync()
    {
        try { await BatteryInfo.ReadAsync(); }
        catch (Exception ex)
        {
            AppLog.Warn("energia", "Falha ao ler a presença de bateria para os Ajustes.", ex);
            return;
        }
        if (_closed) return;
        RefreshSettingsPills();
    }

    /// <summary>Disparo único da leitura de presença (S15 #31).</summary>
    private bool _batteryPresenceLoadStarted;

    /// <summary>
    /// Sentinela opt-in: ao abrir (ou ao ligar o interruptor), arma a
    /// caixa-preta sozinha — exceto se houver sessão recuperada aguardando
    /// exportação, que nunca é apagada por cima.
    /// </summary>
    private void TryAutoArmSentinel()
    {
        CheckRecoveredSession();
        bool recoveredPending = _session.Samples.Count > 0;
        if (!SentinelRules.ShouldAutoArm(
                _settings.SentinelEnabled, _session.IsRecording, recoveredPending))
        {
            if (_settings.SentinelEnabled && recoveredPending && !_session.IsRecording)
                SessionStatus.Text +=
                    " Sentinela aguardando: exporte a sessão recuperada e inicie a gravação.";
            return;
        }
        StartSession(automatic: true);
    }

    // ---------------- gravação de sessão de sensores ----------------

    private void BtnSessionStart_Click(object sender, RoutedEventArgs e) =>
        StartSession(automatic: false);

    private void StartSession(bool automatic)
    {
        bool hadFocus = BtnSessionStart.IsKeyboardFocusWithin;
        DateTimeOffset now = DateTimeOffset.Now;
        _session.Start(now);
        _sessionRecoveredPending = false;
        _journalSequence = 0;
        _journalFailed = false;
        AppLog.ClearWarnOnce("sessao",
            "Falha ao gravar o diário da sessão de sensores; a gravação segue em memória.");
        string id = Guid.NewGuid().ToString("N");
        EnqueueJournal(() =>
        {
            AppSettings.EnsureFolder();
            SessionJournal.WriteLineDurable(
                JournalPath, SessionJournal.StartLine(id, now), append: false);
            // Armar automático nunca apaga evidência recuperada; início
            // manual é decisão da pessoa e limpa a recuperada antiga.
            if (!automatic && File.Exists(RecoveredJournalPath))
                File.Delete(RecoveredJournalPath);
        });
        UpdateSessionButtons();
        UpdateSessionShortStatus();
        if (!automatic && hadFocus) BtnSessionMark.Focus();
        SessionStatus.Text = automatic
            ? "Sentinela gravando sessão de sensores (caixa-preta automática)… use MARCADOR quando algo acontecer."
            : "Gravando sessão de sensores… use MARCADOR quando algo acontecer.";
        AnnounceTerminal(SessionStatus.Text);
    }

    private void BtnSessionMark_Click(object sender, RoutedEventArgs e)
    {
        SessionMarkerKind kind = SelectedMarkerKind();
        int ofKind = _session.Markers.Count(m => m.Kind == kind);
        string label = kind == SessionMarkerKind.Geral
            ? "Marcador " + (_session.Markers.Count + 1)
            : SessionMarkerKinds.Display(kind) + " " + (ofKind + 1);
        if (!_session.Mark(label, DateTimeOffset.Now, kind))
        {
            SessionStatus.Text = "Limite de marcadores atingido nesta sessão.";
            AnnounceTerminal(SessionStatus.Text);
            return;
        }
        SessionMarker marker = _session.Markers[^1];
        EnqueueJournal(() => SessionJournal.WriteLineDurable(
            JournalPath, SessionJournal.MarkerLine(marker), append: true));
        UpdateSessionStatus();
        AnnounceTerminal(
            $"Marcador registrado: {SessionMarkerKinds.Display(kind)} " +
            $"({_session.Markers.Count} no total).");
    }

    private SessionMarkerKind SelectedMarkerKind()
    {
        foreach (RadioButton radio in new[]
                 {
                     RdoMarkerGeral, RdoMarkerInicioCarga, RdoMarkerTravamento,
                     RdoMarkerTelaApagou, RdoMarkerClique,
                 })
            if (radio.IsChecked == true)
                return SessionMarkerKinds.ParseToken(radio.Tag as string);
        return SessionMarkerKind.Geral;
    }

    /// <summary>Correlação dos marcadores para tela/histórico (vazio sem marcador).</summary>
    private string MarkerCorrelationText() =>
        SessionMarkerCorrelation.DescribeSummary(
            SessionMarkerCorrelation.Correlate(_session.Samples, _session.Markers));

    private void BtnSessionStop_Click(object sender, RoutedEventArgs e) =>
        StopSession(rearmSentinel: false);

    private void StopSession(bool rearmSentinel)
    {
        // Rádios de marcador só vivem durante a gravação: foco neles
        // também precisa de destino ao parar, senão cai na janela.
        bool hadFocus = BtnSessionStop.IsKeyboardFocusWithin
            || BtnSessionMark.IsKeyboardFocusWithin
            || RdoMarkerGeral.IsKeyboardFocusWithin
            || RdoMarkerInicioCarga.IsKeyboardFocusWithin
            || RdoMarkerTravamento.IsKeyboardFocusWithin
            || RdoMarkerTelaApagou.IsKeyboardFocusWithin
            || RdoMarkerClique.IsKeyboardFocusWithin;
        SessionSummary summary = _session.Stop(DateTimeOffset.Now);
        UpdateSessionShortStatus();
        DateTimeOffset stoppedAt = DateTimeOffset.Now;
        EnqueueJournal(() =>
        {
            if (File.Exists(JournalPath))
                {
                SessionJournal.WriteLineDurable(
                    JournalPath, SessionJournal.StopLine(stoppedAt), append: true);
                File.Delete(JournalPath); // parada limpa: nada a recuperar
            }
        });
        UpdateSessionButtons();
        if (!rearmSentinel && hadFocus)
        {
            // Com amostras, EXPORTAR; sem nenhuma (parou antes do
            // primeiro tick), EXPORTAR está desabilitado e o destino
            // é o INICIAR — nunca a janela.
            if (_session.Samples.Count > 0) BtnSessionExport.Focus();
            else BtnSessionStart.Focus();
        }
        EpisodeAnalysis episode = SessionEpisodeAnalysis.Analyze(_session.Samples);
        string correlation = MarkerCorrelationText();
        SessionStatus.Text = SensorSessionRecorder.Describe(summary) + " " +
            SessionEpisodeAnalysis.Describe(episode) +
            (correlation.Length > 0 ? " " + correlation : "") +
            " Use EXPORTAR CSV para guardar os dados.";
        AnnounceTerminal(SessionStatus.Text);
        var metrics = new Dictionary<string, double>
        {
            ["amostras"] = summary.SampleCount,
            ["marcadores"] = summary.MarkerCount,
            ["duracaoMin"] = Math.Round(summary.Duration.TotalMinutes, 1),
        };
        if (summary.CpuTemperature is { } cpu) metrics["cpuTempMax"] = Math.Round(cpu.Max, 1);
        if (summary.GpuTemperature is { } gpu) metrics["gpuTempMax"] = Math.Round(gpu.Max, 1);
        if (episode.GpuLoadP95LastMinute is { } loadP95)
            metrics["gpuCargaP95UltimoMin"] = Math.Round(loadP95, 1);
        if (episode.GpuPowerMaxLastMinute is { } powerMax)
            metrics["gpuPotenciaMaxUltimoMin"] = Math.Round(powerMax, 1);
        if (episode.LargestGpuPowerJumpInTenSeconds is { } jump)
            metrics["gpuSaltoPotencia10s"] = Math.Round(jump, 1);
        foreach (var group in _session.Markers.GroupBy(m => m.Kind))
            metrics["marcadores_" + SessionMarkerKinds.Token(group.Key)
                .Replace("-", "_", StringComparison.Ordinal)] = group.Count();
        History.RecordSafe("diagnostico", "Sessão de sensores gravada",
            SensorSessionRecorder.Describe(summary) + " " +
            SessionEpisodeAnalysis.Describe(episode) +
            (correlation.Length > 0 ? " " + correlation : ""), "info", metrics);
        if (rearmSentinel && _settings.SentinelEnabled) RotateSentinelCsv();
    }

    /// <summary>
    /// Janela da sentinela cheia (2 h): guarda o CSV na pasta do programa
    /// (mantém os últimos 5, só apaga o próprio formato), rearma a
    /// caixa-preta e avisa. Falha ao guardar não impede o rearme: o
    /// diário da nova janela continua sendo a proteção principal.
    /// </summary>
    private void RotateSentinelCsv()
    {
        bool saved = false;
        try
        {
            AppSettings.EnsureFolder();
            string name = SentinelRules.RotatedFileName(DateTimeOffset.Now);
            string csvPath = Path.Combine(AppSettings.Folder, name);
            AppSettings.EnsureNotLinkFile(csvPath);
            AtomicFile.WriteText(csvPath, _session.ToCsv());
            saved = true;
            var pruneList = SentinelRules.FilesToPruneCapped(
                Directory.EnumerateFiles(AppSettings.Folder)
                    .Select(Path.GetFileName).OfType<string>(),
                SentinelRules.KeepRotatedCsv,
                SentinelRules.MaxFolderScan, out bool truncated);
            if (truncated)
                AppLog.WarnOnce("sessao",
                    "Arquivos demais na pasta do programa; rotação da sentinela adiada sem apagar nenhum.");
            foreach (string prune in pruneList)
                File.Delete(Path.Combine(AppSettings.Folder, prune));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("sessao",
                "Falha ao guardar o CSV da janela cheia da sentinela.", ex);
        }
        StartSession(automatic: true);
        SessionStatus.Text = SentinelRules.RotatedStatus(saved);
        AnnounceTerminal(SessionStatus.Text);
    }

    private void BtnSessionExport_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Samples.Count == 0)
        {
            SessionStatus.Text = "Nenhuma amostra para exportar ainda.";
            AnnounceTerminal(SessionStatus.Text);
            return;
        }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar sessão de sensores",
            Filter = "Sessão CSV (*.csv)|*.csv",
            DefaultExt = ".csv",
            FileName = "reset-explode-sessao-sensores.csv",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            AtomicFile.WriteText(dlg.FileName, _session.ToCsv());
            _sessionRecoveredPending = false;
            UpdateSessionShortStatus();
            SessionStatus.Text = "Sessão exportada para o arquivo escolhido.";
            AnnounceTerminal(SessionStatus.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("historico", "Falha ao gravar o CSV da sessão.", ex);
            SessionStatus.Text = "Não foi possível gravar o CSV da sessão: " + UserErrorText.From(ex);
            AnnounceTerminal(SessionStatus.Text);
        }
    }

    private void BtnSessionCompare_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Samples.Count == 0)
        {
            SessionStatus.Text =
                "Grave ou recupere uma sessão primeiro; depois compare com o CSV exportado antes da intervenção.";
            AnnounceTerminal(SessionStatus.Text);
            return;
        }
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Comparar com CSV de sessão anterior",
            Filter = "Sessão CSV (*.csv)|*.csv",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            ImportedSession? imported = SessionCsvImport.Parse(
                LocalFiles.ReadTextCapped(dlg.FileName, SessionCsvImport.MaxChars));
            if (imported == null)
            {
                SessionStatus.Text =
                    "Arquivo recusado: não é um CSV de sessão de sensores exportado pelo programa (ou está vazio/grande demais).";
                AnnounceTerminal(SessionStatus.Text);
                return;
            }
            SessionStatus.Text = SessionCsvImport.Compare(
                imported.Samples, _session.Samples,
                imported.Markers, _session.Markers) +
                (imported.IgnoredLines > 0
                    ? $" ({PluralText.Count(imported.IgnoredLines, "linha inválida ignorada", "linhas inválidas ignoradas")} no arquivo.)"
                    : "");
            AnnounceTerminal(SessionStatus.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidDataException)
        {
            AppLog.Warn("sessao", "Falha ao importar CSV de sessão para comparar.", ex);
            SessionStatus.Text = "Não foi possível ler o CSV escolhido.";
            AnnounceTerminal(SessionStatus.Text);
        }
    }

    /// <summary>Amostra de 1 s da sessão em gravação (chamado pelo tick principal).</summary>
    private void CollectSessionSample()
    {
        if (!_session.IsRecording) return;
        (double? fan1, double? fan2) =
            SessionSensorSelection.BoardFans(_monitor.Rows);
        (long ramTotal, long ramAvail) = Optimizer.MemoryStatus();
        bool accepted = _session.Add(new SensorSample(
            DateTimeOffset.Now,
            _monitor.CpuTemperature, MainGpuTemp(),
            _monitor.CpuLoad, MainGpuLoad(),
            _monitor.CpuPower, MainGpuPower(),
            CpuClockMhz: CpuClockAvg(),
            GpuClockMhz: MainGpuClock(Nvml.ClockGraphics, "GPU Core"),
            GpuFanRpm: GpuRowValue(SensorType.Fan, "GPU Fan", startsWith: true),
            GpuFanCommandPct: GpuRowValue(SensorType.Control, "GPU Fan", startsWith: true),
            BoardFan1Rpm: fan1, BoardFan2Rpm: fan2,
            RamLoadPct: SessionSensorSelection.RamLoadPct(ramTotal, ramAvail),
            RamUsedGb: DashOverlayRules.RamUsedGb(ramTotal, ramAvail)));
        if (!accepted)
        {
            // Encheu as 2 horas: para sozinho e avisa, sem apagar o começo.
            // Com a sentinela ligada, guarda o CSV e rearma a caixa-preta.
            StopSession(rearmSentinel: _settings.SentinelEnabled);
            return;
        }
        SensorSample stored = _session.Samples[^1];
        int sequence = _journalSequence++;
        EnqueueJournal(() => SessionJournal.WriteLineDurable(
            JournalPath, SessionJournal.SampleLine(sequence, stored), append: true));
        if (PageSensors.IsVisible) UpdateSessionStatus();
    }

    private void UpdateSessionStatus()
    {
        if (!_session.IsRecording) return;
        SessionStatus.Text =
            $"Gravando… {PluralText.Count(_session.Samples.Count, "amostra", "amostras")}, {PluralText.Count(_session.Markers.Count, "marcador", "marcadores")}." +
            (_journalFailed
                ? " Atenção: o diário em disco falhou; a gravação segue só em memória, " +
                  "sem recuperação se o PC desligar."
                : "");
        UpdateSessionShortStatus();
    }

    private void UpdateSessionButtons()
    {
        SetEnabledKeepingFocus(BtnSessionStart, !_session.IsRecording);
        // GRAVAR só é o botão primário com o expansor aberto (spec de
        // Sensores do zero, §6): recolhido, ele é um contorno como os
        // irmãos — nada de primário escondido atrás de cabeçalho.
        BtnSessionStart.Style = (Style)FindResource(
            !_session.IsRecording && SessionExpander.IsChecked == true
                ? "PrimaryButton" : "OutlineButton");
        SetEnabledKeepingFocus(BtnSessionMark, _session.IsRecording);
        SetEnabledKeepingFocus(BtnSessionStop, _session.IsRecording);
        SetEnabledKeepingFocus(BtnSessionExport,
            !_session.IsRecording && _session.Samples.Count > 0);
        foreach (RadioButton radio in new[]
                 {
                     RdoMarkerGeral, RdoMarkerInicioCarga, RdoMarkerTravamento,
                     RdoMarkerTelaApagou, RdoMarkerClique,
                 })
            SetEnabledKeepingFocus(radio, _session.IsRecording);
    }

    /// <summary>
    /// Escrita do diário em fila de fundo, em ordem: uma linha por segundo
    /// não trava a janela, e falha de escrita degrada para a gravação em
    /// memória, nunca derruba a sessão. A primeira falha AVISA na tela:
    /// degradar em silêncio faria o usuário só descobrir depois do
    /// desligamento, exatamente quando a recuperação era necessária.
    /// </summary>
    private void EnqueueJournal(Action write)
    {
        _journalQueue = _journalQueue.ContinueWith(_ =>
        {
            // Diário como link: append gravaria no alvo. A falha
            // degrada para memória e avisa na tela, como as outras.
            try { AppSettings.EnsureNotLinkFile(JournalPath); write(); }
            catch (Exception ex)
            {
                AppLog.WarnOnce("sessao",
                    "Falha ao gravar o diário da sessão de sensores; a gravação segue em memória.", ex);
                if (!_journalFailed)
                {
                    _journalFailed = true;
                    Dispatcher.BeginInvoke(() =>
                    {
                        UpdateSessionStatus();
                        AnnounceTerminal(
                            "O diário da sessão em disco falhou. A gravação segue só em " +
                            "memória, sem recuperação se o PC desligar.");
                    });
                }
            }
        }, TaskScheduler.Default);
    }

    /// <summary>
    /// Fechar o programa gravando não é desligamento: a parada limpa
    /// precisa entrar no diário, mantendo o arquivo para a próxima
    /// abertura restaurar as amostras — sem o falso alarme de
    /// "interrompida". MF-FECHAMENTO: essa espera morava no Closed
    /// com Wait de 2 s na fila do diário NA thread da janela, que congelava
    /// por até 2 s ao fechar. Agora mora no Closing: sem gravação e
    /// com a fila drenada, o fechamento segue na hora; senão o
    /// fechamento é cancelado, a fila drena FORA da thread da janela
    /// com o mesmo teto de 2 s, a parada é gravada em segundo plano
    /// e só então a janela fecha de verdade (o Closed roda com
    /// _journalCloseReady marcado e não espera fila nenhuma).
    /// Se a fila não drenar no teto, registra e segue: o diário sem
    /// parada continua recuperável como interrompida.
    /// MF-HISTORICO-FILA (C3): o mesmo Closing drena também a fila de
    /// gravação do histórico — um coordenador só, para os dois
    /// fechamentos não disputarem Close(). Caminho rápido exige as
    /// DUAS filas drenadas; a de histórico drena com o mesmo teto de
    /// 2 s, fora da thread da janela, e estouro registra a possível
    /// perda dos eventos mais recentes em vez de fechar preso.
    /// MF-SETTINGS-SAVE-FILA: o mesmo coordenador drena a fila de
    /// gravação das configurações. Caminho rápido exige as TRÊS filas
    /// drenadas e nenhuma pendência de configurações; no caminho
    /// lento, a fila das configurações drena com o mesmo teto de 2 s
    /// e, se ainda restar pendência (a gravação de fundo falhou e
    /// rearmou), o fechamento faz UMA tentativa final síncrona fora
    /// da thread da janela — é a prova de "salvou tudo ao fechar":
    /// preferência enfileirada nunca se perde em silêncio; falha da
    /// tentativa final fica registrada em log.
    /// </summary>
    private async void OnJournalClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_journalCloseReady) return;
        Task filaHistorico = History.FlushQueuedSavesAsync();
        Task filaSettings = _settings.FlushQueuedSavesAsync();
        if (!_session.IsRecording && _journalQueue.IsCompleted
            && filaHistorico.IsCompleted
            && filaSettings.IsCompleted && !_settings.HasPendingSave)
        {
            _journalCloseReady = true;
            return;
        }
        e.Cancel = true;
        if (_journalCloseInProgress) return;
        _journalCloseInProgress = true;
        bool recording = _session.IsRecording;
        if (recording) _session.Stop(DateTimeOffset.Now);
        UpdateSessionStatus();
        try
        {
            Task fila = _journalQueue;
            Task drenou = await Task.WhenAny(fila,
                Task.Delay(TimeSpan.FromSeconds(2)));
            if (drenou != fila)
            {
                AppLog.Warn("sessao",
                    "Fila do diário da sessão não drenou ao fechar; " +
                    "a sessão pode aparecer como interrompida.");
            }
            else if (recording && File.Exists(JournalPath)
                && !AppSettings.IsLink(JournalPath))
            {
                string caminho = JournalPath;
                string linha = SessionJournal.StopLine(DateTimeOffset.Now);
                await Task.Run(() =>
                    SessionJournal.WriteLineDurable(caminho, linha, append: true));
            }
            if (!filaHistorico.IsCompleted)
            {
                Task drenouHistorico = await Task.WhenAny(filaHistorico,
                    Task.Delay(TimeSpan.FromSeconds(2)));
                if (drenouHistorico != filaHistorico)
                {
                    AppLog.Warn("historico",
                        "Fila de gravação do histórico não drenou ao fechar; " +
                        "os eventos mais recentes podem não ter sido gravados.");
                }
            }
            if (filaHistorico.Exception != null)
            {
                AppLog.Warn("historico",
                    "Falha ao drenar a fila do histórico ao fechar.",
                    filaHistorico.Exception);
            }
            if (!filaSettings.IsCompleted)
            {
                Task drenouSettings = await Task.WhenAny(filaSettings,
                    Task.Delay(TimeSpan.FromSeconds(2)));
                if (drenouSettings != filaSettings)
                {
                    AppLog.Warn("config",
                        "Fila de gravação das configurações não drenou ao fechar; " +
                        "tentativa final de salvamento em seguida.");
                }
            }
            if (filaSettings.Exception != null)
            {
                AppLog.Warn("config",
                    "Falha ao drenar a fila das configurações ao fechar.",
                    filaSettings.Exception);
            }
            if (_settings.HasPendingSave)
            {
                // Tentativa final síncrona, fora da thread da janela:
                // a pendência que a fila não gravou (falha rearmada ou
                // teto estourado) é gravada aqui ou registrada.
                await Task.Run(() =>
                {
                    try { _settings.Save(); }
                    catch (Exception saveEx) when (saveEx is IOException
                        or UnauthorizedAccessException)
                    {
                        AppLog.Warn("config",
                            "Não foi possível gravar as configurações ao fechar; " +
                            "as preferências mais recentes podem não ter sido salvas.",
                            saveEx);
                    }
                });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or AggregateException)
        {
            AppLog.Warn("sessao",
                "Falha ao encerrar o diário da sessão ao fechar.", ex);
        }
        finally
        {
            _journalCloseReady = true;
            _journalCloseInProgress = false;
        }
        Close();
    }

    /// <summary>
    /// Na primeira abertura do Histórico: diário sem parada limpa é sessão
    /// interrompida (desligamento/travamento) — recupera para exportar,
    /// mostra a assinatura do episódio e registra uma única vez (o arquivo
    /// vira "recuperada" para não registrar de novo a cada abertura).
    /// </summary>
    private void CheckRecoveredSession()
    {
        if (_recoveredChecked || _session.IsRecording) return;
        _recoveredChecked = true;
        try
        {
            bool fresh = File.Exists(JournalPath);
            string path = fresh ? JournalPath : RecoveredJournalPath;
            if (!File.Exists(path)) return;
            RecoveredSession? recovered = SessionJournal.Recover(
                LocalFiles.ReadLinesCapped(path, SessionJournal.MaxLines + 1,
                    SessionJournal.MaxLineChars,
                    SessionJournal.MaxJournalChars));
            if (recovered == null || recovered.Samples.Count == 0)
            {
                if (fresh) File.Delete(JournalPath);
                return;
            }
            _session.Restore(recovered.Samples, recovered.Markers, recovered.StartedAt);
            // Recuperada aguardando exportação: o expansor da sessão
            // nasce ABERTO (spec §6) e o estado curto anuncia a
            // recuperação — a pessoa não precisa caçar a ferramenta
            // para descobrir que há dados a guardar.
            _sessionRecoveredPending = true;
            SessionExpander.IsChecked = true;
            UpdateSessionButtons();
            UpdateSessionShortStatus();
            EpisodeAnalysis episode = SessionEpisodeAnalysis.Analyze(recovered.Samples);
            string correlation = MarkerCorrelationText();
            string text = recovered.Interrupted
                ? "Sessão de sensores interrompida recuperada " +
                $"({PluralText.Count(recovered.Samples.Count, "amostra", "amostras")}, {PluralText.Count(recovered.Markers.Count, "marcador", "marcadores")}): " +
                "o programa ou o PC fechou sem parada limpa. "
                : "Sessão de sensores anterior restaurada " +
                $"({PluralText.Count(recovered.Samples.Count, "amostra", "amostras")}, {PluralText.Count(recovered.Markers.Count, "marcador", "marcadores")}): " +
                "a gravação foi encerrada ao fechar o programa. ";
            text += SessionEpisodeAnalysis.Describe(episode) +
                (correlation.Length > 0 ? " " + correlation : "") +
                " Use EXPORTAR CSV para guardar os dados.";
            SessionStatus.Text = text;
            if (fresh)
            {
                File.Move(JournalPath, RecoveredJournalPath, overwrite: true);
                History.RecordSafe("diagnostico",
                    recovered.Interrupted
                        ? "Sessão de sensores interrompida recuperada"
                        : "Sessão de sensores anterior restaurada",
                    text, recovered.Interrupted ? "aviso" : "info",
                    new Dictionary<string, double>
                    {
                        ["amostras"] = recovered.Samples.Count,
                        ["marcadores"] = recovered.Markers.Count,
                    });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("sessao", "Falha ao verificar sessão de sensores interrompida.", ex);
        }
    }

    private void RecommendationAction_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string page) return;
        string? navName = HistoryPresentation.NavNameFor(page);
        if (navName == null) return; // etiqueta fora do padrão Page...: nada a abrir
        RadioButton? nav = FindName(navName) as RadioButton;
        if (nav != null)
            nav.IsChecked = true; // dispara Nav_Checked, título e carregamento da página
        else
            ShowPage(page);
    }
}
