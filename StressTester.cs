using System.Diagnostics;
using System.Management;
using System.Globalization;

namespace ResetExplode;

/// <summary>Gera carga sintética de CPU (todos os threads) e/ou RAM (escrita + verificação).</summary>
public sealed class StressTester : IDisposable
{
    private volatile CancellationTokenSource? _cts;
    private readonly List<Thread> _threads = new();
    private readonly Func<long> _freeMemoryProvider;
    private readonly Action<Thread> _threadLauncher;
    private long _memErrors;
    private long _memPasses;

    public StressTester() : this(null, null) { }

    /// <summary>Costuras de teste: provedor de dimensionamento da RAM
    /// (o padrão é a consulta WMI) e lançador de threads (o padrão é
    /// Thread.Start). Em produção, só o construtor sem argumentos é
    /// usado.</summary>
    internal StressTester(Func<long>? freeMemoryProvider, Action<Thread>? threadLauncher)
    {
        _freeMemoryProvider = freeMemoryProvider ?? FreePhysicalMemory;
        _threadLauncher = threadLauncher ?? (static t => t.Start());
    }

    public bool Running => _cts != null;
    /// <summary>Resíduo de partida/parada: CTS presente OU thread
    /// registrada ainda não concluída. Running sozinho não enxerga o
    /// estado "parando" preservado pelo rollback (MF-STRESS-RESIDUO):
    /// quem tratou uma falha de partida usa isto para decidir se há
    /// limpeza a encaminhar.</summary>
    internal bool StillStopping => _cts != null || _threads.Count > 0;
    public long MemoryErrors => Interlocked.Read(ref _memErrors);
    public long MemoryPasses => Interlocked.Read(ref _memPasses);
    public long MemoryAllocatedBytes { get; private set; }
    /// <summary>Bytes de RAM pedidos na alocação (0 = RAM não pedida).</summary>
    public long MemoryRequestedBytes { get; private set; }
    private volatile bool _ramAllocationDone;
    private volatile bool _allocationCancelled;
    /// <summary>Alocação da RAM terminou (com ou sem sucesso).</summary>
    public bool RamAllocationDone => _ramAllocationDone;
    /// <summary>RAM pedida, alocação terminada e nenhum bloco: o teste
    /// de memória não rodou e nenhum veredito pode sair dele.
    /// Cancelamento NÃO é falha de alocação (MF-STRESS-RESIDUO): quem
    /// parou o teste no meio do dimensionamento/alocação não pode
    /// gerar veredito de "sem memória".</summary>
    public bool RamAllocationFailed =>
        MemoryRequestedBytes > 0 && _ramAllocationDone && MemoryAllocatedBytes == 0 &&
        !_allocationCancelled;
    /// <summary>Alocou menos que o pedido (segue testando o que coube).</summary>
    public bool RamAllocationPartial =>
        MemoryRequestedBytes > 0 && _ramAllocationDone &&
        MemoryAllocatedBytes > 0 && MemoryAllocatedBytes < MemoryRequestedBytes &&
        !_allocationCancelled;

    /// <param name="cpu">Carga em todos os processadores lógicos.</param>
    /// <param name="ram">Aloca uma fração da RAM livre e grava/verifica padrões continuamente.</param>
    /// <param name="ramFraction">Fração da memória livre a usar (0.1 a 0.9).</param>
    public void Start(bool cpu, bool ram, double ramFraction = 0.6)
    {
        if (Running || (!cpu && !ram)) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        Interlocked.Exchange(ref _memErrors, 0);
        Interlocked.Exchange(ref _memPasses, 0);
        MemoryAllocatedBytes = 0;
        MemoryRequestedBytes = 0;
        _ramAllocationDone = false;
        _allocationCancelled = false;

        int cpuThreads = CpuThreadCount(cpu, ram, Environment.ProcessorCount);

        try
        {
            if (cpu)
                for (int i = 0; i < cpuThreads; i++)
                {
                    int seed = i;
                    StartThread(() => CpuWorker(seed, token), $"Stress CPU {seed}");
                }

            if (ram)
            {
                // O dimensionamento (consulta WMI, teto de 10 s) NÃO
                // roda aqui: quem chama é a thread da janela e ela
                // congelava justamente no PC lento que o app
                // diagnostica. Ele mora dentro do RamWorker, na
                // thread do próprio stress, via _freeMemoryProvider.
                StartThread(() => RamWorker(ramFraction, token), "Stress RAM");
            }
        }
        catch
        {
            // Partida parcial não pode deixar _cts pendurado com
            // Running preso em verdadeiro e a tela dizendo "parado":
            // reverte tudo o que subiu antes de relançar.
            RollbackFailedStart();
            throw;
        }
    }

    /// <summary>Desfaz uma partida que falhou no meio: cancela o
    /// token na hora e agenda a sondagem/limpeza em tarefa de fundo
    /// (MF-STRESS-SLEEP-UI: a sondagem dormia até 500 ms na thread de
    /// quem chamou Start, que é a da janela — MF-STRESS-RESIDUO já
    /// tinha baixado o teto de 3 s para 500 ms, mas a espera seguia
    /// no chamador). Enquanto a tarefa de fundo não conclui, o CTS
    /// segue presente: Running/StillStopping continuam verdadeiros e
    /// um novo Start é recusado, como no desenho síncrono.</summary>
    private void RollbackFailedStart()
    {
        try { _cts?.Cancel(); }
        catch (ObjectDisposedException) { /* já descartado */ }
        _ = Task.Run(FinishRollbackFailedStart);
    }

    /// <summary>Segunda metade do rollback, fora da thread do
    /// chamador: sonda as threads que subiram com graça curta
    /// (500 ms, só para workers cooperativos encerrarem e o estado
    /// limpar). Se todas encerraram, limpa threads/CTS/contadores —
    /// Running volta a falso e um novo Start é possível. Se alguma
    /// thread não encerrar na graça, o estado "parando" é preservado
    /// (o Stop() do tick conclui), sem declarar parado o que não
    /// parou.</summary>
    private void FinishRollbackFailedStart()
    {
        try
        {
            // Espera sondada, sem Join: a guarda da casa proíbe Join no
            // StressTester (a parada não pode bloquear a janela) e Join
            // em thread que nem chegou a subir lançaria
            // ThreadStateException, mascarando a falha original da
            // partida. Sondar IsAlive cobre os dois casos.
            long deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
            while (_threads.Any(t => t.IsAlive) && Stopwatch.GetTimestamp() < deadline)
                Thread.Sleep(10);
            if (_threads.Any(t => t.IsAlive))
            {
                AppLog.WarnOnce("stress",
                    "Partida do stress falhou e há threads ainda encerrando; a parada será concluída pelo Stop().");
                return;
            }
            _threads.Clear();
            _cts?.Dispose();
            _cts = null;
            MemoryAllocatedBytes = 0;
            MemoryRequestedBytes = 0;
            _ramAllocationDone = false;
            _allocationCancelled = false;
        }
        catch (Exception ex)
        {
            // A limpeza de fundo nunca morre em silêncio: o estado
            // "parando" fica preservado e o Stop() do tick conclui.
            AppLog.Error("stress", "Falha ao concluir o rollback da partida do stress.", ex);
        }
    }

    /// <summary>True só quando todas as threads encerraram. False =
    /// ainda parando: quem chama não pode declarar "parado" nem
    /// liberar um novo teste; tente de novo no próximo tick.
    /// NÃO bloqueia: quem chama é a thread da janela (botão, tick de
    /// 1 s, fechamento) e Join sequencial por thread congelava a
    /// janela por até nº de threads × 2 s a cada tentativa. Cancela
    /// e sonda; o tick repete a sondagem até liberar.</summary>
    public bool Stop()
    {
        if (_cts == null) return true;
        _cts.Cancel();
        if (_threads.Any(t => t.IsAlive))
        {
            // Thread viva com handle perdido rodaria em paralelo com o
            // próximo Start: mantém o estado "parando" e recusa reiniciar.
            AppLog.WarnOnce("stress", "Threads de stress ainda encerrando; aguardando antes de liberar.");
            return false;
        }
        _threads.Clear();
        _cts.Dispose();
        _cts = null;
        // Sem GC.Collect aqui: coleta completa na thread da janela
        // travava a interface ao parar; a RAM volta pelo GC normal.
        return true;
    }

    /// <summary>Sinaliza a parada de qualquer thread (watchdog):
    /// só cancela o token, sem enumerar threads nem descartar nada —
    /// a finalização continua sendo do Stop() na thread da janela.
    /// Idempotente e seguro concorrendo com Stop().</summary>
    public void SignalStop()
    {
        try { _cts?.Cancel(); }
        catch (ObjectDisposedException) { /* Stop() já descartou */ }
    }

    public void Dispose() => Stop();

    private void StartThread(ThreadStart body, string name)
    {
        // BelowNormal mantém a interface responsiva sem reduzir a carga (núcleos continuam a 100%).
        var t = new Thread(body) { IsBackground = true, Name = name, Priority = ThreadPriority.BelowNormal };
        _threads.Add(t);
        _threadLauncher(t);
    }

    private static void CpuWorker(int seed, CancellationToken token)
    {
        // Mistura ponto flutuante (FMA/sqrt/sin) e inteiros sobre um buffer que cabe no cache L1/L2.
        var buf = new double[4096];
        for (int i = 0; i < buf.Length; i++) buf[i] = i + seed + 1;
        ulong x = (ulong)(seed + 1) * 0x9E3779B97F4A7C15UL;

        while (!token.IsCancellationRequested)
        {
            for (int rep = 0; rep < 64; rep++)
            {
                for (int i = 0; i < buf.Length; i++)
                {
                    double v = buf[i];
                    v = Math.FusedMultiplyAdd(v, 1.0000001, 0.5);
                    v = Math.Sqrt(v * v + 1.0) + Math.Sin(v) * 1e-3;
                    buf[i] = v > 1e12 ? i + 1 : v;

                    x ^= x << 13; x ^= x >> 7; x ^= x << 17;
                }
            }
            if (x == 0) buf[0] = 0; // evita que o JIT elimine o cálculo inteiro
        }
    }

    private void RamWorker(double ramFraction, CancellationToken token)
    {
        // Dimensionamento dentro do worker (thread do stress, nunca
        // a da janela): provedor que lança cai no piso de 1 GiB, o
        // mesmo fallback da consulta WMI padrão.
        long totalBytes;
        try
        {
            totalBytes = RamBytes(_freeMemoryProvider(), ramFraction, Environment.Is64BitProcess);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("stress", "Falha ao dimensionar a RAM do stress; usando o piso de segurança.", ex);
            totalBytes = RamBytes(1L << 30, ramFraction, Environment.Is64BitProcess);
        }
        if (token.IsCancellationRequested)
        {
            // Cancelado durante o dimensionamento (MF-STRESS-RESIDUO):
            // não publica pedido nem desfecho de alocação — quem parou
            // o teste não gerou falha de alocação. Done sinalizado só
            // para liberar quem espera o fim do dimensionamento.
            _allocationCancelled = true;
            _ramAllocationDone = true;
            return;
        }
        MemoryRequestedBytes = totalBytes;

        const int chunkLongs = 16 * 1024 * 1024; // 128 MB por bloco
        var chunks = new List<long[]>();
        try
        {
            long allocated = 0;
            try
            {
                while (chunks.Count < RamBlockCount(totalBytes) && !token.IsCancellationRequested)
                {
                    chunks.Add(new long[chunkLongs]);
                    allocated += chunkLongs * 8L;
                }
            }
            catch (OutOfMemoryException)
            {
                // Segue com o que conseguiu alocar, mas registra: parcial
                // ou vazio muda o que o veredito pode afirmar.
                AppLog.Warn("stress",
                    $"RAM do stress alocou {allocated} de {totalBytes} bytes pedidos.");
            }
            if (token.IsCancellationRequested)
            {
                // Cancelado durante a alocação (MF-STRESS-RESIDUO):
                // desfecho de cancelamento não é falha nem parcial;
                // com 0 blocos, despublica o pedido para nenhum
                // leitor derivar "falha de alocação" do trio
                // pedido/done/alocado.
                _allocationCancelled = true;
                if (allocated == 0) MemoryRequestedBytes = 0;
            }
            MemoryAllocatedBytes = allocated;
            _ramAllocationDone = true;
            if (chunks.Count == 0) return;

            ulong pass = 0;
            while (!token.IsCancellationRequested)
            {
                pass++;
                long pattern = unchecked((long)(pass * 0x9E3779B97F4A7C15UL));
                foreach (var c in chunks)
                {
                    // Bloco de 128 MiB sem checar o token atrasava a
                    // parada (sob paging, segundos): checa por fatias.
                    if (!FillPattern(c, pattern, token)) return;
                }
                foreach (var c in chunks)
                {
                    long errs = CountPatternErrors(c, pattern, token);
                    if (errs > 0) Interlocked.Add(ref _memErrors, errs);
                    if (token.IsCancellationRequested) return;
                }
                Interlocked.Increment(ref _memPasses);
            }
        }
        finally
        {
            chunks.Clear();
        }
    }

    private static long FreePhysicalMemory()
    {
        try
        {
            using var s = new ManagementObjectSearcher("SELECT FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (ManagementObject mo in WmiQuery.Objects(s))
                return KbToBytesPlausivel(Convert.ToInt64(mo["FreePhysicalMemory"], CultureInfo.InvariantCulture));
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler a RAM livre para dimensionar o stress test.", ex); }
        return 1L << 30;
    }

    // ---------------- Regras puras (testáveis sem gerar carga) ----------------

    /// <summary>Threads de CPU; com RAM ativa, reserva um para o worker de memória.</summary>
    internal static int CpuThreadCount(bool cpu, bool ram, int processorCount)
    {
        if (!cpu || processorCount <= 0) return 0;
        return ram && processorCount > 1 ? processorCount - 1 : processorCount;
    }

    /// <summary>RAM livre do WMI (KB) para bytes com plausibilidade:
    /// leitura divergente (negativa, overflow do *1024 ou acima de
    /// 4 TB) cai no fallback de 1 GiB — stress supervisionado nunca
    /// dimensiona alocação a partir de número falso.</summary>
    internal static long KbToBytesPlausivel(long kb) =>
        kb is > 0 and <= (4L << 30) ? kb * 1024 : 1L << 30;

    /// <summary>Bytes de RAM a alocar: fração limitada a 0,1–0,9 (NaN usa o padrão 0,6) e teto de 1 GiB em 32 bits.</summary>
    internal static long RamBytes(long freeBytes, double ramFraction, bool is64Bit)
    {
        if (freeBytes <= 0 || freeBytes > (4L << 40)) return 0;
        double fraction = double.IsFinite(ramFraction) ? Math.Clamp(ramFraction, 0.1, 0.9) : 0.6;
        long bytes = (long)(freeBytes * fraction);
        return is64Bit ? bytes : Math.Min(bytes, 1L << 30);
    }

    /// <summary>Blocos de 128 MiB que cabem no total pedido.</summary>
    internal static long RamBlockCount(long totalBytes) =>
        totalBytes <= 0 ? 0 : totalBytes / (128L << 20);

    internal static void FillPattern(long[] chunk, long pattern) =>
        FillPattern(chunk, pattern, CancellationToken.None);

    /// <summary>Preenche checando o cancelamento a cada ~1 M de
    /// elementos; false = cancelado no meio (bloco parcial).</summary>
    internal static bool FillPattern(long[] chunk, long pattern, CancellationToken token)
    {
        for (int i = 0; i < chunk.Length; i++)
        {
            if ((i & 0xFFFFF) == 0 && token.IsCancellationRequested) return false;
            chunk[i] = pattern ^ i;
        }
        return true;
    }

    internal static long CountPatternErrors(long[] chunk, long pattern) =>
        CountPatternErrors(chunk, pattern, CancellationToken.None);

    internal static long CountPatternErrors(long[] chunk, long pattern, CancellationToken token)
    {
        long errs = 0;
        for (int i = 0; i < chunk.Length; i++)
        {
            if ((i & 0xFFFFF) == 0 && token.IsCancellationRequested) break;
            if (chunk[i] != (pattern ^ i)) errs++;
        }
        return errs;
    }
}
