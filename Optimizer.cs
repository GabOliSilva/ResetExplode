using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ResetExplode;

/// <summary>Programa (agrupado pelo nome do executável) que pode ser fechado para liberar recursos.</summary>
public sealed class BackgroundApp : INotifyPropertyChanged
{
    public string ProcessName { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    /// <summary>Memoria somada dos processos do grupo; null quando
    /// NENHUMA leitura funcionou (processo elevado/de outro usuario):
    /// sem leitura nao e "0 MB".</summary>
    public long? MemoryBytes { get; init; }
    public int Count { get; init; }
    public bool HasWindow { get; init; }
    public bool Suggested { get; init; }
    /// <summary>Identidade dos processos listados (PID + início em
    /// ticks UTC, 0 se ilegível): fechar só pode tocar nestes, nunca
    /// num processo novo de mesmo nome aberto depois da listagem.</summary>
    public IReadOnlyList<(int Pid, long StartTicksUtc)> ProcessIds { get; init; } =
        Array.Empty<(int, long)>();
    public string MemoryText => MemoryBytes is { } mb
        ? $"{mb / 1048576.0:N0} MB" : "—";

    private bool _selected;
    public bool Selected
    {
        get => _selected;
        set { _selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected))); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed record CleanupResult(long FreedBytes, int Trimmed, bool StandbyPurged, string? StandbyError, int Skipped = 0);
public sealed record CloseResult(List<string> Closed, List<string> NotClosed);

/// <summary>Limpeza de memória e fechamento de programas em segundo plano.</summary>
public static class Optimizer
{
    /// <summary>Processos que nunca aparecem na lista (sistema, segurança, drivers, o próprio app).</summary>
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost",
        "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw", "RuntimeBroker", "StartMenuExperienceHost",
        "ShellExperienceHost", "SearchHost", "SearchIndexer", "TextInputHost", "SecurityHealthService", "SecurityHealthSystray",
        "MsMpEng", "NisSrv", "SgrmBroker", "audiodg", "conhost", "dllhost", "spoolsv", "WmiPrvSE", "LockApp", "ApplicationFrameHost",
        "SystemSettings", "smartscreen", "MemCompression", "Secure System", "WUDFHost", "dasHost", "nvcontainer", "NVDisplay.Container",
        "atiesrxx", "atieclxx", "amdfendrsr", "RadeonSoftware", "igfxEM", "PawnIO", "ResetExplode", "cmd", "powershell", "WindowsTerminal",
        "OpenConsole", "devenv", "Code", "dotnet",
    };

    /// <summary>Processos de segundo plano seguros de fechar durante o jogo (pré-marcados).</summary>
    private static readonly Dictionary<string, string> SuggestedApps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OneDrive"] = "Sincronização do OneDrive (pode usar disco e rede)",
        ["ms-teams"] = "Microsoft Teams",
        ["Teams"] = "Microsoft Teams (clássico)",
        ["Skype"] = "Skype",
        ["PhoneExperienceHost"] = "Vincular ao Celular",
        ["YourPhone"] = "Vincular ao Celular",
        ["Widgets"] = "Widgets do Windows",
        ["WidgetService"] = "Serviço de Widgets",
        ["AdobeARM"] = "Atualizador da Adobe",
        ["CCXProcess"] = "Adobe Creative Cloud",
        ["Creative Cloud"] = "Adobe Creative Cloud",
        ["AdobeIPCBroker"] = "Adobe (comunicação em segundo plano)",
        ["GoogleDriveFS"] = "Google Drive",
        ["Dropbox"] = "Dropbox",
        ["Cortana"] = "Cortana",
        ["OfficeClickToRun"] = "Atualizador do Office",
    };

    /// <summary>Processo do sistema/segurança/drivers (ou o próprio app): nunca entra na lista de fechamento.</summary>
    internal static bool IsProtected(string? processName) =>
        !string.IsNullOrEmpty(processName) && Protected.Contains(processName);

    /// <summary>
    /// A limpeza de memória pode enxugar este processo? Só segundo
    /// plano comum: processo protegido (sistema, segurança, drivers,
    /// o próprio app), o programa em primeiro plano (o que a pessoa
    /// está usando agora, inclusive o jogo aberto) e nome ilegível
    /// ficam de fora. Puro para teste; PID do próprio app e PID de
    /// sistema (≤ 4) são barrados por quem chama, por PID.
    /// </summary>
    internal static bool ShouldTrim(string? processName, bool isForeground) =>
        !isForeground && !string.IsNullOrEmpty(processName) && !IsProtected(processName);

    /// <summary>PID do processo da janela em primeiro plano; 0 sem leitura.</summary>
    private static int ForegroundPid()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return 0;
            uint thread = GetWindowThreadProcessId(hwnd, out uint pid);
            if (thread == 0) return 0;
            return pid is > 0 and <= int.MaxValue ? (int)pid : 0;
        }
        catch (Exception ex)
        {
            // Sem leitura do primeiro plano: a lista de protegidos continua valendo.
            AppLog.WarnOnce("otimizacao", "Janela em primeiro plano ilegível na limpeza de memória.", ex);
            return 0;
        }
    }

    /// <summary>Descrição quando o programa é seguro de fechar durante o jogo; nulo caso contrário.</summary>
    internal static string? SuggestedDetail(string? processName) =>
        !string.IsNullOrEmpty(processName) && SuggestedApps.TryGetValue(processName, out var detail) ? detail : null;

    /// <summary>Nomes amigáveis fechados para o título da lista de
    /// programas para fechar (Frente P, ficha D4 #33): quando a
    /// descrição do arquivo (FileDescription) não pode ser lida, o
    /// título cai neste mapa — nunca no nome cru do processo para
    /// os casos conhecidos. Fora do mapa, nulo: quem chama decide
    /// o fallback (o nome do processo, como sempre).</summary>
    private static readonly Dictionary<string, string> FriendlyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PhoneExperienceHost"] = "Vincular ao Celular",
        ["YourPhone"] = "Vincular ao Celular",
        ["Widgets"] = "Widgets do Windows",
        ["WidgetService"] = "Widgets do Windows",
        ["msedgewebview2"] = "Componente de navegação do Edge",
        ["CCXProcess"] = "Adobe Creative Cloud",
        ["Creative Cloud"] = "Adobe Creative Cloud",
        ["AdobeARM"] = "Atualizador da Adobe",
        ["AdobeIPCBroker"] = "Adobe (processo auxiliar)",
        ["GoogleDriveFS"] = "Google Drive",
        ["Dropbox"] = "Dropbox",
        ["OneDrive"] = "OneDrive",
        ["ms-teams"] = "Microsoft Teams",
        ["Teams"] = "Microsoft Teams",
        ["Skype"] = "Skype",
        ["Cortana"] = "Cortana",
        ["OfficeClickToRun"] = "Atualizador do Office",
    };

    /// <summary>Nome amigável do processo para exibição; nulo fora do mapa.</summary>
    internal static string? FriendlyNameFor(string? processName) =>
        !string.IsNullOrEmpty(processName) && FriendlyNames.TryGetValue(processName, out var friendly) ? friendly : null;

    public static List<BackgroundApp> ListApps()
    {
        int session;
        using (Process self = Process.GetCurrentProcess()) session = self.SessionId;
        var groups = new Dictionary<string, List<Process>>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.SessionId != session || IsProtected(p.ProcessName)) { p.Dispose(); continue; }
                if (!groups.TryGetValue(p.ProcessName, out var list)) groups[p.ProcessName] = list = new List<Process>();
                list.Add(p);
            }
            catch { p.Dispose(); } // processo saiu no meio da enumeração: sonda por item
        }

        var result = new List<BackgroundApp>();
        foreach (var (name, procs) in groups)
        {
            using var _dispose = new ProcessListDisposer(procs);
            bool hasWindow = procs.Any(p => SafeWindow(p) != IntPtr.Zero);
            string? suggestedDetail = SuggestedDetail(name);
            bool suggested = suggestedDetail != null;
            if (!hasWindow && !suggested) continue; // processos auxiliares sem janela ficam de fora

            string title = FriendlyNameFor(name) ?? name, detail;
            try { using ProcessModule? module = procs[0].MainModule; title = module?.FileVersionInfo.FileDescription is { Length: > 0 } d ? d : title; } catch { } // sem acesso ao módulo: fica o nome amigável do mapa ou o nome do processo
            detail = suggestedDetail ?? (hasWindow ? "Programa aberto" : "");
            if (procs.Count > 1) detail += $" · {procs.Count} processos";
            // Leitura que falha (sem permissao, processo que saiu)
            // nao soma 0 disfarcado: vira null na soma, e o grupo so
            // mostra "—" se NENHUMA leitura funcionou.
            long? mem = SumReadings(procs.Select(p =>
            {
                try { return (long?)p.WorkingSet64; }
                catch { return null; } // sonda por item: processo ilegivel/saiu
            }));

            result.Add(new BackgroundApp
            {
                ProcessName = name, Title = title, Detail = detail, MemoryBytes = mem, Count = procs.Count,
                HasWindow = hasWindow, Suggested = suggested, Selected = suggested,
                ProcessIds = procs.Select(p => (p.Id, StartTicks(p))).ToList(),
            });
        }
        return result.OrderByDescending(a => a.Suggested).ThenByDescending(a => a.MemoryBytes).ToList();
    }

    /// <summary>Soma das leituras que funcionaram; null quando
    /// nenhuma funcionou. Soma satura no teto em vez de dar a volta.</summary>
    internal static long? SumReadings(IEnumerable<long?>? readings)
    {
        long sum = 0;
        bool any = false;
        foreach (long? reading in readings ?? Enumerable.Empty<long?>())
        {
            if (reading is not { } value) continue;
            any = true;
            sum = value > long.MaxValue - sum ? long.MaxValue : sum + value;
        }
        return any ? sum : null;
    }

    private static IntPtr SafeWindow(Process p) { try { return p.MainWindowHandle; } catch { return IntPtr.Zero; } }

    private static long StartTicks(Process p)
    {
        try { return p.StartTime.ToUniversalTime().Ticks; }
        catch (Exception ex)
        {
            // Sem acesso ao início: identidade cai para PID+nome+sessão.
            AppLog.WarnOnce("otimizacao", "Início de processo ilegível ao conferir identidade.", ex);
            return 0;
        }
    }

    /// <summary>
    /// O processo atual é o mesmo que foi listado? PID igual, mesma
    /// sessão, mesmo nome e, quando os dois inícios são legíveis,
    /// mesmo instante de início (PID reusado tem início diferente).
    /// Puro para teste.
    /// </summary>
    internal static bool MatchesIdentity(
        int listedPid, long listedStartTicksUtc,
        int pid, long startTicksUtc, int sessionId, int currentSessionId,
        string? processName, string? listedName) =>
        listedPid > 0 && pid == listedPid &&
        sessionId == currentSessionId &&
        !string.IsNullOrEmpty(listedName) &&
        string.Equals(processName, listedName, StringComparison.OrdinalIgnoreCase) &&
        (listedStartTicksUtc == 0 || startTicksUtc == 0 ||
         listedStartTicksUtc == startTicksUtc);

    private sealed class ProcessListDisposer(List<Process> procs) : IDisposable
    {
        public void Dispose() { foreach (var p in procs) p.Dispose(); }
    }

    /// <summary>
    /// Fecha os programas: com janela → pede para fechar (como clicar no X), sem forçar, para não perder nada
    /// não salvo; sem janela (segundo plano) → encerra.
    /// </summary>
    public static CloseResult CloseApps(IEnumerable<BackgroundApp> apps, CancellationToken ct)
    {
        var closed = new List<string>();
        var notClosed = new List<string>();
        int session;
        using (Process self = Process.GetCurrentProcess()) session = self.SessionId;
        foreach (var app in apps)
        {
            // Cancelar devolve o parcial coletado (resumo honesto), sem
            // lançar: quem chamou decide não seguir para a próxima etapa.
            if (ct.IsCancellationRequested) break;
            // Só os processos listados (PID+início+sessão+nome): um
            // processo novo de mesmo nome, aberto depois da listagem
            // ou de outra sessão, nunca é fechado nem contado.
            var targets = new List<Process>();
            foreach (var (pid, startTicks) in app.ProcessIds)
            {
                Process? p = null;
                try
                {
                    p = Process.GetProcessById(pid);
                    if (MatchesIdentity(pid, startTicks, p.Id, StartTicks(p),
                            p.SessionId, session, p.ProcessName, app.ProcessName))
                        targets.Add(p);
                    else p.Dispose();
                }
                catch { p?.Dispose(); } // já saiu: nada a fechar
            }
            foreach (var p in targets)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        if (SafeWindow(p) != IntPtr.Zero) p.CloseMainWindow();
                        else if (app.Suggested) p.Kill(entireProcessTree: true); // árvore inteira: filho de lançador/cmd não sobrevive ao pai
                    }
                }
                catch (Exception ex) { AppLog.WarnOnce("otimizacao", "Falha ao fechar um programa em segundo plano.", ex); }
            }
            // Dá até 4 s para os listados fecharem sozinhos.
            var sw = Stopwatch.StartNew();
            bool AllExited() => targets.All(p =>
            {
                try { return p.HasExited; }
                catch (Exception ex)
                {
                    AppLog.WarnOnce("otimizacao", "Estado de processo listado ilegível; tratado como encerrado.", ex);
                    return true;
                }
            });
            while (sw.Elapsed.TotalSeconds < 4 && !ct.IsCancellationRequested
                   && !AllExited()) Thread.Sleep(200);
            if (AllExited()) closed.Add(app.Title);
            else notClosed.Add(app.Title);
            foreach (var p in targets) p.Dispose();
        }
        return new CloseResult(closed, notClosed);
    }

    /// <summary>
    /// Esvazia a lista de espera (standby) da RAM, como o ISLC, e enxuga o working set só dos processos de segundo plano comuns (protegidos e o de primeiro plano ficam de fora).
    /// A lista de espera é cache que o Windows libera sozinho quando precisa; esvaziá-la antes de jogar
    /// ajuda quando a RAM está quase cheia e o jogo engasga ao carregar áreas novas.
    /// </summary>
    public static CleanupResult CleanMemory(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        long before = AvailableBytes();
        int trimmed = 0;
        int skipped = 0;
        int self = Environment.ProcessId;
        int foreground = ForegroundPid();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == self || p.Id <= 4) { skipped++; continue; }
                if (!ShouldTrim(p.ProcessName, p.Id == foreground)) { skipped++; continue; }
                if (EmptyWorkingSet(p.Handle)) trimmed++;
            }
            catch { } // EmptyWorkingSet sem admin em processo alheio: o contador trimmed é o resultado
            finally { p.Dispose(); }
        }

        ct.ThrowIfCancellationRequested();
        bool purged = false;
        string? error = null;
        try
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            int command = 4; // MemoryPurgeStandbyList
            int status = NtSetSystemInformation(80 /* SystemMemoryListInformation */, ref command, sizeof(int));
            purged = status == 0;
            if (!purged) error = $"o Windows recusou (0x{status:X8}); é preciso rodar como administrador";
        }
        catch (Exception ex) { error = UserErrorText.From(ex); }

        Thread.Sleep(300);
        return new CleanupResult(Math.Max(0, AvailableBytes() - before), trimmed, purged, error, skipped);
    }

    public static (long Total, long Available) MemoryStatus()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref m) ? ((long)m.ullTotalPhys, (long)m.ullAvailPhys) : (0, 0);
    }

    private static long AvailableBytes() => MemoryStatus().Available;

    private static void EnablePrivilege(string name)
    {
        using Process self = Process.GetCurrentProcess();
        if (!OpenProcessToken(self.Handle, 0x0020 | 0x0008, out var token)) // ADJUST | QUERY
            throw new Win32Exception();
        try
        {
            if (!LookupPrivilegeValue(null, name, out long luid)) throw new Win32Exception();
            var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = 2 }; // SE_PRIVILEGE_ENABLED
            AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally { CloseHandle(token); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TOKEN_PRIVILEGES { public uint PrivilegeCount; public long Luid; public uint Attributes; }

    [DllImport("psapi.dll")] private static extern bool EmptyWorkingSet(IntPtr hProcess);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("ntdll.dll")] private static extern int NtSetSystemInformation(int infoClass, ref int info, int length);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValue(string? system, string name, out long luid);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES state, uint len, IntPtr prev, IntPtr retLen);
}

