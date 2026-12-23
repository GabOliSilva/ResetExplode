using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ResetExplode;

public sealed record DiskBenchResult(string Drive, long FileMb, double SeqReadMBs, double SeqWriteMBs,
                                     double ReadIopsQ1, double WriteIopsQ1, double ReadLatencyUs, double WriteLatencyUs,
                                     double ReadIopsQ8, bool CleanupConfirmed = true)
{
    /// <summary>Nota só para a barra do histórico: sequencial pesa em cópia/carregamento, 4K em abrir programas e sistema.</summary>
    public double Score => DiskBench.ScoreOf(SeqReadMBs, SeqWriteMBs, ReadIopsQ1, WriteIopsQ1, ReadIopsQ8);
}

/// <summary>
/// Benchmark de armazenamento no estilo CrystalDiskMark: leitura e escrita sequenciais (blocos de 1 MB) e acesso
/// aleatório de 4 KB (1 e 8 requisições em paralelo). Usa FILE_FLAG_NO_BUFFERING + WRITE_THROUGH para medir o disco
/// e não o cache do Windows. O arquivo de teste é criado numa pasta própria da unidade e apagado no final.
/// </summary>
public static class DiskBench
{
    private const int FILE_FLAG_NO_BUFFERING = 0x20000000;
    private const int Block = 1 << 20;     // 1 MB (sequencial)
    private const int Small = 4096;        // 4 KB (aleatório)
    private const double RandomSeconds = 4;

    /// <summary>Unidades que podem ser testadas (fixas e removíveis, prontas e com pelo menos 1,5 GB livres).</summary>
    public static List<(string Root, string Text)> Drives()
    {
        var list = new List<(string, string)>();
        Exception? lastError = null;
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                // Tipo e prontidão ANTES de qualquer leitura de
                // espaço ou rótulo: a leitura de espaço de unidade
                // de rede mapeada indisponível (ou de CD) pode
                // prender a chamada por tempo indeterminado, e o
                // filtro a rejeitaria de qualquer forma. Antes, os
                // três argumentos de DriveEligible eram avaliados
                // antes da chamada — a leitura cara acontecia para
                // toda unidade, servindo ou não.
                if (!DriveTypeEligible(d.DriveType, d.IsReady)) continue;
                if (!DriveEligible(d.DriveType, d.IsReady, d.TotalFreeSpace)) continue;
                list.Add((d.Name, DriveLabel(d.Name, d.VolumeLabel)));
            }
            catch (Exception ex) { lastError = ex; }
        }
        // Unidade isolada que some é sonda legítima; lista vazia com erro
        // em todas precisa de pista no log.
        if (list.Count == 0 && lastError != null)
            AppLog.WarnOnce("discos", "Nenhuma unidade pôde ser lida para o benchmark de disco.", lastError);
        return list;
    }

    public static unsafe DiskBenchResult Run(string driveRoot, long fileMb, Action<string, double> progress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(driveRoot)) throw new ArgumentException("Unidade não informada.", nameof(driveRoot));
        if (fileMb <= 0) throw new ArgumentOutOfRangeException(nameof(fileMb), "O arquivo de teste precisa ter tamanho positivo.");
        ArgumentNullException.ThrowIfNull(progress);
        long fileBytes = fileMb << 20;
        var di = new DriveInfo(driveRoot);
        if (di.TotalFreeSpace < fileBytes + (512L << 20))
            throw new IOException($"Pouco espaço livre em {driveRoot} (precisa de {fileMb + 512} MB).");

        string dir = BenchTemp.Create(driveRoot);
        string path = Path.Combine(dir, "bench.tmp");

        void* seqMem = NativeMemory.AlignedAlloc((nuint)Block, 4096);
        DiskBenchResult result;
        bool cleanupConfirmed = false;
        Microsoft.Win32.SafeHandles.SafeFileHandle? parallelHandle = null;
        bool parallelAbandoned = false;
        try
        {
            var seq = new Span<byte>(seqMem, Block);
            new Random(42).NextBytes(seq); // dados incompressíveis (não deixam o controlador "trapacear")

            var h = File.OpenHandle(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None,
                                          FileOptions.WriteThrough | (FileOptions)FILE_FLAG_NO_BUFFERING, fileBytes);
            parallelHandle = h;

            // ---------- Sequencial: escrita (mediana de passadas) ----------
            // MF-DISKBENCH-MEDIANA: uma passada unica deixava um soluco
            // do sistema (antivirus, outro processo) virar O numero do
            // disco. O protocolo roda SequentialPasses passadas sobre o
            // mesmo arquivo e fica com a mediana das vazões.
            var writePasses = new List<double>(SequentialPasses);
            for (int pass = 0; pass < SequentialPasses; pass++)
            {
                var sw = Stopwatch.StartNew();
                for (long off = 0; off < fileBytes; off += Block)
                {
                    ct.ThrowIfCancellationRequested();
                    RandomAccess.Write(h, seq, off);
                    progress("Escrita sequencial (1 MB)", 0.25 * (pass + (double)off / fileBytes) / SequentialPasses);
                }
                writePasses.Add(ThroughputMBs(fileMb, sw.Elapsed.TotalSeconds));
            }
            double seqWrite = MedianOfPasses(writePasses);

            // ---------- Sequencial: leitura (mediana de passadas) ----------
            var readPasses = new List<double>(SequentialPasses);
            for (int pass = 0; pass < SequentialPasses; pass++)
            {
                var sw = Stopwatch.StartNew();
                for (long off = 0; off < fileBytes; off += Block)
                {
                    ct.ThrowIfCancellationRequested();
                    RandomAccess.Read(h, seq, off);
                    progress("Leitura sequencial (1 MB)", 0.25 + 0.25 * (pass + (double)off / fileBytes) / SequentialPasses);
                }
                readPasses.Add(ThroughputMBs(fileMb, sw.Elapsed.TotalSeconds));
            }
            double seqRead = MedianOfPasses(readPasses);

            long slots = fileBytes / Small;

            // ---------- 4 KB aleatório, 1 requisição por vez: leitura ----------
            var small = new Span<byte>(seqMem, Small);
            double readIops = RandomLoop(h, small, slots, write: false, progress, "Leitura 4 KB aleatória (1 por vez)", 0.50, 0.15, ct, out double readLat);

            // ---------- 4 KB aleatório, 1 requisição por vez: escrita ----------
            double writeIops = RandomLoop(h, small, slots, write: true, progress, "Escrita 4 KB aleatória (1 por vez)", 0.65, 0.15, ct, out double writeLat);

            // ---------- 4 KB aleatório, 8 requisições em paralelo: leitura ----------
            progress("Leitura 4 KB aleatória (8 em paralelo)", 0.80);
            double q8 = ParallelRead(h, slots, 8, progress, ct, out parallelAbandoned);

            progress("Concluído", 1.0);
            result = new DiskBenchResult(driveRoot.TrimEnd('\\'), fileMb, seqRead, seqWrite, readIops, writeIops, readLat, writeLat, q8);
        }
        finally
        {
            // Se a espera paralela foi abandonada (leitura pendurada no
            // driver), as tarefas ainda seguram o handle: fecha-lo aqui
            // seria uso apos descarte. Sem o descarte explicito, o
            // SafeFileHandle e fechado pelo finalizador quando as
            // tarefas soltarem a referencia.
            if (!parallelAbandoned) parallelHandle?.Dispose();
            NativeMemory.AlignedFree(seqMem);
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception ex) { AppLog.Warn("discos", "Não foi possível apagar o arquivo de teste do benchmark de disco.", ex); }
            try { BenchTemp.DeleteOwn(dir); }
            catch (Exception ex) { AppLog.Warn("discos", "Não foi possível apagar a pasta de teste do benchmark de disco.", ex); }
            cleanupConfirmed = !File.Exists(path) && !Directory.Exists(dir);
        }
        return result with { CleanupConfirmed = cleanupConfirmed };
    }

    private static double RandomLoop(Microsoft.Win32.SafeHandles.SafeFileHandle h, Span<byte> buf, long slots, bool write,
                                     Action<string, double> progress, string phase, double start, double span,
                                     CancellationToken ct, out double latencyUs)
    {
        var rng = new Random(write ? 7 : 3);
        long ops = 0;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < RandomSeconds)
        {
            // checa o cancelamento a cada 64 operações (barato) e atualiza a barra
            for (int i = 0; i < 64; i++)
            {
                long off = rng.NextInt64(slots) * Small;
                if (write) RandomAccess.Write(h, buf, off); else RandomAccess.Read(h, buf, off);
                ops++;
            }
            ct.ThrowIfCancellationRequested();
            progress(phase, start + span * Math.Min(1, sw.Elapsed.TotalSeconds / RandomSeconds));
        }
        double secs = sw.Elapsed.TotalSeconds;
        latencyUs = LatencyUs(secs, ops);
        return Iops(ops, secs);
    }

    internal enum ParallelWaitOutcome { Completed, AbandonedAfterCancel }

    /// <summary>Carencia entre o cancelamento e o abandono da espera pelas
    /// leituras paralelas: tempo para as tarefas pararem sozinhas antes de
    /// a espera desistir delas (leitura pendurada no driver).</summary>
    internal static readonly TimeSpan ParallelCancelGrace = TimeSpan.FromSeconds(2);

    /// <summary>Espera pelas tarefas em fatias curtas, chamando tick a cada
    /// fatia. Sem cancelamento, espera ate terminarem. Com cancelamento,
    /// devolve AbandonedAfterCancel quando a carencia vence e as tarefas
    /// ainda nao terminaram — nunca espera para sempre por uma leitura
    /// pendurada.</summary>
    internal static ParallelWaitOutcome WaitForWorkers(Task[] tasks, Action tick, TimeSpan graceAfterCancel, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(tick);
        Stopwatch? sinceCancel = null;
        while (!Task.WaitAll(tasks, 150, CancellationToken.None))
        {
            tick();
            if (ct.IsCancellationRequested)
            {
                sinceCancel ??= Stopwatch.StartNew();
                if (sinceCancel.Elapsed >= graceAfterCancel)
                    return ParallelWaitOutcome.AbandonedAfterCancel;
            }
        }
        return ParallelWaitOutcome.Completed;
    }

    private static unsafe double ParallelRead(Microsoft.Win32.SafeHandles.SafeFileHandle h, long slots, int threads,
                                              Action<string, double> progress, CancellationToken ct, out bool abandoned)
    {
        abandoned = false;
        long total = 0;
        var sw = Stopwatch.StartNew();
        var tasks = new Task[threads];
        for (int t = 0; t < threads; t++)
        {
            int seed = 100 + t;
            tasks[t] = Task.Factory.StartNew(() =>
            {
                void* mem = NativeMemory.AlignedAlloc((nuint)Small, 4096);
                try
                {
                    var buf = new Span<byte>(mem, Small);
                    var rng = new Random(seed);
                    long local = 0;
                    while (sw.Elapsed.TotalSeconds < RandomSeconds && !ct.IsCancellationRequested)
                    {
                        for (int i = 0; i < 32; i++)
                        {
                            RandomAccess.Read(h, buf, rng.NextInt64(slots) * Small);
                            local++;
                        }
                    }
                    Interlocked.Add(ref total, local);
                }
                finally { NativeMemory.AlignedFree(mem); }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        // Join com teto apos o cancelamento: as threads usam o handle e
        // param sozinhas ao ver o ct, mas uma leitura pendurada no driver
        // nunca volta para checar o token. A espera observa o ct e, vencida
        // a carencia, abandona a espera (o chamador preserva o handle ate
        // as tarefas soltarem a referencia) em vez de prender o Cancelar.
        var outcome = WaitForWorkers(tasks,
            () => progress("Leitura 4 KB aleatória (8 em paralelo)", 0.80 + 0.19 * Math.Min(1, sw.Elapsed.TotalSeconds / RandomSeconds)),
            ParallelCancelGrace, ct);
        abandoned = outcome == ParallelWaitOutcome.AbandonedAfterCancel;
        if (abandoned)
        {
            AppLog.WarnOnce("discos", "Benchmark de disco: leitura paralela nao terminou apos o cancelamento; espera abandonada com o handle preservado.");
            throw new OperationCanceledException(ct);
        }
        ct.ThrowIfCancellationRequested();
        return Iops(total, sw.Elapsed.TotalSeconds);
    }

    // ---------------- Regras puras (testáveis sem disco) ----------------

    /// <summary>Número de passadas do protocolo sequencial
    /// (MF-DISKBENCH-MEDIANA): o número publicado é a mediana delas.</summary>
    internal const int SequentialPasses = 3;

    /// <summary>Mediana das vazões das passadas: valores não finitos
    /// ou não positivos (passada inválida) não entram; contagem par
    /// usa a média dos dois centrais; sem passada válida, 0 = sem
    /// leitura, como nas demais métricas daqui.</summary>
    internal static double MedianOfPasses(IReadOnlyList<double>? passes)
    {
        double[] valid = (passes ?? Array.Empty<double>())
            .Where(v => double.IsFinite(v) && v > 0).OrderBy(v => v).ToArray();
        if (valid.Length == 0) return 0;
        int mid = valid.Length / 2;
        return valid.Length % 2 == 1 ? valid[mid] : (valid[mid - 1] + valid[mid]) / 2;
    }

    /// <summary>Nota do histórico; valores não finitos/negativos contam como zero.</summary>
    internal static double ScoreOf(double seqRead, double seqWrite, double readIopsQ1, double writeIopsQ1, double readIopsQ8)
    {
        static double Clean(double v) => double.IsFinite(v) && v > 0 ? v : 0;
        return (Clean(seqRead) + Clean(seqWrite)) / 2
             + (Clean(readIopsQ1) + Clean(writeIopsQ1)) / 200.0
             + Clean(readIopsQ8) / 2000.0;
    }

    /// <summary>Pré-filtro barato de elegibilidade: tipo e
    /// prontidão, SEM ler espaço — é o que Drives() aplica antes de
    /// tocar em TotalFreeSpace.</summary>
    internal static bool DriveTypeEligible(DriveType type, bool isReady) =>
        isReady && type is DriveType.Fixed or DriveType.Removable;

    /// <summary>Unidade testável: fixa/removível, pronta e com 1,5 GiB livres.</summary>
    internal static bool DriveEligible(DriveType type, bool isReady, long freeBytes) =>
        DriveTypeEligible(type, isReady) && freeBytes >= (1536L << 20);

    internal static string DriveLabel(string? root, string? volumeLabel)
    {
        string name = (root ?? "").TrimEnd('\\');
        if (string.IsNullOrWhiteSpace(volumeLabel)) return name;
        return name.Length == 0 ? volumeLabel.Trim() : $"{name} {volumeLabel.Trim()}";
    }

    /// <summary>MB/s sem infinito: tempo zero/negativo ou tamanho inválido vira zero.</summary>
    internal static double ThroughputMBs(double fileMb, double seconds) =>
        fileMb > 0 && seconds > 0 && double.IsFinite(seconds) ? fileMb / seconds : 0;

    internal static double Iops(long ops, double seconds) =>
        ops > 0 && seconds > 0 && double.IsFinite(seconds) ? ops / seconds : 0;

    internal static double LatencyUs(double seconds, long ops) =>
        ops > 0 && seconds > 0 && double.IsFinite(seconds) ? seconds / ops * 1e6 : 0;
}

