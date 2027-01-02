using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

// Os campos descartáveis (CTS, timers, monitores) são encerrados no
// evento Closed da janela, que é o ciclo de vida do WPF; IDisposable
// numa Window não seria chamado por ninguém.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "Campos descartáveis encerrados no evento Closed da janela WPF.")]
public partial class MainWindow : Window
{
    private readonly SensorMonitor _monitor;
    private readonly DispatcherTimer _timer;
    private readonly ICollectionView _view;
    private string? _category;   // filtro por chip (null = todos)
    private string _search = ""; // filtro por texto

    /// <summary>Grupos de sensores recolhidos (chave = nome interno do
    /// hardware), espelho em memória de AppSettings.SensorCollapsedGroups
    /// (emenda de 2026-12-20 à spec de Sensores do zero).</summary>
    private readonly HashSet<string> _collapsedSensorGroups = new(StringComparer.Ordinal);

    /// <summary>Chaves de grupo ja registradas como sem alternador ao
    /// aplicar o estado (log uma vez por chave, sem inundar a cada
    /// regeneracao de conteineres).</summary>
    private readonly HashSet<string> _sensorGroupKeysSemAlternador = new(StringComparer.Ordinal);

    /// <summary>Reagendamento pendente de ApplySensorGroupStates:
    /// no maximo uma tentativa extra por cadeia de chamadas; a trava
    /// so libera quando o gerador alcanca ContainersGenerated, entao
    /// a cadeia sempre termina (nunca se reposta indefinidamente).</summary>
    private bool _sensorGroupStateReagendado;

    /// <summary>Os botoes do glossario do Low nascem uma unica vez
    /// (MF-LOW-EXPLAIN-LIGACAO); o ApplyLowMode roda a cada troca de
    /// modo e nao pode duplicar os termos do painel.</summary>
    private bool _lowGlossaryBuilt;

    // Placa de vídeo
    private List<GpuInfo> _gpus = new();
    private GpuInfo? _gpu;

    // Stress test
    private readonly StressTester _stress = new();
    private readonly List<double> _tempHistory = new();
    private const int HistoryLength = 300; // 5 min a 1 amostra/s
    private long _stressStartTimestamp;
    private TimeSpan _stressDuration;
    private double _tempLimit = 90;
    private float _stressMaxTemp;
    private readonly StressSupervisor _stressSupervisor = new();
    private readonly StressWatchdog _stressWatchdog = new();
    private bool _stressRamPartialWarned;
    private bool _stressRamThisRun;
    private string? _stressStopPendingReason;

    // Jogos
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly HowManyFpsClient _fpsApi = new();
    private List<GameRow> _gameRows = new();
    private ListCollectionView? _gameView;
    private CancellationTokenSource? _gameFetch;
    private bool _gamesOpened; // API de FPS só depois de abrir a página de jogos
    private string _cpuName = "", _gpuName = "";
    private double _cpuIdx, _gpuIdx;

    // Gargalo + overlay
    private readonly FrameMonitor _frames = new();
    private BottleneckSession? _bnSession;
    private BottleneckSession? _lastBnSession;
    private int _bnMilestone;
    // Checagens só leitura coletadas em segundo plano durante a
    // sessão do Gargalo: os fatos de RAM derivados delas alimentam
    // o Assistente de upgrade no fim da sessão. Coleta pendente ou
    // com falha no fim = fatos null (sem leitura, sem afirmação).
    private Task<ReadOnlyChecks.Data>? _bnCheckData;
    // Sem índice ainda: o padrão 0 é inválido e o marcador some
    // (nascer em 1 desenhava 'equilibrado' inventado no centro).
    private double _balanceRatio;
    private OverlayWindow? _overlay;
    private DispatcherTimer? _overlayTimer;
    private bool _overlayReady;
    private const int HotkeyId = 0x5245; // "RE"

    // RESET BENCH
    private readonly BenchRenderer _bench = new();
    private System.Windows.Media.Imaging.WriteableBitmap? _benchBitmap;
    private CancellationTokenSource? _benchCts;
    private CancellationTokenSource? _optCts;
    private DispatcherTimer? _benchTimer;
    private long _benchStart; // timestamp monotônico
    private string _benchPhase = "";
    private long _benchPhaseStart; // timestamp monotônico

    // RESET OTIMIZA
    private List<BackgroundApp> _apps = new();
    private readonly List<Tweak> _tweaks = WindowsTweaks.All(); // só as definições; o estado é lido ao abrir a página
    private bool _optInit;
    private bool _optLoading;
    private int _optAppsGen;

    // Stress de GPU (estilo FurMark)
    private readonly GpuBurn _burn = new();
    private bool _gpuBurnOn;
    private double _gpuTempLimit = 85;
    private float _gpuMaxTemp;
    private readonly List<double> _gpuTempHistory = new();

    private Brush Fg => (Brush)FindResource("Fg");
    private Brush Ink => (Brush)FindResource("Ink");
    private Brush Muted => (Brush)FindResource("Muted");
    private Brush Card => (Brush)FindResource("Card");

    private readonly AdminAction? _pendingAdminAction;
    private readonly Dictionary<RadioButton, string> _navOriginalLabels = new();
    private bool _tickFalhou;
    private bool _sensorRefreshFailed;
    private DateTimeOffset _lastWakeRefresh = DateTimeOffset.MinValue;

    public MainWindow(AdminAction? pendingAdminAction = null,
        (string Version, string Nonce)? updatedNotice = null,
        string? revertedVersion = null)
    {
        _pendingAdminAction = pendingAdminAction;
        _updatedNotice = updatedNotice;
        _revertedVersion = revertedVersion;
        InitializeComponent();
        // Versão da lateral vem da assembly (csproj), nunca hardcoded no
        // XAML: bump de versão não pode divergir da tela em silêncio.
        SideVersion.Text = "v" + (System.Reflection.Assembly.GetExecutingAssembly()
            .GetName().Version?.ToString(3) ?? "");
        ThemeManager.Apply(_settings.LightTheme);
        ApplyLowMode();
        UpdateThemeButton();
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        // MF-SONO-RETOMADA-SENSORES: sono/hibernação e bloqueio de
        // sessão não tinham NENHUM tratamento — os sensores podiam
        // voltar congelados do driver sem sinal nenhum (E2-18).
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
        ShowPage("PageDash");
        // MF-MYHOME-LIGACAO: "Ver em..." da My Home navega pela casca
        // (a pagina nao navega sozinha — contrato PartActivated).
        PageMyHome.PartActivated += OnMyHomePartActivated;

        // Sensores: a lista começa vazia e é preenchida quando a detecção do hardware termina (LoadHardwareAsync).
        _monitor = new SensorMonitor();
        _view = CollectionViewSource.GetDefaultView(_monitor.Rows);
        // Grupo pelo nome de EXIBIÇÃO do hardware (spec de Sensores do
        // zero, §4.1): o título do grupo é o que a pessoa lê ("Memória
        // RAM", "Memória virtual"); o nome cru continua sendo a chave
        // interna (coleta, persistência do recolhido, seletores).
        _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SensorRow.HardwareDisplayName)));
        // Dentro do grupo: a régua de sempre (Order) com desempate pelo
        // nome de exibição — a mesma do GpuLive.
        _view.SortDescriptions.Add(new SortDescription(nameof(SensorRow.Order), ListSortDirection.Ascending));
        _view.SortDescriptions.Add(new SortDescription(nameof(SensorRow.DisplayName), ListSortDirection.Ascending));
        SensorGrid.ItemsSource = _view;
        // Estado recolhido dos grupos (emenda de 2026-12-20): nasce do
        // que ficou salvo nas preferências e é reaplicado a cada
        // geração de contêineres (a vista se reconstrói no filtro).
        foreach (string g in _settings.SensorCollapsedGroups)
            _collapsedSensorGroups.Add(g);
        SensorGrid.ItemContainerGenerator.StatusChanged += (_, _) =>
            ApplySensorGroupStates();
        SystemSub.Text = "Lendo informações do sistema…";
        StatusText.Text = "Detectando o hardware…";

        InitBench();
        _ = SnapshotUsbAsync();
        _ = RefreshDrivesAsync();
        TitlePage.Text = "Visão geral";
        UpdateDashboard();

        // A janela aparece já; as coletas pesadas (WMI, sensores, GPU) rodam em paralelo fora da thread da janela.
        Loaded += async (_, _) =>
        {
            // Contexto do relançamento elevado: só informa; nada é executado sozinho.
            if (_pendingAdminAction is { } pending && Privilege.IsElevated)
                MessageBox.Show(this, 
                    $"O RESET EXPLODE reabriu como administrador para {Privilege.Describe(pending)}.\n\n" +
                    "Nenhuma alteração foi feita automaticamente: repita a ação para continuar.",
                    "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
            TryAutoArmSentinel();
            InitUpdateOnLoaded();
            // Recolhe pastas temporárias próprias velhas (fechamento ou
            // crash no meio de bench/driver/SDK deixava centenas de MB
            // para sempre). Fora da thread da janela e sem travar a
            // abertura; só prefixo próprio + Guid, velha e sem link.
            _ = Task.Run(() =>
            {
                try
                {
                    int removed = DriverManager.CleanupStaleDownloadFolders(
                        System.IO.Path.GetTempPath(), DateTime.UtcNow);
                    // Bench de disco cria a pasta na raiz da unidade
                    // testada, fora do Temp: varre também as raízes
                    // fixas e removíveis prontas (bench aceita as duas).
                    foreach (DriveInfo drive in DriveInfo.GetDrives())
                    {
                        if (!DriverManager.SweepEligible(drive.DriveType, drive.IsReady))
                            continue;
                        removed += DriverManager.CleanupStaleDownloadFolders(
                            drive.RootDirectory.FullName, DateTime.UtcNow);
                    }
                    if (removed > 0)
                        AppLog.Info("temporarios",
                            $"{removed} pasta(s) temporária(s) antiga(s) do programa removida(s).");
                }
                catch (Exception ex)
                {
                    AppLog.Warn("temporarios",
                        "Varredura de temporários antigos falhou.", ex);
                }
            });
            try { await LoadHardwareAsync(); }
            catch (Exception ex) { AppLog.Error("abertura", "Falha ao carregar o hardware; a janela continua aberta.", ex); }
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) =>
        {
          try
          {
            // Durante a cena de GPU as leituras de sensores (NVML/driver) ficam pausadas: cada consulta trava o driver
            // por um instante e aparecia como engasgo no 1% low do benchmark.
            // A supervisão do stress NÃO pausa junto: sem leitura nova,
            // a temperatura conta como ausência e a carência aborta.
            if (_gpuBenchActive) { SuperviseStressGuarded(sensorsPaused: true); _stressWatchdog.Heartbeat(); return; }
            bool loteNovo = false;
            try { loteNovo = await _monitor.RefreshAsync(); if (loteNovo) _sensorRefreshFailed = false; }
            catch (Exception ex)
            {
                _sensorRefreshFailed = true;
                // Supervisão do stress não pode depender da leitura:
                // se Refresh falhar sempre, a parada térmica/duração
                // precisa continuar rodando com a última leitura.
                if (!_tickFalhou) AppLog.Error("leitura-ao-vivo", "Falha ao atualizar sensores; supervisão do stress segue.", ex);
                _tickFalhou = true;
            }
            // Segurança antes do cosmético: exceção no painel não pode
            // desligar a parada térmica/duração. A supervisão e o
            // watchdog rodam em TODO tick, mesmo sem lote novo.
            SuperviseStressGuarded(sensorsPaused: false);
            _stressWatchdog.Heartbeat();
            UpdateStressPanel();
            // MF-TICK-REENTRANTE (C1): o handler é async e o timer
            // volta a disparar enquanto um RefreshAsync lento não
            // concluiu; esse tick seguinte recebia false (coleta em
            // voo) e mesmo assim atualizava painéis e coletava
            // amostras sobre o lote vencido — e a continuação do
            // tick original repetia o mesmo bloco depois. Painéis,
            // alertas e amostras agora só rodam com lote novo
            // aplicado neste tick; sem lote novo, o tick encerra
            // depois da supervisão.
            if (loteNovo)
            {
                if (_monitor.IsOpen) StatusText.Text = ShellPresentation.SensorsStatus(
                    _monitor.Rows.Count, DateTime.Now, CultureInfo.CurrentCulture);
                UpdateThermalAlerts();
                UpdateFanAlerts();
                UpdateResourceAlerts();
                CollectSessionSample();
                if (++_batteryTick >= 300) { _batteryTick = 0; _ = UpdateBatteryAlertsAsync(); }
                if (++_diskAlertTick >= 300) { _diskAlertTick = 0; _ = UpdateDiskAlertsAsync(); }
                UpdateSensorEmpty(announce: false);
                UpdateGpuLive();
                UpdateCpuSensorWarning();
                CollectDashSample();
                UpdateBottleneck();
                if (PageBench.IsVisible) UpdateBenchLive();
                if (PageMyHome.IsVisible) RefreshMyHome();
                if (PageOptimize.IsVisible) UpdateRamStatus();
            }
            _tickFalhou = false;
          }
          catch (Exception ex)
          {
            // Leitura ao vivo não pode derrubar o programa: registra uma vez
            // por sequência de falhas e tenta de novo no próximo segundo.
            if (!_tickFalhou) AppLog.Error("leitura-ao-vivo", "Falha na atualização periódica contida.", ex);
            _tickFalhou = true;
          }
        };
        _timer.Start();

        StateChanged += (_, _) =>
        {
            bool max = WindowState == WindowState.Maximized;
            Root.Margin = new Thickness(0); // MaximizeHook limita a janela à área útil: não há mais sobra de 7 px
            BtnMax.Content = max ? "" : "";
            BtnMax.ToolTip = max ? "Restaurar" : "Maximizar";
            System.Windows.Automation.AutomationProperties.SetName(
                BtnMax, EnergyNetPresentation.MaximizeAccessibleName(max));
        };
        Closing += OnJournalClosing;
        Closed += (_, _) =>
        {
            _closed = true;
            // Fechar cancela tudo: continuação de tarefa longa não pode
            // escrever na janela fechada nem gravar histórico depois.
            // Cada passo contido: um que lança não pula os seguintes
            // (overlay aberto manteria o processo vivo sem janela).
            void Step(string name, Action action)
            {
                try { action(); }
                catch (Exception ex) { AppLog.Warn("fechamento", $"Falha ao {name} no fechamento.", ex); }
            }
            Step("salvar perfil pendente", () => { if (_profileSavePending) FlushProfileSave(); });
            Step("parar timers", () =>
            {
                _timer.Stop(); _overlayTimer?.Stop();
                _benchTimer?.Stop(); _usbDebounce?.Stop();
                _updateDelayTimer?.Stop();
            });
            Step("parar watchdog do stress", () => _stressWatchdog.Dispose());
            Step("parar stress", () =>
            {
                // Stop devolve se a thread confirmou a parada: no
                // fechamento ninguém tenta de novo (o tick já parou),
                // então parada não confirmada vira registro, nunca
                // silêncio que afirma o contrário (D3).
                bool cpuStopped = _stress.Stop();
                bool gpuStopped = _burn.Stop();
                if (!cpuStopped || !gpuStopped)
                {
                    string cpuText = cpuStopped ? "parada" : "sem confirmação";
                    string gpuText = gpuStopped ? "parada" : "sem confirmação";
                    AppLog.Warn("fechamento",
                        "Parada do stress não confirmada no fechamento " +
                        "(CPU " + cpuText + ", GPU " + gpuText + "). " +
                        "As threads são de fundo e terminam com o processo.");
                }
            });
            Step("cancelar tarefas", () =>
            {
                _benchCts?.Cancel(); _gameBenchCts?.Cancel();
                _netCts?.Cancel(); _ocCts?.Cancel(); _drvCts?.Cancel();
                _gameFetch?.Cancel(); _launchCts?.Cancel();
                _gpuBench?.Cancel(); _rtBench?.Cancel(); _appsCts?.Cancel();
                _makerCts?.Cancel(); _steamCts?.Cancel(); _optCts?.Cancel();
                _updateCts?.Cancel(); _energyCts?.Cancel();
            });
            Step("fechar overlay", () => _overlay?.Close());
            Step("fechar toast", () => _toast?.Close());
            Step("parar coleta de frames", () => _frames.Dispose());
            Step("remover hotkey", () =>
                UnregisterHotKey(new System.Windows.Interop.WindowInteropHelper(this).Handle, HotkeyId));
            Step("encerrar integrações", ShutdownInteg);
            Step("desinscrever tema do Windows", () =>
                Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged);
            Step("desinscrever energia e sessão", () =>
            {
                Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
            });
            Step("liberar drivers do Windows Update", () =>
            {
                // _drvWu guarda objetos COM vivos: sem liberar aqui,
                // eles só eram soltos na troca da lista ou após
                // instalar (MF-FECHAMENTO, grau baixo).
                DriverManager.ReleaseWuDrivers(_drvWu);
                _drvWu = new();
            });
            Step("fechar sensores", () => _monitor.Dispose());
        };
    }

    private void OnUserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        // Alternar alto contraste/tema do Windows com o app aberto reaplica
        // a paleta sem reiniciar.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            ThemeManager.Apply(_settings.LightTheme);
            UpdateThemeButton();
        }));
    }

    private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e) =>
        OnWakeSignal(WakeResumeRules.FromPowerMode(e.Mode));

    private void OnSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e) =>
        OnWakeSignal(WakeResumeRules.FromSessionReason(e.Reason));

    /// <summary>Retomada do sono/hibernação ou do bloqueio: o driver
    /// pode devolver cache congelado sem exceção, então a retomada
    /// pede leitura imediata (coalescida pela régua pura), marca a
    /// lacuna na sessão em gravação e nunca escreve em janela fechada.</summary>
    private void OnWakeSignal(WakeSignal signal)
    {
        if (!WakeResumeRules.ShouldRefresh(signal)) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_closed) return;
            DateTimeOffset now = DateTimeOffset.Now;
            if (WakeResumeRules.IsDuplicate(_lastWakeRefresh, now)) return;
            _lastWakeRefresh = now;
            AppLog.Info("retomada",
                $"Sinal de retomada ({signal}); leitura imediata dos sensores solicitada.");
            MarkWakeInSession(now);
            _ = RefreshSensorsAfterWakeAsync();
        }));
    }

    private void MarkWakeInSession(DateTimeOffset now)
    {
        if (!_session.IsRecording) return;
        if (!_session.Mark("Retomada do sistema (sono/bloqueio)", now)) return;
        SessionMarker marker = _session.Markers[^1];
        EnqueueJournal(() => SessionJournal.WriteLineDurable(
            JournalPath, SessionJournal.MarkerLine(marker), append: true));
        UpdateSessionStatus();
    }

    private async Task RefreshSensorsAfterWakeAsync()
    {
        bool loteNovo;
        try { loteNovo = await _monitor.RefreshAsync(); }
        catch (Exception ex)
        {
            AppLog.Warn("retomada",
                "Falha na leitura imediata após a retomada; o temporizador segue tentando.", ex);
            return;
        }
        if (_closed || !loteNovo) return;
        UpdateCpuSensorWarning();
        UpdateDashboard();
    }

    /// <summary>Coletas lentas da abertura, em paralelo e fora da thread da janela; cada parte preenche a tela quando fica pronta.</summary>
    private async Task LoadHardwareAsync()
    {
        async Task LoadInfo()
        {
            try
            {
                var info = await Task.Run(SystemInfoCollector.Collect);
                if (_closed) return; // fechou durante a coleta: sem escrever na janela morta
                InfoCategories.ItemsSource = info;
                InfoCategories.SelectedIndex = 0;
                InfoEmpty.Visibility = Visibility.Collapsed;
                SystemSub.Text = $"{Environment.MachineName} · {info.Count} categorias";
            }
            catch (Exception ex) { AppLog.Warn("sistema", "Falha ao ler as informações do sistema.", ex); SystemSub.Text = $"Não foi possível ler as informações do sistema: {UserErrorText.From(ex)}"; InfoEmpty.Text = "Não foi possível ler as informações do sistema. Feche e abra o programa de novo para tentar outra vez."; }
        }

        async Task LoadSensors()
        {
            try { await _monitor.OpenAsync(); }
            catch (Exception ex) { AppLog.Warn("sensores", "Falha ao abrir os sensores.", ex); if (!_closed) StatusText.Text = $"Sensores indisponíveis: {UserErrorText.From(ex)}"; return; }
            if (_closed) return;
            try { await _monitor.RefreshAsync(); }
            catch (Exception ex) { AppLog.Warn("sensores", "Falha na primeira leitura dos sensores; as próximas tentativas seguem no temporizador.", ex); }
            if (_closed) return;
            UpdateCpuSensorWarning();
            AddChip("Todos", null, isChecked: true);
            foreach (var c in _monitor.Rows.Select(r => r.Category).Distinct().OrderBy(x => x))
                AddChip(c, c);
            UpdateDashboard();
        }

        async Task LoadGpu()
        {
            try { _gpus = await Task.Run(GpuInfoCollector.Collect); }
            catch (Exception ex) { _gpus = new(); AppLog.Warn("gpu", "Falha ao coletar informações da GPU.", ex); }
            // Fechou durante a detecção: não inicializa overlay/gargalo/OC
            // (o InitBottleneckAndOverlay ligaria a coleta de frames
            // depois do passo de fechamento que a parou).
            if (_closed) return;
            for (int i = 0; i < _gpus.Count && _gpus.Count > 1; i++)
            {
                var g = _gpus[i];
                var chip = new RadioButton { Content = g.DisplayName, GroupName = "Gpu", Style = (Style)FindResource("Chip"), IsChecked = i == 0 };
                System.Windows.Automation.AutomationProperties.SetName(chip, $"{g.DisplayName} (placa de vídeo)");
                chip.Checked += (_, _) => ShowGpu(g);
                GpuChips.Children.Add(chip);
            }
            if (_gpus.Count > 0) ShowGpu(_gpus[0]);
            else GpuEmpty.Visibility = Visibility.Visible;

            // Dependem do nome da GPU/CPU
            InitGames();
            InitBottleneckAndOverlay();
            InitOc();
            UpdateDashboard();
        }

        await Task.WhenAll(LoadInfo(), LoadSensors(), LoadGpu());
    }

    // ---------------- Sensores da CPU (PawnIO) ----------------

    /// <summary>Mostra o aviso no menu quando temperatura/consumo da CPU não respondem, com o motivo provável.</summary>
    private void UpdateCpuSensorWarning()
    {
        if (!_monitor.IsOpen) return; // ainda detectando: não acusar falta de sensor antes da hora
        var p = _monitor.DiagnoseCpuSensors();
        CpuSensorWarn.Visibility = p == SensorMonitor.CpuSensorProblem.None ? Visibility.Collapsed : Visibility.Visible;
        CpuSensorWarnText.Text = ShellPresentation.CpuSensorWarning(p);
    }

    private void BtnFixCpuSensors_Click(object sender, RoutedEventArgs e)
    {
        var p = _monitor.DiagnoseCpuSensors();
        string why = SensorMonitor.Explain(p);

        // Serviço de sensores (fatia 3C-F3): a oferta principal
        // vem do estado VERIFICADO na hora (detecção SCM + PawnIO
        // presente?), pela função pura da apresentação — não do
        // diagnóstico presumido. Instalar/reparar é a oferta
        // principal; recusada ela, o fluxo cai para as ofertas de
        // hoje (elevar só desta vez e o PawnIO pelo winget), que
        // seguem alcançáveis abaixo, sem mudança.
        SensorServiceStatus serviceStatus = SensorMonitor.DetectServiceStatus();
        bool pawnIoInstalled = SensorMonitor.IsPawnIOInstalled;
        ShellPresentation.SensorServiceOfferKind offer =
            ShellPresentation.SensorServiceOfferKindFor(serviceStatus, pawnIoInstalled);
        if (offer is ShellPresentation.SensorServiceOfferKind.InstallService
            or ShellPresentation.SensorServiceOfferKind.RepairService)
        {
            var (offerTitle, offerText) = ShellPresentation.SensorServiceOfferText(offer);
            if (Privilege.IsElevated)
            {
                // Clique repetido já elevado (a regra da casa: a
                // instância elevada NUNCA executa ao abrir — ela
                // avisa e o Gabriel repete o clique): executa o
                // plano com as primitivas reais e mostra o
                // desfecho pelo estado RE-verificado depois da
                // execução (SCM + a sonda de lote fresco pelo
                // pipe, a mesma do DecideSource) — nunca o
                // presumido pelo clique.
                var plan = SensorServiceInstallPlan.PlanInstall(
                    new SensorServiceInstallState(pawnIoInstalled, serviceStatus));
                SensorServiceInstallReport report = SensorServiceInstaller.ExecuteInstall(
                    plan, new SensorServiceScmPrimitives(),
                    Environment.ProcessPath ?? "", TimeSpan.FromSeconds(30));
                SensorServiceStatus after = SensorMonitor.DetectServiceStatus();
                SensorBatch? lote = new SensorPipeClient().TryReadLatest(TimeSpan.FromSeconds(2));
                bool loteFresco = SensorServiceRules.DecideSource(after, lote is not null)
                    == SensorSource.Service;
                MessageBox.Show(this,
                    ShellPresentation.SensorServiceInstallResultText(after, loteFresco, report),
                    "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
                UpdateCpuSensorWarning();
                return;
            }
            var offerAnswer = MessageBox.Show(this, offerText +
                    "\n\nReabrir agora como administrador para continuar? Nenhuma alteração será feita " +
                    "automaticamente: depois de reabrir, repita o clique para executar.",
                offerTitle, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (offerAnswer == MessageBoxResult.Yes)
            {
                if (Privilege.TryRelaunchElevated(AdminAction.InstallSensorService)) Close();
                else MessageBox.Show(this, "Elevação cancelada. Nenhuma alteração foi feita.",
                    "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            // Oferta do serviço recusada: segue para a oferta
            // secundária de hoje (elevar só desta vez), abaixo.
        }

        if (p == SensorMonitor.CpuSensorProblem.NotElevated)
        {
            var answer = MessageBox.Show(this, why + "\n\nReabrir agora como administrador? " +
                    "Se cancelar, o programa continua aberto e utilizável, só sem temperatura e consumo da CPU.",
                "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer == MessageBoxResult.Yes)
            {
                if (Privilege.TryRelaunchElevated(AdminAction.ReadCpuSensors)) Close();
                else MessageBox.Show(this, "Elevação cancelada. O programa continua aberto, sem os sensores internos da CPU.",
                    "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            return;
        }
        if (p != SensorMonitor.CpuSensorProblem.PawnIOMissing)
        {
            MessageBox.Show(this, why, "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // winget vem com o Windows 11 e com o Windows 10 atualizado (App Installer).
        string winget = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                               @"Microsoft\WindowsApps\winget.exe");
        if (!System.IO.File.Exists(winget))
        {
            MessageBox.Show(this, why + "\n\nO instalador de pacotes do Windows (winget) não foi encontrado neste PC. " +
                            "Atualize o \"Instalador de Aplicativo\" pela Microsoft Store e use o botão de novo, " +
                            "ou instale o PawnIO (autor: namazso) manualmente.",
                            "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (Privilege.IsElevated)
        {
            MessageBox.Show(this, why + "\n\nPara instalar o PawnIO, feche o RESET EXPLODE e abra sem administrador: " +
                            "o winget fica em pasta do usuário e não deve rodar a partir de uma janela elevada. " +
                            "O instalador pede a confirmação de administrador sozinho se precisar.",
                            "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var r = MessageBox.Show(this, why + "\n\nInstalar o PawnIO agora? Vai abrir uma janela com o instalador do Windows (winget). " +
                                "Quando terminar, feche o RESET EXPLODE e abra de novo.",
                                "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        // cmd e winget por caminho absoluto: nome nu acharia executável
        // plantado na pasta do app antes do System32/WindowsApps.
        // /c com pause final de leitura: /k deixava um shell aberto
        // sem dono nem prazo depois da instalação.
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                ExternalProcess.ResolveSystemTool("cmd.exe"),
                "/c \"\"" + winget + "\" install --id namazso.PawnIO -e --accept-package-agreements --accept-source-agreements" +
                " && echo. && echo Pronto! Feche o RESET EXPLODE e abra de novo. & pause\"")
            { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Warn("sensores", "Falha ao abrir o instalador do PawnIO pelo winget.", ex);
            MessageBox.Show(this, "Não foi possível abrir o instalador do PawnIO: " + UserErrorText.From(ex) +
                            "\n\nInstale o PawnIO (autor: namazso) manualmente e abra o RESET EXPLODE de novo.",
                            "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Seção do serviço de sensores em Ajustes: a oferta
    /// de remoção só aparece quando o serviço EXISTE (a função pura
    /// decide, do estado verificado na hora) e o texto diz o estado
    /// dele sem prometer leitura que não foi conferida.</summary>
    private void RefreshSensorServiceSettings()
    {
        SensorServiceStatus status = SensorMonitor.DetectServiceStatus();
        bool offered = ShellPresentation.SensorServiceRemovalOffered(status);
        SensorServiceSection.Visibility = offered ? Visibility.Visible : Visibility.Collapsed;
        if (offered)
            SensorServiceStatusText.Text = status == SensorServiceStatus.Running
                ? "Instalado e rodando: a temperatura e o consumo da CPU chegam pelo serviço, sem abrir como administrador."
                : "Instalado, mas parado: a CPU não está chegando pelo serviço. O CORRIGIR dos sensores oferece o reparo.";
    }

    /// <summary>Remoção do serviço de sensores (fatia 3C-F3), pelo
    /// mesmo padrão das ações administrativas da casa: sem
    /// elevação, a porta única relança com o contexto tipado e a
    /// instância elevada NÃO executa ao abrir — o Gabriel repete o
    /// clique já elevado, confirma, e só então o executor roda o
    /// plano de remoção com as primitivas reais. O desfecho é
    /// conferido no estado real (SCM + a pasta), nunca presumido;
    /// depois da remoção o app segue na coleta local, como hoje, e
    /// o PawnIO (de terceiros) nunca é tocado.</summary>
    private void BtnRemoveSensorService_Click(object sender, RoutedEventArgs e)
    {
        SensorServiceStatus status = SensorMonitor.DetectServiceStatus();
        if (!ShellPresentation.SensorServiceRemovalOffered(status))
        {
            RefreshSensorServiceSettings();
            return;
        }
        if (!Privilege.IsElevated)
        {
            _ = RequireAdmin(AdminAction.RemoveSensorService);
            return;
        }
        var confirm = MessageBox.Show(this,
            "Remover o serviço de sensores? O Windows apaga o registro do serviço e a cópia do programa " +
            "em Arquivos de Programas. Depois disso, a temperatura e o consumo da CPU voltam a exigir " +
            "abrir como administrador, e o programa segue na coleta local, como hoje. " +
            "O PawnIO não é tocado: é de terceiros e pode servir a outros programas.",
            "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes) return;

        var plan = SensorServiceInstallPlan.PlanRemove(
            new SensorServiceInstallState(SensorMonitor.IsPawnIOInstalled, status));
        SensorServiceInstallReport report = SensorServiceInstaller.ExecuteRemove(
            plan, new SensorServiceScmPrimitives(), TimeSpan.FromSeconds(30));
        SensorServiceStatus after = SensorMonitor.DetectServiceStatus();
        bool pastaSumiu = !System.IO.Directory.Exists(
            SensorServiceInstallPlan.ServiceBinaryFolder);
        string texto;
        if (report.RefusalReason is { } recusa)
            texto = $"A remoção não continuou: {recusa}";
        else if (report.FailedStep is { } passoFalho)
        {
            string? motivo = null;
            foreach (SensorServiceStepOutcome passo in report.Steps)
                if (passo.Step == passoFalho) motivo = passo.FailureReason;
            texto = $"A remoção parou na etapa \"{ShellPresentation.SensorServiceStepText(passoFalho)}\""
                + (motivo is null ? "." : $": {motivo}");
        }
        else if (after == SensorServiceStatus.NotInstalled && pastaSumiu)
            texto = "Serviço de sensores removido: o registro saiu do Windows e a pasta da cópia foi apagada. " +
                    "O programa segue na coleta local, como hoje.";
        else if (after == SensorServiceStatus.NotInstalled)
            texto = "O registro do serviço saiu do Windows, mas a pasta da cópia continua em " +
                    "Arquivos de Programas. O programa segue na coleta local, como hoje.";
        else
            texto = "A remoção não concluiu: o serviço continua "
                + (after == SensorServiceStatus.Running ? "rodando." : "parado.");
        MessageBox.Show(this, texto, "RESET EXPLODE",
            MessageBoxButton.OK, MessageBoxImage.Information);
        RefreshSensorServiceSettings();
        UpdateCpuSensorWarning();
    }

    // ---------------- Janela / navegação ----------------

    private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Max_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void LowChoiceSimple_Click(object sender, RoutedEventArgs e) =>
        ChooseLowMode(true);

    private void LowChoiceFull_Click(object sender, RoutedEventArgs e) =>
        ChooseLowMode(false);

    /// <summary>Resposta à pergunta de perfil da primeira abertura:
    /// grava a escolha (lembrada entre sessões) e aplica na hora.</summary>
    private void ChooseLowMode(bool simple)
    {
        _settings.LowModeEnabled = simple;
        _settings.LowModeChoiceMade = true;
        _settings.MarkUserSet(nameof(AppSettings.LowModeEnabled));
        _settings.MarkUserSet(nameof(AppSettings.LowModeChoiceMade));
        _settings.Save();
        ChkLowMode.IsChecked = simple;
        ApplyLowMode();
        RefreshSettingsPills();
    }

    private void LowMode_Changed(object sender, RoutedEventArgs e)
    {
        _settings.LowModeEnabled = ChkLowMode.IsChecked == true;
        _settings.LowModeChoiceMade = true;
        _settings.MarkUserSet(nameof(AppSettings.LowModeEnabled));
        _settings.MarkUserSet(nameof(AppSettings.LowModeChoiceMade));
        _settings.Save();
        ApplyLowMode();
        RefreshSettingsPills();
    }

    /// <summary>
    /// Aplica o modo Low à navegação: ligado, só as páginas do mapa
    /// puro aparecem, com os nomes simples (o título da barra segue o
    /// rótulo, como no Nav_Checked), os cabeçalhos de categoria somem
    /// e a nota das áreas avançadas aparece; desligado, rótulos e
    /// visibilidade originais voltam. Página aberta que saiu do Low
    /// volta para a inicial simples.
    /// </summary>
    private void ApplyLowMode()
    {
        bool low = _settings.LowModeEnabled;
        var navs = new[]
        {
            NavDash, NavSettings, NavMyHome, NavSystem, NavSensors, NavComponents, NavEnergy,
            NavHistory, NavLauncher, NavGames,
            NavOverlay, NavBench, NavStress, NavOc,
            NavOptimize, NavStartup, NavApps, NavDriver, NavInteg,
            NavMakerPorts, NavReport,
        };
        foreach (RadioButton rb in navs)
        {
            string page = (string)rb.Tag;
            if (rb.Content is Panel panel
                && panel.Children.OfType<TextBlock>().LastOrDefault() is { } label)
            {
                if (!_navOriginalLabels.ContainsKey(rb))
                    _navOriginalLabels[rb] = label.Text;
                string text = low
                    ? LowMode.SimpleName(page) ?? _navOriginalLabels[rb]
                    : _navOriginalLabels[rb];
                label.Text = text;
                System.Windows.Automation.AutomationProperties.SetName(rb, text);
            }
            bool visivel = !low || LowMode.IsPageVisible(page);
            rb.Visibility = visivel
                ? Visibility.Visible : Visibility.Collapsed;
        }
        foreach (var group in new[] { GrpExplode, GrpGames, GrpPerf, GrpTools, GrpMaker })
            group.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        SideSensorsLine.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        // C-18/C-20: no Low, nada clicavel leva para fora do mapa
        // simples — o botao RESET OTIMIZA da home some.
        // O CORRIGIR do aviso de sensores da CPU fica TAMBEM no Low
        // (validacao de Gabriel em 2026-12-18 21:22: no Low nao havia
        // como dar permissao de administrador — o rodape so dizia
        // "Sem permissao de administrador", sem botao de acao). O
        // clique segue o mesmo caminho do modo completo: oferece
        // reabrir elevado e cancelar mantem o programa aberto.
        BtnDashOptimize.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        DashChartRow.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        // Cartões de leitura e nota de rodapé do painel: no Low
        // quem responde é o LowHomeCard (antes os números ficavam
        // dentro da linha do gráfico; a recomposição Mac os
        // tirou de lá, então o Low os esconde por conta própria).
        DashLiveRow.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        DashFootNote.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        // No Low, quem responde "está tudo bem?" é o LowHomeCard.
        DashVerdictCard.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        // Faixa 2 da Visão geral: no Low o Desempenho (placar do
        // benchmark) some. (O cartão My home que ficava ao lado dele
        // foi removido da Visão geral na onda Interface do Zero.)
        DashScoreCard.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        DashComponentsCard.Visibility = low ? Visibility.Collapsed : Visibility.Visible;
        LowModeNote.Text = LowMode.HiddenAreasNote;
        LowModeNote.Visibility = low ? Visibility.Visible : Visibility.Collapsed;
        EnsureLowGlossary();
        LowHomeCard.Visibility = low ? Visibility.Visible : Visibility.Collapsed;
        LowChoiceCard.Visibility = _settings.LowModeChoiceMade
            ? Visibility.Collapsed : Visibility.Visible;
        if (low && navs.FirstOrDefault(rb => rb.IsChecked == true) is { } atual
            && atual.Visibility != Visibility.Visible)
            NavDash.IsChecked = true;
    }

    /// <summary>MF-LOW-EXPLAIN-LIGACAO: monta os botoes dos termos
    /// do glossario (LowMode.ExplainableTerms) no cartao inicial do
    /// Low. A frase vem de LowMode.Explain — a superficie consome a
    /// funcao pura como ela e, sem texto duplicado na janela.</summary>
    private void EnsureLowGlossary()
    {
        if (_lowGlossaryBuilt) return;
        _lowGlossaryBuilt = true;
        foreach (string term in LowMode.ExplainableTerms)
        {
            var botao = new Button
            {
                Content = term,
                Tag = term,
                Style = (Style)FindResource("OutlineButton"),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 8),
            };
            System.Windows.Automation.AutomationProperties.SetName(
                botao, "Explicar: " + term);
            botao.Click += LowGlossaryTerm_Click;
            LowGlossaryPanel.Children.Add(botao);
        }
    }

    private void LowGlossaryTerm_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string term }) return;
        string? text = LowMode.Explain(term);
        LowGlossaryText.Text = text ?? "";
        LowGlossaryText.Visibility = text == null
            ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageSystem == null) return; // disparado durante InitializeComponent
        var item = (FrameworkElement)sender;
        string page = (string)item.Tag;
        ShowPage(page);

        // Abre a categoria da página (ex.: quando o painel pula direto para o Benchmark)
        // e mostra "CATEGORIA · página" na barra de título.
        string name = item is ContentControl { Content: Panel panel }
            ? panel.Children.OfType<TextBlock>().LastOrDefault()?.Text ?? "" : "";
        if (item.Parent is FrameworkElement { Name: var items }
            && ShellPresentation.GroupName(items) is { } groupName
            && FindName(groupName) is System.Windows.Controls.Primitives.ToggleButton group)
        {
            group.IsChecked = true;
            name = LowMode.TitleText(_settings.LowModeEnabled,
                group.Content?.ToString(), name);
        }
        TitlePage.Text = name;

        // Algumas páginas carregam dados só quando abertas.
        foreach (var action in NavigationRules.OnOpen(page))
            switch (action)
            {
                case PageOpenAction.Dashboard: UpdateDashboard(); break;
                case PageOpenAction.History: RefreshHistory(); break;
                case PageOpenAction.Settings: SyncSettingsControls(); break;
                case PageOpenAction.SensorsSession: RefreshSessionStatus(); break;
                case PageOpenAction.DiskHealth: _ = RefreshDiskHealthAsync(); break;
                case PageOpenAction.Energy: _ = RefreshEnergyAsync(); break;
                case PageOpenAction.Notebook: _ = RefreshNotebookAsync(); break;
                case PageOpenAction.MyHome: RefreshMyHome(); break;
                case PageOpenAction.OcGpuState: UpdateOcGpuState(); break;
                case PageOpenAction.RecentErrors: _ = UpdateRecentErrorsAsync(); break;
                case PageOpenAction.Integ: InitInteg(); break;
                case PageOpenAction.Launcher: InitLauncher(); break;
                case PageOpenAction.Driver: InitDriver(); break;
                case PageOpenAction.Startup: ScanStartup(); break;
                case PageOpenAction.Apps: _ = InitApps(); break;
                case PageOpenAction.UsbScan: ScanUsb(); break;
                case PageOpenAction.MakerDrivers: InitMakerDrivers(); break;
                case PageOpenAction.Optimize: _ = InitOptimizeAsync(); break;
                case PageOpenAction.StressHardware: UpdateStressHardware(); break;
                case PageOpenAction.GamesFps: _gamesOpened = true; RefreshGames(); break;
                case PageOpenAction.OverlaySync: SyncOverlayControls(); break;
                case PageOpenAction.BenchHistory: UpdateGameBenchHistory(); break;
            }

        // A seção do serviço de sensores em Ajustes reflete o
        // estado verificado a cada abertura da página (fatia 3C-F3).
        if (page == "PageSettings") RefreshSensorServiceSettings();
    }

    private void ShowPage(string name)
    {
        foreach (var p in new FrameworkElement[] { PageDash, PageSettings, PageHistory, PageMyHome, PageSystem, PageSensors, PageComponents, PageGames, PageOverlay, PageBench, PageOptimize, PageOc, PageInteg, PageLauncher, PageDriver, PageStartup, PageApps, PageMakerPorts, PageEnergy, PageStress, PageReport })
            p.Visibility = NavigationRules.IsVisible(p.Name, name)
                ? Visibility.Visible : Visibility.Collapsed;
        // Se o foco estava na página que fechou, ele cairia na janela e o
        // teclado se perderia: devolve para o item de navegação da página.
        if (System.Windows.Input.Keyboard.FocusedElement is FrameworkElement focused
            && !focused.IsVisible
            && HistoryPresentation.NavNameFor(name) is { } navName
            && FindName(navName) is RadioButton nav)
            nav.Focus();
    }

    // ---------------- Sistema ----------------

    private void InfoCategories_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (InfoCategories.SelectedItem is not InfoNode node) return;
        InfoTitle.Text = node.Header;
        InfoDetails.ItemsSource = node.Children;
        bool storage = node.Header == "Armazenamento";
        DrivesPanel.Visibility = storage ? Visibility.Visible : Visibility.Collapsed;
        if (storage) _ = RefreshDrivesAsync();
    }

    // ---------------- Unidades e dispositivos conectados ----------------

    private List<DriveCard> _drives = new();
    private Dictionary<string, UsbDevice> _usbPresent = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastVolumeEvent = DateTime.MinValue;
    private DispatcherTimer? _usbDebounce;
    private ToastWindow? _toast;
    private bool _closed;
    private readonly ThermalAlertTracker _thermalAlerts = new();
    private readonly FanAlertTracker _fanAlerts = new();
    private readonly BoardFanAlertTracker _boardFanAlerts = new();
    private readonly BatteryAlertTracker _batteryAlerts = new();
    private readonly ResourceAlertTracker _resourceAlerts = new();
    private readonly SensorSessionRecorder _session = new();
    private int _batteryTick;
    private bool _batteryBusy;
    private int _diskAlertTick = 240; // primeira leitura de disco ~1 min após abrir
    private bool _diskAlertBusy;
    private int _drivesGeneration;

    /// <summary>
    /// Alerta de temperatura sustentada fora de testes pesados (nelas o
    /// calor é esperado e já há corte de segurança próprio).
    /// </summary>
    private void UpdateThermalAlerts()
    {
        if (!_settings.ThermalAlertsEnabled || AnyBenchRunning || TestRunning || _ocRunning)
        {
            _thermalAlerts.Reset();
            return;
        }
        foreach (ThermalAlert alert in _thermalAlerts.Evaluate(
                     _monitor.CpuTemperature, MainGpuTemp(), DateTimeOffset.Now))
        {
            string text = ThermalAlertTracker.Describe(alert);
            Toast("Temperatura alta sustentada", text, "\ue7ba");
            History.RecordSafe("diagnostico", "Temperatura alta sustentada", text, "aviso",
                new Dictionary<string, double>
                {
                    ["temperatura"] = Math.Round(alert.Temperature, 1),
                    ["limiar"] = alert.Threshold,
                });
        }
    }

    /// <summary>
    /// Ventoinha da GPU parada sob carga: vale também durante bench/stress,
    /// que é quando a parada machuca. Mesmo interruptor dos alertas térmicos.
    /// </summary>
    private void UpdateFanAlerts()
    {
        if (!_settings.ThermalAlertsEnabled)
        {
            _fanAlerts.Reset();
            _boardFanAlerts.Reset();
            return;
        }
        UpdateBoardFanAlerts();
        FanAlert? alert = _fanAlerts.Evaluate(
            GpuRowValue(SensorType.Fan, "GPU Fan", startsWith: true),
            GpuRowValue(SensorType.Control, "GPU Fan", startsWith: true),
            MainGpuLoad(), MainGpuTemp(), DateTimeOffset.Now);
        if (alert == null) return;
        string text = FanAlertTracker.Describe(alert);
        Toast("Ventoinha da GPU parada sob carga", text, "\ue7ba");
        var metrics = new Dictionary<string, double>();
        if (alert.GpuLoad is { } load) metrics["gpuCargaPct"] = Math.Round(load, 1);
        if (alert.GpuTemperature is { } temp) metrics["gpuTemperatura"] = Math.Round(temp, 1);
        History.RecordSafe("diagnostico", "Ventoinha da GPU parada sob carga", text, "aviso",
            metrics);
    }

    /// <summary>
    /// Ventoinha da placa-mãe parada por 60 s: a que já girou e parou
    /// alerta sempre; a que nunca girou só com a sentinela ligada
    /// (header vazio também lê 0 rpm). Mesmo interruptor térmico.
    /// </summary>
    private void UpdateBoardFanAlerts()
    {
        (double? fan1, double? fan2) =
            SessionSensorSelection.BoardFans(_monitor.Rows);
        foreach (BoardFanAlert alert in _boardFanAlerts.Evaluate(
                     fan1, fan2, _settings.SentinelEnabled, DateTimeOffset.Now))
        {
            string text = BoardFanAlertTracker.Describe(alert);
            Toast("Ventoinha da placa-mãe parada", text, "\ue7ba");
            History.RecordSafe("diagnostico", "Ventoinha da placa-mãe parada",
                text, "aviso",
                new Dictionary<string, double>
                {
                    ["ventoinha"] = alert.FanIndex,
                    ["nuncaGirou"] = alert.NeverSpun ? 1 : 0,
                });
        }
    }

    /// <summary>Alerta de bateria a cada 5 minutos (leitura WMI fora da thread da janela).</summary>
    private async Task UpdateBatteryAlertsAsync()
    {
        if (_batteryBusy) return; // leitura anterior ainda em andamento
        _batteryBusy = true;
        // Chamado com _ = : sem catch externo, falha no Toast/histórico
        // virava tarefa não observada, sem log nem alerta.
        try { await UpdateBatteryAlertsCoreAsync(); }
        catch (Exception ex) { AppLog.Warn("bateria", "Falha nos alertas de bateria.", ex); }
        finally { _batteryBusy = false; }
    }

    private async Task UpdateBatteryAlertsCoreAsync()
    {
        if (!_settings.BatteryAlertsEnabled) { _batteryAlerts.Reset(); return; }
        BatterySnapshot? snapshot;
        try { snapshot = await Task.Run(BatteryInfo.Snapshot); }
        catch (Exception ex) { AppLog.Warn("bateria", "Falha ao ler a bateria para alertas.", ex); return; }
        if (snapshot == null) return; // PC de mesa, sem bateria
        if (_batteryAlerts.EvaluateLowCharge(snapshot) is { } low)
        {
            Toast("Bateria baixa", low, "\ue851");
            History.RecordSafe("diagnostico", "Bateria baixa", low, "aviso",
                new Dictionary<string, double> { ["carga"] = snapshot.ChargePercent ?? 0 });
        }
        if (BatteryAlertTracker.ShouldRecordWear(
                History.QuerySafe(take: HistoryStore.MaxEvents), snapshot, DateTimeOffset.UtcNow))
        {
            string summary = BatteryAlertTracker.WearSummary(snapshot.WearPercent!.Value);
            Toast(BatteryAlertTracker.WearTitle, summary, "\ue851");
            History.RecordSafe("diagnostico", BatteryAlertTracker.WearTitle, summary, "aviso",
                new Dictionary<string, double> { ["desgaste"] = Math.Round(snapshot.WearPercent.Value, 1) });
        }
    }

    /// <summary>Alerta de RAM sustentada, avaliado a cada segundo (leitura barata).</summary>
    private void UpdateResourceAlerts()
    {
        if (!_settings.ResourceAlertsEnabled) { _resourceAlerts.Reset(); return; }
        var (total, available) = Optimizer.MemoryStatus();
        if (_resourceAlerts.EvaluateRam(total, available, DateTimeOffset.Now) is { } alert)
            ShowResourceAlert(alert, "ramPercentual");
    }

    /// <summary>Alerta de disco quase cheio a cada 5 minutos (leitura fora da thread da janela).</summary>
    private async Task UpdateDiskAlertsAsync()
    {
        if (_diskAlertBusy) return; // leitura anterior ainda em andamento
        _diskAlertBusy = true;
        try
        {
            if (!_settings.ResourceAlertsEnabled) return;
            List<DriveCard> drives;
            try { drives = await Task.Run(DriveMap.Read); }
            catch (Exception ex)
            {
                AppLog.Warn("discos", "Falha ao ler as unidades para alertas.", ex);
                return;
            }
            var snapshots = drives
                .Select(d => new DiskSpaceSnapshot(d.Letter, d.Total, d.Free, d.Removable))
                .ToList();
            foreach (ResourceAlert alert in _resourceAlerts.EvaluateDisks(snapshots, DateTimeOffset.Now))
                ShowResourceAlert(alert, "livreGb");
        }
        catch (Exception ex) { AppLog.Warn("discos", "Falha nos alertas de disco.", ex); }
        finally { _diskAlertBusy = false; }
    }

    private void ShowResourceAlert(ResourceAlert alert, string metric)
    {
        Toast(alert.Title, alert.Text, "");
        History.RecordSafe("diagnostico", alert.Title, alert.Text, "aviso",
            new Dictionary<string, double> { [metric] = alert.Value });
    }

    private async Task RefreshDrivesAsync()
    {
        int generation = ++_drivesGeneration;
        try
        {
            DrivesSummary.Text = "Lendo as unidades…";
            var drives = await Task.Run(DriveMap.Read);
            if (_closed) return;
            if (generation != _drivesGeneration) return; // coleta velha não vence a nova
            _drives = drives;
            DriveCards.ItemsSource = _drives;
            long total = _drives.Sum(d => d.Total), free = _drives.Sum(d => d.Free);
            DrivesSummary.Text = ShellPresentation.DrivesSummary(
                _drives.Count, DriveCard.Fmt(free), DriveCard.Fmt(total));
        }
        catch (Exception ex)
        {
            AppLog.Warn("discos", "Falha ao atualizar os cartões de disco.", ex);
            // Falha não pode deixar o painel mudo: o resumo explica.
            if (!_closed && generation == _drivesGeneration)
                DrivesSummary.Text = "Não foi possível ler as unidades agora.";
        }
    }

    private void Toast(string title, string text, string icon)
    {
        // Continuação tardia (USB/alerta) após fechar criava toast
        // oculto que mantinha o processo vivo e bloqueava reabrir.
        if (_closed) return;
        AddEvent(icon, title, ShellPresentation.FirstLine(text), "");
        AnnounceAlert(ToastRules.Announcement(title, text));
        _toast ??= new ToastWindow();
        _toast.Notify(title, text, icon);
    }

    // Geração compartilhada foto inicial × diff: leitura velha que
    // termina depois não regride o mapa de presença nem duplica aviso.
    private int _usbPresentGen;
    private int _volumesGen;

    private async Task SnapshotUsbAsync()
    {
        int gen = ++_usbPresentGen;
        try
        {
            var list = await Task.Run(UsbCleaner.List);
            if (gen != _usbPresentGen) return;
            _usbPresent = UsbChangeDiff.PresentMap(list);
        }
        catch (Exception ex) { AppLog.WarnOnce("usb", "Falha ao listar dispositivos USB.", ex); }
    }

    /// <summary>WM_DEVICECHANGE: unidades (pendrive, HD externo) e qualquer dispositivo USB.</summary>
    private void OnDeviceChange(int ev, IntPtr lParam)
    {
        bool hasLParam = lParam != IntPtr.Zero;
        int? deviceType = DeviceChangeRules.ShouldReadDeviceType(ev, hasLParam)
            ? Marshal.ReadInt32(lParam, 4)
            : null;
        var action = DeviceChangeRules.Classify(ev, hasLParam, deviceType);
        if (action is DeviceChangeAction.VolumeArrived or DeviceChangeAction.VolumeRemoved)
        {
            int mask = Marshal.ReadInt32(lParam, 12); // DEV_BROADCAST_VOLUME.dbcv_unitmask: bit 0 = A:
            var letters = UsbChangeDiff.LettersFromMask(mask);
            _lastVolumeEvent = DateTime.Now;
            _ = OnVolumesAsync(letters, action == DeviceChangeAction.VolumeArrived);
        }
        else if (action == DeviceChangeAction.DevicesChanged)
        {
            // Chega várias vezes seguidas por dispositivo: espera assentar e compara com a lista anterior.
            _usbDebounce ??= new DispatcherTimer(TimeSpan.FromMilliseconds(1500), DispatcherPriority.Normal, (_, _) =>
            {
                _usbDebounce!.Stop();
                _ = DiffUsbAsync();
            }, Dispatcher);
            _usbDebounce.Stop();
            _usbDebounce.Start();
        }
    }

    private async Task OnVolumesAsync(List<string> letters, bool arrived)
    {
      int gen = ++_volumesGen;
      // Invalida coleta de unidades em voo: ela leria o estado
      // anterior ao plug/unplug e venceria esta, mais nova.
      ++_drivesGeneration;
      try
      {
        if (arrived) await Task.Delay(800); // o sistema de arquivos leva um instante para montar
        var before = _drives;
        var now = await Task.Run(DriveMap.Read);
        if (gen != _volumesGen) return; // evento mais novo decide
        foreach (var l in letters)
        {
            if (arrived && now.FirstOrDefault(d => d.Letter.Equals(l, StringComparison.OrdinalIgnoreCase)) is { } d)
            {
                var toast = ShellPresentation.VolumeArrived(d.Removable, d.Title,
                    DriveCard.Fmt(d.Free), DriveCard.Fmt(d.Total), d.Disk);
                Toast(toast.Title, toast.Text, "\ue88e");
            }
            else if (!arrived)
            {
                var old = before.FirstOrDefault(d => d.Letter.Equals(l, StringComparison.OrdinalIgnoreCase));
                var toast = ShellPresentation.VolumeRemoved(old?.Title, l);
                Toast(toast.Title, toast.Text, "\ue88e");
            }
        }
        _drives = now;

        // Discos físicos (lista abaixo dos cartões) também mudam com pendrive/HD externo.
        if (InfoCategories.ItemsSource is IEnumerable<InfoNode> cats && cats.FirstOrDefault(c => c.Header == "Armazenamento") is { } storage)
        {
            await Task.Run(() => SystemInfoCollector.RefreshDisks(storage));
            if (InfoCategories.SelectedItem == storage) { InfoDetails.ItemsSource = null; InfoDetails.ItemsSource = storage.Children; }
        }
        if (DrivesPanel.IsVisible) await RefreshDrivesAsync();
      }
      catch (Exception ex) { AppLog.Warn("discos", "Falha ao tratar mudança de volume.", ex); }
    }

    private async Task DiffUsbAsync()
    {
        // Chamado com _ = : corpo inteiro contido, como os irmãos.
        int gen = ++_usbPresentGen;
        try
        {
            List<UsbDevice> list;
            try { list = await Task.Run(UsbCleaner.List); } catch (Exception ex) { AppLog.WarnOnce("usb", "Falha ao listar dispositivos USB para o aviso de mudança.", ex); return; }
            if (gen != _usbPresentGen) return; // diff velho não avisa nem regride o mapa
            var diff = UsbChangeDiff.Diff(_usbPresent, list, DateTime.Now, _lastVolumeEvent);
            _usbPresent = diff.Present;
            if (PageMakerPorts.IsVisible) { ScanUsb(); RefreshMakerDevices(); } // página única: portas e diagnóstico de drivers
            if (diff.ToastTitle != null && diff.ToastText != null)
                Toast(diff.ToastTitle, diff.ToastText, "");
        }
        catch (Exception ex) { AppLog.Warn("usb", "Falha ao tratar mudança de dispositivos USB.", ex); }
    }

    // ---------------- Placa de vídeo ----------------

    private void ShowGpu(GpuInfo g)
    {
        _gpu = g;
        GpuName.Text = g.DisplayName;
        GpuSubtitle.Text = g.Subtitle;
        GpuVendor.Text = g.Vendor;
        // MF-PAINEL-GPU-MARCA: acento da marca (filete do cartão e
        // ponto da pílula) acompanhando o nome do fabricante em
        // texto; marca desconhecida volta ao neutro da pele.
        var brandBrush = BrandAccent.BrushForVendor(g.Vendor);
        GpuVendorDot.Background = brandBrush ?? (Brush)FindResource("Muted");
        if (brandBrush != null)
        {
            GpuBrandFilete.Background = brandBrush;
            GpuBrandFilete.Visibility = Visibility.Visible;
        }
        else
        {
            GpuBrandFilete.Visibility = Visibility.Collapsed;
        }
        GpuSections.ItemsSource = g.Sections;

        // Sensores do LibreHardwareMonitor deste hardware, em ordem fixa (clock, temperatura, carga...).
        var live = new ListCollectionView(_monitor.Rows)
        {
            Filter = o => ((SensorRow)o).Hardware == g.Name
        };
        live.SortDescriptions.Add(new SortDescription(nameof(SensorRow.Order), ListSortDirection.Ascending));
        live.SortDescriptions.Add(new SortDescription(nameof(SensorRow.DisplayName), ListSortDirection.Ascending));
        GpuLive.ItemsSource = live;
        GpuExtras.ItemsSource = g.LiveExtras();
    }

    private void UpdateGpuLive()
    {
        // Barra lateral: GPU principal (dedicada = primeira da lista).
        if (_gpus.Count > 0)
        {
            (SideGpuTemp.Text, SideGpuLoad.Text) = ShellPresentation.SideGpu(
                MainGpuTemp(), MainGpuSensorRules.CoreLoad(_monitor.Rows, _gpus[0].Name),
                CultureInfo.CurrentCulture);
        }
        if (_gpu != null && PageComponents.IsVisible) GpuExtras.ItemsSource = _gpu.LiveExtras();
    }

    // ---------------- Jogos ----------------

    private void InitGames()
    {
        try
        {
            using var s = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
            foreach (System.Management.ManagementObject mo in WmiQuery.Objects(s)) { _cpuName = mo["Name"]?.ToString()?.Trim() ?? ""; break; }
        }
        catch (Exception ex) { AppLog.Warn("sistema", "Falha ao ler o nome da CPU para a estimativa de FPS.", ex); }
        _gpuName = _gpus.Count > 0 ? _gpus[0].Name : "";
        // MF-ANCORA-TABELA-TJMAX: ancora oficial do alerta termico da CPU.
        _thermalAlerts.CpuOfficialLimit = CpuThermalLimits.Find(_cpuName);
        _gpuIdx = GameCatalog.GpuPerf(_gpuName) ?? 0;
        _cpuIdx = GameCatalog.CpuPerf(_cpuName) ?? 0;
        GamesSub.Text = GamePresentation.Subtitle(
            GameCatalog.ShortGpuName(_gpuName), GameCatalog.ShortCpuName(_cpuName))
            + GamePresentation.UnknownHardwareText(_gpuIdx, _cpuIdx);

        _fpsApi.ApiKey = _settings.HowManyFpsKey;
        if (_fpsApi.Configured) ApiKeyBox.Password = _settings.HowManyFpsKey;

        _gameRows = GameCatalog.Games.Select(g => new GameRow(g)).ToList();
        _gameView = new ListCollectionView(_gameRows);
        GameList.ItemsSource = _gameView;
        RefreshGames();
    }

    private void GameOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_gameView != null) RefreshGames(); // também dispara durante InitializeComponent
    }

    private void GameSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (_gameView == null) return;
        string q = GameSearch.Text.Trim();
        _gameView.Filter = q.Length == 0 ? null : o => SearchFilter.TextMatches(q, ((GameRow)o).Name);
        // Grade vazia muda parecia página quebrada: diz o que houve.
        string empty = GamePresentation.SearchEmptyText(
            q, _gameRows.Count, _gameView.Count);
        GameSearchEmpty.Text = empty;
        GameSearchEmptyCard.Visibility = empty.Length == 0
            ? Visibility.Collapsed : Visibility.Visible;
        if (empty.Length > 0 && !_gameSearchEmptyAnnounced)
        {
            _gameSearchEmptyAnnounced = true;
            AnnounceImmediate(empty);
        }
        else if (empty.Length == 0) _gameSearchEmptyAnnounced = false;
    }

    private void ApiKeyBox_Changed(object sender, RoutedEventArgs e)
        => ApiKeyHint.Visibility = ApiKeyBox.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void BtnApiKey_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _settings.HowManyFpsKey = ApiKeyBox.Password.Trim();
            _settings.Save();
        }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao salvar a chave da API.", ex);
            GameSourceText.Text = "Não foi possível salvar a chave: " +
                UserErrorText.From(ex);
            AnnounceTerminal(GameSourceText.Text);
            return;
        }
        _fpsApi.ApiKey = _settings.HowManyFpsKey;
        RefreshGames();
        // RefreshGames reescreve o bloco da fonte; a confirmação vem
        // depois para o clique não terminar em silêncio.
        GameSourceText.Text = GamePresentation.ApiKeySavedText(_fpsApi.Configured);
        AnnounceTerminal(GameSourceText.Text);
    }

    /// <summary>Recalcula a estimativa local de todos os jogos e, com chave configurada, busca os dados reais na API.</summary>
    private void RefreshGames()
    {
        string res = CheckedTag(GameResPanel) ?? "1920x1080";
        string preset = CheckedTag(GamePresetPanel) ?? "Alto";
        string up = CheckedTag(GameUpscalePanel) ?? "Native";

        foreach (var row in _gameRows)
        {
            if (_gpuIdx <= 0 || _cpuIdx <= 0)
            {
                row.Set(0, 0, "SEM ESTIMATIVA", "modelo fora da tabela");
                continue;
            }
            var est = GameCatalog.Estimate(row.Game, _gpuIdx, _cpuIdx, res, preset, up);
            string limiter = GamePresentation.LimiterText(
                est.Limiter, row.Game.EngineCap, CultureInfo.CurrentCulture);
            row.Set(est.Avg, 0, "ESTIMATIVA", limiter);
        }

        _gameFetch?.Cancel();
        var source = GamePresentation.SourceFor(_fpsApi.Configured);
        GameSourceTitle.Text = source.Title;
        GameSourceText.Text = source.Text
            + GamePresentation.UnknownHardwareText(_gpuIdx, _cpuIdx);
        BtnApiKey.Content = source.Button;
        // Privacidade: nada de rede na abertura do programa. A estimativa
        // local aparece sempre; a API só é consultada depois que a página
        // de jogos é aberta pela primeira vez (ver PRIVACY.md).
        if (_fpsApi.Configured && _gamesOpened)
        {
            GameSourceText.Text = GamePresentation.FetchingText()
                + GamePresentation.UnknownHardwareText(_gpuIdx, _cpuIdx);
            var fetchCts = _gameFetch = new CancellationTokenSource();
            _ = FetchGamesAsync(res, up, fetchCts);
        }
    }

    private async Task FetchGamesAsync(string res, string up, CancellationTokenSource cts)
    {
        CancellationToken ct = cts.Token;
        try { await FetchGamesCoreAsync(res, up, ct); }
        catch (OperationCanceledException) { /* página trocou/cancelou */ }
        catch (Exception ex) { AppLog.Warn("jogos", "Falha ao buscar estimativas de FPS.", ex); }
        finally { cts.Dispose(); if (_gameFetch == cts) _gameFetch = null; }
    }

    private async Task FetchGamesCoreAsync(string res, string up, CancellationToken ct)
    {
        string cpu = GameCatalog.ShortCpuName(_cpuName), gpu = GameCatalog.ShortGpuName(_gpuName);
        int ok = 0;
        foreach (var row in _gameRows)
        {
            if (ct.IsCancellationRequested) return;
            try
            {
                var r = await _fpsApi.GetAsync(cpu, gpu, row.Name, res, up, ct);
                if (ct.IsCancellationRequested) return; // busca velha não sobrescreve a nova
                row.Set(r.AvgFps, r.Min1Fps, "HOWMANYFPS", "");
                ok++;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                if (ct.IsCancellationRequested) return;
                row.Set(row.Fps, 0, "ESTIMATIVA", $"API: {UserErrorText.Sanitize(UserErrorText.From(ex))}");
                if (GamePresentation.IsFatalApiError(ex.Message))
                {
                    GameSourceText.Text = GamePresentation.ApiRefusedText(UserErrorText.Sanitize(UserErrorText.From(ex)));
                    return; // não adianta insistir nos outros jogos
                }
            }
        }
        if (!ct.IsCancellationRequested)
            GameSourceText.Text = GamePresentation.FetchSummary(ok, _gameRows.Count);
    }

    // ---------------- Gargalo ----------------

    private void InitBottleneckAndOverlay()
    {
        _frames.Start();

        var (ratio, text) = BottleneckAnalyzer.Balance(_gpuIdx, _cpuIdx);
        _balanceRatio = ratio;
        (BnCpuName.Text, BnGpuName.Text) = BottleneckPresentation.BalanceNames(
            GameCatalog.ShortCpuName(_cpuName), GameCatalog.ShortGpuName(_gpuName));
        BnBalanceText.Text = text;

        // Preferências do overlay
        SyncOverlayControls();
        BuildOverlayPicker();
        _overlayReady = true;
        UpdateOverlayStatus(null);
    }

    /// <summary>Espelha as preferencias do overlay nos radios da pagina
    /// (MF-MAPA-ABERTURA-COMPLETO): chamado na construcao e TODA vez que
    /// a pagina do overlay abre — antes, importar preferencias com a
    /// pagina fechada deixava os controles mostrando o valor velho ate
    /// reabrir o programa.</summary>
    private void SyncOverlayControls()
    {
        foreach (var rb in OvCornerPanel.Children.OfType<RadioButton>())
            rb.IsChecked = (string)rb.Tag == _settings.OverlayCorner;
        foreach (var rb in OvScalePanel.Children.OfType<RadioButton>())
            rb.IsChecked = Math.Abs(UiTagParsing.DoubleOr(rb.Tag as string, -1) - _settings.OverlayScale) < 0.01;
    }

    /// <summary>Posição do marcador: escala logarítmica da razão GPU/CPU (0,4× … 2,5×), centro = equilibrado.</summary>
    private void BnBalanceCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = BnBalanceCanvas.ActualWidth;
        double? t = BottleneckPresentation.BalanceFraction(_balanceRatio);
        // Sem índice não há ponto: centro seria "equilibrado" inventado.
        BnBalanceDot.Visibility = t == null
            ? System.Windows.Visibility.Collapsed
            : System.Windows.Visibility.Visible;
        // Cor semantica do ponto: verde equilibrado, ambar desbalanceado
        // (BalanceTone decide; sem indice o ponto ja esta oculto acima).
        BnBalanceDot.Fill = (System.Windows.Media.Brush)FindResource(
            BottleneckPresentation.BalanceTone(_balanceRatio) switch
            {
                "Equilibrado" => "Success",
                "Desbalanceado" => "Warning",
                _ => "Accent",
            });
        if (t is { } fraction)
            Canvas.SetLeft(BnBalanceDot, fraction * (w - BnBalanceDot.Width));
    }

    private void UpdateBottleneck()
    {
        // Pagina oculta e sem sessao: a amostra (ETW + sensores) nao
        // tem consumidor — nao pagar o custo a cada segundo.
        if (!PageGames.IsVisible && _bnSession == null) return;
        var frames = _frames.GetForegroundStats();
        var s = BottleneckAnalyzer.Sample(_monitor, _gpus.FirstOrDefault(), frames);
        var lim = s.Classify();

        if (PageGames.IsVisible || _bnSession != null)
        {
            bool gameDetected = frames?.Fps is { } liveFps &&
                                double.IsFinite(liveFps) && liveFps > 0;
            var (liveTitle, liveAdvice) = BottleneckPresentation.LiveVerdict(
                gameDetected, s.HasSensorData, lim, s.HasLoadEvidence);
            BnLiveTitle.Text = liveTitle;
            BnLiveAdvice.Text = liveAdvice;
            BnLiveGame.Text = BottleneckPresentation.LiveGameText(
                frames?.ProcessName, frames?.Fps, frames?.Low1Fps, CultureInfo.CurrentCulture);
            bool alert = gameDetected && s.HasSensorData &&
                         BottleneckPresentation.IsAlert(lim);
            // Sem alerta, limpa o fundo local para o vidro do estilo
            // voltar; com alerta, cartão invertido como antes.
            if (alert) BnLiveCard.Background = Fg;
            else BnLiveCard.ClearValue(Border.BackgroundProperty);
            BnLiveTitle.Foreground = alert ? Ink : Fg;
            BnLiveLabel.Foreground = BnLiveGame.Foreground = BnLiveAdvice.Foreground = alert ? Ink : Muted;

            BnMeters.ItemsSource = BottleneckPresentation.LiveMeters(s);
        }

        if (_bnSession != null)
        {
            _bnSession.Add(s);
            var el = _bnSession.Elapsed;
            BnSessionStatus.Text = BottleneckPresentation.SessionStatus(
                el, _bnSession.Duration, _bnSession.Count, frames?.ProcessName,
                CultureInfo.CurrentCulture);
            AnnounceProgress("Análise de gargalo",
                el.TotalSeconds / _bnSession.Duration.TotalSeconds, ref _bnMilestone);
            if (_bnSession.Done) FinishBottleneckSession();
        }
    }

    private void BtnBnSession_Click(object sender, RoutedEventArgs e)
    {
        if (_bnSession != null)
        {
            _bnSession = null;
            _bnCheckData = null;
            SetActionState(BtnBnSession, false, "INICIAR ANÁLISE", "INICIAR ANÁLISE de gargalo", "CANCELAR", "CANCELAR análise de gargalo");
            BtnBnSession.Style = (Style)FindResource("PrimaryButton");
            BnSessionStatus.Text = "Análise cancelada.";
            AnnounceTerminal("Análise de gargalo cancelada.");
            return;
        }
        int minutes = UiTagParsing.IntOr(CheckedTag(BnDurationPanel), 1);
        _bnSession = new BottleneckSession { Duration = TimeSpan.FromMinutes(minutes) };
        _bnMilestone = 0;
        _bnCheckData = Task.Run(SystemInfoCollector.CollectCheckData);
        BnResult.Visibility = Visibility.Collapsed;
        SetActionState(BtnBnSession, true, "INICIAR ANÁLISE", "INICIAR ANÁLISE de gargalo", "CANCELAR", "CANCELAR análise de gargalo");
        BtnBnSession.Style = (Style)FindResource("OutlineButton");
        BnSessionStatus.Text = "Coletando… abra o jogo agora.";
        AnnounceImmediate("Análise de gargalo iniciada. Coletando: abra o jogo agora.");
    }

    private void FinishBottleneckSession()
    {
        var sess = _bnSession!;
        _bnSession = null;
        SetActionState(BtnBnSession, false, "INICIAR ANÁLISE", "INICIAR ANÁLISE de gargalo", "CANCELAR", "CANCELAR análise de gargalo");
        BtnBnSession.Style = (Style)FindResource("PrimaryButton");
        BnSessionStatus.Text = BottleneckPresentation.SessionDoneText(
            DateTime.Now, sess.Count, CultureInfo.CurrentCulture);

        var main = sess.Main ?? Limiter.Capped;
        var (resultTitle, resultAdvice) =
            BottleneckPresentation.SessionVerdict(
                sess.SawGame, sess.DiagnosticCount, main);
        BnResultTitle.Text = resultTitle;
        string sessionSummary = BottleneckPresentation.SessionSummary(
            sess.AvgFps, sess.Avg(x => x.GpuLoad), sess.Avg(x => x.CpuTotal),
            sess.Avg(x => x.CpuMaxCore), sess.Max(x => x.VramPct), sess.Max(x => x.GpuTemp));
        string coverage = $"{sess.GameCount} de {PluralText.Count(sess.Count, "amostra", "amostras")} com jogo";
        BnResultSummary.Text = sessionSummary.Length > 0
            ? sessionSummary + " · " + coverage
            : "Sem amostras com FPS de jogo nesta sessão. " + coverage + ".";
        BnDistribution.ItemsSource = BottleneckPresentation.DistributionMeters(sess.Distribution());
        BnResultAdvice.Text = resultAdvice;
        // Assistente de upgrade v1: os fatos de RAM vêm das checagens
        // só leitura coletadas em segundo plano no início da sessão.
        // Coleta ainda pendente ou com falha = fatos null — sem
        // leitura, o assistente não afirma nada sobre a RAM.
        (bool? ramSingleChannel, bool? ramBelowProfile) = (null, null);
        if (_bnCheckData is { IsCompletedSuccessfully: true } checkTask)
            (ramSingleChannel, ramBelowProfile) =
                ReadOnlyChecks.RamUpgradeFacts(checkTask.Result);
        _bnCheckData = null;
        BnUpgradeText.Text = BottleneckPresentation.UpgradeText(
            sess.SawGame, sess.DiagnosticCount, sess.Distribution(),
            _balanceRatio, ramSingleChannel, ramBelowProfile);
        BnResult.Visibility = Visibility.Visible;
        _lastBnSession = sess;
        var history = SessionExport.Build(sess, CultureInfo.CurrentCulture);
        History.RecordSafe("jogo", history.Title, history.Summary,
            history.Severity, history.Metrics);
        AnnounceTerminal($"Análise de gargalo concluída. {BnResultTitle.Text}. {BnResultSummary.Text}");
    }

    private void BtnBnExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_lastBnSession == null)
        {
            BnSessionStatus.Text = "Conclua uma análise de sessão antes de exportar.";
            AnnounceTerminal(BnSessionStatus.Text);
            return;
        }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar sessão de gargalo",
            Filter = "Sessão CSV (*.csv)|*.csv",
            DefaultExt = ".csv",
            FileName = "reset-explode-sessao-gargalo.csv",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            AtomicFile.WriteText(dlg.FileName, SessionExport.Csv(_lastBnSession));
            BnSessionStatus.Text =
                "Sessão exportada em CSV, sem nome de processo ou jogo.";
            AnnounceTerminal(BnSessionStatus.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("jogos", "Não foi possível exportar a sessão de gargalo.", ex);
            BnSessionStatus.Text = "Não foi possível gravar o CSV da sessão: " + UserErrorText.From(ex);
            AnnounceTerminal(BnSessionStatus.Text);
        }
    }

    // ---------------- RESET BENCH ----------------

    private void InitBench()
    {
        _benchBitmap = new System.Windows.Media.Imaging.WriteableBitmap(BenchRenderer.Width, BenchRenderer.Height, 96, 96,
                                                                       PixelFormats.Bgra32, null);
        BenchImage.Source = _benchBitmap;
        UpdateBenchHistory();
        UpdateBenchLive();
    }

    private bool BenchRunning => _benchCts != null;
    private int _benchMilestone, _gbMilestone, _simMilestone, _memMilestone, _stressMilestone;

    private async void BtnBench_Click(object sender, RoutedEventArgs e)
    {
        var benchDecision = BenchGuardRules.Decide(BenchRunning, _gameBenchRunning || _ocRunning || _netRunning, TestRunning);
        if (benchDecision == BenchStartDecision.CancelOwn) { _benchCts!.Cancel(); AnnounceImmediate("Cancelando o benchmark de CPU…"); return; }
        if (benchDecision == BenchStartDecision.Blocked) { BenchHint.Text = "Pare o outro teste antes de rodar o benchmark."; AnnounceImmediate(BenchHint.Text); return; }

        var plan = BenchCpuRules.PlanFor(CheckedTag(BenchModePanel), CheckedTag(BenchDurationPanel));
        bool sustained = plan.Sustained;
        var minDuration = plan.MinDuration;
        int threads = Environment.ProcessorCount;

        var cts = _benchCts = new CancellationTokenSource();
        var ct = cts.Token;
        SetActionState(BtnBench, true, "Iniciar", "Iniciar benchmark de CPU", "PARAR", "PARAR benchmark de CPU");
        AnnounceImmediate("Benchmark de CPU iniciado. O botão agora para o teste.");
        BtnBench.Style = (Style)FindResource("OutlineButton");
        SetEnabledKeepingFocus(BenchModePanel, false); SetEnabledKeepingFocus(BenchDurationPanel, false); SetEnabledKeepingFocus(BenchTestPanel, false);
        BenchHint.Text = "";
        BenchIdle.Visibility = Visibility.Collapsed;
        BenchMt.Text = BenchSt.Text = "—";
        BenchRatio.Text = "";
        _benchStart = System.Diagnostics.Stopwatch.GetTimestamp();
        _benchTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Render, (_, _) => { if (_closed) return; UpdateBenchView(); }, Dispatcher);
        _benchTimer.Start();

        double? mt = null, st = null;
        bool failed = false;
        try
        {
            if (plan.RunMulti)
            {
                _benchPhase = $"Vários núcleos · {threads} tarefas";
                _benchMilestone = 0;
                _benchPhaseStart = System.Diagnostics.Stopwatch.GetTimestamp();
                var r = await Task.Run(() => _bench.Run(threads, minDuration, ct), ct);
                if (!ct.IsCancellationRequested) { mt = r.Score; BenchMt.Text = BenchCpuPresentation.ScoreText(r.Score, CultureInfo.CurrentCulture); }
            }
            if (!ct.IsCancellationRequested && plan.RunSingle)
            {
                _benchPhase = "Um núcleo só · 1 tarefa";
                _benchMilestone = 0;
                _benchPhaseStart = System.Diagnostics.Stopwatch.GetTimestamp();
                var r = await Task.Run(() => _bench.Run(1, minDuration, ct), ct);
                if (!ct.IsCancellationRequested) { st = r.Score; BenchSt.Text = BenchCpuPresentation.ScoreText(r.Score, CultureInfo.CurrentCulture); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            // Sem isto, falha fora do cancelamento deixava painéis
            // desabilitados e o timer vivo (a restauração abaixo roda
            // porque o catch não relança).
            failed = true;
            AppLog.Warn("bench", "Benchmark de CPU falhou.", ex);
            if (!_closed)
            {
                BenchHint.Text = "Falhou: " + UserErrorText.From(ex);
                AnnounceTerminal("Benchmark de CPU falhou: " + UserErrorText.From(ex));
            }
        }

        _benchTimer.Stop();
        bool cancelled = ct.IsCancellationRequested;
        cts.Dispose(); if (_benchCts == cts) _benchCts = null;
        // Fechou no meio do benchmark: timer parado e CTS descartado
        // acima; nenhuma escrita de tela nem de historico depois disso.
        if (_closed) return;
        UpdateBenchView();
        SetActionState(BtnBench, false, "Iniciar", "Iniciar benchmark de CPU", "PARAR", "PARAR benchmark de CPU");
        BtnBench.Style = (Style)FindResource("PrimaryButton");
        SetEnabledKeepingFocus(BenchModePanel, true); SetEnabledKeepingFocus(BenchDurationPanel, true); SetEnabledKeepingFocus(BenchTestPanel, true);
        BenchBuckets.Children.Clear();

        var total = System.Diagnostics.Stopwatch.GetElapsedTime(_benchStart);
        if (failed)
        {
            // Falha não é conclusão: sem status de sucesso, sem nota no
            // histórico e sem métrica parcial gravada como medida.
            SetBenchStatus("Falhou");
            return;
        }
        if (cancelled)
        {
            SetBenchStatus("Cancelado");
            AnnounceTerminal("Benchmark de CPU cancelado.");
            return;
        }
        SetBenchStatus(BenchCpuPresentation.CompletedText(total, CultureInfo.CurrentCulture));
        AnnounceTerminal(BenchStatus.Text);
        BenchRatio.Text = BenchCpuPresentation.RatioText(
            mt, st, threads, Environment.ProcessorCount, CultureInfo.CurrentCulture);

        _settings.BenchRuns.Insert(0, new BenchRun(DateTime.Now, mt, st, sustained, GameCatalog.ShortCpuName(_cpuName)));
        // Só grava a métrica que foi medida: zero falso poluiria a
        // comparação antes/depois do histórico.
        var cpuMetrics = new Dictionary<string, double>();
        if (mt is double multiValue) cpuMetrics["multi"] = multiValue;
        if (st is double singleValue) cpuMetrics["single"] = singleValue;
        History.RecordSafe("benchmark", "Render de CPU", BenchCpuPresentation.HistoryDetail(sustained), "sucesso",
            cpuMetrics);
        AddEvent("\ue8b9", "RESET BENCH", "Render de CPU", BenchCpuPresentation.EventValue(mt, st, CultureInfo.CurrentCulture));
        BenchCpuRules.Trim(_settings.BenchRuns);
        _settings.Save();
        UpdateBenchHistory();
    }

    /// <summary>Status do Render (S7): o texto continua no BenchStatus
    /// (leitor de tela e textos existentes) e a pílula do cartão
    /// Resultado mostra o mesmo estado com ponto e tom da casa,
    /// resolvidos pela função pura — falha ganha estado desenhado
    /// próprio (tom Error), sem texto novo inventado.</summary>
    private void SetBenchStatus(string status)
    {
        BenchStatus.Text = status;
        var (pilula, ponto) = BenchCpuPresentation.StatusKindFor(status) switch
        {
            BenchCpuPresentation.StatusKind.Error => ("StatePillError", "StatePillDotError"),
            BenchCpuPresentation.StatusKind.Ok => ("StatePillOk", "StatePillDotOk"),
            BenchCpuPresentation.StatusKind.Warn => ("StatePillWarn", "StatePillDotWarn"),
            _ => ("StatePillNeutral", "StatePillDotNeutral"),
        };
        BenchStatePill.Style = (Style)FindResource(pilula);
        BenchStatePillDot.Style = (Style)FindResource(ponto);
        BenchStatePillText.Text = BenchCpuPresentation.StatusPillText(status);
    }

    /// <summary>Copia a imagem parcial e desenha o contorno dos blocos que cada thread está renderizando.</summary>
    private void UpdateBenchView()
    {
        _benchBitmap!.WritePixels(new Int32Rect(0, 0, BenchRenderer.Width, BenchRenderer.Height),
                                  _bench.Pixels, BenchRenderer.Width * 4, 0);

        BenchBuckets.Children.Clear();
        var active = _bench.Active;
        foreach (int b in active)
        {
            if (b < 0) continue;
            var (x, y, w, h) = _bench.Buckets[b];
            var rect = new Rectangle { Width = w, Height = h, Stroke = Brushes.White, StrokeThickness = 1.5 };
            Canvas.SetLeft(rect, x); Canvas.SetTop(rect, y);
            BenchBuckets.Children.Add(rect);
        }

        if (BenchRunning)
        {
            double frac = BenchCpuPresentation.Fraction(_bench.BucketsDone, _bench.BucketsTotal);
            BenchProgress.Value = AccessibleProgress.Percent(frac);
            AnnounceProgress("Benchmark de CPU", frac, ref _benchMilestone);
            SetBenchStatus(
                BenchCpuPresentation.StatusText(
                _benchPhase, frac, System.Diagnostics.Stopwatch.GetElapsedTime(_benchPhaseStart), CultureInfo.CurrentCulture));
            BenchElapsed.Text = BenchCpuPresentation.ElapsedText(
                System.Diagnostics.Stopwatch.GetElapsedTime(_benchStart), CultureInfo.CurrentCulture);
        }
        else BenchProgress.Value = AccessibleProgress.Percent(0);
    }

    /// <summary>Temperatura, clock médio dos núcleos e consumo da CPU (atualizado junto com os sensores).</summary>
    private void UpdateBenchLive()
    {
        BenchLive.ItemsSource = BenchCpuPresentation.LiveRows(
            GameCatalog.ShortCpuName(_cpuName), Environment.ProcessorCount,
            _monitor.CpuTemperature, CpuClockStats().Active,
            _monitor.CpuPower, _monitor.CpuLoad, CultureInfo.CurrentCulture);
    }

    private void UpdateBenchHistory()
    {
        var runs = _settings.BenchRuns;
        BenchHistoryEmpty.Visibility = runs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BenchHistory.ItemsSource = BenchHistoryPresentation.CpuRuns(runs, CultureInfo.CurrentCulture);
    }

    // ---------------- RESET OTIMIZA ----------------

    /// <summary>Carrega a página RESET OTIMIZA quando ela é aberta.
    /// Os ajustes do Windows são RELIDOS a cada abertura (C-16):
    /// mudança feita fora do programa com ele aberto não pode deixar
    /// o interruptor mostrando o estado antigo, nem um clique gravar
    /// backup do valor errado.</summary>
    private async Task InitOptimizeAsync()
    {
        // Chamado com _ = : falha na leitura não pode sumir.
        try { await RefreshAppsAsync(); }
        catch (Exception ex) { AppLog.Warn("otimizacao", "Falha ao listar aplicativos instalados.", ex); }
        try { UpdateRamStatus(); }
        catch (Exception ex) { AppLog.Warn("otimizacao", "Falha ao atualizar o estado da RAM.", ex); }
        try { await RefreshChecksAsync(); }
        catch (Exception ex) { AppLog.Warn("otimizacao", "Falha ao fazer as checagens rápidas.", ex); }
        try { await RefreshHeavyAsync(); }
        catch (Exception ex) { AppLog.Warn("otimizacao", "Falha ao medir quem está pesando e resumir a inicialização.", ex); }
        await RefreshTweakStatesAsync();
        try { UpdatePlayProfileStatus(); }
        catch (Exception ex) { AppLog.Warn("otimizacao", "Falha ao mostrar o estado do perfil Antes de jogar.", ex); }
    }

    /// <summary>Checagens só leitura da página (item 3 da fila de
    /// Otimização): coleta WMI/DriveInfo fora da UI e mostra o
    /// veredito do ReadOnlyChecks. Falha da coleta mostra a
    /// ausência honesta no lugar das checagens, sem travar a
    /// página nem virar erro genérico.</summary>
    private async Task RefreshChecksAsync()
    {
        var data = await Task.Run(SystemInfoCollector.CollectCheckData);
        if (_closed) return;
        var checks = ReadOnlyChecks.Evaluate(data);
        OptChecksList.ItemsSource = ReadOnlyChecks.CheckRows(checks);
        OptChecksText.Text = "";
    }

    /// <summary>Quem está pesando agora + resumo da inicialização
    /// (item 3, parte 2, da fila de Otimização): coletas fora da UI,
    /// cada uma degradando sozinha para a ausência honesta no seu
    /// texto. Só leitura: quem pesa é amostra do momento e a
    /// inicialização é resumo — desativar, remover e restaurar
    /// continuam só na página Inicialização, com backup.</summary>
    private async Task RefreshHeavyAsync()
    {
        var heavy = await Task.Run(SystemInfoCollector.CollectHeavyUse);
        var startup = await Task.Run(() =>
        {
            var list = StartupManager.List(out var failed);
            return (List: list, Failed: failed);
        });
        if (_closed) return;
        OptHeavyList.ItemsSource = HeavyUse.Rows(
            heavy.Rows, heavy.Cores, CultureInfo.CurrentCulture);
        OptHeavyText.Text = HeavyUse.Note(
            heavy.Rows, heavy.Cores, CultureInfo.CurrentCulture);
        OptStartupText.Text = StartupImpact.Summary(startup.List, startup.Failed);
    }

    /// <summary>Relê o estado real de cada ajuste e atualiza os
    /// interruptores. A lista já nasce interativa, mas a leitura leva
    /// até ~5 s: a trava (_optLoading) impede aplicar um ajuste nesse
    /// intervalo e ser sobrescrito pelo estado pré-clique ao fim da
    /// leitura; a primeira leitura também mostra "Lendo os ajustes…"
    /// (sem isto, os ajustes apareceriam "desligados" pelo IsOn
    /// padrão como se fosse o estado real). Ler o plano de energia
    /// chama powercfg (até 5 s): fora da thread da janela, senão
    /// abrir a página congela a UI. Leitura já em andamento ou ajuste
    /// sendo aplicado/restaurado: não sobrescreve no meio da
    /// operação. Erro de leitura antigo some quando a releitura
    /// consegue ler.</summary>
    private async Task RefreshTweakStatesAsync()
    {
        if (_optLoading || _tweakBusy) return;
        bool primeira = !_optInit;
        _optInit = true;
        _optLoading = true;
        if (primeira)
        {
            OptResult.Text = "Lendo os ajustes…";
            OptTweaks.ItemsSource = _tweaks;
        }
        try
        {
            var estados = await Task.Run(() => _tweaks
                .Select(t => { try { return (On: t.ReadState(), Erro: (string?)null); }
                               catch (Exception ex) { return (On: false, Erro: (string?)UserErrorText.From(ex)); } })
                .ToList());
            if (_closed) return;
            for (int i = 0; i < _tweaks.Count; i++)
            {
                _tweaks[i].IsOn = estados[i].On;
                if (estados[i].Erro is { } erro) _tweaks[i].Status = $"Não foi possível ler: {erro}";
                else if (_tweaks[i].Status.StartsWith("Não foi possível ler:", StringComparison.Ordinal))
                    _tweaks[i].Status = "";
            }
        }
        catch (Exception ex) { AppLog.Warn("otimizacao", "Falha ao ler os ajustes do Windows.", ex); }
        finally { _optLoading = false; if (OptResult.Text == "Lendo os ajustes…") OptResult.Text = ""; }
    }

    private void UpdateRamStatus()
    {
        var (total, avail) = Optimizer.MemoryStatus();
        if (OptimizePresentation.RamStatus(total, avail, CultureInfo.CurrentCulture) is not { } ram) return;
        OptRamText.Text = ram.Text;
        OptRamBar.ScaleX = ram.Fraction;
        OptHeroMeta.Text = OptimizePresentation.HeroMeta(
            GameCatalog.ShortCpuName(_cpuName), GameCatalog.ShortGpuName(_gpuName), ram.Text);
        if (OptimizePresentation.RamHeadline(total, avail, CultureInfo.CurrentCulture) is { } headline)
            OptRamHeadline.Text = headline;
    }

    /// <summary>Enumeração de processos (módulo/janela/memória de cada
    /// um) fora da UI: abrir a página ou atualizar não prende a janela.
    /// Geração descarta leitura velha se outra começou no meio.</summary>
    private async Task RefreshAppsAsync()
    {
        int gen = ++_optAppsGen;
        OptAppsStatus.Text = OptimizePresentation.AppsStatus(loading: true, count: 0);
        OptAppsStatusBox.Visibility = Visibility.Visible;
        var apps = await Task.Run(Optimizer.ListApps);
        if (_closed) return;
        if (gen != _optAppsGen) return;
        _apps = apps;
        OptApps.ItemsSource = _apps;
        OptAppsStatus.Text = OptimizePresentation.AppsStatus(loading: false, count: _apps.Count);
        OptAppsStatusBox.Visibility = _apps.Count == 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void BtnRefreshApps_Click(object sender, RoutedEventArgs e)
    {
        var button = sender as System.Windows.Controls.Button;
        if (button != null) DisableKeepingFocus(button);
        try
        {
            await RefreshAppsAsync();
            AnnounceTerminal($"Lista de programas atualizada: {PluralText.Count(_apps.Count, "programa", "programas")}.");
        }
        catch (Exception ex)
        {
            AppLog.Warn("otimizacao", "Falha ao listar programas abertos.", ex);
            AnnounceTerminal("Não foi possível atualizar a lista de programas.");
        }
        finally { if (button != null) EnableRestoringFocus(button); }
    }

    private async void BtnOptimize_Click(object sender, RoutedEventArgs e)
    {
        var toClose = _apps.Where(a => a.Selected).ToList();
        var r = MessageBox.Show(this, OptimizePresentation.ConfirmText(toClose.Select(a => a.Title)),
                                "RESET OTIMIZA", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;

        DisableKeepingFocus(BtnOptimize);
        BtnOptimize.Content = "OTIMIZANDO…";
        System.Windows.Automation.AutomationProperties.SetName(BtnOptimize, "OTIMIZANDO (otimização em andamento)");
        OptResult.Text = "";
        OptResultBlocks.ItemsSource = null;
        OptResultEmpty.Visibility = Visibility.Visible;
        AnnounceImmediate("Otimização iniciada.");
        CloseResult closeResult;
        CleanupResult mem;
        var cts = _optCts = new CancellationTokenSource();
        try
        {
            closeResult = await Task.Run(() => Optimizer.CloseApps(toClose, cts.Token), cts.Token);
            // Fechar no meio não limpa memória nem grava histórico depois.
            cts.Token.ThrowIfCancellationRequested();
            mem = await Task.Run(() => Optimizer.CleanMemory(cts.Token), cts.Token); // depois de fechar, para contar a memória liberada por eles também
        }
        catch (OperationCanceledException)
        {
            OptResult.Text = "Cancelado.";
            return;
        }
        catch (Exception ex)
        {
            AppLog.Warn("otimizacao", "Otimização falhou.", ex);
            OptResult.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal("Otimização falhou: " + UserErrorText.From(ex));
            return;
        }
        finally
        {
            cts.Dispose(); if (_optCts == cts) _optCts = null;
            EnableRestoringFocus(BtnOptimize);
            BtnOptimize.Content = "RESET OTIMIZA";
            System.Windows.Automation.AutomationProperties.SetName(BtnOptimize, "RESET OTIMIZA (executar otimização)");
        }

        // RAM estimada dos programas que fecharam de verdade (a da
        // listagem): parte separada e honesta do resultado (P-26).
        var closedTitles = new HashSet<string>(closeResult.Closed, StringComparer.OrdinalIgnoreCase);
        long? closedBytes = Optimizer.SumReadings(
            toClose.Where(a => closedTitles.Contains(a.Title)).Select(a => a.MemoryBytes));
        string resultText = OptimizePresentation.ResultText(mem, closeResult, CultureInfo.CurrentCulture, closedBytes);
        OptResult.Text = "";
        OptResultBlocks.ItemsSource = OptimizePresentation.ResultBlocks(mem, closeResult, CultureInfo.CurrentCulture, closedBytes);
        OptResultEmpty.Visibility = Visibility.Collapsed;
        AnnounceTerminal("Otimização concluída. " + resultText);
        History.RecordSafe("otimizacao", "Otimização executada",
            OptimizePresentation.HistorySummary(mem, closeResult, CultureInfo.CurrentCulture),
            closeResult.NotClosed.Count > 0 ? "aviso" : "sucesso",
            new Dictionary<string, double>
            {
                ["fechados"] = closeResult.Closed.Count,
                ["naoFecharam"] = closeResult.NotClosed.Count,
                ["memoriaLiberadaMb"] = Math.Round(mem.FreedBytes / 1048576.0),
            });
        await RefreshAppsAsync();
        UpdateRamStatus();
    }

    private bool _tweakBusy;

    private async void Tweak_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: Tweak t } box) return;
        bool turnOn = box.IsChecked == true;
        if (_optLoading)
        {
            box.IsChecked = t.IsOn;
            AnnounceImmediate("Aguarde a leitura dos ajustes terminar.");
            return;
        }
        if (_tweakBusy)
        {
            box.IsChecked = t.IsOn;
            AnnounceImmediate("Aguarde o ajuste anterior terminar.");
            return;
        }
        if (t.NeedsAdmin && !RequireAdmin(AdminAction.ApplyAdminTweak))
        {
            t.Status = "Requer administrador: nenhuma alteração foi feita.";
            box.IsChecked = t.IsOn;
            AnnounceTerminal($"{t.Title}: {t.Status}");
            return;
        }
        // O plano de energia chama powercfg até 3 vezes (5 s cada no pior
        // caso): aplicar fora da thread da janela, com a caixa travada.
        _tweakBusy = true;
        DisableKeepingFocus(box);
        t.Status = turnOn ? "Aplicando…" : "Desligando…";
        AnnounceImmediate($"{t.Title}: {t.Status}");
        try
        {
            bool isOn = await Task.Run(() =>
            {
                t.Write(turnOn, _settings);
                return t.ReadState();
            });
            _settings.Save(); // mesmo fechada: persiste o backup do ajuste
            if (_closed) return;
            t.IsOn = isOn;
            t.Status = OptimizePresentation.TweakStatus(t.IsOn, turnOn, t.NeedsRestart);
            History.RecordSafe("otimizacao",
                turnOn ? "Ajuste aplicado" : "Ajuste desligado",
                $"{t.Title}: {t.Status}",
                t.IsOn == turnOn ? "sucesso" : "aviso");
        }
        catch (Exception ex)
        {
            AppLog.Warn("otimizacao", "Falha ao aplicar ajuste do Windows.", ex);
            // Write pode ter gravado o backup (e parte do ajuste) antes
            // de falhar: sem salvar aqui, fechar o app perdia o valor
            // original e "Restaurar originais" não desfazia nada.
            try { _settings.Save(); }
            catch (Exception saveEx) { AppLog.Warn("config", "Falha ao salvar backup do ajuste após erro.", saveEx); }
            if (_closed) return;
            try { t.IsOn = await Task.Run(t.ReadState); }
            catch (Exception readEx) { AppLog.Warn("otimizacao", "Falha ao reler ajuste após erro.", readEx); }
            t.Status = $"Falhou: {UserErrorText.From(ex)}";
            History.RecordSafe("otimizacao", "Ajuste não aplicado",
                $"{t.Title}: {UserErrorText.From(ex)}", "aviso");
        }
        finally
        {
            _tweakBusy = false;
            if (!_closed) EnableRestoringFocus(box);
        }
        box.IsChecked = t.IsOn; // o binding é só leitura: volta ao estado real
        AnnounceTerminal($"{t.Title}: {t.Status}");
    }

    /// <summary>Estado do cartão do perfil a partir do retrato salvo.</summary>
    private void UpdatePlayProfileStatus()
    {
        OptProfileText.Text = PlayProfile.StatusText(_settings.PlayProfileSnapshot);
        OptProfilePill.Text = PlayProfile.PillText(_settings.PlayProfileSnapshot);
        bool perfilAtivo = PlayProfile.IsActive(_settings.PlayProfileSnapshot);
        OptProfilePillBorder.Style = (Style)FindResource(perfilAtivo ? "StatePillOk" : "StatePillNeutral");
        OptProfilePillDot.Style = (Style)FindResource(perfilAtivo ? "StatePillDotOk" : "StatePillDotNeutral");
    }

    /// <summary>Âncora do herói: leva à lista de programas para fechar
    /// da própria página (o bloco 5 do mockup aprovado).</summary>
    private void BtnOptSeeApps_Click(object sender, RoutedEventArgs e) =>
        OptAppsCard.BringIntoView();

    /// <summary>Cartão de diagnóstico da Inicialização: só aponta —
    /// a gestão completa mora na página Inicialização (mockup).</summary>
    private void BtnOptOpenStartup_Click(object sender, RoutedEventArgs e)
    {
        if (FindName("NavStartup") is RadioButton nav)
            nav.IsChecked = true; // dispara Nav_Checked, título e carregamento
        else
            ShowPage("PageStartup");
    }

    private List<Tweak> ProfileTweaks() =>
        _tweaks.Where(t => PlayProfile.IsTweakId(t.Id)).ToList();

    /// <summary>Perfil "Antes de jogar" (item 4 da fila de Otimização):
    /// um clique guarda o retrato do estado atual dos ajustes do
    /// perfil, liga os que estão desligados, fecha os programas
    /// sugeridos (listagem nova, identidade por PID) e limpa a memória
    /// — tudo reaproveitando Tweak.Write, Optimizer.CloseApps e
    /// Optimizer.CleanMemory. Sem leitura de algum ajuste do perfil,
    /// nada é alterado. O HAGS fica fora (administrador + reiniciar).</summary>
    private async void BtnProfileGame_Click(object sender, RoutedEventArgs e)
    {
        if (_optLoading) { AnnounceImmediate("Aguarde a leitura dos ajustes terminar."); return; }
        if (_tweakBusy) { AnnounceImmediate("Aguarde o ajuste anterior terminar."); return; }
        if (PlayProfile.IsActive(_settings.PlayProfileSnapshot))
        {
            OptProfileResult.Text = "O perfil Antes de jogar já está aplicado. Para desfazer, use RESTAURAR PERFIL.";
            AnnounceTerminal(OptProfileResult.Text);
            return;
        }
        var profileTweaks = ProfileTweaks();
        var titles = profileTweaks.ToDictionary(t => t.Id, t => t.Title);
        _tweakBusy = true;
        DisableKeepingFocus(BtnProfileGame);
        BtnProfileGame.Content = "APLICANDO…";
        System.Windows.Automation.AutomationProperties.SetName(BtnProfileGame, "APLICANDO (perfil Antes de jogar em andamento)");
        OptProfileResult.Text = "";
        AnnounceImmediate("Perfil Antes de jogar: lendo os ajustes.");
        bool retratoTomado = false;
        var cts = _optCts = new CancellationTokenSource();
        try
        {
            var lidos = await Task.Run(() => profileTweaks.Select(t =>
            {
                try { return (t.Id, On: t.ReadState(), Erro: (string?)null); }
                catch (Exception ex) { return (t.Id, On: false, Erro: UserErrorText.From(ex)); }
            }).ToList());
            var erros = lidos.Where(l => l.Erro != null).ToList();
            if (erros.Count > 0)
            {
                OptProfileResult.Text = $"Não foi possível ler: {string.Join(", ", erros.Select(l => titles[l.Id]))}. Nada foi alterado.";
                AnnounceTerminal("Perfil não aplicado. " + OptProfileResult.Text);
                return;
            }
            var states = lidos.ToDictionary(l => l.Id, l => l.On);
            var toClose = (await Task.Run(Optimizer.ListApps)).Where(a => a.Suggested).ToList();
            var toTurnOn = PlayProfile.ToTurnOn(states);
            var r = MessageBox.Show(this,
                PlayProfile.ConfirmText(toTurnOn.Select(id => titles[id]), toClose.Select(a => a.Title)),
                "ANTES DE JOGAR", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) { OptProfileResult.Text = "Perfil não aplicado."; return; }

            // O retrato é guardado ANTES de ligar qualquer ajuste: se
            // algo falhar no meio, restaurar devolve o estado de agora.
            _settings.PlayProfileSnapshot = PlayProfile.BuildSnapshot(states);
            retratoTomado = true;
            AnnounceImmediate("Perfil Antes de jogar iniciado.");
            var tweakResult = await Task.Run(() =>
            {
                var applied = new List<string>();
                var failed = new List<string>();
                foreach (var t in profileTweaks)
                {
                    if (!toTurnOn.Contains(t.Id)) continue;
                    try { t.Write(true, _settings); applied.Add(t.Id); }
                    catch (Exception ex) { AppLog.Warn("otimizacao", $"Falha ao ligar {t.Title} pelo perfil.", ex); failed.Add(t.Id); }
                }
                return (Applied: applied, Failed: failed);
            });
            cts.Token.ThrowIfCancellationRequested();
            var closeResult = await Task.Run(() => Optimizer.CloseApps(toClose, cts.Token), cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            var mem = await Task.Run(() => Optimizer.CleanMemory(cts.Token), cts.Token);
            _settings.Save();
            if (_closed) return;
            foreach (var t in profileTweaks)
                if (tweakResult.Applied.Contains(t.Id)) t.IsOn = true;
            var closedTitles = new HashSet<string>(closeResult.Closed, StringComparer.OrdinalIgnoreCase);
            long? closedBytes = Optimizer.SumReadings(
                toClose.Where(a => closedTitles.Contains(a.Title)).Select(a => a.MemoryBytes));
            string tweaksText = PlayProfile.ApplyTweakText(
                tweakResult.Applied.Select(id => titles[id]).ToList(),
                profileTweaks.Where(t => !toTurnOn.Contains(t.Id)).Select(t => t.Title).ToList(),
                tweakResult.Failed.Select(id => titles[id]).ToList());
            OptProfileResult.Text = tweaksText + " · " +
                OptimizePresentation.ResultText(mem, closeResult, CultureInfo.CurrentCulture, closedBytes);
            AnnounceTerminal("Perfil Antes de jogar aplicado. " + OptProfileResult.Text);
            History.RecordSafe("otimizacao", "Perfil Antes de jogar aplicado",
                tweaksText + "; " + OptimizePresentation.HistorySummary(mem, closeResult, CultureInfo.CurrentCulture),
                tweakResult.Failed.Count > 0 || closeResult.NotClosed.Count > 0 ? "aviso" : "sucesso",
                new Dictionary<string, double>
                {
                    ["ajustesLigados"] = tweakResult.Applied.Count,
                    ["fechados"] = closeResult.Closed.Count,
                });
            UpdatePlayProfileStatus();
            await RefreshAppsAsync();
            UpdateRamStatus();
        }
        catch (OperationCanceledException)
        {
            // Retrato já tomado fica salvo: restaurar continua possível.
            if (retratoTomado) { try { _settings.Save(); } catch (Exception ex) { AppLog.Warn("config", "Falha ao salvar o retrato do perfil após cancelamento.", ex); } }
            if (_closed) return;
            OptProfileResult.Text = "Cancelado. Se algum ajuste já tinha sido ligado, use RESTAURAR PERFIL para desfazer.";
            UpdatePlayProfileStatus();
        }
        catch (Exception ex)
        {
            AppLog.Warn("otimizacao", "Falha ao aplicar o perfil Antes de jogar.", ex);
            if (retratoTomado) { try { _settings.Save(); } catch (Exception saveEx) { AppLog.Warn("config", "Falha ao salvar o retrato do perfil após erro.", saveEx); } }
            if (_closed) return;
            OptProfileResult.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal("Perfil falhou: " + UserErrorText.From(ex));
            UpdatePlayProfileStatus();
        }
        finally
        {
            cts.Dispose(); if (_optCts == cts) _optCts = null;
            _tweakBusy = false;
            if (!_closed)
            {
                EnableRestoringFocus(BtnProfileGame);
                BtnProfileGame.Content = "Antes de jogar";
                System.Windows.Automation.AutomationProperties.SetName(BtnProfileGame, "Antes de jogar (aplicar perfil de jogo)");
            }
        }
    }

    /// <summary>Desfaz o perfil: devolve cada ajuste ao estado do
    /// retrato pré-perfil (via Tweak.Write, sem tocar no TweakBackup).
    /// Falha parcial mantém no retrato só os ajustes que falharam, para
    /// a próxima tentativa restaurar só o que falta.</summary>
    private async void BtnProfileRestore_Click(object sender, RoutedEventArgs e)
    {
        if (_optLoading) { AnnounceImmediate("Aguarde a leitura dos ajustes terminar."); return; }
        if (_tweakBusy) { AnnounceImmediate("Aguarde o ajuste anterior terminar."); return; }
        var snapshot = PlayProfile.Sanitize(_settings.PlayProfileSnapshot);
        if (snapshot.Count == 0)
        {
            OptProfileResult.Text = "Nenhum perfil ativo para restaurar.";
            AnnounceTerminal(OptProfileResult.Text);
            return;
        }
        var profileTweaks = ProfileTweaks();
        var titles = profileTweaks.ToDictionary(t => t.Id, t => t.Title);
        var r = MessageBox.Show(this,
            "RESTAURAR PERFIL vai devolver estes ajustes ao estado em que estavam antes do perfil:\n\n" +
            string.Join("\n", snapshot.Keys.Select(id => $"  • {titles.GetValueOrDefault(id, id)}")) +
            "\n\nProgramas fechados pelo perfil NÃO reabrem sozinhos. Continuar?",
            "RESTAURAR PERFIL", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        _tweakBusy = true;
        DisableKeepingFocus(BtnProfileRestore);
        BtnProfileRestore.Content = "RESTAURANDO…";
        System.Windows.Automation.AutomationProperties.SetName(BtnProfileRestore, "RESTAURANDO (restauração do perfil em andamento)");
        AnnounceImmediate("Restauração do perfil iniciada.");
        try
        {
            var result = await Task.Run(() =>
            {
                var restored = new List<string>();
                var failed = new List<string>();
                foreach (var t in profileTweaks)
                {
                    if (!snapshot.TryGetValue(t.Id, out bool wasOn)) continue;
                    try { t.Write(wasOn, _settings); restored.Add(t.Id); }
                    catch (Exception ex) { AppLog.Warn("otimizacao", $"Falha ao restaurar {t.Title} do perfil.", ex); failed.Add(t.Id); }
                }
                var states = new Dictionary<string, bool>();
                foreach (var t in profileTweaks)
                {
                    try { states[t.Id] = t.ReadState(); }
                    catch (Exception ex) { AppLog.Warn("otimizacao", $"Falha ao reler {t.Title} após restaurar o perfil.", ex); }
                }
                return (Restored: restored, Failed: failed, States: states);
            });
            _settings.PlayProfileSnapshot = result.Failed.Count == 0
                ? new Dictionary<string, bool>()
                : snapshot.Where(kv => result.Failed.Contains(kv.Key))
                          .ToDictionary(kv => kv.Key, kv => kv.Value);
            _settings.Save();
            if (_closed) return;
            foreach (var t in profileTweaks)
                if (result.States.TryGetValue(t.Id, out bool on)) t.IsOn = on;
            OptProfileResult.Text = PlayProfile.RestoreText(
                result.Restored.Select(id => titles.GetValueOrDefault(id, id)).ToList(),
                result.Failed.Select(id => titles.GetValueOrDefault(id, id)).ToList());
            AnnounceTerminal(OptProfileResult.Text);
            History.RecordSafe("otimizacao", "Perfil Antes de jogar restaurado",
                OptProfileResult.Text, result.Failed.Count > 0 ? "aviso" : "sucesso");
            UpdatePlayProfileStatus();
        }
        catch (Exception ex)
        {
            AppLog.Warn("otimizacao", "Falha ao restaurar o perfil Antes de jogar.", ex);
            if (_closed) return;
            OptProfileResult.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal("Restauração do perfil falhou: " + UserErrorText.From(ex));
        }
        finally
        {
            _tweakBusy = false;
            if (!_closed)
            {
                EnableRestoringFocus(BtnProfileRestore);
                BtnProfileRestore.Content = "Restaurar perfil";
                System.Windows.Automation.AutomationProperties.SetName(BtnProfileRestore, "Restaurar perfil (desfazer o perfil Antes de jogar)");
            }
        }
    }

    // ----- USB e portas COM -----

    private List<UsbDevice> _usb = new();
    private int _usbScanGen;

    // Régua única do REMOVER: a mesma do clique, calculada sobre _usb
    // (lista completa) — nunca sobre selection.Shown, que é subconjunto
    // filtrado: fantasma marcado e escondido pelo filtro continua
    // removível. Passa por SetEnabledKeepingFocus (idioma da casa) para
    // não derrubar nem puxar de volta o foco de teclado à toa.
    private void UpdateUsbRemoveEnabled() =>
        SetEnabledKeepingFocus(BtnUsbRemove,
            UsbScanRules.AnyRemovableSelected(_usb));

    // Marcar/desmarcar na tela (binding do CheckBox) dispara
    // PropertyChanged de Selected no item; a régua reavalia na hora,
    // sem reabrir a página nem revarrer.
    private void UsbDevice_SelectedChanged(object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UsbDevice.Selected))
            UpdateUsbRemoveEnabled();
    }

    // Enumeração USB/COM fora da UI: List/ComStatus varrem registro e
    // SetupAPI e travavam a janela ao abrir a página e a cada filtro.
    // Geração descarta resultado velho se outra varredura começou.
    private void ScanUsb(bool anunciar = false) =>
        _ = ScanUsbContidoAsync(anunciar);

    private async Task ScanUsbContidoAsync(bool anunciar)
    {
        try { await ScanUsbAsync(anunciar); }
        catch (Exception ex) { AppLog.Warn("usb", "Falha inesperada na varredura USB.", ex); }
    }

    private async Task ScanUsbAsync(bool anunciar = false)
    {
        int gen = ++_usbScanGen;
        // Estado de procura antes da leitura (que roda fora da UI):
        // sem ele a pagina abre com rotulos e valores em branco,
        // sem distinguir "procurando" de "nada encontrado" — as
        // paginas de discos, energia e notebook ja escrevem o
        // "Lendo…" antes do await.
        UsbSummary.Text = "Procurando dispositivos USB e portas COM…";
        bool showAll = UsbShowAll.IsChecked == true;
        List<UsbDevice> list;
        try { list = await Task.Run(UsbCleaner.List); }
        catch (Exception ex)
        {
            if (gen != _usbScanGen || _closed) return;
            AppLog.Warn("usb", "Falha ao listar dispositivos USB.", ex);
            UsbResult.Text = $"Não foi possível listar os dispositivos: {UserErrorText.From(ex)}";
            if (anunciar) AnnounceTerminal(UsbResult.Text);
            return;
        }
        if (gen != _usbScanGen || _closed) return;
        // Foco e seleção sobrevivem à reconstrução da lista.
        string? focusedId = UsbList.IsKeyboardFocusWithin &&
            System.Windows.Input.Keyboard.FocusedElement is CheckBox
                { DataContext: UsbDevice focused }
            ? focused.InstanceId : null;
        UsbScanRules.PreserveSelection(_usb, list);
        _usb = list;
        foreach (var d in _usb) d.PropertyChanged += UsbDevice_SelectedChanged;

        var selection = UsbScanRules.Select(_usb, showAll);
        UsbConnected.Text = UsbPresentation.ConnectedText(
            selection.Connected.Select(d => (d.Port, d.Name)));
        UsbList.ItemsSource = selection.Shown;
        UpdateUsbRemoveEnabled();
        UsbSummary.Text = UsbPresentation.SummaryText(selection.Shown.Count, selection.Ghosts);
        if (anunciar) AnnounceTerminal(UsbSummary.Text);
        if (focusedId != null)
        {
            int focus = selection.Shown.FindIndex(d =>
                d.InstanceId.Equals(focusedId, StringComparison.OrdinalIgnoreCase));
            if (focus >= 0)
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Background,
                    () => FocusUsbCheckBox(focus));
        }

        try
        {
            var (reserved, inUse) = await Task.Run(UsbCleaner.ComStatus);
            if (gen != _usbScanGen || _closed) return;
            UsbComDb.Text = UsbPresentation.ComDbText(reserved, inUse);
        }
        catch (Exception ex)
        {
            if (gen != _usbScanGen || _closed) return;
            AppLog.Warn("usb", "Falha ao ler o estado das portas COM.", ex); UsbComDb.Text = UserErrorText.From(ex);
        }
        SetEnabledKeepingFocus(BtnComDbRestore, _settings.ComDbBackup != null);
    }

    private void FocusUsbCheckBox(int index)
    {
        UsbList.UpdateLayout();
        if (UsbList.ItemContainerGenerator.ContainerFromIndex(index)
                is not FrameworkElement container) return;
        FindCheckBox(container)?.Focus();
    }

    private void BtnUsbScan_Click(object sender, RoutedEventArgs e) => ScanUsb(anunciar: true);
    private void UsbShowAll_Changed(object sender, RoutedEventArgs e) { if (UsbList != null) ScanUsb(anunciar: true); }

    /// <summary>
    /// Porta única das ações administrativas: se já estiver elevado, segue; senão
    /// pede confirmação e relança elevado com o contexto tipado da ação (Privilege).
    /// Retorna false quando a ação não deve continuar nesta instância.
    /// </summary>
    private bool RequireAdmin(AdminAction action)
    {
        if (Privilege.Decide(Privilege.IsElevated) == ElevationDecision.Allowed) return true;
        MessageBoxResult answer = MessageBox.Show(this, 
            $"Para {Privilege.Describe(action)} são necessários privilégios de administrador.\n\n" +
            "O RESET EXPLODE normalmente roda sem elevação. Reabrir agora como administrador? " +
            "Nenhuma alteração será feita automaticamente: você repete a ação depois de reabrir.",
            "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes)
        {
            if (Privilege.TryRelaunchElevated(action)) Close();
            else
                MessageBox.Show(this, "Elevação cancelada. Nenhuma alteração foi feita.", "RESET EXPLODE",
                                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        return false;
    }

    private async void BtnUsbRemove_Click(object sender, RoutedEventArgs e)
    {
        var sel = _usb.Where(d => d.Selected && !d.Present).ToList();
        if (sel.Count == 0) { UsbResult.Text = "Nenhum registro selecionado."; AnnounceImmediate(UsbResult.Text); return; }
        if (!RequireAdmin(AdminAction.RemoveUsbGhosts)) return;
        var r = MessageBox.Show(this, 
            UsbPresentation.RemoveConfirm(sel.Select(d => (d.Name, d.Port, d.Class)).ToList()),
            "RESET MAKER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;

        DisableKeepingFocus(BtnUsbRemove);
        UsbResult.Text = "Removendo…";
        AnnounceImmediate("Removendo registros USB selecionados…");
        try
        {
            var (removed, failed) = await Task.Run(() => UsbCleaner.Remove(sel.Select(d => d.InstanceId)));
            if (_closed) return; // sem UI nem nova varredura após fechar
            UsbResult.Text = UsbPresentation.RemoveResult(removed, failed);
        }
        catch (Exception ex) { AppLog.Warn("usb", "Falha ao remover registros USB.", ex); if (_closed) return; UsbResult.Text = $"Falhou: {UserErrorText.From(ex)}"; }
        UpdateUsbRemoveEnabled();
        AnnounceTerminal(UsbResult.Text);
        ScanUsb();
    }

    private async void BtnComDb_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAdmin(AdminAction.FreeComNumbers)) return;
        (List<int> reserved, List<int> inUse) status;
        try { status = await Task.Run(UsbCleaner.ComStatus); }
        catch (Exception ex)
        {
            AppLog.Warn("usb", "Falha ao ler o estado das portas COM.", ex);
            if (_closed) return;
            UsbResult.Text = $"Falhou: {UserErrorText.From(ex)}";
            AnnounceTerminal(UsbResult.Text);
            return;
        }
        if (_closed) return;
        var (reserved, inUse) = status;
        var freed = UsbPresentation.FreedNumbers(reserved, inUse);
        if (freed.Count == 0) { UsbResult.Text = "Nenhum número COM preso: todos os reservados estão em uso."; AnnounceTerminal(UsbResult.Text); return; }
        var r = MessageBox.Show(this, UsbPresentation.FreeComConfirm(freed, inUse),
                                "RESET MAKER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        try
        {
            var old = UsbCleaner.RebuildComDb();
            _settings.ComDbBackup ??= old; // guarda o original da primeira vez
            _settings.Save();
            UsbResult.Text = UsbPresentation.FreedText(freed);
        }
        catch (Exception ex) { AppLog.Warn("usb", "Falha ao liberar números COM.", ex); UsbResult.Text = $"Falhou: {UserErrorText.From(ex)}"; }
        AnnounceTerminal(UsbResult.Text);
        ScanUsb();
    }

    private void BtnComDbRestore_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.ComDbBackup == null || !RequireAdmin(AdminAction.RestoreComNumbers)) return;
        try
        {
            UsbCleaner.RestoreComDb(_settings.ComDbBackup);
            _settings.ComDbBackup = null;
            _settings.Save();
            UsbResult.Text = "Reservas de números COM restauradas para como estavam.";
        }
        catch (Exception ex) { AppLog.Warn("usb", "Falha ao restaurar reservas de números COM.", ex); UsbResult.Text = $"Falhou: {UserErrorText.From(ex)}"; }
        AnnounceTerminal(UsbResult.Text);
        ScanUsb();
    }

    private async void BtnRestoreTweaks_Click(object sender, RoutedEventArgs e)
    {
        if (_optLoading) { AnnounceImmediate("Aguarde a leitura dos ajustes terminar."); return; }
        if (_tweakBusy) { AnnounceImmediate("Aguarde o ajuste anterior terminar."); return; }
        if (_settings.TweakBackupCount == 0)
        {
            MessageBox.Show(this, "Nenhum ajuste foi alterado pelo RESET EXPLODE ainda.", "RESET OTIMIZA",
                            MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (WindowsTweaks.RestoreNeedsAdmin(_tweaks, _settings) && !RequireAdmin(AdminAction.RestoreTweaks)) return;
        var r = MessageBox.Show(this, OptimizePresentation.RestoreOriginalsConfirmText(
                                    _tweaks.Where(t => _settings.HasAnyTweakBackupFor(t.Id))
                                           .Select(t => (t.Title, t.IsOn))),
                                "RESET OTIMIZA", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        bool restart = _tweaks.Any(t => t.NeedsRestart && _settings.HasTweakBackup(t.Id));
        _tweakBusy = true;
        WindowsTweaks.RestoreResult result;
        try
        {
            // Restaurar inclui powercfg: fora da thread da janela.
            result = await Task.Run(() => WindowsTweaks.RestoreAll(
                _tweaks, _settings, save: _ => { }));
            _settings.Save(); // mesmo fechada: backup limpo/preservado persiste
            if (_closed) return; // sem MessageBox/histórico após fechar
        }
        catch (Exception ex)
        {
            AppLog.Warn("otimizacao", "Falha ao restaurar ajustes do Windows.", ex);
            if (_closed) return;
            MessageBox.Show(this, $"Falhou: {UserErrorText.From(ex)}", "RESET OTIMIZA",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        finally { _tweakBusy = false; }
        History.RecordSafe("otimizacao", "Restauração de ajustes",
            result.FullSuccess ? "Todos os ajustes foram restaurados." : "Restauração parcial; backup preservado.",
            result.FullSuccess ? "sucesso" : "aviso",
            new Dictionary<string, double>
            {
                ["restaurados"] = result.Restored.Count,
                ["falhas"] = result.Failed.Count,
            });
        var estados = await Task.Run(() => _tweaks
            .Select(t => { try { return t.ReadState(); } catch (Exception ex) { AppLog.WarnOnce("otimizacao", "Falha ao reler ajuste restaurado.", ex); return t.IsOn; } }).ToList());
        if (_closed) return;
        for (int i = 0; i < _tweaks.Count; i++)
        {
            _tweaks[i].IsOn = estados[i];
            _tweaks[i].Status = result.FullSuccess ? "Restaurado." : "Verifique a restauração.";
        }
        if (!result.FullSuccess)
            MessageBox.Show(this, "Nem todos os ajustes puderam ser restaurados. O backup foi preservado.\n\n" +
                            string.Join("\n", result.Failed),
                            "RESET OTIMIZA", MessageBoxButton.OK, MessageBoxImage.Warning);
        if (restart) MessageBox.Show(this, "Alguns ajustes só voltam ao original depois de reiniciar o PC.", "RESET OTIMIZA");
    }

    // ---------------- RESET BENCH: benchmarks de jogo ----------------

    public sealed record MemRow(string Label, string Value, string Hint);
    private bool _gameBenchRunning;
    private GameBenchOwner _gameBenchOwner;
    private GpuGameBench? _gpuBench;
    // Contador, não bool: quem termina primeiro não religa a leitura
    // de sensores no meio da cena do outro.
    private int _gpuBenchActiveCount;
    private bool _gpuBenchActive => _gpuBenchActiveCount > 0;
    private void BeginSensorPause() => _gpuBenchActiveCount++;
    private void EndSensorPause() =>
        _gpuBenchActiveCount = Math.Max(0, _gpuBenchActiveCount - 1);
    private CancellationTokenSource? _gameBenchCts;
    private System.Windows.Media.Imaging.WriteableBitmap? _simBitmap;
    private int[] _simPixels = Array.Empty<int>();
    private const int SimViewSize = 440;

    private bool AnyBenchRunning => BenchRunning || _gameBenchRunning;

    private void BenchTest_Checked(object sender, RoutedEventArgs e)
    {
        if (BenchPanelRender == null) return; // durante InitializeComponent
        string test = (string)((FrameworkElement)sender).Tag;
        BenchPanelRender.Visibility = WindowGeometry.BenchPanelVisible(test, "render") ? Visibility.Visible : Visibility.Collapsed;
        BenchPanelGpu.Visibility = WindowGeometry.BenchPanelVisible(test, "gpu") ? Visibility.Visible : Visibility.Collapsed;
        BenchPanelRt.Visibility = WindowGeometry.BenchPanelVisible(test, "rt") ? Visibility.Visible : Visibility.Collapsed;
        BenchPanelSim.Visibility = WindowGeometry.BenchPanelVisible(test, "sim") ? Visibility.Visible : Visibility.Collapsed;
        BenchPanelMem.Visibility = WindowGeometry.BenchPanelVisible(test, "mem") ? Visibility.Visible : Visibility.Collapsed;
        BenchPanelDisk.Visibility = WindowGeometry.BenchPanelVisible(test, "disk") ? Visibility.Visible : Visibility.Collapsed;
        if (test == "disk") InitDiskBench();
        BenchSub.Text = BenchResultPresentation.Subtitle(test);
        UpdateGameBenchHistory();
    }

    private void SaveBenchRecord(
        string test, double score, string summary,
        IReadOnlyDictionary<string, double>? extraMetrics = null,
        string? historyTest = null)
    {
        AddEvent("", "Benchmark concluído", summary, "");
        // Score não finito nunca entra nas configurações/histórico:
        // envenenaria todo Save seguinte até reiniciar.
        score = BenchResultPresentation.SafeScore(score);
        _settings.BenchRecords.Insert(0, new BenchRecord(DateTime.Now, test, score, summary));
        // A chave carrega o teste comparável (ray tracing: preset e
        // resolução; disco: unidade), para a comparação só juntar
        // medições comparáveis. Métricas extras finitas acompanham o evento.
        var metrics = new Dictionary<string, double>();
        if (extraMetrics != null)
            foreach ((string key, double value) in extraMetrics)
                if (!string.IsNullOrWhiteSpace(key) && double.IsFinite(value) && value >= 0)
                    metrics[key] = value;
        metrics["score:" + (historyTest ?? test)] = score;
        History.RecordSafe("benchmark", "Benchmark " + test, summary, "sucesso", metrics);
        _settings.BenchRecords = BenchHistoryPresentation.Trim(_settings.BenchRecords);
        _settings.Save();
        UpdateGameBenchHistory();
    }

    private void UpdateGameBenchHistory()
    {
        List<MeterItem> For(string test) =>
            BenchHistoryPresentation.ForTest(_settings.BenchRecords, test, CultureInfo.CurrentCulture);
        var gb = For("gpu"); var rt = RtHistoryItems(); var sim = For("sim");
        var mem = For("mem"); var disk = For("disk");
        GbHistory.ItemsSource = gb;
        RtHistory.ItemsSource = rt;
        SimHistory.ItemsSource = sim;
        MemHistory.ItemsSource = mem;
        DiskHistory.ItemsSource = disk;
        // Sem nenhum teste rodado, cada cartao explica o vazio em vez
        // de abrir em branco — o historico de CPU ja fazia assim.
        GbHistoryEmpty.Visibility = gb.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RtHistoryEmpty.Visibility = rt.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SimHistoryEmpty.Visibility = sim.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MemHistoryEmpty.Visibility = mem.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DiskHistoryEmpty.Visibility = disk.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Anuncia marcos de progresso (25/50/75) sem repetir nem inundar o leitor de tela.</summary>
    private void AnnounceProgress(string task, double fraction, ref int lastMilestone)
    {
        if (!AccessibleProgress.ShouldAnnounce(lastMilestone, fraction)) return;
        lastMilestone = AccessibleProgress.Milestone(fraction);
        ProgressAnnouncer.Text = AccessibleProgress.AnnouncementText(task, fraction);
    }

    /// <summary>
    /// Anuncia o desfecho da tarefa (conclusão, cancelamento ou falha) na
    /// região ao vivo: os textos de status não são regiões ao vivo de
    /// propósito, pois atualizam rápido demais e inundariam o leitor.
    /// </summary>
    private void AnnounceTerminal(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (AccessibleProgress.NeedsClear(ProgressAnnouncer.Text, text))
        {
            ProgressAnnouncer.Text = "";
            Dispatcher.BeginInvoke(new Action(() => ProgressAnnouncer.Text = text));
        }
        else ProgressAnnouncer.Text = text;
    }

    /// <summary>
    /// Anuncia na hora o início, o cancelamento ou a recusa de uma ação:
    /// sem isso, entre o clique e o primeiro marco (25%) o leitor de tela
    /// ficava em silêncio e a instrução era só visual.
    /// </summary>
    private void AnnounceImmediate(string text) => AnnounceTerminal(text);

    /// <summary>Alerta urgente na região assertiva própria: não divide
    /// fila com progresso/desfecho polite nem é sobrescrito por eles.</summary>
    private void AnnounceAlert(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (AccessibleProgress.NeedsClear(AlertAnnouncer.Text, text))
        {
            AlertAnnouncer.Text = "";
            Dispatcher.BeginInvoke(new Action(() => AlertAnnouncer.Text = text));
        }
        else AlertAnnouncer.Text = text;
    }

    private readonly HashSet<FrameworkElement> _focusToRestore = new();

    /// <summary>Desabilita lembrando se o foco de teclado estava dentro.</summary>
    private void DisableKeepingFocus(FrameworkElement element)
    {
        if (element.IsKeyboardFocusWithin) _focusToRestore.Add(element);
        element.IsEnabled = false;
    }

    /// <summary>Reabilita e devolve o foco a quem o tinha ao desabilitar.
    /// Painel (WrapPanel e afins) não é focável: foca o descendente
    /// marcado ou o primeiro focável habilitado, senão o foco se perde
    /// para a janela após a tarefa longa.</summary>
    private void EnableRestoringFocus(FrameworkElement element)
    {
        element.IsEnabled = true;
        bool focusLost = System.Windows.Input.Keyboard.FocusedElement is null
            || ReferenceEquals(System.Windows.Input.Keyboard.FocusedElement, this);
        if (!AccessibleProgress.ShouldRestoreFocus(
                _focusToRestore.Remove(element), element.IsEnabled, focusLost))
            return;
        if (element.Focusable && element.Focus()) return;
        foreach (FrameworkElement child in Descendants(element))
        {
            bool marked = child is System.Windows.Controls.Primitives.ToggleButton { IsChecked: true };
            if (marked && child.IsEnabled && child.Focus()) return;
        }
        foreach (FrameworkElement child in Descendants(element))
            if (child.Focusable && child.IsEnabled && child.Focus()) return;
    }

    private static IEnumerable<FrameworkElement> Descendants(FrameworkElement root)
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            if (System.Windows.Media.VisualTreeHelper.GetChild(root, i) is FrameworkElement child)
            {
                yield return child;
                foreach (FrameworkElement nested in Descendants(child))
                    yield return nested;
            }
        }
    }

    /// <summary>Esconde o botão PARAR ao fim da tarefa sem derrubar o
    /// foco de quem navegava por teclado: se o foco estava nele, vai
    /// para o botão principal da aba.</summary>
    private void HideKeepingFocus(FrameworkElement element, FrameworkElement fallback)
    {
        bool hadFocus = element.IsKeyboardFocusWithin;
        element.Visibility = Visibility.Collapsed;
        _focusToRestore.Remove(element);
        if (hadFocus && fallback.IsEnabled) fallback.Focus();
    }

    private void SetEnabledKeepingFocus(FrameworkElement element, bool enabled)
    {
        if (enabled) EnableRestoringFocus(element);
        else DisableKeepingFocus(element);
    }

    /// <summary>Troca conteúdo e nome acessível do botão de ação juntos.</summary>
    private static void SetActionState(Button btn, bool running,
        string startContent, string startName, string stopContent, string stopName)
    {
        btn.Content = running ? stopContent : startContent;
        System.Windows.Automation.AutomationProperties.SetName(btn,
            AccessibleProgress.ActionName(startName, stopName, running));
    }

    private void SetGameBenchRunning(Button btn, bool running)
    {
        _gameBenchRunning = running;
        _gameBenchOwner = running ? btn.Name switch
        {
            "BtnGpuBench" => GameBenchOwner.Gpu,
            "BtnRtBench" => GameBenchOwner.Rt,
            "BtnSimBench" => GameBenchOwner.Sim,
            "BtnMemBench" => GameBenchOwner.Mem,
            "BtnDiskBench" => GameBenchOwner.Disk,
            "BtnDiskScan" => GameBenchOwner.DiskScan,
            _ => GameBenchOwner.None,
        } : GameBenchOwner.None;
        (string startContent, string startName, string stopName) = btn.Name switch
        {
            "BtnGpuBench" => ("Iniciar", "Iniciar benchmark de GPU", "CANCELAR benchmark de GPU"),
            "BtnRtBench" => ("Iniciar", "Iniciar benchmark de ray tracing", "CANCELAR benchmark de ray tracing"),
            "BtnSimBench" => ("Iniciar", "Iniciar simulação de jogo", "CANCELAR simulação de jogo"),
            "BtnMemBench" => ("Iniciar", "Iniciar benchmark de memória", "CANCELAR benchmark de memória"),
            "BtnDiskBench" => ("Iniciar", "Iniciar benchmark de disco", "CANCELAR benchmark de disco"),
            "BtnDiskScan" => ("Verificar", "Verificar superfície do disco", "CANCELAR verificação de superfície do disco"),
            _ => ("Iniciar", "Iniciar", "CANCELAR"),
        };
        SetActionState(btn, running, startContent, startName, "CANCELAR", stopName);
        // Repouso do BtnDiskScan é Outline (S7: um primário por contexto
        // no painel Disco); os demais voltam ao PrimaryButton.
        string repouso = btn.Name switch
        {
            "BtnDiskScan" => "OutlineButton",
            _ => "PrimaryButton",
        };
        btn.Style = (Style)FindResource(running ? "OutlineButton" : repouso);
        SetEnabledKeepingFocus(BenchTestPanel, !running);
    }

    // ----- Cena de jogo (GPU) -----

    private async void BtnGpuBench_Click(object sender, RoutedEventArgs e)
    {
        var gbDecision = BenchGuardRules.DecideGameBench(GameBenchOwner.Gpu, _gameBenchOwner, BenchRunning || _ocRunning || _netRunning, TestRunning);
        if (gbDecision == BenchStartDecision.CancelOwn) { _gpuBench?.Cancel(); AnnounceImmediate("Cancelando o benchmark de GPU…"); return; }
        if (gbDecision == BenchStartDecision.Blocked) { GbStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(GbStatus.Text); return; }

        var size = UiTagParsing.Resolution(CheckedTag(GbResPanel), 1920, 1080);
        int secs = UiTagParsing.IntOr(CheckedTag(GbDurPanel), 60);
        _gpuBench = new GpuGameBench
        {
            Width = size.Width, Height = size.Height, Duration = TimeSpan.FromSeconds(secs),
            AdapterName = _gpus.Count > 0 ? _gpus[0].Name : ""
        };
        SetGameBenchRunning(BtnGpuBench, true);
        AnnounceImmediate("Benchmark de GPU iniciado. O botão agora cancela o teste.");
        _gbMilestone = 0;
        GbResult.ItemsSource = null;
        var bench = _gpuBench;
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Normal, (_, _) =>
        {
            GbFpsNow.Text = BenchResultPresentation.FpsNow(bench.CurrentFps, CultureInfo.CurrentCulture);
            GbProgress.Value = AccessibleProgress.Percent(bench.Progress);
            AnnounceProgress("Benchmark de GPU", bench.Progress, ref _gbMilestone);
            GbStatus.Text = BenchResultPresentation.GpuRunning(
                size.Width, size.Height, bench.Progress, CultureInfo.CurrentCulture);
        }, Dispatcher);
        timer.Start();
        BeginSensorPause();
        GbGpuNow.Text = "sensores pausados";
        bool overlayWasOn = ChkOverlay.IsChecked == true;
        if (overlayWasOn) ChkOverlay.IsChecked = false; // o overlay também consulta a GPU

        // Thread dedicada: a cena roda num loop próprio com prioridade alta.
        GpuGameResult? r = null;
        try
        {
            r = await Task.Factory.StartNew(bench.Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch (Exception ex)
        {
            AppLog.Warn("bench", "Benchmark de GPU falhou fora do tratamento interno.", ex);
            if (_closed) return;
            GbStatus.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal("Benchmark de GPU falhou: " + UserErrorText.From(ex));
            return;
        }
        finally
        {
            timer.Stop();
            EndSensorPause();
            if (overlayWasOn && !_closed) ChkOverlay.IsChecked = true;
            GbGpuNow.Text = "—";
            SetGameBenchRunning(BtnGpuBench, false);
            GbProgress.Value = AccessibleProgress.Percent(0);
            GbFpsNow.Text = "—";
        }

        if (_closed) return;
        if (r == null)
        {
            GbStatus.Text = BenchResultPresentation.FailureText(bench.Cancelled, bench.Error);
            AnnounceTerminal(GbStatus.Text);
            return;
        }
        GbStatus.Text = $"Concluído · {r.Adapter}";
        AnnounceTerminal("Benchmark de GPU concluído.");
        GbResult.ItemsSource = BenchResultPresentation.GpuRows(r, CultureInfo.CurrentCulture);
        SaveBenchRecord("gpu", r.Score, BenchResultPresentation.GpuSummary(r, CultureInfo.CurrentCulture),
            historyTest: BenchResultPresentation.GpuHistoryKey(r));
    }

    // ----- Simulação de jogo (CPU) -----

    private async void BtnSimBench_Click(object sender, RoutedEventArgs e)
    {
        var simDecision = BenchGuardRules.DecideGameBench(GameBenchOwner.Sim, _gameBenchOwner, BenchRunning || _ocRunning || _netRunning, TestRunning);
        if (simDecision == BenchStartDecision.CancelOwn) { _gameBenchCts?.Cancel(); AnnounceImmediate("Cancelando o simulação de jogo…"); return; }
        if (simDecision == BenchStartDecision.Blocked) { SimStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(SimStatus.Text); return; }

        int secs = UiTagParsing.IntOr(CheckedTag(SimDurPanel), 20);
        _simBitmap ??= new System.Windows.Media.Imaging.WriteableBitmap(SimViewSize, SimViewSize, 96, 96, PixelFormats.Bgra32, null);
        if (_simPixels.Length == 0) _simPixels = new int[SimViewSize * SimViewSize];
        SimImage.Source = _simBitmap;
        SimIdle.Visibility = Visibility.Collapsed;

        var sim = new GameSimBench();
        var cts = _gameBenchCts = new CancellationTokenSource();
        var ct = cts.Token;
        SetGameBenchRunning(BtnSimBench, true);
        AnnounceImmediate("Simulação de jogo iniciada. O botão agora cancela o teste.");
        _simMilestone = 0;
        SimResult.ItemsSource = null;
        SimStatus.Text = "Aquecendo (2 s)…";
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Render, (_, _) =>
        {
            if (_closed) return;
            DrawSim(sim);
            SimProgress.Value = AccessibleProgress.Percent(sim.Progress);
            AnnounceProgress("Simulação de jogo", sim.Progress, ref _simMilestone);
            if (sim.FramesDone > 0)
                SimStatus.Text = SimView.RunningText(sim.Progress, CultureInfo.CurrentCulture);
            SimFpsNow.Text = SimView.FpsText(sim.CurrentFps, CultureInfo.CurrentCulture);
        }, Dispatcher);
        timer.Start();

        GameSimResult r;
        try
        {
            r = await Task.Run(() => sim.Run(TimeSpan.FromSeconds(secs), ct));
        }
        catch (OperationCanceledException)
        {
            if (_closed) return;
            SimStatus.Text = "Cancelado";
            AnnounceTerminal("Simulação de jogo cancelada.");
            return;
        }
        catch (Exception ex)
        {
            // Exceção comum junto do cancelamento também é cancelamento;
            // com filtro no catch ela escapava do manipulador.
            if (ct.IsCancellationRequested)
            {
                if (_closed) return;
                SimStatus.Text = "Cancelado";
                AnnounceTerminal("Simulação de jogo cancelada.");
                return;
            }
            AppLog.Warn("bench", "Simulação de jogo falhou.", ex);
            if (_closed) return;
            SimStatus.Text = "Falhou: " + UserErrorText.From(ex);
            AnnounceTerminal("Simulação de jogo falhou: " + UserErrorText.From(ex));
            return;
        }
        finally
        {
            timer.Stop();
            cts.Dispose(); if (_gameBenchCts == cts) _gameBenchCts = null;
            if (!_closed)
            {
                SetGameBenchRunning(BtnSimBench, false);
                SimProgress.Value = AccessibleProgress.Percent(0);
                SimFpsNow.Text = "";
            }
        }
        if (_closed) return;
        bool cancelled = ct.IsCancellationRequested;
        if (cancelled) { SimStatus.Text = "Cancelado"; AnnounceTerminal("Simulação de jogo cancelada."); return; }

        SimStatus.Text = BenchResultPresentation.SimCompleted(r, CultureInfo.CurrentCulture);
        AnnounceTerminal(SimStatus.Text);
        SimResult.ItemsSource = BenchResultPresentation.SimRows(
            r, GameSimBench.Entities, CultureInfo.CurrentCulture);
        SaveBenchRecord("sim", r.Score, BenchResultPresentation.SimSummary(r, CultureInfo.CurrentCulture));
    }

    /// <summary>Vista de cima da batalha: time A em branco, time B em cinza.</summary>
    private void DrawSim(GameSimBench sim)
    {
        SimView.Render(_simPixels, SimViewSize, GameSimBench.World,
            sim.ViewX, sim.ViewY, sim.ViewTeam, GameSimBench.Entities);
        _simBitmap!.WritePixels(new Int32Rect(0, 0, SimViewSize, SimViewSize),
            _simPixels, SimViewSize * 4, 0);
    }

    // ----- Memória e carregamento -----

    private async void BtnMemBench_Click(object sender, RoutedEventArgs e)
    {
        var memDecision = BenchGuardRules.DecideGameBench(GameBenchOwner.Mem, _gameBenchOwner, BenchRunning || _ocRunning || _netRunning, TestRunning);
        if (memDecision == BenchStartDecision.CancelOwn) { _gameBenchCts?.Cancel(); AnnounceImmediate("Cancelando o benchmark de memória…"); return; }
        if (memDecision == BenchStartDecision.Blocked) { MemStatus.Text = "Termine o outro teste antes."; AnnounceImmediate(MemStatus.Text); return; }

        var cts = _gameBenchCts = new CancellationTokenSource();
        var ct = cts.Token;
        SetGameBenchRunning(BtnMemBench, true);
        MemResultEmpty.Visibility = Visibility.Collapsed;
        AnnounceImmediate("Benchmark de memória iniciado. O botão agora cancela o teste.");
        _memMilestone = 0;
        var rows = new List<MemRow>();
        void Show() { if (_closed) return; MemResult.ItemsSource = rows.ToList(); }
        (string Phase, double Frac) progress = ("", 0);
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Normal, (_, _) =>
        {
            if (_closed) return;
            MemStatus.Text = progress.Phase;
            MemProgress.Value = AccessibleProgress.Percent(progress.Frac);
            AnnounceProgress("Benchmark de memória", progress.Frac, ref _memMilestone);
        }, Dispatcher);
        timer.Start();

        try
        {
            progress = ("Medindo latência da RAM…", 0.05);
            double lat = await Task.Run(() => MemoryBench.MeasureLatencyNs(ct));
            ct.ThrowIfCancellationRequested();
            var latRow = BenchResultPresentation.MemLatencyRow(lat, CultureInfo.CurrentCulture);
            rows.Add(new MemRow(latRow.Label, latRow.Value, latRow.Hint));
            Show();

            progress = ("Medindo banda da RAM…", 0.2);
            var bw = await Task.Run(() => MemoryBench.MeasureBandwidth(ct));
            ct.ThrowIfCancellationRequested();
            rows.AddRange(BenchResultPresentation.MemBandwidthRows(bw.Read, bw.Copy, CultureInfo.CurrentCulture)
                .Select(row => new MemRow(row.Label, row.Value, row.Hint)));
            Show();

            var load = await Task.Run(() => MemoryBench.MeasureLoading(
                (phase, f) => progress = (phase, BenchResultPresentation.LoadingFraction(f)), ct));
            ct.ThrowIfCancellationRequested(); // cancelar no fim não salva como concluído
            rows.AddRange(BenchResultPresentation.MemLoadingRows(load, CultureInfo.CurrentCulture)
                .Select(row => new MemRow(row.Label, row.Value, row.Hint)));
            Show();

            MemStatus.Text = "Concluído · arquivos de teste apagados";
            AnnounceTerminal("Benchmark de memória concluído.");
            // Nota para a barra do histórico: mais rápido = maior (inverso da latência × velocidade de carga).
            SaveBenchRecord("mem", BenchResultPresentation.MemScore(lat, load.MapLoadSeconds),
                            BenchResultPresentation.MemSummary(lat, bw.Read, load.MapLoadSeconds, CultureInfo.CurrentCulture));
        }
        catch (OperationCanceledException) { if (_closed) return; MemStatus.Text = "Cancelado (arquivos de teste apagados)"; AnnounceTerminal("Benchmark de memória cancelado."); }
        catch (Exception ex) { AppLog.Warn("bench", "Benchmark de memória falhou.", ex); if (_closed) return; MemStatus.Text = $"Falhou: {UserErrorText.From(ex)}"; AnnounceTerminal("Benchmark de memória falhou: " + UserErrorText.From(ex)); }
        finally
        {
            timer.Stop();
            cts.Dispose(); if (_gameBenchCts == cts) _gameBenchCts = null;
            if (!_closed)
            {
                MemProgress.Value = AccessibleProgress.Percent(0);
                SetGameBenchRunning(BtnMemBench, false);
                if (rows.Count == 0) MemResultEmpty.Visibility = Visibility.Visible;
            }
        }
    }

    // ---------------- Overlay ----------------

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        System.Windows.Interop.HwndSource.FromHwnd(hwnd)?.AddHook(HotkeyHook);
        System.Windows.Interop.HwndSource.FromHwnd(hwnd)?.AddHook(MaximizeHook);
        WindowFrame.Apply(hwnd);
        // Ctrl + Shift + O, sem repetição ao segurar
        RegisterHotKey(hwnd, HotkeyId, 0x0002 | 0x0004 | 0x4000, 0x4F);
    }

    // ---- Maximizar sem cobrir a barra de tarefas (em qualquer lado da tela e em qualquer monitor) ----

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo { public NativePoint Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public int Flags; }

    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    /// <summary>
    /// Sem borda nativa, o Windows maximiza a janela para a tela inteira e a barra de tarefas (principalmente em cima ou
    /// nas laterais) cobre parte dela. Aqui a área máxima passa a ser a área útil do monitor onde a janela está.
    /// </summary>
    private IntPtr MaximizeHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (!WindowGeometry.IsGetMinMaxInfo(msg)) return IntPtr.Zero;
        try
        {
            var monitor = MonitorFromWindow(hwnd, 2); // MONITOR_DEFAULTTONEAREST
            var mi = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref mi))
            {
                var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
                var area = WindowGeometry.MaximizeArea(mi.Monitor.Left, mi.Monitor.Top,
                    mi.Work.Left, mi.Work.Top, mi.Work.Right, mi.Work.Bottom);
                info.MaxPosition = new NativePoint { X = area.X, Y = area.Y };
                info.MaxSize = new NativePoint { X = area.Width, Y = area.Height };
                Marshal.StructureToPtr(info, lParam, true);
                handled = true;
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("interface", "Falha ao ajustar os limites da janela maximizada.", ex); }
        return IntPtr.Zero;
    }

    private IntPtr HotkeyHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Este hook vê TODAS as mensagens da janela, inclusive a rodinha:
        // descer traz delta assinado no HIWORD (wParam 0xFF880000) e o
        // antigo wParam.ToInt32() estourava com OverflowException,
        // matando a mensagem antes de a página rolar (GAB-6). Só as
        // mensagens que interessam convertem o wParam, e a conversão
        // trunca os bits baixos sem estourar.
        if (msg == WindowGeometry.WmHotkey
            && WindowGeometry.IsHotkey(msg, WindowGeometry.WParamLow32(wParam.ToInt64()), HotkeyId))
        {
            ChkOverlay.IsChecked = ChkOverlay.IsChecked != true;
            AnnounceImmediate(ChkOverlay.IsChecked == true ? "Overlay ligado." : "Overlay desligado.");
            handled = true;
        }
        else if (WindowGeometry.IsDeviceChange(msg))
            OnDeviceChange(WindowGeometry.WParamLow32(wParam.ToInt64()), lParam);
        return IntPtr.Zero;
    }

    private void ChkOverlay_Changed(object sender, RoutedEventArgs e)
    {
        // Depois do fechamento, restaurar o overlay (finally de bench)
        // chamava Show() na instância já fechada: exceção e limpeza abortada.
        if (_closed) return;
        if (ChkOverlay.IsChecked == true)
        {
            _overlay ??= new OverlayWindow();
            ApplyOverlayOptions();
            _overlay.Show();
            _overlayTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Normal,
                                                  (_, _) => UpdateOverlay(), Dispatcher);
            _overlayTimer.Start();
            UpdateOverlay();
        }
        else
        {
            _overlayTimer?.Stop();
            _overlay?.Hide();
        }
    }

    private void OvOption_Changed(object sender, RoutedEventArgs e)
    {
        if (!_overlayReady) return;
        _settings.OverlayCorner = CheckedTag(OvCornerPanel) ?? "TL";
        _settings.OverlayScale = UiTagParsing.DoubleOr(CheckedTag(OvScalePanel), 1);
        _settings.Save();
        ApplyOverlayOptions();
    }

    private void ApplyOverlayOptions()
    {
        if (_overlay == null) return;
        _overlay.Corner = _settings.OverlayCorner;
        _overlay.SetScale(_settings.OverlayScale);
        _overlay.Reposition();
    }

    private void UpdateOverlay()
    {
        var f = _frames.GetForegroundStats();
        if (_overlay != null && _overlay.IsVisible)
        {
            _overlay.Update(f, BuildOverlayLines(f), OvShow, OvShow.Contains("clock") ? DateTime.Now.ToString("HH:mm", CultureInfo.CurrentCulture) : null, _frames.Error);
            _overlay.KeepOnTop(); // o jogo pode ter passado na frente (janela sem borda "sempre no topo")
        }
        UpdateOverlayStatus(f);
    }


    private void UpdateOverlayStatus(FrameStats? f)
    {
        OvStatus.Text = ShellPresentation.OverlayStatus(_frames.Error,
            f?.ProcessName, f?.Fps, f?.FrameTimeMs, f?.Low1Fps, CultureInfo.CurrentCulture);
        // Pílula única da Frente 0 (S1/P33): o mesmo status, agora com
        // ponto e cor por tipo — erro, ativa e espera não têm mais a
        // mesma cara. Só apresentação: o texto acima não muda.
        var (pilula, ponto) =
            ShellPresentation.OverlayStatusKindFor(_frames.Error,
                f?.ProcessName, f?.Fps, f?.FrameTimeMs) switch
            {
                ShellPresentation.OverlayStatusKind.Error =>
                    ("StatePillError", "StatePillDotError"),
                ShellPresentation.OverlayStatusKind.Active =>
                    ("StatePillOk", "StatePillDotOk"),
                _ => ("StatePillNeutral", "StatePillDotNeutral"),
            };
        OvStatusPill.Style = (Style)FindResource(pilula);
        OvStatusDot.Style = (Style)FindResource(ponto);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // ---------------- Sensores ----------------

    private void AddChip(string label, string? category, bool isChecked = false)
    {
        var chip = new RadioButton
        {
            Content = label,
            GroupName = "Category",
            Style = (Style)FindResource("Chip"),
            IsChecked = isChecked
        };
        System.Windows.Automation.AutomationProperties.SetName(chip, $"{label} (categoria de sensor)");
        chip.Checked += (_, _) => { _category = category; ApplySensorFilter(); };
        CategoryChips.Children.Add(chip);
    }

    private void SensorSearch_Changed(object sender, TextChangedEventArgs e)
    {
        _search = SensorSearch.Text.Trim();
        ApplySensorFilter();
    }

    private void ApplySensorFilter()
    {
        if (_view == null) return;
        if (!SearchFilter.IsActive(_category, _search)) { _view.Filter = null; UpdateSensorEmpty(announce: false); return; }
        _view.Filter = o =>
        {
            var r = (SensorRow)o;
            return SearchFilter.SensorMatches(_category, _search, r.Category, r.Name, r.Hardware,
                r.DisplayName, r.HardwareDisplayName);
        };
        ExpandSensorGroupsWithResults();
        UpdateSensorEmpty(announce: true);
    }

    /// <summary>
    /// Busca que encontra item em grupo recolhido EXPANDE o grupo
    /// (emenda E5): resultado escondido atrás de grupo fechado é busca
    /// que finge não achar. A expansão vale para a sessão e para a
    /// preferência salva — o grupo sai do conjunto dos recolhidos.
    /// </summary>
    private void ExpandSensorGroupsWithResults()
    {
        if (string.IsNullOrEmpty(_search) || _collapsedSensorGroups.Count == 0)
            return;
        bool changed = false;
        foreach (CollectionViewGroup group in _view.Groups)
        {
            string? key = group.Items.OfType<SensorRow>().FirstOrDefault()?.Hardware;
            if (key != null && _collapsedSensorGroups.Remove(key))
                changed = true;
        }
        if (changed) PersistSensorCollapsedGroups();
    }

    private void PersistSensorCollapsedGroups()
    {
        try
        {
            _settings.SensorCollapsedGroups =
                _collapsedSensorGroups.OrderBy(x => x, StringComparer.Ordinal).ToList();
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Persistencia e consequencia, nunca pre-condicao do efeito
            // visual: a falha fica registrada e o estado da sessao vale.
            AppLog.Warn("sensores", "Falha ao salvar os grupos de sensores recolhidos.", ex);
        }
    }

    /// <summary>Alternador do cabeçalho de grupo: registra o estado
    /// novo na preferência (chave = hardware interno da primeira linha
    /// do grupo, nunca o nome de exibição).</summary>
    private void SensorGroupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Primitives.ToggleButton toggle
            || toggle.DataContext is not CollectionViewGroup group)
            return;
        string? key = group.Items.OfType<SensorRow>().FirstOrDefault()?.Hardware;
        if (key == null) return;
        if (toggle.IsChecked == true) _collapsedSensorGroups.Remove(key);
        else _collapsedSensorGroups.Add(key);
        PersistSensorCollapsedGroups();
    }

    private void SensorExpandAll_Click(object sender, RoutedEventArgs e)
    {
        _collapsedSensorGroups.Clear();
        ApplySensorGroupStates();
        PersistSensorCollapsedGroups();
    }

    private void SensorCollapseAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (CollectionViewGroup group in _view.Groups)
        {
            string? key = group.Items.OfType<SensorRow>().FirstOrDefault()?.Hardware;
            if (key != null) _collapsedSensorGroups.Add(key);
        }
        ApplySensorGroupStates();
        PersistSensorCollapsedGroups();
    }

    /// <summary>Reaplica o estado recolhido/expandido aos alternadores
    /// dos grupos gerados: a vista se reconstrói a cada filtro e os
    /// contêineres nascem expandidos — sem isto, a persistência se
    /// perderia na primeira busca.</summary>
    private void ApplySensorGroupStates()
    {
        var gen = SensorGrid.ItemContainerGenerator;
        if (gen.Status != System.Windows.Controls.Primitives.GeneratorStatus.ContainersGenerated)
        {
            // Sem retorno seco: reagenda UMA tentativa extra por cadeia.
            // A trava NAO libera no callback: ela so libera no caminho
            // de sucesso abaixo. Se o gerador nunca gerar (pagina nunca
            // exibida), a tentativa extra ve a trava ocupada e a cadeia
            // termina — nunca se reposta indefinidamente.
            if (!_sensorGroupStateReagendado)
            {
                _sensorGroupStateReagendado = true;
                Dispatcher.BeginInvoke(new Action(ApplySensorGroupStates), DispatcherPriority.Loaded);
            }
            return;
        }
        _sensorGroupStateReagendado = false;
        foreach (CollectionViewGroup group in _view.Groups)
        {
            string? key = group.Items.OfType<SensorRow>().FirstOrDefault()?.Hardware;
            if (key == null) continue;
            var toggle = gen.ContainerFromItem(group) is GroupItem item
                ? Descendants(item).OfType<System.Windows.Controls.Primitives.ToggleButton>().FirstOrDefault()
                : null;
            if (toggle == null)
            {
                if (_sensorGroupKeysSemAlternador.Add(key))
                    AppLog.Warn("sensores", $"Grupo sem alternador ao aplicar estado: {key}");
                continue;
            }
            _sensorGroupKeysSemAlternador.Remove(key);
            bool expanded = !_collapsedSensorGroups.Contains(key);
            if (toggle.IsChecked != expanded) toggle.IsChecked = expanded;
        }
    }

    private bool _sensorEmptyAnnounced;
    private bool _gameSearchEmptyAnnounced;

    /// <summary>
    /// Estado vazio da busca de sensores: com filtro ativo e nenhuma linha
    /// visível, a tabela vazia ganha explicação (e anúncio uma vez por
    /// episódio vazio, sem inundar o leitor a cada tecla). Chamado também
    /// no tick de 1 s: sensor que aparece depois da busca apaga a mensagem
    /// sem anunciar de novo. Sem filtro, nunca mostra: tabela vazia na
    /// abertura é "detectando o hardware", já dito no subtítulo.
    /// </summary>
    private void UpdateSensorEmpty(bool announce)
    {
        if (SensorEmpty == null || _view == null) return;
        bool empty = SearchFilter.IsActive(_category, _search) && !_view.Cast<object>().Any();
        if (!empty)
        {
            SensorEmpty.Visibility = Visibility.Collapsed;
            _sensorEmptyAnnounced = false;
            return;
        }
        string text = SearchFilter.EmptySensorsText(_category, _search);
        SensorEmpty.Text = text;
        SensorEmpty.Visibility = Visibility.Visible;
        // Uma vez por episódio vazio: anunciar a cada tecla (o texto muda
        // com o termo) inundaria o leitor de tela.
        if (announce && !_sensorEmptyAnnounced)
        {
            _sensorEmptyAnnounced = true;
            AnnounceImmediate(text);
        }
    }

    // ---------------- Stress test ----------------

    private bool TestRunning => _stress.Running || _gpuBurnOn;

    private void BtnStress_Click(object sender, RoutedEventArgs e)
    {
        if (TestRunning) StopStress("Parado pelo usuário");
        else StartStress();
    }

    private void ChkRam_Click(object sender, RoutedEventArgs e)
    {
        if (RamFractionPanel != null) RamFractionPanel.IsEnabled = ChkRam.IsChecked == true;
    }

    private void ChkGpu_Click(object sender, RoutedEventArgs e)
    {
        if (GpuOptions != null) GpuOptions.IsEnabled = GpuTempLimit.IsEnabled = ChkGpu.IsChecked == true;
        if (PageStress != null) DrawChart(); // mostra/oculta a linha de limite da GPU
    }

    private static string? CheckedTag(Panel panel)
        => panel.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Tag as string;

    private void StartStress()
    {
        StressHint.Text = "";
        if (BenchGuardRules.StressStartBlocked(AnyBenchRunning, _ocRunning, _netRunning))
        {
            StressHint.Text = "Termine o outro teste antes.";
            AnnounceImmediate(StressHint.Text);
            return;
        }
        bool cpu = ChkCpu.IsChecked == true, ram = ChkRam.IsChecked == true, gpu = ChkGpu.IsChecked == true;
        if (!cpu && !ram && !gpu) { StressHint.Text = "Ative CPU, RAM ou GPU."; AnnounceImmediate(StressHint.Text); return; }

        var input = StressRules.Validate(TempLimit.Text, GpuTempLimit.Text, TxtDuration.Text, gpu, CultureInfo.CurrentCulture);
        if (input.Error != null) { StressHint.Text = input.Error; AnnounceImmediate(StressHint.Text); return; }
        _tempLimit = input.CpuLimit;
        if (gpu) _gpuTempLimit = input.GpuLimit;
        double minutes = input.Minutes;
        if ((cpu || ram) && SupervisedCpuTemp(Stopwatch.GetTimestamp()) == null)
        {
            var r = MessageBox.Show(this, 
                StressPresentation.NoCpuSensorWarning(SensorMonitor.IsPawnIOInstalled),
                "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
        }
        if (gpu && SupervisedGpuTemp(Stopwatch.GetTimestamp()) == null)
        {
            var r = MessageBox.Show(this, StressPresentation.NoGpuSensorWarning(),
                                    "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
        }

        double fraction = UiTagParsing.DoubleOr(CheckedTag(RamFractionPanel), 0.6);

        _stressDuration = TimeSpan.FromMinutes(minutes);
        _stressStartTimestamp = Stopwatch.GetTimestamp();
        long startNow = Stopwatch.GetTimestamp();
        _stressSupervisor.Reset(SupervisedCpuTemp(startNow) != null,
                                gpu && SupervisedGpuTemp(startNow) != null);
        _stressRamPartialWarned = false;
        _stressRamThisRun = ram;
        _stressStopPendingReason = null;
        _stressMaxTemp = 0;
        _gpuMaxTemp = 0;
        _tempHistory.Clear();
        _gpuTempHistory.Clear();

        // Watchdog armado ANTES de qualquer carga: se a partida falhar no
        // meio, a carga que já subiu não fica sem quem sinalize a parada
        // quando o tick travar.
        _stressWatchdog.Arm(() => { _stress.SignalStop(); _burn.SignalStop(); });
        string gpuDesc = "não";
        try
        {
        if (cpu || ram) _stress.Start(cpu, ram, fraction);

        if (gpu)
        {
            string res = CheckedTag(GpuResPanel) ?? "1920x1080";
            int msaa = UiTagParsing.IntOr(CheckedTag(GpuMsaaPanel), 4);
            var intensity = UiTagParsing.Pair(CheckedTag(GpuIntensityPanel), 128, 48);
            bool full = res == "full";
            var size = full ? (Width: 0, Height: 0) : UiTagParsing.Resolution(res, 1920, 1080);
            _burn.Start(new GpuBurnSettings
            {
                Fullscreen = full, Width = size.Width, Height = size.Height, Msaa = msaa,
                Shells = intensity.First, Iterations = intensity.Second,
                AdapterName = _gpus.Count > 0 ? _gpus[0].Name : ""
            });
            _gpuBurnOn = true;
            gpuDesc = StressPresentation.GpuDescription(full, res, msaa,
                GpuIntensityPanel.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Content?.ToString(),
                _gpuTempLimit, CultureInfo.CurrentCulture);
        }

        }
        catch (Exception ex)
        {
            _stress.SignalStop();
            _burn.SignalStop();
            AppLog.Warn("stress", "Não foi possível iniciar o teste de stress.", ex);
            StressHint.Text = "Não foi possível iniciar o teste. Veja o registro.";
            AnnounceImmediate(StressHint.Text);
            if (_stress.StillStopping || _burn.Running)
            {
                // MF-STRESS-RESIDUO: a partida falhou com carga viva
                // (thread preservada pelo rollback ou GPU já rodando).
                // Encaminha a conclusão à parada pendente em vez de
                // declarar parado: o watchdog fica ARMADO, _gpuBurnOn
                // reflete a GPU real (o StopStress só para a GPU se
                // ele estiver ligado) e o tick conclui via StopStress,
                // que desarma e registra com o motivo de aborto.
                // Controles travados como "rodando" até concluir —
                // sem janela de reentrada sobre a carga antiga.
                _gpuBurnOn = _burn.Running;
                if (_stressStopPendingReason == null)
                    _stressStopPendingReason = "ABORTADO: falha ao iniciar o teste de stress";
                SetStressControls(running: true);
                SetStatus("Parando…");
                SideStress.Text = "parando";
            }
            else
            {
                _gpuBurnOn = false;
                _stressWatchdog.Disarm();
            }
            return;
        }
        SetStressControls(running: true);
        SetStatus("Rodando");
        UpdateStressHardware();
        _stressMilestone = 0;
        Log(StressPresentation.StartLog(cpu, _tempLimit, ram, fraction, gpuDesc, minutes,
                                        CultureInfo.CurrentCulture));
        AnnounceImmediate("Teste de estresse iniciado. O botão agora para o teste.");
    }

    private void StopStress(string reason)
    {
        if (!TestRunning && _stressStopPendingReason == null) return;
        bool hadCpu = _stress.Running;
        bool cpuStopped = _stress.Stop();

        string gpuSummary = "";
        bool gpuStopped = true;
        if (_gpuBurnOn)
        {
            gpuStopped = _burn.Stop();
            if (gpuStopped) _gpuBurnOn = false;
            // "Pontuação" no estilo FurMark: frames renderizados e FPS médio.
            gpuSummary = StressPresentation.GpuSummary(
                _burn.Frames, _burn.AverageFps, _gpuMaxTemp, CultureInfo.CurrentCulture);
        }
        if (!cpuStopped || !gpuStopped)
        {
            // Thread ainda gerando carga: não declara parado, não grava
            // histórico e não libera novo teste. O tick tenta de novo.
            // Log só na transição (retry a cada segundo inundava o
            // registro) e o primeiro motivo é o que vale no histórico:
            // clicar PARAR durante a espera não apaga o aborto original.
            bool firstPending = _stressStopPendingReason == null;
            _stressStopPendingReason ??= reason;
            SetStatus("Parando…");
            SideStress.Text = "parando";
            if (firstPending)
                Log("Parando o teste de estresse: aguardando as threads encerrarem…");
            return;
        }
        _stressWatchdog.Disarm();
        reason = _stressStopPendingReason ?? _stressWatchdog.TakePendingReason() ?? reason;
        _stressStopPendingReason = null;
        // Snapshot depois da parada confirmada (erros do desligamento
        // contam) e só da RAM desta execução: contador velho não
        // contamina um teste seguinte só de GPU.
        var errors = _stressRamThisRun ? _stress.MemoryErrors : 0;
        var passes = _stressRamThisRun ? _stress.MemoryPasses : 0;
        bool hadRam = _stressRamThisRun && _stress.MemoryAllocatedBytes > 0;
        AddEvent("", "Teste de estresse", reason, StressPresentation.IsAborted(reason) ? "abortado" : "ok");
        SetStressControls(running: false);

        bool aborted = StressPresentation.IsAborted(reason);
        SetStatus(aborted ? "Abortado" : "Parado");
        string stopLog = StressPresentation.StopLog(reason,
            StressRules.ElapsedSince(_stressStartTimestamp, Stopwatch.GetTimestamp()),
            hadCpu, _stressMaxTemp, hadRam, passes, errors, gpuSummary,
            CultureInfo.CurrentCulture);
        Log(stopLog);
        AnnounceTerminal(stopLog);
        var stressMetrics = new Dictionary<string, double>
        {
            ["errosMemoria"] = errors,
            ["passesMemoria"] = passes,
        };
        if (_stressMaxTemp > 0) stressMetrics["tempMaxCpu"] = Math.Round(_stressMaxTemp, 1);
        if (_gpuMaxTemp > 0) stressMetrics["tempMaxGpu"] = Math.Round(_gpuMaxTemp, 1);
        History.RecordSafe("diagnostico", "Teste de estresse", stopLog,
            StressPresentation.HistorySeverity(reason, errors), stressMetrics);
    }

    private void SetStressControls(bool running)
    {
        SetActionState(BtnStress, running, "Iniciar", "Iniciar teste de estresse", "Parar", "Parar teste de estresse");
        BtnStress.Style = (Style)FindResource(running ? "OutlineButton" : "PrimaryButton");
        ChkCpu.IsEnabled = ChkRam.IsEnabled = ChkGpu.IsEnabled = !running;
        RamFractionPanel.IsEnabled = !running && ChkRam.IsChecked == true;
        GpuOptions.IsEnabled = GpuTempLimit.IsEnabled = !running && ChkGpu.IsChecked == true;
        TempLimit.IsEnabled = TxtDuration.IsEnabled = !running;
        SideStress.Text = running ? "rodando" : "parado";
    }

    /// <summary>Estado do stress na pílula da casa (frente S13,
    /// decisão D-S13-1): o tom puro de StressPresentation.StatusTone
    /// escolhe os estilos StatePill*/StatePillDot* da pílula — a
    /// inversão antiga do cartão inteiro (fundo Fg, texto Ink) foi
    /// substituída pelo sinal único das páginas fechadas S11/S12.
    /// Escritor único do texto de status: Rodando, Parando…,
    /// Abortado e Parado são os únicos textos que chegam aqui.</summary>
    private void SetStatus(string text)
    {
        StStatus.Text = text;
        string toneName = StressPresentation.ToneName(StressPresentation.StatusTone(text));
        StressStatusPill.Style = (Style)FindResource($"StatePill{toneName}");
        StressStatusDot.Style = (Style)FindResource($"StatePillDot{toneName}");
    }

    /// <summary>Temperatura do núcleo da GPU principal (dedicada).</summary>
    private float? MainGpuTemp() =>
        MainGpuSensorRules.Temp(_monitor.Rows, _gpus.Count > 0 ? _gpus[0].Name : null);

    /// <summary>Temperatura da CPU para supervisão: fresca e de grupo
    /// não congelado; velha/congelada conta como ausência.</summary>
    private float? SupervisedCpuTemp(long now)
    {
        var group = _monitor.GroupState(_monitor.CpuHardwareName);
        return SensorFreshness.Effective(_monitor.CpuTemperature,
            _monitor.CpuTempLastSeen, group?.ChangedAt, group?.Count ?? 0, now);
    }

    /// <summary>Temperatura da GPU para supervisão, idem CPU.</summary>
    private float? SupervisedGpuTemp(long now)
    {
        string? name = _gpus.Count > 0 ? _gpus[0].Name : null;
        var row = MainGpuSensorRules.TempRow(_monitor.Rows, name, now);
        var group = _monitor.GroupState(name);
        float? temp = row?.RawValue is > 0 ? row.RawValue : null;
        return SensorFreshness.Effective(temp, row?.LastSeenTimestamp ?? 0,
            group?.ChangedAt, group?.Count ?? 0, now);
    }

    /// <summary>Consumo da GPU principal: NVML quando disponível, senão LibreHardwareMonitor.</summary>
    private float? MainGpuPower()
    {
        if (_gpus.Count == 0) return null;
        var g = _gpus[0];
        uint? nvmlMw = g.NvmlHandle != IntPtr.Zero ? Nvml.PowerUsageMw(g.NvmlHandle) : null;
        return MainGpuSensorRules.Power(nvmlMw, _monitor.Rows, g.Name);
    }

    private string MainGpuPerfCap() =>
        _gpus.Count == 0 ? "" : MainGpuSensorRules.PerfCap(_gpus[0].LiveExtras());

    /// <summary>Supervisão com contenção própria: se ela falhar, o
    /// stress aborta — carga sem supervisão térmica não continua em
    /// silêncio atrás de um log.</summary>
    private void SuperviseStressGuarded(bool sensorsPaused)
    {
        try { SuperviseStress(sensorsPaused); }
        catch (Exception ex)
        {
            AppLog.Error("stress", "Falha na supervisão do stress; abortando por segurança.", ex);
            try { StopStress("ABORTADO: a supervisão do stress falhou; sem supervisão não é seguro continuar"); }
            catch (Exception stopEx)
            {
                AppLog.Error("stress", "Falha também ao abortar o stress após erro de supervisão.", stopEx);
            }
        }
    }

    /// <summary>Decisão de parada do stress, separada do painel:
    /// roda antes de qualquer texto cosmético no tick. Leitura velha
    /// (atualização falhou ou sensores pausados) conta como ausência:
    /// sensor congelado abaixo do limite não segura o teste.</summary>
    private void SuperviseStress(bool sensorsPaused)
    {
        string? watchdogReason = _stressWatchdog.TakePendingReason();
        if (watchdogReason != null) _stressStopPendingReason ??= watchdogReason;
        if (!TestRunning && _stressStopPendingReason == null) return;
        bool stale = sensorsPaused || _sensorRefreshFailed;
        long now = Stopwatch.GetTimestamp();
        float? cpuTemp = StressRules.EffectiveTemp(SupervisedCpuTemp(now), stale);
        float? gpuTemp = StressRules.EffectiveTemp(SupervisedGpuTemp(now), stale);
        var (cpuMissing, gpuMissing) = _stressSupervisor.Observe(cpuTemp, gpuTemp, now);
        if (_stressStopPendingReason != null)
        {
            StopStress(_stressStopPendingReason);
            return;
        }
        string? stop = StressRules.StopReason(_stress.Running, cpuTemp, _tempLimit,
                                              _gpuBurnOn, gpuTemp, _gpuTempLimit,
                                              _stress.MemoryErrors, _burn.Running, _burn.Error,
                                              _stressDuration,
                                              StressRules.ElapsedSince(_stressStartTimestamp, now),
                                              cpuMissing, gpuMissing,
                                              _stress.RamAllocationFailed);
        if (stop != null) StopStress(stop);
    }

    private void UpdateStressPanel()
    {
        float? temp = _monitor.CpuTemperature;
        float? load = _monitor.CpuLoad;
        float? power = _monitor.CpuPower;
        float? gTemp = MainGpuTemp();
        float? gPower = MainGpuPower();

        _stressMaxTemp = StressHistoryRules.Append(
            _tempHistory, temp, HistoryLength, _stress.Running, _stressMaxTemp);
        _gpuMaxTemp = StressHistoryRules.Append(
            _gpuTempHistory, gTemp, HistoryLength, _gpuBurnOn, _gpuMaxTemp);

        var panel = StressPresentation.PanelTexts(temp, _stressMaxTemp, load, power,
            gTemp, _gpuMaxTemp, gPower, MainGpuPerfCap(),
            _gpuBurnOn, _burn.Fps, _burn.AverageFps, CultureInfo.CurrentCulture);
        StTemp.Text = SideTemp.Text = panel.Temp;
        StTempMax.Text = panel.TempMax;
        SideLoad.Text = panel.LoadSide;
        StLoad.Text = panel.Load;
        StPower.Text = panel.Power;
        StGpuTemp.Text = panel.GpuTemp;
        StGpuTempMax.Text = panel.GpuTempMax;
        StGpuPower.Text = panel.GpuPower;
        StGpuCap.Text = panel.GpuCap;
        StFps.Text = panel.Fps;
        StFpsAvg.Text = panel.FpsAvg;

        if (TestRunning)
        {
            var elapsed = StressRules.ElapsedSince(_stressStartTimestamp, Stopwatch.GetTimestamp());
            StElapsed.Text = StressPresentation.DurationText(elapsed);
            if (_stressDuration > TimeSpan.Zero)
                AnnounceProgress("Teste de estresse",
                    elapsed / _stressDuration, ref _stressMilestone);
            StRam.Text = _stress.MemoryAllocatedBytes > 0
                ? $"{_stress.MemoryPasses} / {_stress.MemoryErrors}"
                : "—";
            if (_stress.RamAllocationPartial && !_stressRamPartialWarned)
            {
                _stressRamPartialWarned = true;
                string aviso = "Aviso: a RAM do stress alocou menos que o pedido; " +
                               "o teste segue com o que coube.";
                StressHint.Text = aviso;
                Log(aviso);
                AnnounceImmediate(aviso);
            }
        }

        if (PageStress.IsVisible) DrawChart();
    }

    /// <summary>Linha com CPU, GPU e RAM da máquina no topo do registro, para constar em capturas de tela.</summary>
    private void UpdateStressHardware()
    {
        var (total, _) = Optimizer.MemoryStatus();
        StressHw.Text = StressPresentation.HardwareLine(
            _cpuName, _gpus.Select(g => g.Name), total, CultureInfo.CurrentCulture);
        RefreshStressEmpty();
    }

    /// <summary>Estado vazio do REGISTRO: sem nenhuma linha, mostra o
    /// texto de estado e o log não ocupa nada; com a primeira linha, o
    /// log aparece e o texto some. Transição de mão única — as linhas
    /// do registro nunca são removidas.</summary>
    private void RefreshStressEmpty()
    {
        bool empty = StressLog.Items.Count == 0;
        StressEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        StressLog.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Log(string msg)
    {
        StressLog.Items.Add(StressPresentation.LogLine(DateTime.Now, msg, CultureInfo.CurrentCulture));
        StressLog.ScrollIntoView(StressLog.Items[^1]);
        RefreshStressEmpty();
    }

    private void TempChart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawChart();

    /// <summary>Desenha o histórico de temperatura da CPU (branco) e da GPU (cinza) com as linhas de limite.</summary>
    private void DrawChart()
    {
        TempChart.Children.Clear();
        double w = TempChart.ActualWidth, h = TempChart.ActualHeight;
        var layout = ChartGeometry.Temperature(
            w, h, _tempLimit, _gpuTempLimit, _tempHistory, _gpuTempHistory, HistoryLength);
        if (layout == null) return;
        double left = layout.Left;

        var gridBrush = (Brush)FindResource("Line");
        foreach (var (v, y) in layout.Ticks)
        {
            TempChart.Children.Add(new Line { X1 = left, X2 = w, Y1 = y, Y2 = y, Stroke = gridBrush });
            var lbl = new TextBlock { Text = $"{v:0}°", FontSize = 12, Foreground = (Brush)FindResource("Faint"),
                                      FontFamily = (FontFamily)FindResource("Mono") };
            Canvas.SetLeft(lbl, 0); Canvas.SetTop(lbl, y - 7);
            TempChart.Children.Add(lbl);
        }

        void LimitLine(double y, Brush b) => TempChart.Children.Add(new Line
        {
            X1 = left, X2 = w, Y1 = y, Y2 = y,
            Stroke = b, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 }
        });
        LimitLine(layout.CpuLimitY, Muted);
        if (ChkGpu.IsChecked == true) LimitLine(layout.GpuLimitY, (Brush)FindResource("Faint"));

        void Series(IReadOnlyList<(double X, double Y)> points, Brush stroke, bool fill)
        {
            if (points.Count < 2) return;
            var line = new Polyline { Stroke = stroke, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            foreach (var p in points) line.Points.Add(new Point(p.X, p.Y));
            if (fill)
            {
                var area = new Polygon { Fill = new SolidColorBrush(Color.FromArgb(0x16, ((SolidColorBrush)FindResource("Fg")).Color.R, ((SolidColorBrush)FindResource("Fg")).Color.G, ((SolidColorBrush)FindResource("Fg")).Color.B)) };
                foreach (var p in line.Points) area.Points.Add(p);
                area.Points.Add(new Point(line.Points[^1].X, layout.Top + layout.PlotHeight));
                area.Points.Add(new Point(line.Points[0].X, layout.Top + layout.PlotHeight));
                TempChart.Children.Add(area);
            }
            TempChart.Children.Add(line);
        }
        Series(layout.Gpu, Muted, fill: false);
        Series(layout.Cpu, Fg, fill: true);
    }
}







