using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ResetExplode;

public sealed record SurfaceScanResult(string Drive, bool Full, long ScannedBytes, long TotalBytes, long BadSectors,
                                       int SlowReads, double AvgMBs, List<(long Offset, long Length)> BadRanges, bool Cancelled);

/// <summary>
/// Teste de setores defeituosos (bad blocks) SOMENTE LEITURA: lê o volume inteiro (ou uma amostra) direto do disco,
/// sem cache do Windows, e anota onde a leitura falha ou fica muito lenta. Não grava nada, então é seguro em disco com dados.
/// Um setor que falha na leitura é um sinal sério de defeito; leituras muito lentas costumam indicar setores em desgaste.
/// </summary>
public static class DiskSurfaceScan
{
    private const uint GENERIC_READ = 0x80000000;
    private const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2;
    private const uint OPEN_EXISTING = 3;
    private const uint FILE_FLAG_NO_BUFFERING = 0x20000000, FILE_FLAG_SEQUENTIAL_SCAN = 0x08000000;
    internal const int Block = 4 << 20;        // leitura em blocos de 4 MB
    internal const int Sector = 4096;          // varredura fina de um bloco com erro
    internal const double SlowMs = 700;        // um bloco de 4 MB que demora mais que isso é suspeito
    internal const long Segment = 256L << 20;  // no modo rápido: lê 256 MB e pula 9 segmentos

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);


    /// <summary>Segmentos lidos: no modo completo todos; no rápido, 256 MB a cada 2,5 GB.</summary>
    internal static IEnumerable<(long Start, long End)> Segments(long total, bool full)
    {
        long step = full ? Segment : Segment * 10;
        for (long start = 0; start < total; start += step)
            yield return (start, Math.Min(total, start + Segment));
    }

    /// <summary>Tamanho do próximo bloco, truncado a múltiplo do setor (cauda menor que um setor não é lida).</summary>
    internal static int BlockLength(long remaining) => (int)Math.Min(Block, remaining / Sector * Sector);

    /// <summary>Fração do progresso (denominador do modo rápido é um décimo do total), limitada a 1.</summary>
    internal static double ProgressFraction(long scanned, long total, bool full) =>
        Math.Min(1, scanned / (double)Math.Max(1, full ? total : total / 10));

    internal static double MegabytesPerSecond(long scanned, double seconds) =>
        scanned / 1048576.0 / Math.Max(0.1, seconds);

    internal static bool IsSlow(double milliseconds) => milliseconds > SlowMs;

    internal delegate int SpanReader(Span<byte> buffer);

    /// <summary>Lê até completar o buffer ou acabar a fonte. Leitura curta
    /// (fim de volume/erro parcial) devolve só os bytes reais: antes o
    /// retorno era descartado e "lido" inflava, mascarando setor ruim.</summary>
    internal static int ReadFully(SpanReader read, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = read(buffer[total..]);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    private static int ReadFully(SafeFileHandle handle, Span<byte> buffer, long offset)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = RandomAccess.Read(handle, buffer[total..], offset + total);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    /// <summary>Anota faixa defeituosa fundindo com a anterior se contígua; no máximo 500 faixas guardadas.</summary>
    internal static void AddBadRange(List<(long, long)> bad, long pos, long length)
    {
        if (bad.Count > 0 && bad[^1].Item1 + bad[^1].Item2 == pos) bad[^1] = (bad[^1].Item1, bad[^1].Item2 + length);
        else if (bad.Count < 500) bad.Add((pos, length));
    }

    /// <summary>
    /// Varredura fina de um bloco com erro, setor a setor, com
    /// cancelamento conferido a cada setor. Leitor devolve falso (ou
    /// lança IOException) no setor defeituoso.
    /// </summary>
    internal static (long Scanned, long BadSectors, List<long> BadOffsets, bool Cancelled)
        ScanSectors(int want, Func<int, bool> readSector, CancellationToken ct)
    {
        long scanned = 0, badSectors = 0;
        var badOffsets = new List<long>();
        for (int s = 0; s < want; s += Sector)
        {
            if (ct.IsCancellationRequested)
                return (scanned, badSectors, badOffsets, true);
            try
            {
                if (!readSector(s)) throw new IOException("Leitura curta do setor.");
                scanned += Sector;
            }
            catch (IOException)
            {
                badSectors++;
                badOffsets.Add(s);
            }
        }
        return (scanned, badSectors, badOffsets, false);
    }

    /// <summary>Unidades fixas e removíveis prontas para a verificação.</summary>
    public static List<(string Root, string Text)> Drives() => DiskBench.Drives();

    public static unsafe SurfaceScanResult Run(string driveRoot, bool full, Action<string, double> progress, CancellationToken ct)
    {
        var di = new DriveInfo(driveRoot);
        long total = di.TotalSize;
        string letter = driveRoot.TrimEnd('\\');
        using var h = CreateFileW(@"\\.\" + letter, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING,
                                  FILE_FLAG_NO_BUFFERING | FILE_FLAG_SEQUENTIAL_SCAN, IntPtr.Zero);
        if (h.IsInvalid)
            throw new IOException($"Não foi possível abrir {letter} para leitura (erro {Marshal.GetLastWin32Error()}). Execute o programa como administrador.");

        void* mem = NativeMemory.AlignedAlloc((nuint)Block, 4096);
        var bad = new List<(long, long)>();
        long badSectors = 0, scanned = 0;
        int slow = 0;
        var clock = Stopwatch.StartNew();
        bool cancelled = false;
        try
        {
            var buf = new Span<byte>(mem, Block);
            foreach (var (segStart, segEnd) in Segments(total, full))
            {
                if (cancelled) break;
                for (long off = segStart; off < segEnd; off += Block)
                {
                    if (ct.IsCancellationRequested) { cancelled = true; break; }
                    int want = BlockLength(segEnd - off);
                    if (want <= 0) break;
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        if (ReadFully(h, buf[..want], off) < want)
                            throw new IOException("Leitura curta do volume.");
                        scanned += want;
                    }
                    catch (IOException)
                    {
                        // Bloco com erro: lê setor a setor para achar
                        // onde está o defeito. Cancelar vale também
                        // aqui: num disco falhando cada leitura pode
                        // demorar, e 1.024 setores sem checar prendiam
                        // o PARAR justamente no pior caso.
                        var fine = ScanSectors(want,
                            s => ReadFully(h, new Span<byte>(mem, Sector), off + s) >= Sector,
                            ct);
                        scanned += fine.Scanned;
                        badSectors += fine.BadSectors;
                        foreach (long badAt in fine.BadOffsets)
                            AddBadRange(bad, off + badAt, Sector);
                        if (fine.Cancelled) cancelled = true;
                    }
                    if (cancelled) break;
                    if (IsSlow(sw.Elapsed.TotalMilliseconds)) slow++;
                    double done = ProgressFraction(scanned, total, full);
                    double mbs = MegabytesPerSecond(scanned, clock.Elapsed.TotalSeconds);
                    progress($"Lendo {letter} · {off / 1073741824.0:0.0} de {total / 1073741824.0:0.0} GB · {mbs:0} MB/s · {PluralText.Count(badSectors, "setor ruim", "setores ruins")} · {PluralText.Count(slow, "leitura lenta", "leituras lentas")}",
                             done);
                }
            }
        }
        finally { NativeMemory.AlignedFree(mem); }

        double avg = MegabytesPerSecond(scanned, clock.Elapsed.TotalSeconds);
        return new SurfaceScanResult(driveRoot, full, scanned, total, badSectors, slow, avg, bad, cancelled);
    }
}

