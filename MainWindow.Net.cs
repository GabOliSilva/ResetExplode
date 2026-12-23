using System.Windows;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>Páginas Energia (bateria e fonte) e Rede (diagnóstico de lag).</summary>
public partial class MainWindow
{
    // ================= Energia =================

    private bool _energyBusy;
    private DateTimeOffset? _energyReadAt;
    private CancellationTokenSource? _energyCts;

    /// <summary>Estado vazio da Energia (MF-ESTADOS-VAZIO-PADRAO):
    /// sem cartão nenhum, a frase própria aparece — durante a leitura
    /// com o texto de leitura, fora dela com a saída ATUALIZAR; com
    /// cartão, some. A contagem vem do que está de fato na tela.</summary>
    private void SyncEnergyEmpty(bool reading)
    {
        int count = (EnergyCards.ItemsSource as System.Collections.ICollection)?.Count ?? 0;
        EnergyEmpty.Visibility = EnergyNetPresentation.ShowEnergyEmpty(count)
            ? Visibility.Visible : Visibility.Collapsed;
        EnergyEmptyText.Text = EnergyNetPresentation.EnergyEmptyText(reading);
    }

    private async Task RefreshEnergyAsync(bool anunciar = false)
    {
        if (_energyBusy) return;
        // Página quase estática (O-4): reabrir dentro da validade
        // mostra a leitura já feita, sem repetir as consultas WMI da
        // bateria. O botão ATUALIZAR (anunciar) força a releitura.
        if (StaticPageCache.IsFresh(_energyReadAt, anunciar, DateTimeOffset.Now))
            return;
        _energyBusy = true;
        DisableKeepingFocus(BtnEnergyRefresh);
        EnergyStatus.Text = "Lendo bateria e energia…";
        SyncEnergyEmpty(reading: true);
        // P0 Energia (2026-12-21): a leitura corre contra um PRAZO
        // TOTAL. Sem ele, um provedor WMI travado deixava a página
        // parada no carregamento pela soma dos tetos de cada consulta
        // em sequência (nominal ~70 s). Prazo esgotado vira estado
        // honesto na tela e a trava libera NA HORA (o finally abaixo):
        // o botão ATUALIZAR que o texto indica funciona de verdade.
        // A leitura abandonada nunca mais toca a tela — ninguém a
        // aguarda depois do prazo e a continuação só registra falha
        // tardia no log; o resultado dela é descartado por desenho.
        // MF-BATERIA-ASYNC: desistir agora também CANCELA a leitura
        // pelo CTS próprio — consulta que ainda não partiu nem parte,
        // o resgate do plano não roda e nada se acumula para a próxima
        // tentativa; fechar a janela cancela pelo mesmo CTS (passo
        // "cancelar tarefas" do Closed).
        CancellationTokenSource? energyCts = null;
        Task<(List<DiskHealthCard> Cards, bool BatteryReadFailed)>? readTask = null;
        try
        {
            var sensors = SensorSnapshot.SnapshotOf(_monitor.Rows);
            bool batteryReadFailed = false;
            energyCts = new CancellationTokenSource();
            _energyCts = energyCts;
            readTask = BatteryInfo.ReadAsync(sensors, energyCts.Token);
            if (await Task.WhenAny(readTask, Task.Delay(EnergyNetPresentation.ReadTimeout)) != readTask)
            {
                // C10: a janela pode ter fechado durante a espera — a
                // continuação não escreve em controles mortos.
                if (_closed) return;
                energyCts.Cancel();
                AppLog.Warn("energia", "Leitura de energia excedeu o prazo total e foi interrompida nesta tela.");
                EnergyStatus.Text = EnergyNetPresentation.EnergyTimeoutStatus();
                SyncEnergyEmpty(reading: false);
                if (anunciar) AnnounceTerminal(EnergyStatus.Text);
                _ = readTask.ContinueWith(t =>
                {
                    if (t.IsFaulted && t.Exception != null)
                        AppLog.Warn("energia", "Leitura de energia de fundo falhou após o prazo.", t.Exception.GetBaseException());
                }, TaskScheduler.Default);
                return;
            }
            var (cards, failed) = await readTask;
            batteryReadFailed = failed;
            // C10: idem após a leitura completar — fechou, não toca a tela.
            if (_closed) return;
            _energyReadAt = DateTimeOffset.Now;
            EnergyCards.ItemsSource = cards;
            SyncEnergyEmpty(reading: false);
            EnergyStatus.Text = EnergyNetPresentation.EnergyStatus(
                cards.Count, DateTime.Now, System.Globalization.CultureInfo.CurrentCulture,
                batteryReadFailed);
            if (anunciar) AnnounceTerminal(EnergyStatus.Text);
        }
        catch (Exception ex)
        {
            // Fechamento cancelou a leitura pelo _energyCts: nada de tela.
            if (ex is OperationCanceledException && _closed) return;
            AppLog.Warn("energia", "Falha ao atualizar os cartões de energia.", ex);
            EnergyStatus.Text = "Falhou: " + UserErrorText.From(ex);
            SyncEnergyEmpty(reading: false);
            if (anunciar) AnnounceTerminal(EnergyStatus.Text);
        }
        finally
        {
            _energyBusy = false;
            // O CTS só é descartado com a leitura terminada: leitura
            // abandonada pelo prazo ainda segura o token em fundo
            // (descartar a fonte com o token em uso lançaria nela).
            if (energyCts != null && readTask is { IsCompleted: true })
                energyCts.Dispose();
            if (ReferenceEquals(_energyCts, energyCts)) _energyCts = null;
            EnableRestoringFocus(BtnEnergyRefresh);
        }
    }

    private void BtnEnergyRefresh_Click(object sender, RoutedEventArgs e) => _ = RefreshEnergyAsync(anunciar: true);

    // ================= Rede =================

    private CancellationTokenSource? _netCts;
    private bool _netRunning;
    private int _netMilestone;
    private List<DiskHealthCard>? _lastNet;

    private async void BtnNetTest_Click(object sender, RoutedEventArgs e)
    {
        var netDecision = BenchGuardRules.Decide(_netRunning, AnyBenchRunning || _ocRunning, TestRunning);
        if (netDecision == BenchStartDecision.CancelOwn) { _netCts?.Cancel(); AnnounceImmediate("Cancelando o teste de rede…"); return; }
        if (netDecision == BenchStartDecision.Blocked) { NetStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(NetStatus.Text); return; }

        _netRunning = true;
        _netCts = new CancellationTokenSource();
        var ct = _netCts.Token;
        SetActionState(BtnNetTest, true, "TESTAR", "TESTAR rede", "CANCELAR", "CANCELAR teste de rede");
        AnnounceImmediate("Teste de rede iniciado. O botão agora cancela o teste.");
        NetCards.ItemsSource = null;
        NetProgress.Value = AccessibleProgress.Percent(0);
        _netMilestone = 0;
        try
        {
            var result = await NetworkTest.Run((text, frac) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_closed) return;
                NetStatus.Text = text;
                NetProgress.Value = AccessibleProgress.Percent(EnergyNetPresentation.ClampFraction(frac));
                AnnounceProgress("Teste de rede", EnergyNetPresentation.ClampFraction(frac), ref _netMilestone);
            })), ct);
            if (_closed) return;
            _lastNet = result.Cards;
            NetCards.ItemsSource = result.Cards;
            History.RecordSafe("diagnostico", result.History.Title,
                result.History.Summary, result.History.Severity, result.History.Metrics);
            NetStatus.Text = EnergyNetPresentation.NetCompleted(
                DateTime.Now, System.Globalization.CultureInfo.CurrentCulture);
            NetProgress.Value = AccessibleProgress.Percent(1);
            AnnounceTerminal("Teste de rede concluído.");
        }
        catch (OperationCanceledException) { if (_closed) return; NetStatus.Text = OperationOutcomeText.Describe(OperationOutcome.Cancelado, "teste de rede"); NetProgress.Value = AccessibleProgress.Percent(0); AnnounceTerminal("Teste de rede cancelado."); }
        catch (Exception ex) { AppLog.Warn("rede", "Falha no teste de rede.", ex); if (_closed) return; NetStatus.Text = "Falhou: " + UserErrorText.From(ex); NetProgress.Value = AccessibleProgress.Percent(0); AnnounceTerminal("Teste de rede falhou: " + UserErrorText.From(ex)); }
        finally
        {
            _netRunning = false;
            _netCts?.Dispose();
            _netCts = null;
            if (!_closed) SetActionState(BtnNetTest, false, "TESTAR", "TESTAR rede", "CANCELAR", "CANCELAR teste de rede");
        }
    }

    // ================= Tema (escuro / claro) =================

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        ThemeManager.Apply(!ThemeManager.IsLight);
        if (ThemeManager.IsHighContrast)
            AnnounceTerminal("O tema segue o alto contraste do Windows; a preferência fica salva para quando ele sair.");
        else
            // Trocar o nome acessível do botão focado não é anunciado
            // de forma confiável: confirma o tema que entrou.
            AnnounceTerminal(ThemeManager.IsLight
                ? "Tema claro ativado." : "Tema escuro ativado.");
        _settings.LightTheme = ThemeManager.IsLight;
        _settings.MarkUserSet(nameof(AppSettings.LightTheme));
        _settings.SaveQueued(); // fila de fundo: falha fica contida e registrada no laço, com nova tentativa no fechamento
        UpdateThemeButton();
    }

    /// <summary>Mostra o ícone do modo para onde o clique leva (sol = ir para o claro, lua = ir para o escuro) e troca o logo.</summary>
    private void UpdateThemeButton()
    {
        bool light = ThemeManager.IsLight;
        BtnTheme.Content = EnergyNetPresentation.ThemeIcon(light);
        BtnTheme.ToolTip = EnergyNetPresentation.ThemeTooltip(light, ThemeManager.IsHighContrast);
        System.Windows.Automation.AutomationProperties.SetName(
            BtnTheme, EnergyNetPresentation.ThemeAccessibleName(light, ThemeManager.IsHighContrast));
        TitleLogo.Source = new System.Windows.Media.Imaging.BitmapImage(
            new Uri(EnergyNetPresentation.ThemeLogoUri(light)));
    }
}

