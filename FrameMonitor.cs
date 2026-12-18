using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace ResetExplode;

/// <summary>
/// Mede o FPS de qualquer processo sem injetar código, como o PresentMon: escuta via ETW os eventos
/// "Present" que o Windows emite a cada frame entregue por DXGI (DirectX 10/11/12) e Direct3D 9.
/// Jogos Vulkan/OpenGL só aparecem se apresentarem via DXGI (comum em drivers recentes, não garantido).
/// </summary>
public sealed class FrameMonitor : IDisposable
{
    private const string SessionName = "ResetExplode-Frames";
    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    private const int DxgiPresentStart = 42, D3D9PresentStart = 1;
    private const double HistoryMs = 10_000; // janela para o 1% low
    private const int MaxTrackedPids = 512;  // teto de processos rastreados
    private const double StalePidSeconds = 10; // sem frame há tanto: fila podada

    private volatile bool _disposed;
    private TraceEventSession? _session;
    private Thread? _thread;
    private readonly object _lock = new();
    private readonly Dictionary<int, Queue<double>> _presents = new(); // pid → timestamps (ms, relógio do ETW)
    private readonly Dictionary<int, long> _lastSeen = new();           // pid → Stopwatch do último evento recebido

    public bool Running => _thread?.IsAlive == true;
    public string? Error { get; private set; }

    public void Start()
    {
        // Depois do Dispose (fechamento da janela), Start tardio de uma
        // coleta de abertura recriava sessão ETW e thread num programa
        // já fechado. Descartado é definitivo, como no SensorMonitor.
        if (_disposed || Running) return;
        // Sessão morta de uma tentativa anterior não é sobrescrita sem descarte.
        DisposeSession();
        try
        {
            // Opção Create derruba uma sessão antiga com o mesmo nome (ex.: app fechado à força).
            var session = new TraceEventSession(SessionName, TraceEventSessionOptions.Create) { StopOnDispose = true };
            _session = session;
            session.EnableProvider(DxgiProvider, TraceEventLevel.Informational, ulong.MaxValue, null);
            session.EnableProvider(D3D9Provider, TraceEventLevel.Informational, ulong.MaxValue, null);
            session.Source.AllEvents += OnEvent;
            // A thread captura a sessão local: ler o campo após o Dispose
            // viraria referência nula registrada como erro ETW.
            _thread = new Thread(() =>
            {
                try { session.Source.Process(); }
                catch (Exception ex)
                {
                    AppLog.Warn("overlay", "Sessão ETW de frames parou com erro.", ex);
                    // Erro só da sessão atual: sessão velha morrendo
                    // depois de um Start novo não apaga o estado novo.
                    if (ReferenceEquals(Volatile.Read(ref _session), session))
                    {
                        Error = UserErrorText.From(ex);
                        DisposeSession();
                    }
                }
            }) { IsBackground = true, Name = "ETW frames" };
            _thread.Start();
            Error = null;
        }
        catch (Exception ex)
        {
            AppLog.Warn("overlay", "Falha ao iniciar a sessão ETW de frames.", ex);
            Error = UserErrorText.From(ex);
            DisposeSession();
        }
    }

    private void DisposeSession()
    {
        // Troca atômica: a thread do ETW (erro) e o fechamento podem
        // chamar ao mesmo tempo; só quem pega a sessão descarta, o
        // outro vê null — sem StopProcessing/Dispose em dobro.
        var session = Interlocked.Exchange(ref _session, null);
        if (session == null) return;
        // Encerramento ETW: sessão já morta não é falha nova.
        try { session.Source.AllEvents -= OnEvent; session.Source.StopProcessing(); } catch { }
        session.Dispose();
    }

    private void OnEvent(TraceEvent e)
    {
        int id = (int)e.ID;
        bool present = (e.ProviderGuid == DxgiProvider && id == DxgiPresentStart) ||
                       (e.ProviderGuid == D3D9Provider && id == D3D9PresentStart);
        if (!present) return;

        double t = e.TimeStampRelativeMSec;
        lock (_lock)
        {
            if (!_presents.TryGetValue(e.ProcessID, out var q))
            {
                if (_presents.Count >= MaxTrackedPids)
                {
                    // Cheio: poda processo morto antes de recusar o novo;
                    // persistindo cheio, ignora o novo em vez de crescer.
                    // A decisão é regra pura testada (FrameStatistics).
                    var stale = FrameStatistics.StalePids(
                        _lastSeen, ts0 => Stopwatch.GetElapsedTime(ts0).TotalSeconds, StalePidSeconds);
                    var decision = FrameStatistics.DecideNewPid(
                        _presents.Count, stale.Count, MaxTrackedPids);
                    if (decision == FrameStatistics.NewPidDecision.Reject) return;
                    if (decision == FrameStatistics.NewPidDecision.PruneThenAdmit)
                        foreach (int stalePid in stale)
                        {
                            _presents.Remove(stalePid);
                            _lastSeen.Remove(stalePid);
                        }
                }
                _presents[e.ProcessID] = q = new Queue<double>();
            }
            FrameStatistics.EnqueueCapped(q, t, HistoryMs, FrameStatistics.MaxPresentsPerPid);
            _lastSeen[e.ProcessID] = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Estatísticas do processo, ou null se ele não apresentou frames nos últimos 2 s.</summary>
    public FrameStats? GetStats(int pid)
    {
        double[] ts;
        lock (_lock)
        {
            // Poda processo morto/sem frame há 10 s: sem isto as filas
            // cresciam para sempre numa sessão longa de overlay.
            foreach (int stale in FrameStatistics.StalePids(
                         _lastSeen, ts0 => Stopwatch.GetElapsedTime(ts0).TotalSeconds, StalePidSeconds))
            {
                _presents.Remove(stale);
                _lastSeen.Remove(stale);
            }
            if (!_presents.TryGetValue(pid, out var q)) return null;
            if (!FrameStatistics.HasFreshStats(q.Count,
                    Stopwatch.GetElapsedTime(_lastSeen[pid]).TotalSeconds)) return null;
            ts = q.ToArray();
        }

        // Cálculo puro e testável em FrameStatistics; aqui fica só a coleta ETW.
        return FrameStatistics.Compute(pid, ProcessName(pid), ts);
    }

    /// <summary>Estatísticas do programa em primeiro plano (o jogo que está na tela).</summary>
    public FrameStats? GetForegroundStats()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == 0 || pid == Environment.ProcessId ? null : GetStats((int)pid);
    }

    private static string ProcessName(int pid)
    {
        // using: chamado a cada GetStats (overlay/gargalo), sem
        // descartar segurava handle até o GC.
        try { using Process process = Process.GetProcessById(pid); return process.ProcessName; }
        catch { return $"PID {pid}"; }
    }

    public void Dispose()
    {
        _disposed = true;
        DisposeSession();
        // Aguarda a thread sair (com teto) e limpa o histórico coletado.
        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        lock (_lock) { _presents.Clear(); _lastSeen.Clear(); }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
}
