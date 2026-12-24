using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Item da lista de dispositivos de iluminação (caixa de seleção + nome).</summary>
public sealed class LightDeviceVm
{
    public LightDevice Device { get; init; } = null!;
    public string Name => Device.Name;
    public string Detail => Device.Detail;
    public bool Selected { get; set; } = true;
}

/// <summary>
/// Aba RESET INTEGRAÇÃO: controle de iluminação e efeitos. Pontes: Corsair iCUE (SDK), OpenRGB (MSI Mystic Light, Gigabyte RGB Fusion,
/// ASUS Aura e outras marcas) e Razer Chroma. Todos os dispositivos aparecem numa lista só e recebem o mesmo efeito.
/// </summary>
public partial class MainWindow
{
    private CorsairSdk? _cue;
    private CorsairBackend? _corsair;
    private OpenRgbBackend? _orgb;
    private RazerChromaBackend? _razer;
    private readonly Dictionary<string, List<LightDevice>> _devsByBackend = new();
    private List<LightDeviceVm> _lightVms = new();
    private DispatcherTimer? _lightTimer;
    private bool _lightRunning, _lightBusy, _lightInited;
    private bool _lightRunBusy, _lightShutdown;
    // Tentativa corrente de conexão por backend (vigia do defeito 4).
    private int _cueConnectAttempt, _orgbConnectAttempt, _razerConnectAttempt;
    private bool _orgbOpening;
    private CancellationTokenSource? _sdkCts;
    private string _effect = "static";
    private (byte R, byte G, byte B) _lightColor = (255, 255, 255);
    private readonly Stopwatch _lightClock = Stopwatch.StartNew();
    private readonly Dictionary<string, ((byte, byte, byte)[] Colors, long At)> _lightLast = new();
    private float _smoothValue = float.NaN;
    private int _lastLightError;
    private readonly Dictionary<string, int> _lightErrByDevice = new();
    private readonly DiagLog _diag = new();

    /// <summary>Linha do painel de diagnóstico da aba (últimas 80 linhas).</summary>
    private void Diag(string line)
    {
        string text = _diag.Add(DateTime.Now, line,
            System.Globalization.CultureInfo.CurrentCulture);
        if (LightDiag != null) { LightDiag.Text = text; LightDiag.ScrollToEnd(); }
    }

    // ---------- Status das integrações (S8): texto + pílula ----------

    private void PaintStatusPill(Border pill, Border dot, string status)
    {
        var (pilula, ponto) = IntegPresentation.StatusKindFor(status) switch
        {
            IntegStatusKind.Error => ("StatePillError", "StatePillDotError"),
            IntegStatusKind.Ok => ("StatePillOk", "StatePillDotOk"),
            IntegStatusKind.Warn => ("StatePillWarn", "StatePillDotWarn"),
            _ => ("StatePillNeutral", "StatePillDotNeutral"),
        };
        pill.Style = (Style)FindResource(pilula);
        dot.Style = (Style)FindResource(ponto);
    }

    private void SetLightStatus(string status)
    {
        LightStatus.Text = status;
        PaintStatusPill(LightStatusPill, LightStatusPillDot, status);
    }

    private void SetOrgbStatus(string status)
    {
        OrgbStatus.Text = status;
        PaintStatusPill(OrgbStatusPill, OrgbStatusPillDot, status);
    }

    private void SetRazerStatus(string status)
    {
        RazerStatus.Text = status;
        PaintStatusPill(RazerStatusPill, RazerStatusPillDot, status);
    }

    private void InitInteg()
    {
        if (_lightInited) return;
        _lightInited = true;
        foreach (var (name, r, g, b) in IntegPresentation.Swatches)
        {
            var btn = new Button
            {
                Width = 30, Height = 30, Margin = new Thickness(0, 0, 8, 8), Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = name, BorderBrush = (Brush)FindResource("LineStrong"), BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b)),
                Tag = (r, g, b),
                Template = SwatchTemplate(),
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, $"Cor {name}");
            btn.Click += (_, _) => { var (rr, gg, bb) = ((byte, byte, byte))btn.Tag; LightR.Value = rr; LightG.Value = gg; LightB.Value = bb; AnnounceImmediate(IntegPresentation.CurrentColorName(rr, gg, bb)); };
            LightSwatches.Children.Add(btn);
        }
        _lightTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _lightTimer.Tick += LightTick;
        LightColor_Changed(null, null!);
        BtnOrgbOpen.Content = IntegPresentation.OpenRgbButtonText(FindOpenRgb() != null);
        _ = ConnectAllAsync(); // primeira abertura da aba: tenta conectar em tudo
    }

    private static ControlTemplate SwatchTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        // Anel de foco do teclado: sem ele a amostra focada é
        // indistinguível das outras para quem navega sem mouse.
        var focused = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(3), "border"));
        border.Name = "border";
        template.Triggers.Add(focused);
        return template;
    }

    // ---------------- Conexões ----------------

    private async Task ConnectAllAsync(bool anunciar = false)
    {
        // Fechar a janela durante a espera do OpenRGB (4 s) ou do SDK
        // reconectava Corsair/OpenRGB/Razer depois do ShutdownInteg.
        if (_lightBusy || _lightShutdown) return;
        _lightBusy = true;
        // Tentativa nova, painel novo (defeito 4 do rodízio): sem
        // limpar, as falhas gravadas da tentativa anterior conviviam
        // com o "Conectando…" da corrente, como se a tentativa já
        // tivesse concluído e o selo estivesse preso.
        _diag.Clear();
        if (LightDiag != null) LightDiag.Text = "";
        DisableKeepingFocus(BtnLightConnect);
        try
        {
            await Task.WhenAll(ConnectCorsairAsync(), ConnectOrgbAsync(), ConnectRazerAsync());
            if (_lightShutdown) return;
            RebuildLightList();
            // Só anuncia quando veio do clique: a primeira abertura da aba
            // conecta sozinha e não deve tagarelar na navegação.
            if (anunciar) AnnounceTerminal(LightDevicesHint.Text);
        }
        catch (Exception ex)
        {
            AppLog.Warn("integracao", "Falha geral ao conectar a iluminação.", ex);
            Diag("Falha geral: " + UserErrorText.From(ex));
            if (anunciar) AnnounceTerminal("Falha ao conectar a iluminação: " + UserErrorText.From(ex));
        }
        finally { _lightBusy = false; EnableRestoringFocus(BtnLightConnect); }
    }

    /// <summary>Vigia de conexão (defeito 4 do rodízio): se a
    /// tentativa corrente seguir com o selo em "Conectando…" além do
    /// prazo puro, conclui o selo com o motivo curto. A decisão é de
    /// IntegPresentation (WatchdogShouldConclude/ConnectWatchdogText);
    /// aqui ficam só o prazo, a leitura do selo e a pintura. Se a
    /// tentativa real concluir depois do vigia, o texto dela
    /// sobrescreve (chega por último) e o diagnóstico registra os
    /// dois fatos.</summary>
    private async Task WatchConnectAsync(string backend, int attempt,
        Func<int> latestAttempt, Func<string?> currentText, Action<string> conclude)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(
                IntegPresentation.ConnectWatchdogSeconds));
            if (_closed || _lightShutdown) return;
            if (!IntegPresentation.WatchdogShouldConclude(
                    currentText(), attempt, latestAttempt())) return;
            conclude(IntegPresentation.ConnectWatchdogText(backend));
            Diag(backend + " · a tentativa estourou o prazo do vigia de conexão.");
            AppLog.WarnOnce("integracao",
                "Vigia de conexão concluiu o selo de " + backend + " por prazo.");
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("integracao", "Falha no vigia de conexão.", ex);
        }
    }

    private void RebuildLightList()
    {
        var devices = _devsByBackend.Values.SelectMany(x => x).ToList();
        var selected = IntegPresentation.SelectedAfterRebuild(
            _lightVms.Select(v => (v.Device.Key, v.Selected)),
            devices.Select(d => d.Key).ToList());
        _lightVms = devices
            .Select((d, i) => new LightDeviceVm { Device = d, Selected = selected[i] }).ToList();
        LightDevices.ItemsSource = _lightVms;
        int totalLeds = _lightVms.Sum(v => v.Device.LedCount);
        LightDevicesHint.Text = IntegPresentation.DevicesHint(
            _lightVms.Count, totalLeds);
        LightEmptyState.Visibility = _lightVms.Count == 0
            ? Visibility.Visible : Visibility.Collapsed;
        // Linha de estado do cartão EFEITO/COR: visível quando não há
        // dispositivo com LED na lista. A régua é só LedCount, SEM
        // Selected — propositalmente diferente da régua do clique de
        // ativar (Selected && LedCount > 0): configurar ≠ ativar.
        // O IsEnabled do contêiner LightControls NÃO entra aqui: ele é
        // o ramo A×B, decisão pendente de Gabriel.
        LightNoDeviceHint.Visibility = totalLeds == 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task ConnectCorsairAsync()
    {
        try
        {
            if (_cue == null)
            {
                _cue = new CorsairSdk();
                _corsair = new CorsairBackend(_cue);
                _cue.StateChanged += s => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!IntegPresentation.CorsairIsConnected(s) && _lightRunning)
                    { _corsair?.EndSession(); StopLighting(false); SetLightStatus(IntegPresentation.CorsairDisconnectedText(CorsairSdk.StateText(s))); }
                }));
            }
            _devsByBackend.Remove(_corsair!.Name);
            string? dllProblem = _cue.LoadDll();
            BtnLightSdk.Visibility = dllProblem != null ? Visibility.Visible : Visibility.Collapsed;
            if (dllProblem != null)
            {
                SetLightStatus(IntegPresentation.CorsairDllMissingText);
                return;
            }

            if (!IntegPresentation.CorsairIsConnected(_cue.State))
            {
                SetLightStatus("Conectando ao iCUE…");
                int cueAttempt = ++_cueConnectAttempt;
                _ = WatchConnectAsync("iCUE", cueAttempt,
                    () => _cueConnectAttempt, () => LightStatus.Text, SetLightStatus);
                var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                void OnState(int s) { if (IntegPresentation.CorsairIsTerminal(s)) tcs.TrySetResult(s); }
                _cue.StateChanged += OnState;
                int err;
                try
                {
                    err = _cue.Connect();
                    if (err != 0 || IntegPresentation.CorsairIsConnected(_cue.State)) tcs.TrySetResult(_cue.State);
                    await Task.WhenAny(tcs.Task, Task.Delay(6000));
                }
                finally { _cue.StateChanged -= OnState; }
                if (_lightShutdown) { _corsair.Shutdown(); return; }
                if (!IntegPresentation.CorsairIsConnected(_cue.State))
                {
                    SetLightStatus(IntegPresentation.CorsairConnectFailedText(
                        err != 0 ? CorsairSdk.ErrorText(err) : CorsairSdk.StateText(_cue.State)));
                    return;
                }
            }

            if (_lightShutdown) { _corsair.Shutdown(); return; }
            string? prob = null;
            var devs = await Task.Run(() => _cue.ReadDevices(out prob));
            if (_lightShutdown) { _corsair.Shutdown(); return; }
            if (prob != null) { SetLightStatus(prob); return; }
            _devsByBackend[_corsair.Name] = _corsair.Wrap(devs);

            Diag($"iCUE · DLL: {_cue.LoadedFrom} · sessão: {CorsairSdk.StateText(_cue.State)} · {PluralText.Count(devs.Count, "dispositivo", "dispositivos")}");
            foreach (var d in devs)
                Diag(IntegPresentation.CorsairDeviceDiag(d.TypeName, d.Model, d.Id,
                    d.InfoLedCount, d.LedCount, d.ChannelCount,
                    d.LedCount > 0 ? (int)d.LedIds[0] : null,
                    d.LedCount > 0 ? d.LedX[0] : null, d.LedReadInfo,
                    System.Globalization.CultureInfo.CurrentCulture));
            SetLightStatus(IntegPresentation.CorsairConnectedText(
                devs.Count, devs.Sum(d => d.LedCount)));
        }
        catch (Exception ex) { AppLog.Warn("integracao", "Falha na ação de iluminação.", ex); SetLightStatus("Falhou: " + UserErrorText.From(ex)); }
    }

    private async Task ConnectOrgbAsync()
    {
        try
        {
            SetOrgbStatus("Conectando ao OpenRGB…");
            int orgbAttempt = ++_orgbConnectAttempt;
            _ = WatchConnectAsync("OpenRGB", orgbAttempt,
                () => _orgbConnectAttempt, () => OrgbStatus.Text, SetOrgbStatus);
            _orgb ??= new OpenRgbBackend();
            _devsByBackend.Remove(_orgb.Name);
            var (devs, status) = await Task.Run(() => _orgb.Connect("127.0.0.1", 6742));
            if (_lightShutdown) { _orgb.Shutdown(); return; }
            if (devs.Count > 0) _devsByBackend[_orgb.Name] = devs;
            SetOrgbStatus(IntegPresentation.OpenRgbStatusText(status, devs.Count > 0));
            Diag("OpenRGB · " + status);
            foreach (var d in devs) Diag($"  {d.Name} · {d.Detail}");
        }
        catch (Exception ex) { AppLog.Warn("integracao", "Falha na ação do OpenRGB.", ex); SetOrgbStatus("OpenRGB: falhou: " + UserErrorText.From(ex)); }
    }

    private async Task ConnectRazerAsync()
    {
        try
        {
            SetRazerStatus("Conectando ao Razer Synapse…");
            int razerAttempt = ++_razerConnectAttempt;
            _ = WatchConnectAsync("Razer Chroma", razerAttempt,
                () => _razerConnectAttempt, () => RazerStatus.Text, SetRazerStatus);
            _razer ??= new RazerChromaBackend();
            _razer.EndSession();
            _devsByBackend.Remove(_razer.Name);
            var (devs, status) = await _razer.ConnectAsync();
            if (_lightShutdown) { _razer.Shutdown(); return; }
            if (devs.Count > 0) _devsByBackend[_razer.Name] = devs;
            SetRazerStatus("Razer Chroma: " + status);
            Diag("Razer Chroma · " + status);
        }
        catch (Exception ex) { AppLog.Warn("integracao", "Falha na ação do Razer Chroma.", ex); SetRazerStatus("Razer Chroma: falhou: " + UserErrorText.From(ex)); }
    }

    private async void BtnLightConnect_Click(object sender, RoutedEventArgs e)
    {
        if (_lightRunBusy)
        {
            AnnounceImmediate("Aguarde a iluminação terminar de assumir ou devolver o controle.");
            return;
        }
        if (_lightRunning) await StopLightingAsync(anunciar: false);
        AnnounceImmediate("Conectando aos programas de iluminação…");
        await ConnectAllAsync(anunciar: true);
    }

    private static string? FindOpenRgb()
    {
        try
        {
            // Downloads/Desktop são graváveis: sem teto, dezenas de
            // milhares de pastas OpenRGB* plantadas (cada uma com as
            // subpastas materializadas) prenderiam o clique.
            static List<(string, IReadOnlyList<string>)> FoundIn(string baseDir)
            {
                var found = new List<(string, IReadOnlyList<string>)>();
                if (!Directory.Exists(baseDir)) return found;
                var candidates = AppInstaller.TakeCapped(
                    Directory.EnumerateDirectories(baseDir, "OpenRGB*"),
                    IntegPresentation.MaxOpenRgbScan, out bool truncated);
                if (truncated)
                    AppLog.WarnOnce("integracao",
                        $"Pastas OpenRGB demais em {Path.GetFileName(baseDir)}: só as primeiras {IntegPresentation.MaxOpenRgbScan} foram examinadas.");
                foreach (string sub in candidates)
                {
                    var subDirs = AppInstaller.TakeCapped(
                        Directory.EnumerateDirectories(sub),
                        IntegPresentation.MaxOpenRgbScan, out bool subTruncated);
                    if (subTruncated)
                        AppLog.WarnOnce("integracao",
                            $"Subpastas demais numa candidata OpenRGB: só as primeiras {IntegPresentation.MaxOpenRgbScan} foram examinadas.");
                    found.Add((sub, subDirs));
                }
                return found;
            }
            var dirs = IntegPresentation.OpenRgbCandidateDirs(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                FoundIn(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads"),
                FoundIn(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
            foreach (var d in dirs)
            {
                string exe = Path.Combine(d, "OpenRGB.exe");
                if (File.Exists(exe)) return exe;
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao procurar o OpenRGB instalado.", ex); }
        return null;
    }

    private async void BtnOrgbOpen_Click(object sender, RoutedEventArgs e)
    {
        // Sem trava, duplo clique/Enter repetido durante a espera de
        // 4 s lançava um segundo servidor OpenRGB disputando a porta.
        if (_orgbOpening) return;
        _orgbOpening = true;
        try { await OpenOrgbAsync(); }
        finally { _orgbOpening = false; }
    }

    private async Task OpenOrgbAsync()
    {
        string? exe = FindOpenRgb();
        if (exe == null)
        {
            bool abriu = true;
            try { if (!OfficialUrl.Open("https://openrgb.org/")) throw new InvalidOperationException("URL recusada."); } catch (Exception ex) { abriu = false; AppLog.Warn("integracao", "Falha ao abrir o site do OpenRGB no navegador.", ex); }
            SetOrgbStatus(abriu
                ? "OpenRGB: abri o site openrgb.org no navegador. Baixe, descompacte (pode ser em Downloads ou Documentos), e volte aqui."
                : "OpenRGB: não consegui abrir o navegador. Acesse openrgb.org, baixe, descompacte (pode ser em Downloads ou Documentos), e volte aqui.");
            AnnounceTerminal(OrgbStatus.Text);
            return;
        }
        if (!IntegPresentation.IsStandardOpenRgbPath(exe,
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)))
        {
            var confirm = MessageBox.Show(this, IntegPresentation.OpenRgbConfirmPrompt(exe),
                "RESET EXPLODE · OpenRGB", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirm != MessageBoxResult.Yes)
            {
                SetOrgbStatus("OpenRGB: abertura cancelada. Se não foi você que baixou esse arquivo, apague a pasta.");
                AnnounceTerminal(OrgbStatus.Text);
                return;
            }
        }
        if (Privilege.IsElevated)
        {
            var confirmElevated = MessageBox.Show(this,
                "O RESET EXPLODE está aberto como administrador e este programa herdaria esse privilégio sem precisar:\n\n" + exe + "\n\nAbrir mesmo assim? O recomendado é fechar e abrir sem administrador.",
                "RESET EXPLODE · OpenRGB", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirmElevated != MessageBoxResult.Yes)
            {
                SetOrgbStatus("OpenRGB: abertura cancelada para não rodar como administrador.");
                AnnounceTerminal(OrgbStatus.Text);
                return;
            }
        }
        try
        {
            Process.Start(new ProcessStartInfo(exe, "--server --startminimized") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! })?.Dispose();
            SetOrgbStatus("OpenRGB: abrindo o servidor…");
            AnnounceImmediate(OrgbStatus.Text);
            await Task.Delay(4000);
            if (_lightRunBusy)
            {
                AnnounceImmediate("Aguarde a iluminação terminar de assumir ou devolver o controle.");
                return;
            }
            if (_lightRunning) await StopLightingAsync(anunciar: false);
            await ConnectAllAsync(anunciar: true);
        }
        catch (Exception ex) { AppLog.Warn("integracao", "Falha ao abrir o OpenRGB.", ex); SetOrgbStatus("OpenRGB: não consegui abrir: " + UserErrorText.From(ex)); AnnounceTerminal(OrgbStatus.Text); }
    }

    private async void BtnLightSdk_Click(object sender, RoutedEventArgs e)
    {
        if (_lightBusy) return;
        var ok = MessageBox.Show(this,
            IntegPresentation.SdkInstallPrompt(CorsairSdkInstaller.TargetPath),
            "RESET EXPLODE · SDK da Corsair", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (ok != MessageBoxResult.Yes) return;

        _lightBusy = true;
        DisableKeepingFocus(BtnLightSdk);
        DisableKeepingFocus(BtnLightConnect);
        AnnounceImmediate("Baixando e instalando o SDK da Corsair…");
        var cts = _sdkCts = new CancellationTokenSource();
        try
        {
            string msg = await CorsairSdkInstaller.InstallAsync(
                t => Dispatcher.BeginInvoke(new Action(() => { if (!_closed) SetLightStatus(t); })), cts.Token);
            if (_closed) return; // janela fechou durante o download: nada de tela nem de reconexao
            SetLightStatus(msg);
            AnnounceTerminal(msg);
            BtnLightSdk.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException) { if (_closed) return; SetLightStatus("Instalação do SDK cancelada."); return; }
        catch (Exception ex) { AppLog.Warn("integracao", "Falha ao baixar/instalar o SDK Corsair.", ex); if (_closed) return; SetLightStatus("Não foi possível instalar o SDK: " + UserErrorText.From(ex)); AnnounceTerminal(LightStatus.Text); return; }
        finally
        {
            cts.Dispose(); if (_sdkCts == cts) _sdkCts = null;
            _lightBusy = false;
            if (_closed) { /* janela fechada: sem foco nem tela; o fluxo pos-finally tambem para */ }
            else if (BtnLightSdk.Visibility == Visibility.Collapsed)
            {
                // Sucesso remove o botão focado: foco vai para o próximo
                // controle visível, não se perde na janela.
                BtnLightSdk.IsEnabled = true;
                _focusToRestore.Remove(BtnLightSdk);
                EnableRestoringFocus(BtnLightConnect);
                // Só foca se o foco se perdeu com o botão que sumiu;
                // quem já navegou para outro lugar não é puxado.
                if (System.Windows.Input.Keyboard.FocusedElement is null
                    || ReferenceEquals(
                        System.Windows.Input.Keyboard.FocusedElement, this))
                    BtnLightConnect.Focus();
            }
            else
            {
                EnableRestoringFocus(BtnLightSdk);
                EnableRestoringFocus(BtnLightConnect);
            }
        }
        if (_closed) return; // fechou durante a instalacao: nao reconecta em janela morta
        if (_lightRunBusy)
        {
            AnnounceImmediate("Aguarde a iluminação terminar de assumir ou devolver o controle.");
            return;
        }
        if (_lightRunning) await StopLightingAsync(anunciar: false);
        await ConnectAllAsync(anunciar: true);
    }

    // ---------------- Controle ----------------

    // Assumir/devolver controle chama SDK nativo (Corsair, sob gate) e
    // socket (OpenRGB, escrita com timeout de 3 s por dispositivo):
    // na janela, iCUE ou servidor travado congelava a interface a
    // cada clique. Agora roda fora da UI, com trava contra clique
    // duplo/conectar no meio e sem iniciar o timer se a janela fechou
    // durante a aquisição. Fechamento/desconexão seguem síncronos
    // (StopLighting), porque precisam terminar antes de liberar o SDK.
    private async void BtnLightRun_Click(object sender, RoutedEventArgs e)
    {
        if (_lightRunBusy) return;
        if (_lightBusy)
        {
            AnnounceImmediate("Aguarde a conexão com os programas de iluminação terminar.");
            return;
        }
        if (_lightRunning) { await StopLightingAsync(anunciar: true); return; }
        var sel = _lightVms.Where(v => v.Selected && v.Device.LedCount > 0).ToList();
        if (sel.Count == 0) { LightRunHint.Text = IntegPresentation.NoSelectionText; AnnounceImmediate(LightRunHint.Text); return; }
        LightRunHint.Text = "Assumindo o controle da iluminação…";
        bool exclusive = LightExclusive.IsChecked == true;
        _lightRunBusy = true;
        DisableKeepingFocus(BtnLightRun);
        try
        {
            var (problems, diag, error) =
                await Task.Run(() => AcquireLighting(sel, exclusive));
            foreach (string line in diag) Diag(line);
            if (error != null)
            {
                LightRunHint.Text = "Não foi possível assumir o controle da iluminação: " + error;
                AnnounceTerminal(LightRunHint.Text);
                return;
            }
            if (_lightShutdown)
            {
                // Janela fechou adquirindo: devolve e não liga o timer.
                await Task.Run(() => ReleaseLighting(sel));
                return;
            }
            _lightLast.Clear();
            _smoothValue = float.NaN;
            _lightRunning = true;
            BtnLightRun.Content = "Devolver ao original";
            LightRunHint.Text = IntegPresentation.RunHint(sel.Count, problems);
            AnnounceTerminal(LightRunHint.Text);
            _lightTimer!.Start();
        }
        catch (Exception ex)
        {
            AppLog.Warn("integracao", "Falha ao assumir o controle da iluminação.", ex);
            LightRunHint.Text = "Não foi possível assumir o controle da iluminação: " + UserErrorText.From(ex);
            AnnounceTerminal(LightRunHint.Text);
        }
        finally { _lightRunBusy = false; EnableRestoringFocus(BtnLightRun); }
    }

    /// <summary>Fora da UI: prioridade do iCUE + aquisição de cada dispositivo.</summary>
    private (List<string> Problems, List<string> Diag, string? Error)
        AcquireLighting(List<LightDeviceVm> sel, bool exclusive)
    {
        var problems = new List<string>();
        var diag = new List<string>();
        // Exceção no meio da aquisição (backend/socket) não pode deixar
        // dispositivo já adquirido sem timer nem liberação: devolve o
        // que já pegou e avisa.
        var acquired = new List<LightDeviceVm>();
        try
        {
            if (_cue != null && IntegPresentation.CorsairIsConnected(_cue.State) && sel.Any(v => v.Device.Backend == _corsair))
            {
                int pr = _cue.SetLayerPriority(255);
                diag.Add($"iCUE · prioridade da camada 255: {(pr == -1 ? "função ausente nesta versão do SDK" : CorsairSdk.ErrorText(pr))} · modo {(exclusive ? "exclusivo" : "compartilhado")}");
            }
            _lightErrByDevice.Clear();
            foreach (var v in sel)
            {
                int err = v.Device.Backend.Acquire(v.Device, exclusive);
                diag.Add($"Pedido de controle de \"{v.Name}\" ({v.Device.Backend.Name}): {v.Device.Backend.ErrorText(err)}");
                if (err != 0) problems.Add(IntegPresentation.ProblemText(v.Name, v.Device.Backend.ErrorText(err)));
                else acquired.Add(v);
            }
            return (problems, diag, null);
        }
        catch (Exception ex)
        {
            AppLog.Warn("integracao", "Falha ao assumir o controle da iluminação.", ex);
            foreach (var v in acquired)
            {
                try { v.Device.Backend.Release(v.Device); }
                catch (Exception releaseEx) { AppLog.WarnOnce("integracao", "Falha ao devolver dispositivo após erro de aquisição.", releaseEx); }
            }
            return (problems, diag, UserErrorText.From(ex));
        }
    }

    /// <summary>Libera dispositivos e encerra as sessões (contido por dispositivo).</summary>
    private static void ReleaseLighting(List<LightDeviceVm> selected)
    {
        var backends = new HashSet<ILightBackend>();
        foreach (var v in selected)
        {
            try { v.Device.Backend.Release(v.Device); backends.Add(v.Device.Backend); }
            catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao liberar um dispositivo de iluminação.", ex); }
        }
        foreach (var b in backends)
        {
            try { b.EndSession(); }
            catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao encerrar a sessão de iluminação.", ex); }
        }
    }

    /// <summary>Devolver pelo clique, fora da UI (socket/SDK podem demorar).</summary>
    private async Task StopLightingAsync(bool anunciar)
    {
        if (_lightRunBusy) return;
        _lightRunBusy = true;
        var selected = _lightVms.Where(v => v.Selected).ToList();
        _lightTimer?.Stop();
        _lightRunning = false;
        BtnLightRun.Content = "Ativar controle";
        LightLive.Text = "";
        DisableKeepingFocus(BtnLightRun);
        try { await Task.Run(() => ReleaseLighting(selected)); }
        catch (Exception ex)
        {
            AppLog.Warn("integracao", "Falha ao devolver o controle da iluminação.", ex);
        }
        finally { _lightRunBusy = false; if (!_closed) EnableRestoringFocus(BtnLightRun); }
        if (_closed) return; // janela fechou ao devolver o controle: nada de tela
        LightRunHint.Text = IntegPresentation.ReleasedText;
        if (anunciar) AnnounceTerminal(LightRunHint.Text);
    }

    private void StopLighting(bool release, bool anunciar = false)
    {
        _lightTimer?.Stop();
        _lightRunning = false;
        BtnLightRun.Content = "Ativar controle";
        LightLive.Text = "";
        if (!release) return;
        ReleaseLighting(_lightVms.Where(v => v.Selected).ToList());
        LightRunHint.Text = IntegPresentation.ReleasedText;
        if (anunciar) AnnounceTerminal(LightRunHint.Text);
    }

    private void ShutdownInteg()
    {
        _lightShutdown = true;
        _sdkCts?.Cancel();
        try { StopLighting(true); }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao parar a iluminação no fechamento.", ex); }
        try { _corsair?.Shutdown(); }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao encerrar a ponte Corsair no fechamento.", ex); }
        try { _cue?.Dispose(); }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao liberar o SDK Corsair no fechamento.", ex); }
        try { _orgb?.Shutdown(); }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao encerrar o OpenRGB no fechamento.", ex); }
        try { _razer?.Shutdown(); }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao encerrar o Razer Chroma no fechamento.", ex); }
    }

    private void LightFx_Checked(object sender, RoutedEventArgs e)
    {
        if (LightLive == null) return;
        _effect = (string)((FrameworkElement)sender).Tag;
        _smoothValue = float.NaN;
        _lightLast.Clear();
    }

    private void LightColor_Changed(object? sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (LightLive == null) return;
        _lightColor = IntegPresentation.RgbFromSliders(LightR.Value, LightG.Value, LightB.Value);
        LightPreview.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(_lightColor.R, _lightColor.G, _lightColor.B));
        System.Windows.Automation.AutomationProperties.SetName(LightPreview,
            IntegPresentation.CurrentColorName(_lightColor.R, _lightColor.G, _lightColor.B));
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        LightRText.Text = IntegPresentation.ChannelText(LightR.Value, culture);
        LightGText.Text = IntegPresentation.ChannelText(LightG.Value, culture);
        LightBText.Text = IntegPresentation.ChannelText(LightB.Value, culture);
        LightBrightText.Text = IntegPresentation.BrightnessText(LightBright.Value, culture);
        LightSpeedText.Text = IntegPresentation.SpeedText(LightSpeed.Value, culture);
        _lightLast.Clear();
    }

    // ---------------- Efeitos ----------------

    private float? GpuTemperature() =>
        IntegPresentation.PickGpuTemperature(_monitor.Rows);

    /// <summary>Valor ao vivo que dirige o efeito (temperatura ou carga), já suavizado. Null se o sensor não responde.</summary>
    private float? LiveValue()
    {
        float? raw = IntegPresentation.RawLiveValue(_effect,
            _monitor.CpuTemperature, _effect == "gpu" ? GpuTemperature() : null,
            _monitor.CpuLoad);
        if (raw == null) return null;
        _smoothValue = LightEffects.Smooth(_smoothValue, raw.Value);
        return _smoothValue;
    }

    private void LightTick(object? sender, EventArgs e)
    {
        double t = _lightClock.Elapsed.TotalSeconds;
        double bright = LightBright.Value / 100.0;
        double speed = LightSpeed.Value;
        var (cr, cg, cb) = _lightColor;

        (byte, byte, byte)? live = null;
        if (LightFrame.IsLiveEffect(_effect))
        {
            var (color, text) = LightFrame.Live(_effect, LiveValue());
            live = color;
            LightLive.Text = text;
        }
        else LightLive.Text = "";

        long now = Environment.TickCount64;
        foreach (var vm in _lightVms)
        {
            var d = vm.Device;
            if (IntegPresentation.ShouldSkipDevice(vm.Selected, d.LedCount,
                    d.Backend == _corsair,
                    _cue != null && IntegPresentation.CorsairIsConnected(_cue.State))) continue;

            bool have = _lightLast.TryGetValue(d.Key, out var last);
            if (LightFrame.IsThrottled(have, now - last.At, d.Backend.MinIntervalMs)) continue;

            var cols = new (byte, byte, byte)[d.LedCount];
            for (int i = 0; i < cols.Length; i++)
                cols[i] = LightFrame.ColorFor(_effect, (cr, cg, cb), live, d.LedX[i], t, speed, bright);

            // só reenvia se mudou (ou a cada 2 s, para o fabricante não retomar as luzes)
            if (have && LightFrame.IsDuplicateWithinWindow(have, now - last.At, last.Colors.AsSpan().SequenceEqual(cols))) continue;
            int err = d.Backend.Send(d, cols);
            _lightLast[d.Key] = (cols, now);
            if (IntegPresentation.ShouldReportError(
                    _lightErrByDevice.TryGetValue(d.Key, out int prevErr) ? prevErr : null, err))
            {
                _lightErrByDevice[d.Key] = err;
                Diag($"Cores enviadas a \"{vm.Name}\" ({d.Backend.Name}, {cols.Length} LEDs, primeiro = {cols[0].Item1},{cols[0].Item2},{cols[0].Item3}): {d.Backend.ErrorText(err)}");
            }
            if (err != 0 && err != _lastLightError)
                LightRunHint.Text = IntegPresentation.ProblemText(vm.Name, d.Backend.ErrorText(err));
            _lastLightError = err;
        }
    }
}

