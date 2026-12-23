using System.Windows;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>
/// Interface da atualização automática (GAB-7): verificação ao abrir no
/// máximo uma vez por dia (interruptor na página de Histórico), aviso
/// com confirmação antes de baixar e outra antes de instalar/reiniciar,
/// progresso anunciado e cancelável fechando o programa. Sem publicação
/// oficial ainda, tudo fica dormente: a verificação automática não
/// mostra erro e a manual explica honestamente.
/// </summary>
public partial class MainWindow
{
    private readonly (string Version, string Nonce)? _updatedNotice;
    private readonly string? _revertedVersion;
    private CancellationTokenSource? _updateCts;
    private DispatcherTimer? _updateDelayTimer;
    private bool _updateBusy;
    private AppUpdate.Phase _updatePhase;
    private int _updateMilestone;

    /// <summary>
    /// Abertura: reconcilia resíduo de atualização, confirma a versão
    /// nova (marcador só com a janela aberta), avisa reversão, grava a
    /// maior versão já vista e agenda a verificação automática com
    /// atraso, nunca no meio de benchmark/stress.
    /// </summary>
    private void InitUpdateOnLoaded()
    {
        // MF-MIGRACAO-AUTOUPDATE: a migracao nunca e silenciosa — o
        // aviso unico aparece na abertura, a chave limpa e salva, e o
        // interruptor da pagina ja nasce no valor migrado (a leitura
        // dele acontece mais abaixo, depois deste bloco).
        if (_settings.AutoUpdateMigrationNoticePending)
        {
            _settings.AutoUpdateMigrationNoticePending = false;
            _settings.Save();
            Toast("Atualização automática desligada",
                AppSettings.AutoUpdateMigrationNotice, "\ue7ba");
            History.RecordSafe("atualizacao", "Atualização automática desligada pela migração",
                AppSettings.AutoUpdateMigrationNotice, "aviso");
        }
        string current = AppUpdateService.CurrentVersion.ToString(3);
        bool justUpdated = _updatedNotice is { } notice &&
                           notice.Version.Equals(current, StringComparison.Ordinal);
        AppUpdateSwap.ReconcileOnStartup(justUpdated);

        bool settingsChanged = false;
        if (!AppUpdate.TryParseVersion(_settings.HighestSeenVersion, out Version highest) ||
            AppUpdateService.CurrentVersion > highest)
        {
            _settings.HighestSeenVersion = current;
            settingsChanged = true;
        }

        if (justUpdated && _updatedNotice is { } confirmed)
        {
            try { AppUpdateSwap.WriteConfirmationMarker(confirmed.Version, confirmed.Nonce); }
            catch (Exception ex) when (ex is System.IO.IOException
                                           or UnauthorizedAccessException)
            {
                AppLog.Error("atualizacao",
                    "Não foi possível gravar a confirmação da atualização.", ex);
            }
            _settings.SkippedUpdateVersion = null;
            _settings.FailedUpdateVersion = null;
            settingsChanged = true;
            History.RecordSafe("atualizacao", "Programa atualizado",
                $"RESET EXPLODE atualizado para a v{current} com hash conferido; " +
                "a versão anterior ficou guardada ao lado do executável até a " +
                "próxima abertura.", "info");
            Toast("Atualização concluída",
                $"Você está na v{current}. Configurações e histórico foram mantidos.",
                "");
            UpdateStatusText.Text =
                $"Atualizado para a v{current}. A versão anterior está guardada " +
                "como .anterior ao lado do executável até a próxima abertura.";
        }
        else if (_revertedVersion != null)
        {
            _settings.FailedUpdateVersion = _revertedVersion;
            settingsChanged = true;
            History.RecordSafe("atualizacao", "Atualização revertida",
                $"A v{_revertedVersion} não confirmou a abertura e a " +
                $"v{current} foi restaurada automaticamente.", "aviso");
            MessageBox.Show(this,
                $"A atualização para a v{_revertedVersion} não abriu como " +
                $"esperado, então a v{current} foi restaurada automaticamente, " +
                "com suas configurações e histórico.\n\n" +
                "Ela não será oferecida de novo automaticamente; você pode " +
                "tentar pela verificação manual na página de Histórico.",
                "RESET EXPLODE · Atualização revertida",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            UpdateStatusText.Text =
                $"A v{_revertedVersion} falhou e foi revertida; você segue na v{current}.";
        }
        if (settingsChanged) _settings.Save();
        ChkAutoUpdate.IsChecked = _settings.AutoUpdateEnabled;

        if (_pendingAdminAction != null || justUpdated || _revertedVersion != null)
            return; // relançamento com contexto: não empilhar prompt
        if (!_settings.AutoUpdateEnabled ||
            !AppUpdate.AutoCheckDue(_settings.LastUpdateCheckUtc, DateTime.UtcNow))
            return;
        // Campo, não local: fechar nos primeiros 8 s para o timer no
        // Closed em vez de disparar verificação sobre janela fechada.
        _updateDelayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        _updateDelayTimer.Tick += (_, _) =>
        {
            _updateDelayTimer?.Stop();
            _ = CheckForUpdateAsync(manual: false);
        };
        _updateDelayTimer.Start();
    }

    private void AutoUpdate_Changed(object sender, RoutedEventArgs e)
    {
        _settings.AutoUpdateEnabled = ChkAutoUpdate.IsChecked == true;
        _settings.MarkUserSet(nameof(AppSettings.AutoUpdateEnabled));
        _settings.Save();
        UpdateStatusText.Text = _settings.AutoUpdateEnabled
            ? "Atualização automática ligada: confere a release oficial no " +
              "máximo uma vez por dia ao abrir e só baixa com a sua confirmação."
            : "Atualização automática desligada: nenhuma consulta ao abrir. " +
              "O botão de verificar continua disponível.";
        AnnounceTerminal(UpdateStatusText.Text);
    }

    private void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updateBusy)
        {
            AnnounceImmediate(_updatePhase == AppUpdate.Phase.Downloading
                ? "Cancelando o download da atualização…"
                : "Cancelando a verificação de atualização…");
            _updateCts?.Cancel();
            return;
        }
        _ = CheckForUpdateAsync(manual: true);
    }

    private bool UpdateBlockedByWork =>
        AnyBenchRunning || TestRunning || _ocRunning || _session.IsRecording;

    private async Task CheckForUpdateAsync(bool manual)
    {
        if (_updateBusy) return;
        if (UpdateBlockedByWork)
        {
            if (manual)
            {
                UpdateStatusText.Text =
                    "Termine o teste/gravação em andamento antes de atualizar: " +
                    "a troca reinicia o programa.";
                AnnounceTerminal(UpdateStatusText.Text);
            }
            return;
        }
        _updateBusy = true;
        _updatePhase = AppUpdate.Phase.Checking;
        _updateCts = new CancellationTokenSource();
        SetActionState(BtnCheckUpdate, true,
            "Verificar atualização",
            "Verificar atualização do RESET EXPLODE agora",
            AppUpdate.CancelLabel(_updatePhase),
            AppUpdate.CancelAccessibleName(_updatePhase));
        try
        {
            if (manual)
            {
                UpdateStatusText.Text = "Verificando a release oficial…";
                AnnounceTerminal(UpdateStatusText.Text);
            }
            AppUpdateService.CheckResult result =
                await AppUpdateService.CheckAsync(_updateCts.Token);
            if (_closed) return; // janela fechou durante a verificacao: nada de Save, tela ou modal
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            _settings.Save();

            switch (result.Outcome)
            {
                case AppUpdateService.CheckOutcome.NoRelease:
                case AppUpdateService.CheckOutcome.UpToDate:
                case AppUpdateService.CheckOutcome.Failed:
                    if (manual)
                    {
                        UpdateStatusText.Text = result.Message;
                        AnnounceTerminal(result.Message);
                    }
                    else
                    {
                        AppLog.Info("atualizacao",
                            "Verificação automática: " + result.Message);
                    }
                    return;
            }

            AppUpdate.Release release = result.Release!;
            // Anti-rollback e silêncios combinados: versão recusada ou que
            // falhou não volta no automático; manual sempre pode.
            if (!manual &&
                (release.VersionText.Equals(_settings.SkippedUpdateVersion,
                     StringComparison.Ordinal) ||
                 release.VersionText.Equals(_settings.FailedUpdateVersion,
                     StringComparison.Ordinal)))
            {
                AppLog.Info("atualizacao",
                    $"v{release.VersionText} já recusada/falhou antes; " +
                    "não oferecida no automático.");
                return;
            }
            if (AppUpdate.TryParseVersion(_settings.HighestSeenVersion,
                    out Version highest) && release.Version < highest)
            {
                AppLog.Warn("atualizacao",
                    $"Release v{release.VersionText} abaixo da maior já vista " +
                    $"v{highest.ToString(3)}; ignorada.", null);
                if (manual)
                {
                    UpdateStatusText.Text =
                        "A release publicada é anterior à maior versão já " +
                        "usada aqui; por segurança, ela não será instalada.";
                    AnnounceTerminal(UpdateStatusText.Text);
                }
                return;
            }
            if (UpdateBlockedByWork)
            {
                AppLog.Info("atualizacao",
                    "Atualização disponível, mas há teste em andamento; " +
                    "aviso adiado para a próxima abertura.");
                return;
            }

            long exeBytes = release.Assets[
                AppUpdate.ExeAssetName(AppUpdateService.Is64BitProcess)].Size;
            MessageBoxResult answer = MessageBox.Show(this,
                AppUpdate.PromptText(
                    AppUpdateService.CurrentVersion, release, exeBytes),
                "RESET EXPLODE · Atualização disponível",
                MessageBoxButton.YesNo, MessageBoxImage.Information,
                MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
            {
                _settings.SkippedUpdateVersion = release.VersionText;
                _settings.Save();
                UpdateStatusText.Text =
                    $"Atualização para a v{release.VersionText} adiada; ela não " +
                    "será oferecida de novo automaticamente, só uma versão " +
                    "mais nova (ou a verificação manual).";
                AnnounceTerminal(UpdateStatusText.Text);
                return;
            }

            string? refusal = AppUpdateSwap.Preflight(exeBytes);
            if (refusal != null)
            {
                if (_closed) return; // janela fechando: modal nunca abre
                UpdateStatusText.Text = refusal;
                // Sem AnnounceTerminal: o diálogo modal já é anunciado;
                // os dois canais repetiam o mesmo texto.
                MessageBox.Show(this, refusal,
                    "RESET EXPLODE · Atualização",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _updatePhase = AppUpdate.Phase.Downloading;
            SetActionState(BtnCheckUpdate, true,
                "Verificar atualização",
                "Verificar atualização do RESET EXPLODE agora",
                AppUpdate.CancelLabel(_updatePhase),
                AppUpdate.CancelAccessibleName(_updatePhase));
            // Quem usa leitor de tela ouve o início e os marcos
            // (25/50/75%), como nas outras tarefas longas; antes era
            // silêncio do "Sim" até o desfecho.
            AnnounceImmediate(
                $"Baixando a atualização v{release.VersionText}. " +
                "O botão agora cancela o download.");
            _updateMilestone = 0;
            AppUpdateService.StagedUpdate staged =
                await AppUpdateService.DownloadAndStageAsync(release,
                    text =>
                    {
                        if (_closed) return; // progresso nao escreve em janela fechada
                        UpdateStatusText.Text = text;
                        StatusText.Text = text;
                    },
                    fraction =>
                    {
                        if (_closed) return;
                        AnnounceProgress(
                            "Download da atualização", fraction,
                            ref _updateMilestone);
                    },
                    _updateCts.Token);
            if (_closed) return; // janela fechou durante o download: nada de tela ou modal de instalacao
            UpdateStatusText.Text =
                $"v{release.VersionText} baixada e conferida (SHA-256).";
            // Sem AnnounceTerminal: o modal logo abaixo já é anunciado
            // com o mesmo fato; os dois canais repetiam o texto (mesma
            // régua da recusa de preflight acima). O desfecho pós-modal
            // (adiado/instalando) continua anunciado.

            MessageBoxResult install = MessageBox.Show(this,
                $"A v{release.VersionText} foi baixada e o SHA-256 conferiu.\n\n" +
                "Instalar e reiniciar agora? O programa fecha, troca o " +
                "executável e reabre sozinho na versão nova. Se ela não " +
                "abrir, a atual volta automaticamente.",
                "RESET EXPLODE · Instalar atualização",
                MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No);
            if (install != MessageBoxResult.Yes)
            {
                UpdateStatusText.Text =
                    $"v{release.VersionText} baixada e conferida, instalação " +
                    "adiada. Verifique de novo quando quiser instalar.";
                AnnounceTerminal(UpdateStatusText.Text);
                return;
            }
            if (UpdateBlockedByWork)
            {
                UpdateStatusText.Text =
                    "Um teste começou durante o download; instalação adiada " +
                    "para não interromper. Verifique de novo ao terminar.";
                AnnounceTerminal(UpdateStatusText.Text);
                return;
            }

            UpdateStatusText.Text = "Instalando e reiniciando…";
            AnnounceTerminal(UpdateStatusText.Text);
            AppUpdateSwap.PrepareAndLaunchHelper(staged);
            // A partir daqui quem grava é a versão nova (ou a anterior
            // restaurada): fechar sem salvar configurações/histórico.
            _updateBusy = false;
            Application.Current.Shutdown();
        }
        catch (OperationCanceledException)
        {
            if (_closed) return; // fechamento cancela pelo Closed: nada de tela
            // Cancelamento do usuário e timeout do download chegam pelo
            // mesmo tipo: só o primeiro é "cancelado" por escolha.
            UpdateStatusText.Text = AppUpdate.CancelledText(
                _updatePhase, _updateCts?.IsCancellationRequested == true);
            AnnounceTerminal(UpdateStatusText.Text);
        }
        catch (System.Net.Http.HttpRequestException ex)
        {
            AppLog.Error("atualizacao", "Falha de rede na atualização.", ex);
            if (_closed) return; // nada de tela ou modal com a janela fechada
            UpdateStatusText.Text =
                "Não foi possível falar com o GitHub (falha de rede); " +
                "nada foi alterado. Confira a conexão e tente de novo.";
            if (manual)
                MessageBox.Show(this, UpdateStatusText.Text,
                    "RESET EXPLODE · Atualização",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            else AnnounceTerminal(UpdateStatusText.Text);
        }
        catch (Exception ex) when (ex is InvalidOperationException
                                       or System.IO.IOException
                                       or UnauthorizedAccessException)
        {
            AppLog.Error("atualizacao", "Atualização não concluída.", ex);
            if (_closed) return; // nada de tela ou modal com a janela fechada
            // InvalidOperation aqui é mensagem própria da atualização
            // (texto para o usuário, teto maior); IO/permissão viram
            // frase curta sem caminho do PC.
            string updateError = ex is InvalidOperationException
                ? UserErrorText.Sanitize(ex.Message, 400)
                : UserErrorText.From(ex);
            UpdateStatusText.Text = updateError;
            if (manual)
                MessageBox.Show(this, updateError,
                    "RESET EXPLODE · Atualização",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            else AnnounceTerminal(updateError);
        }
        finally
        {
            _updateBusy = false;
            _updateCts?.Dispose();
            _updateCts = null;
            if (!_closed)
                SetActionState(BtnCheckUpdate, false,
                    "Verificar atualização",
                    "Verificar atualização do RESET EXPLODE agora",
                    AppUpdate.CancelLabel(AppUpdate.Phase.Checking),
                    AppUpdate.CancelAccessibleName(AppUpdate.Phase.Checking));
        }
    }
}
