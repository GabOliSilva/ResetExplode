using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Aba RESET JOGOS: lista os jogos instalados, guarda um perfil por jogo e inicia aplicando o perfil.</summary>
public partial class MainWindow
{
    private List<LibGame> _libGames = new();
    private LibGame? _lg;
    private GameProfile? _lp;
    private bool _lLoading, _launcherInited;
    private CancellationTokenSource? _launchCts;
    private string? _launchGameName;
    private CancellationTokenSource? _steamCts;
    private int _steamNowGen;
    private int _scanGamesGen;
    private readonly Dictionary<string, string?> _exeGuess = new();
    private DispatcherTimer? _profileSaveTimer;
    private bool _profileSavePending;

    private void InitLauncher()
    {
        if (_launcherInited) return;
        _launcherInited = true;
        foreach (var (label, token, hint) in LauncherPresentation.ExtraPresets)
        {
            var b = new Button
            {
                Content = label, Tag = token, Style = (Style)FindResource("OutlineButton"),
                Padding = new Thickness(10, 4, 10, 4), FontSize = 14, Margin = new Thickness(0, 0, 6, 6),
                ToolTip = hint,
            };
            System.Windows.Automation.AutomationProperties.SetName(b, $"Adicionar {label}: {hint}");
            b.Click += (_, _) =>
            {
                string token = (string)b.Tag;
                string before = LExtra.Text;
                LExtra.Text = LaunchExtraArgs.AppendToken(before, token);
                AnnounceTerminal(LExtra.Text == before
                    ? $"Argumento {token} já estava presente. Argumentos atuais: {LExtra.Text}."
                    : $"Argumento {token} adicionado. Argumentos atuais: {LExtra.Text}.");
            };
            LExtraPresets.Children.Add(b);
        }
        _ = ScanGamesAsync();
    }

    // ---------------- Lista ----------------

    private async Task ScanGamesAsync(bool anunciarInicio = false)
    {
        // Geração como nos irmãos: varredura velha (snapshot anterior
        // a um jogo manual recém-adicionado) não sobrescreve a nova.
        int gen = ++_scanGamesGen;
        DisableKeepingFocus(BtnScanGames);
        LGameCount.Text = "Procurando seus jogos…";
        if (anunciarInicio) AnnounceImmediate(LGameCount.Text);
        try
        {
            var custom = _settings.CustomGames.ToList();
            var games = await Task.Run(() => GameLibrary.Scan(custom));
            if (gen != _scanGamesGen || _closed) return; // varredura velha ou janela fechada: nada de tela
            _libGames = games;
            ApplyGameFilter();
            LGameCount.Text = LauncherPresentation.ScanSummary(_libGames.Select(g => g.Store));
            AnnounceTerminal("Busca de jogos concluída. " + LGameCount.Text);
        }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Busca de jogos falhou.", ex);
            if (gen == _scanGamesGen && !_closed)
            {
                LGameCount.Text = "Falhou: " + UserErrorText.From(ex);
                AnnounceTerminal("Busca de jogos falhou: " + UserErrorText.From(ex));
            }
        }
        finally { if (gen == _scanGamesGen && !_closed) EnableRestoringFocus(BtnScanGames); }
    }

    private void ApplyGameFilter()
    {
        var (indices, selected) = LauncherPresentation.FilterGames(
            _libGames.Select(g => (g.Key, g.Name)).ToList(), LGameSearch.Text, _lg?.Key);
        var list = indices.Select(i => _libGames[i]).ToList();
        LGameList.ItemsSource = list;
        LEmpty.Text = LauncherPresentation.EmptyListText(
            LGameSearch.Text, _libGames.Count, list.Count);
        // Cartão curto sob a lista: visível só nos casos informativos
        // reais (busca sem resultado; biblioteca vazia com busca
        // digitada) — ou seja, quando o texto difere do genérico.
        // A comparação é contra a constante nomeada, nunca um segundo
        // literal: EmptyListText continua a fonte única do texto.
        LEmptyCard.Visibility = LEmpty.Text != LauncherPresentation.DefaultEmptyText
            ? Visibility.Visible : Visibility.Collapsed;
        if (_lg != null)
            LGameList.SelectedItem = selected >= 0 ? list[selected] : null;
    }

    private bool _launcherSearchEmptyAnnounced;

    private void LGameSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (LGameList == null) return;
        ApplyGameFilter();
        if (LEmpty.Text.Length > 0 && !_launcherSearchEmptyAnnounced)
        {
            _launcherSearchEmptyAnnounced = true;
            AnnounceImmediate(LEmpty.Text);
        }
        else if (LEmpty.Text.Length == 0) _launcherSearchEmptyAnnounced = false;
    }

    private async void BtnScanGames_Click(object sender, RoutedEventArgs e) => await ScanGamesAsync(anunciarInicio: true);

    private async void BtnAddExe_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Escolha o .exe do jogo" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            if (!LauncherPresentation.IsDuplicateCustom(
                    _settings.CustomGames.Select(c => c.Exe), dlg.FileName))
            {
                _settings.CustomGames.Add(new CustomGame { Name = Path.GetFileNameWithoutExtension(dlg.FileName), Exe = dlg.FileName });
                _settings.Save();
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao adicionar jogo manual.", ex);
            LStatus.Text = "Falhou ao adicionar o jogo: " + UserErrorText.From(ex);
            AnnounceTerminal(LStatus.Text);
            return;
        }
        await ScanGamesAsync();
        if (LGameList.ItemsSource is IEnumerable<LibGame> shown)
        {
            var list = shown.ToList();
            int index = LauncherPresentation.ManualGameIndex(
                list.Select(g => (g.Store, g.Id)).ToList(), dlg.FileName);
            LGameList.SelectedItem = index >= 0 ? list[index] : null;
        }
    }

    // ---------------- Perfil ----------------

    private static void SetChip(Panel panel, string tag)
    {
        var chips = panel.Children.OfType<RadioButton>().ToList();
        int index = LauncherPresentation.ChipIndex(
            chips.Select(c => c.Tag as string).ToList(), tag);
        if (index >= 0) chips[index].IsChecked = true;
    }

    private async void LGameList_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_profileSavePending) FlushProfileSave();
        _lg = LGameList.SelectedItem as LibGame;
        if (_lg == null) { LDetail.Visibility = Visibility.Collapsed; LDetailEmpty.Visibility = Visibility.Visible; _lp = null; return; }
        LDetail.Visibility = Visibility.Visible;
        LDetailEmpty.Visibility = Visibility.Collapsed;

        var g = _lg;
        if (!_settings.GameProfiles.TryGetValue(g.Key, out var p)) { p = new GameProfile(); _settings.GameProfiles[g.Key] = p; }
        _lLoading = true;
        try
        {
        _lp = p;
        LTitle.Text = g.Name;
        // Nome contextual do JOGAR segue a seleção, mas durante o
        // acompanhamento continua sendo o jogo em execução (o clique
        // para ele, não o recém-selecionado).
        if (_launchCts == null)
            SetActionState(BtnPlay, false, "JOGAR",
                LauncherPresentation.PlayName(g.Name, tracking: false),
                "PARAR ACOMPANHAMENTO",
                LauncherPresentation.PlayName(g.Name, tracking: true));
        LSub.Text = LauncherPresentation.Subtitle(g.Store, g.InstallDir);
        SetChip(LPriorityPanel, p.Priority);
        LChkPlan.IsChecked = p.HighPerfPlan;
        LChkGpu.IsChecked = p.GpuHigh;
        LChkFso.IsChecked = p.DisableFso;
        SetChip(LModePanel, p.WinMode);
        SetChip(LResPanel, p.Res);
        SetChip(LHzPanel, p.Hz.ToString(CultureInfo.InvariantCulture));
        SetChip(LStylePanel, p.Style);
        LExtra.Text = p.Extra;
        LHelpers.ItemsSource = null;
        LHelpers.ItemsSource = p.Helpers;
        LSteamBox.Visibility = g.IsSteam ? Visibility.Visible : Visibility.Collapsed;
        LSteamNow.Text = g.IsSteam ? "Opções atuais na Steam: lendo…" : "";
        LGfxNote.Text = LauncherPresentation.GraphicsNote(g.IsSteam, g.LaunchUri != null);
        LStatus.Text = "";
        }
        finally { _lLoading = false; }
        UpdateLauncherPreview();
        if (g.IsSteam) _ = RefreshSteamNowAsync(g);
        try { await ShowExeAsync(g, p); }
        catch (Exception ex) { AppLog.Warn("jogos", "Falha ao procurar o executável do jogo.", ex); }
    }

    /// <summary>Lê as opções atuais da Steam fora da UI: o
    /// localconfig.vdf pode ter até 10 MB e o parse prendia a troca de
    /// jogo. Geração descarta leitura velha se a seleção mudou.</summary>
    private async Task RefreshSteamNowAsync(LibGame g)
    {
        int gen = ++_steamNowGen;
        string id = g.Id;
        string? current = await Task.Run(() => SteamInfo.GetLaunchOptions(id));
        if (gen != _steamNowGen || _lg != g || _closed) return;
        LSteamNow.Text = LauncherPresentation.SteamNowText(current);
    }

    private async Task ShowExeAsync(LibGame g, GameProfile p)
    {
        string? exe = p.ExePath ?? g.ExePath;
        if (exe == null)
        {
            LExeText.Text = "Procurando o executável…";
            if (!_exeGuess.TryGetValue(g.Key, out exe))
            {
                string dir = g.InstallDir, name = g.Name;
                exe = await Task.Run(() => GameLauncher.FindMainExe(dir, name));
                _exeGuess[g.Key] = exe;
            }
            if (_lg != g || _closed) return; // o usuário já trocou de jogo, ou a janela fechou
            LExeText.Text = LauncherPresentation.ExeText(exe, detected: true);
        }
        else LExeText.Text = LauncherPresentation.ExeText(exe, detected: false);
    }

    private void SaveProfileFromControls(bool debounce = false)
    {
        if (_lLoading || _lp == null || LPreview == null) return;
        LauncherPresentation.ApplyControls(_lp,
            CheckedTag(LPriorityPanel), LChkPlan.IsChecked == true,
            LChkGpu.IsChecked == true, LChkFso.IsChecked == true,
            CheckedTag(LModePanel), CheckedTag(LResPanel), CheckedTag(LHzPanel),
            CheckedTag(LStylePanel), LExtra.Text);
        // Digitar nos argumentos extras salvava settings.json com
        // fsync a cada tecla, travando a UI. O perfil e a prévia
        // atualizam na hora; o disco espera 600 ms sem tecla, com
        // flush ao trocar de jogo e ao fechar a janela.
        if (debounce)
        {
            _profileSavePending = true;
            _profileSaveTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _profileSaveTimer.Tick -= ProfileSaveTimer_Tick;
            _profileSaveTimer.Tick += ProfileSaveTimer_Tick;
            _profileSaveTimer.Stop();
            _profileSaveTimer.Start();
        }
        else FlushProfileSave();
        UpdateLauncherPreview();
    }

    private void ProfileSaveTimer_Tick(object? sender, EventArgs e)
    {
        _profileSaveTimer?.Stop();
        FlushProfileSave();
    }

    internal void FlushProfileSave()
    {
        _profileSaveTimer?.Stop();
        if (!_profileSavePending && _lp == null) return;
        try
        {
            _settings.Save();
            // MF-PERFIL-PENDENTE (C9): a pendência só limpa depois
            // de Save() com sucesso. Limpar antes perdia as
            // alterações quando a gravação falhava (ex.: arquivo
            // travado), porque o fechamento só tenta de novo se a
            // flag estiver ligada.
            _profileSavePending = false;
            AppLog.ClearWarnOnce("config", "Falha ao salvar o perfil do jogo.");
        }
        catch (Exception ex)
        {
            // Falha rearma a pendência: o fechamento tenta de novo.
            _profileSavePending = true;
            AppLog.WarnOnce("config", "Falha ao salvar o perfil do jogo.", ex);
        }
    }

    private void LProfile_Changed(object sender, RoutedEventArgs e) => SaveProfileFromControls();
    private void LExtra_Changed(object sender, TextChangedEventArgs e) => SaveProfileFromControls(debounce: true);

    private void UpdateLauncherPreview()
    {
        if (_lp == null || LPreview == null) return;
        LPreview.Text = LauncherPresentation.PreviewText(GameLauncher.BuildArgs(_lp));
    }

    private void BtnRecommended_Click(object sender, RoutedEventArgs e)
    {
        if (_lp == null) return;
        _lLoading = true;
        try
        {
            SetChip(LPriorityPanel, "high");
            LChkPlan.IsChecked = true;
            LChkGpu.IsChecked = true;
            LChkFso.IsChecked = true;
        }
        finally { _lLoading = false; }
        SaveProfileFromControls();
        LStatus.Text = LauncherPresentation.RecommendedStatus;
        AnnounceTerminal(LStatus.Text);
    }

    private async void BtnPickExe_Click(object sender, RoutedEventArgs e)
    {
        if (_lg == null || _lp == null) return;
        var dlg = new OpenFileDialog
        {
            Filter = "Programas (*.exe)|*.exe", Title = "Escolha o .exe do jogo",
            InitialDirectory = Directory.Exists(_lg.InstallDir) ? _lg.InstallDir : "",
        };
        if (dlg.ShowDialog(this) != true) return;
        _lp.ExePath = dlg.FileName;
        try { _settings.Save(); } catch (Exception ex) { AppLog.Warn("config", "Falha ao salvar o executável escolhido do jogo.", ex); }
        await ShowExeAsync(_lg, _lp);
    }

    // ---------------- Programas auxiliares ----------------

    private void BtnAddHelper_Click(object sender, RoutedEventArgs e)
    {
        if (_lp == null) return;
        var dlg = new OpenFileDialog { Filter = "Programas e scripts|*.exe;*.bat;*.cmd;*.lnk", Title = "Programa para abrir junto com o jogo" };
        if (dlg.ShowDialog(this) != true) return;
        _lp.Helpers.Add(new HelperProgram { Path = dlg.FileName, CloseWithGame = LHelperClose.IsChecked == true });
        try { _settings.Save(); } catch (Exception ex) { AppLog.Warn("config", "Falha ao salvar o programa auxiliar adicionado.", ex); }
        LHelpers.ItemsSource = null;
        LHelpers.ItemsSource = _lp.Helpers;
        AnnounceTerminal(
            $"Programa auxiliar adicionado: {Path.GetFileName(dlg.FileName)}.");
    }

    private void BtnRemoveHelper_Click(object sender, RoutedEventArgs e)
    {
        if (_lp == null || ((FrameworkElement)sender).Tag is not HelperProgram h) return;
        bool hadFocus = ((FrameworkElement)sender).IsKeyboardFocusWithin;
        int removedIndex = _lp.Helpers.IndexOf(h);
        _lp.Helpers.Remove(h);
        try { _settings.Save(); } catch (Exception ex) { AppLog.Warn("config", "Falha ao salvar a remoção do programa auxiliar.", ex); }
        LHelpers.ItemsSource = null;
        LHelpers.ItemsSource = _lp.Helpers;
        AnnounceTerminal($"Programa auxiliar removido: {Path.GetFileName(h.Path)}.");
        if (!hadFocus) return;
        // O botão REMOVER focado foi destruído com a lista: foco vai
        // para o REMOVER que ocupou o lugar, ou para ADICIONAR
        // PROGRAMA quando era o último ajudante.
        int focus = AccessibleProgress.TerminalFocusIndex(
            removedIndex, _lp.Helpers.Count);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
        {
            if (focus >= 0)
            {
                LHelpers.UpdateLayout();
                if (LHelpers.ItemContainerGenerator.ContainerFromIndex(focus)
                        is FrameworkElement container
                    && Descendants(container).OfType<Button>()
                        .FirstOrDefault(b => b.Tag is HelperProgram) is { } next)
                {
                    next.Focus();
                    return;
                }
            }
            BtnAddHelper.Focus();
        });
    }

    // ---------------- Steam: opções de inicialização ----------------

    private async void BtnSteamApply_Click(object sender, RoutedEventArgs e)
    {
        var g = _lg;
        if (g == null || !g.IsSteam || _lp == null) return;
        string opts = GameLauncher.BuildArgs(_lp);
        DisableKeepingFocus(BtnSteamApply);
        var cts = _steamCts = new CancellationTokenSource();
        try
        {
            if (SteamInfo.IsRunning)
            {
                if (Privilege.IsElevated)
                {
                    // steam.exe -shutdown herdaria administrador de uma
                    // instância elevada (caminho vindo do registro do
                    // usuário): mesmo aviso do botão Jogar.
                    var confirm = MessageBox.Show(this,
                        "O RESET EXPLODE está aberto como administrador. Fechar a Steam a partir daqui pode fazer o steam.exe herdar esse privilégio, o que não é necessário.\n\nContinuar mesmo assim? O recomendado é fechar e abrir sem administrador.",
                        "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                    if (confirm != MessageBoxResult.Yes) return;
                }
                var ask = MessageBox.Show(this,
                    "A Steam precisa ser fechada para gravar as opções de inicialização (senão ela as sobrescreve ao sair).\n\n" +
                    "Fechar a Steam agora? Jogos abertos serão encerrados. Feito um backup do arquivo antes de alterar.",
                    "RESET JOGOS · Steam", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (ask != MessageBoxResult.Yes) return;
                LStatus.Text = "Fechando a Steam…";
                AnnounceImmediate(LStatus.Text);
                bool shut = await SteamInfo.ShutdownAsync(cts.Token);
                if (_closed) return; // janela fechou esperando a Steam: nada de tela nem de gravacao
                if (!shut) { LStatus.Text = "A Steam não fechou. Feche-a manualmente e tente de novo."; AnnounceTerminal(LStatus.Text); return; }
            }
            // Fechar durante a espera não grava as opções depois.
            cts.Token.ThrowIfCancellationRequested();
            string? err = await Task.Run(() => SteamInfo.SetLaunchOptions(g.Id, opts), cts.Token);
            if (_closed) return; // gravou, mas a janela fechou: nada de tela
            LStatus.Text = LauncherPresentation.SteamAppliedText(err, opts);
            AnnounceTerminal(LStatus.Text);
            await RefreshSteamNowAsync(g);
        }
        catch (OperationCanceledException) { if (_closed) return; LStatus.Text = "Cancelado: nada foi gravado."; }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao aplicar opções de inicialização da Steam.", ex);
            if (_closed) return; // nada de tela com a janela fechada
            LStatus.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal(LStatus.Text);
        }
        finally { cts.Dispose(); if (_steamCts == cts) _steamCts = null; if (!_closed) EnableRestoringFocus(BtnSteamApply); }
    }

    // ---------------- Jogar ----------------

    private async void BtnPlay_Click(object sender, RoutedEventArgs e)
    {
        if (_launchCts != null)
        {
            _launchCts.Cancel();
            AnnounceImmediate(_launchGameName != null
                ? $"Parando o acompanhamento de {_launchGameName}…"
                : "Parando o acompanhamento do jogo…");
            return;
        }
        var g = _lg;
        var p = _lp;
        if (g == null || p == null) return;
        if (Privilege.IsElevated)
        {
            // Filho de instância elevada herda administrador sem aviso:
            // jogo e programas auxiliares não precisam disso.
            string target = g.IsSteam
                ? GameLibrary.SteamLaunchUri(g.Id) ?? "Steam"
                : g.LaunchUri ?? p.ExePath ?? g.ExePath
                    ?? "(executável descoberto na pasta do jogo)";
            var confirm = MessageBox.Show(this,
                LauncherPresentation.ElevatedPlayConfirmText(
                    target, p.Helpers.Select(h => h.Path
                        + (string.IsNullOrWhiteSpace(h.Args) ? "" : " " + h.Args))),
                "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirm != MessageBoxResult.Yes) return;
        }

        _launchCts = new CancellationTokenSource();
        _launchGameName = g.Name;
        SetActionState(BtnPlay, true, "JOGAR",
            LauncherPresentation.PlayName(g.Name, tracking: false),
            "PARAR ACOMPANHAMENTO",
            LauncherPresentation.PlayName(g.Name, tracking: true));
        AnnounceImmediate(LauncherPresentation.PlayStartAnnounce(g.Name));
        string ultimoStatus = "";
        try
        {
            await GameLauncher.RunAsync(g, p,
                t => { ultimoStatus = t; Dispatcher.BeginInvoke(new Action(() => { if (!_closed) LStatus.Text = t; })); },
                exe => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_closed) return; // continuacao despachada nao escreve em janela fechada
                    if (LauncherPresentation.ExeChanged(p.ExePath, exe))
                    {
                        p.ExePath = exe;
                        try { _settings.Save(); } catch (Exception ex) { AppLog.Warn("config", "Falha ao salvar o executável detectado do jogo.", ex); }
                        if (_lg == g) LExeText.Text = LauncherPresentation.ExeText(exe, detected: false);
                    }
                })),
                _launchCts.Token);
            if (_closed) return; // janela fechou durante o acompanhamento: nada de tela
            // Início e desfecho são falados; estados intermediários inundariam o leitor.
            AnnounceTerminal(ultimoStatus);
        }
        catch (OperationCanceledException) { if (_closed) return; AnnounceTerminal("Acompanhamento do jogo parado."); }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao iniciar/acompanhar o jogo.", ex);
            if (_closed) return; // nada de tela com a janela fechada
            LStatus.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal(LStatus.Text);
        }
        finally
        {
            _launchCts?.Dispose();
            _launchCts = null;
            _launchGameName = null;
            if (_closed) return; // estado interno limpo acima; tela so com a janela viva
            // O nome de início volta a refletir a seleção atual, que pode
            // ter mudado durante o acompanhamento.
            SetActionState(BtnPlay, false, "JOGAR",
                LauncherPresentation.PlayName(_lg?.Name, tracking: false),
                "PARAR ACOMPANHAMENTO",
                LauncherPresentation.PlayName(_lg?.Name, tracking: true));
        }
    }
}
