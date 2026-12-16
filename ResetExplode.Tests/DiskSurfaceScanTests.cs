using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Verificação de superfície: planejamento de segmentos, tamanho de bloco,
/// progresso, velocidade, lentidão e fusão de faixas defeituosas, sem ler disco.
/// </summary>
public sealed class DiskSurfaceScanTests
{
    [Fact]
    public void ScanSectors_CancelarParaNaHoraPreservandoContadores()
    {
        using var cts = new CancellationTokenSource();
        int reads = 0;
        var r = DiskSurfaceScan.ScanSectors(DiskSurfaceScan.Block, s =>
        {
            reads++;
            if (reads == 2) { cts.Cancel(); return false; }
            return true;
        }, cts.Token);
        Assert.True(r.Cancelled);
        Assert.Equal(2, reads);
        Assert.Equal(DiskSurfaceScan.Sector, r.Scanned);
        Assert.Equal(1, r.BadSectors);
        Assert.Equal(new[] { (long)DiskSurfaceScan.Sector }, r.BadOffsets);
    }

    [Fact]
    public void ScanSectors_SemCancelar_VarreTudo()
    {
        var r = DiskSurfaceScan.ScanSectors(
            DiskSurfaceScan.Sector * 3, s => s != DiskSurfaceScan.Sector,
            CancellationToken.None);
        Assert.False(r.Cancelled);
        Assert.Equal(DiskSurfaceScan.Sector * 2L, r.Scanned);
        Assert.Equal(1, r.BadSectors);
    }

    private const long Segment = DiskSurfaceScan.Segment;

    [Fact]
    public void Segments_CompletoCobreTudo()
    {
        Assert.Empty(DiskSurfaceScan.Segments(0, full: true));
        Assert.Equal(new[] { (0L, 1L) }, DiskSurfaceScan.Segments(1, full: true));
        Assert.Equal(new[] { (0L, Segment) }, DiskSurfaceScan.Segments(Segment, full: true));
        Assert.Equal(new[] { (0L, Segment), (Segment, Segment + 1) },
                     DiskSurfaceScan.Segments(Segment + 1, full: true));
    }

    [Fact]
    public void Segments_RapidoLeUmDecimo()
    {
        var segments = DiskSurfaceScan.Segments(Segment * 10 + 1, full: false).ToList();
        Assert.Equal(new[] { (0L, Segment), (Segment * 10, Segment * 10 + 1) }, segments);
        // disco pequeno: o primeiro segmento já cobre tudo
        Assert.Equal(new[] { (0L, Segment / 2) }, DiskSurfaceScan.Segments(Segment / 2, full: false));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4095, 0)] // cauda menor que um setor não é lida
    [InlineData(4096, 4096)]
    [InlineData(5000, 4096)]
    [InlineData(100_000_000, 4 << 20)]
    public void BlockLength_TruncaParaSetor(long remaining, int expected) =>
        Assert.Equal(expected, DiskSurfaceScan.BlockLength(remaining));

    [Fact]
    public void ProgressFraction_LimitaAUm()
    {
        Assert.Equal(0.5, DiskSurfaceScan.ProgressFraction(500, 1000, full: true));
        Assert.Equal(1, DiskSurfaceScan.ProgressFraction(2000, 1000, full: true));
        Assert.Equal(0.5, DiskSurfaceScan.ProgressFraction(50, 1000, full: false));
        Assert.Equal(0, DiskSurfaceScan.ProgressFraction(0, 0, full: true));
    }

    [Fact]
    public void MegabytesPerSecond_SemDivisaoPorZero()
    {
        Assert.Equal(100, DiskSurfaceScan.MegabytesPerSecond(100L << 20, 1));
        Assert.Equal(1000, DiskSurfaceScan.MegabytesPerSecond(100L << 20, 0)); // denominador mínimo 0,1 s
        Assert.Equal(0, DiskSurfaceScan.MegabytesPerSecond(0, 5));
    }

    [Theory]
    [InlineData(699, false)]
    [InlineData(700, false)]
    [InlineData(701, true)]
    public void IsSlow_Limiar(double ms, bool expected) =>
        Assert.Equal(expected, DiskSurfaceScan.IsSlow(ms));

    [Fact]
    public void AddBadRange_FundeContiguasEParaEm500()
    {
        var bad = new List<(long, long)>();
        DiskSurfaceScan.AddBadRange(bad, 0, 4096);
        DiskSurfaceScan.AddBadRange(bad, 4096, 4096);
        DiskSurfaceScan.AddBadRange(bad, 16384, 4096);
        Assert.Equal(new[] { (0L, 8192L), (16384L, 4096L) }, bad);

        var many = new List<(long, long)>();
        for (int i = 0; i < 600; i++) DiskSurfaceScan.AddBadRange(many, i * 8192L, 4096);
        Assert.Equal(500, many.Count);
        // contígua à última ainda funde mesmo no teto
        DiskSurfaceScan.AddBadRange(many, 499 * 8192L + 4096, 4096);
        Assert.Equal(500, many.Count);
        Assert.Equal(8192, many[^1].Item2);
    }

    [Fact]
    public void ReadFully_LeituraCurtaRepeteAteCompletar()
    {
        var pedacos = new Queue<int>(new[] { 3, 2, 5 });
        byte[] buffer = new byte[10];
        int lidos = DiskSurfaceScan.ReadFully(destino =>
        {
            int n = Math.Min(pedacos.Dequeue(), destino.Length);
            destino[..n].Fill(7);
            return n;
        }, buffer);
        Assert.Equal(10, lidos);
        Assert.All(buffer, b => Assert.Equal(7, b));
    }

    [Fact]
    public void ReadFully_FimDaFonteDevolveSoOQueLeu()
    {
        var pedacos = new Queue<int>(new[] { 4, 0 });
        int lidos = DiskSurfaceScan.ReadFully(
            destino => Math.Min(pedacos.Dequeue(), destino.Length), new byte[10]);
        Assert.Equal(4, lidos);
    }
}
