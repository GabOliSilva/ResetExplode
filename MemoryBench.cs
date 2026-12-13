using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ResetExplode;

public sealed record LoadResult(double SeqReadMBs, double SmallFilesMBs, double FilesPerSec, double MapLoadSeconds, string Drive);

/// <summary>
/// Testes do que pesa em jogos fora da CPU/GPU: latência e banda da RAM, e velocidade de "carregamento de mapa"
/// (um pacote grande + muitos arquivos pequenos), lendo do disco sem o cache do Windows.
/// </summary>
public static class MemoryBench
{
    private const long LatencyBytes = 256L << 20;     // 256 MB: bem maior que qualquer cache L3
    private const long BandwidthBytes = 1L << 30;     // 1 GB
    private const long PackBytes = 512L << 20;        // "pacote" do mapa
    private const int AssetCount = 1000, AssetBytes = 64 << 10;
    private const int FILE_FLAG_NO_BUFFERING = 0x20000000;

    // ------------------------------------------------------------------ RAM

    /// <summary>
    /// Latência: percorre uma lista encadeada em ordem aleatória (permutação de Sattolo = um único ciclo).
    /// Cada leitura depende da anterior, então o processador não consegue adiantar: mede o tempo de ida à RAM.
    /// </summary>
    public static double MeasureLatencyNs(CancellationToken ct)
    {
        int n = (int)(LatencyBytes / sizeof(long));
        var next = BuildLatencyChain(n / 8, seed: 42);

        long p = 0;
        for (int i = 0; i < 200_000; i++) p = next[p]; // aquece TLB/páginas
        const int steps = 20_000_000;
        int executed = 0;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < steps; i++)
        {
            p = next[p];
            executed++;
            if ((i & 0xFFFFF) == 0 && ct.IsCancellationRequested) break;
        }
        ct.ThrowIfCancellationRequested();
        double ns = LatencyNs(sw.Elapsed.TotalMilliseconds, executed);
        GC.KeepAlive(p);
        return ns;
    }

    /// <summary>Banda de leitura (soma) e de cópia com todas as threads, em GB/s (melhor de 3).</summary>
    public static (double Read, double Copy) MeasureBandwidth(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        int threads = Environment.ProcessorCount;
        int n = (int)(BandwidthBytes / sizeof(long));
        var src = new long[n];
        var dst = new long[n];
        Parallel.For(0, threads, t => { var (start, length) = Partition(n, threads, t); Array.Fill(src, t + 1, start, length); });

        double bestRead = 0, bestCopy = 0;
        for (int rep = 0; rep < 3 && !ct.IsCancellationRequested; rep++)
        {
            var sw = Stopwatch.StartNew();
            long total = 0;
            Parallel.For(0, threads, () => 0L, (t, _, acc) =>
            {
                var (start, length) = Partition(n, threads, t);
                var span = new ReadOnlySpan<long>(src, start, length);
                long s0 = 0, s1 = 0, s2 = 0, s3 = 0;
                int i = 0;
                for (; i + 3 < span.Length; i += 4) { s0 += span[i]; s1 += span[i + 1]; s2 += span[i + 2]; s3 += span[i + 3]; }
                for (; i < span.Length; i++) s0 += span[i];
                return acc + s0 + s1 + s2 + s3;
            }, acc => Interlocked.Add(ref total, acc));
            bestRead = Math.Max(bestRead, BandwidthGBs(BandwidthBytes, sw.Elapsed.TotalSeconds));

            sw.Restart();
            Parallel.For(0, threads, t =>
            {
                var (start, length) = Partition(n, threads, t);
                Array.Copy(src, start, dst, start, length);
            });
            // Cópia lê e escreve: conta os dois sentidos, como os benchmarks de memória fazem.
            bestCopy = Math.Max(bestCopy, BandwidthGBs(BandwidthBytes, sw.Elapsed.TotalSeconds, multiplier: 2));
        }
        ct.ThrowIfCancellationRequested();
        return (bestRead, bestCopy);
    }

    // ------------------------------------------------------------------ disco

    /// <summary>
    /// Cria os arquivos de teste numa pasta temporária, lê sem cache e apaga tudo no final.
    /// progress recebe (fase, fração).
    /// </summary>
    public static LoadResult MeasureLoading(Action<string, double> progress, CancellationToken ct)
    {
        string dir = Path.Combine(Path.GetTempPath(), "ResetExplodeBench");
        string drive = Path.GetPathRoot(dir) ?? "";
        try
        {
            Directory.CreateDirectory(dir);
            string pack = Path.Combine(dir, "mapa.pak");

            // 1) Preparação (escrita) — não entra na nota.
            var block = new byte[4 << 20];
            new Random(7).NextBytes(block); // dados incompressíveis
            using (var fs = new FileStream(pack, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.WriteThrough))
                for (long w = 0; w < PackBytes && !ct.IsCancellationRequested; w += block.Length)
                {
                    fs.Write(block);
                    progress("Preparando arquivos de teste", w / (double)(PackBytes + (long)AssetCount * AssetBytes));
                }
            for (int i = 0; i < AssetCount && !ct.IsCancellationRequested; i++)
            {
                File.WriteAllBytes(Path.Combine(dir, AssetName(i)), block.AsSpan(0, AssetBytes).ToArray());
                if (i % 50 == 0) progress("Preparando arquivos de teste", (PackBytes + (double)i * AssetBytes) / (PackBytes + (long)AssetCount * AssetBytes));
            }
            ct.ThrowIfCancellationRequested();

            // 2) Leitura sequencial do pacote, sem cache (FILE_FLAG_NO_BUFFERING exige buffer alinhado).
            const int chunk = 4 << 20;
            double seqMBs, smallMBs, filesPerSec;
            unsafe
            {
                void* mem = NativeMemory.AlignedAlloc(chunk, 4096);
                try
                {
                    var buf = new Span<byte>(mem, chunk);
                    var sw = Stopwatch.StartNew();
                    using (var h = File.OpenHandle(pack, FileMode.Open, FileAccess.Read, FileShare.Read, (FileOptions)FILE_FLAG_NO_BUFFERING))
                        for (long off = 0; off < PackBytes && !ct.IsCancellationRequested; off += chunk)
                        {
                            RandomAccess.Read(h, buf, off);
                            progress("Lendo pacote do mapa", off / (double)PackBytes);
                        }
                    seqMBs = RateMBs(PackBytes, sw.Elapsed.TotalSeconds);

                    // 3) Muitos arquivos pequenos (texturas, sons, scripts): abrir + ler + fechar, com 8 threads
                    //    como as engines modernas. Antes, uma passada não medida: o antivírus escaneia cada arquivo
                    //    novo na 1ª abertura (~30x mais lento), coisa que já aconteceu com os arquivos de um jogo instalado.
                    progress("Antivírus verificando os arquivos novos", 0);
                    ReadAssets(dir, 8, ct);
                    sw.Restart();
                    progress("Lendo assets pequenos (8 threads)", 0.5);
                    ReadAssets(dir, 8, ct);
                    double secs = sw.Elapsed.TotalSeconds;
                    (double mapSeconds, smallMBs, filesPerSec) =
                        LoadingMetrics(PackBytes / 1048576.0, seqMBs, AssetCount, AssetBytes, secs);
                    ct.ThrowIfCancellationRequested();
                    return new LoadResult(seqMBs, smallMBs, filesPerSec, mapSeconds, drive);
                }
                finally { NativeMemory.AlignedFree(mem); }
            }
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
            catch (Exception ex) { AppLog.Warn("memoria", "Não foi possível apagar a pasta de teste do benchmark de memória.", ex); }
        }
    }

    private static unsafe void ReadAssets(string dir, int threads, CancellationToken ct)
    {
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
        {
            void* mem = NativeMemory.AlignedAlloc(AssetBytes, 4096);
            try
            {
                var buf = new Span<byte>(mem, AssetBytes);
                for (int i = t; i < AssetCount && !ct.IsCancellationRequested; i += threads)
                {
                    using var h = File.OpenHandle(Path.Combine(dir, AssetName(i)), FileMode.Open, FileAccess.Read,
                                                  FileShare.Read, (FileOptions)FILE_FLAG_NO_BUFFERING);
                    RandomAccess.Read(h, buf, 0);
                }
            }
            finally { NativeMemory.AlignedFree(mem); }
        });
    }

    // ---------------- Regras puras (testáveis sem medir) ----------------

    /// <summary>Cadeia de latência: permutação de Sattolo sobre linhas de 64 bytes = um único ciclo.</summary>
    internal static long[] BuildLatencyChain(int lines, int seed)
    {
        if (lines <= 0) return Array.Empty<long>();
        var next = new long[lines * 8];
        var order = new int[lines];
        for (int i = 0; i < lines; i++) order[i] = i;
        var rng = new Random(seed);
        for (int i = lines - 1; i > 0; i--) { int j = rng.Next(i); (order[i], order[j]) = (order[j], order[i]); }
        for (int i = 0; i < lines; i++) next[order[i] * 8] = order[(i + 1) % lines] * 8;
        return next;
    }

    internal static double LatencyNs(double elapsedMs, long executedSteps) =>
        executedSteps > 0 && elapsedMs > 0 && double.IsFinite(elapsedMs)
            ? elapsedMs * 1e6 / executedSteps : 0;

    /// <summary>Fatia da thread t cobrindo todos os elementos (o resto vai para as primeiras).</summary>
    internal static (int Start, int Length) Partition(int n, int threads, int t)
    {
        if (n <= 0 || threads <= 0 || t < 0 || t >= threads) return (0, 0);
        int per = n / threads, remainder = n % threads;
        int start = t * per + Math.Min(t, remainder);
        int length = per + (t < remainder ? 1 : 0);
        return (start, length);
    }

    internal static double BandwidthGBs(long bytes, double seconds, double multiplier = 1) =>
        bytes > 0 && seconds > 0 && double.IsFinite(seconds)
            ? multiplier * bytes / seconds / 1e9 : 0;

    internal static double RateMBs(long bytes, double seconds) =>
        bytes > 0 && seconds > 0 && double.IsFinite(seconds)
            ? bytes / 1048576.0 / seconds : 0;

    internal static string AssetName(int i) => $"asset{i:D4}.dat";

    /// <summary>Métricas do carregamento de mapa, sem divisão por zero.</summary>
    internal static (double MapSeconds, double SmallMBs, double FilesPerSec) LoadingMetrics(
        double packMB, double seqMBs, int assetCount, int assetBytes, double assetSeconds)
    {
        double packSeconds = seqMBs > 0 && double.IsFinite(seqMBs) ? packMB / seqMBs : 0;
        double secs = assetSeconds > 0 && double.IsFinite(assetSeconds) ? assetSeconds : 0;
        double smallMBs = secs > 0 ? (double)assetCount * assetBytes / 1048576.0 / secs : 0;
        double filesPerSec = secs > 0 ? assetCount / secs : 0;
        return (packSeconds + secs, smallMBs, filesPerSec);
    }
}
