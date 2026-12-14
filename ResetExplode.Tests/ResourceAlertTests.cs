using Xunit;

namespace ResetExplode.Tests;

/// <summary>Alertas de recurso: RAM sustentada e disco quase cheio, sem spam.</summary>
public sealed class ResourceAlertTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);
    private const long Gb = 1024L * 1024 * 1024;

    [Fact]
    public void Ram_SoAvisaAposSustentacao()
    {
        var tracker = new ResourceAlertTracker();
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0)); // 93,75%
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddSeconds(59)));
        ResourceAlert? alert = tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddSeconds(60));
        Assert.NotNull(alert);
        Assert.Equal("ram", alert!.Kind);
        Assert.Contains("RAM", alert.Text);
        // Mesmo episódio não repete.
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(5)));
    }

    [Fact]
    public void Ram_AlivioReiniciaContagemERearma()
    {
        var tracker = new ResourceAlertTracker();
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0));
        // 87,5%: abaixo do limiar, acima do rearme — contagem zera.
        Assert.Null(tracker.EvaluateRam(16 * Gb, 2 * Gb, T0.AddSeconds(30)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddSeconds(40)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddSeconds(90)));
        Assert.NotNull(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddSeconds(100)));
        // Rearme abaixo de 85% libera novo episódio, mas o cooldown segura.
        Assert.Null(tracker.EvaluateRam(16 * Gb, 4 * Gb, T0.AddMinutes(3)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(4)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(6)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 4 * Gb, T0.AddMinutes(31)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(32)));
        Assert.NotNull(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(33)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(16, 17)]
    [InlineData(16, -1)]
    public void Ram_LeituraImplausivelNaoAvisa(long total, long available)
    {
        var tracker = new ResourceAlertTracker();
        Assert.Null(tracker.EvaluateRam(total * Gb, available * Gb, T0));
        Assert.Null(tracker.EvaluateRam(total * Gb, available * Gb, T0.AddMinutes(10)));
    }

    [Fact]
    public void Disco_CriticoPorPercentualOuPorBytes()
    {
        var tracker = new ResourceAlertTracker();
        var disks = new[]
        {
            new DiskSpaceSnapshot("C:", 500 * Gb, 20 * Gb, Removable: false), // 4%
            new DiskSpaceSnapshot("D:", 2000 * Gb, 1 * Gb, Removable: false), // 0,05% e <2 GB
            new DiskSpaceSnapshot("E:", 100 * Gb, 50 * Gb, Removable: false), // saudável
        };
        IReadOnlyList<ResourceAlert> alerts = tracker.EvaluateDisks(disks, T0);
        Assert.Equal(2, alerts.Count);
        Assert.All(alerts, a => Assert.Equal("disco", a.Kind));
        Assert.Contains(alerts, a => a.Title.Contains("C:"));
        // Mesmo episódio não repete.
        Assert.Empty(tracker.EvaluateDisks(disks, T0.AddHours(1)));
    }

    [Fact]
    public void Disco_RemovivelEInvalidoNuncaAlertam()
    {
        var tracker = new ResourceAlertTracker();
        var disks = new[]
        {
            new DiskSpaceSnapshot("F:", 32 * Gb, 0, Removable: true),
            new DiskSpaceSnapshot("G:", 0, 0, Removable: false),
            new DiskSpaceSnapshot("H:", 100 * Gb, 101 * Gb, Removable: false),
            new DiskSpaceSnapshot("??", 100 * Gb, 0, Removable: false),
            new DiskSpaceSnapshot("", 100 * Gb, 0, Removable: false),
        };
        Assert.Empty(tracker.EvaluateDisks(disks, T0));
    }

    [Fact]
    public void Disco_RearmaSoComFolgaECooldownDiario()
    {
        var tracker = new ResourceAlertTracker();
        DiskSpaceSnapshot[] Critical() => new[]
            { new DiskSpaceSnapshot("C:", 500 * Gb, 10 * Gb, Removable: false) };
        Assert.Single(tracker.EvaluateDisks(Critical(), T0));
        // 6% livres: saiu do crítico, mas ainda não rearmou.
        Assert.Empty(tracker.EvaluateDisks(
            new[] { new DiskSpaceSnapshot("C:", 500 * Gb, 30 * Gb, Removable: false) },
            T0.AddHours(2)));
        Assert.Empty(tracker.EvaluateDisks(Critical(), T0.AddHours(3)));
        // 20% livres rearma; voltar ao crítico no mesmo dia esbarra no cooldown.
        Assert.Empty(tracker.EvaluateDisks(
            new[] { new DiskSpaceSnapshot("C:", 500 * Gb, 100 * Gb, Removable: false) },
            T0.AddHours(4)));
        Assert.Empty(tracker.EvaluateDisks(Critical(), T0.AddHours(5)));
        Assert.Single(tracker.EvaluateDisks(Critical(), T0.AddHours(25)));
    }

    [Theory]
    [InlineData("c", "C:")]
    [InlineData("C:", "C:")]
    [InlineData(" d:\\ ", "D:")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("1:", "")]
    public void Letra_Normalizada(string? input, string expected) =>
        Assert.Equal(expected, ResourceAlertTracker.NormalizeLetter(input));

    [Fact]
    public void Reset_ZeraEpisodios()
    {
        var tracker = new ResourceAlertTracker();
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0));
        tracker.Reset();
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(2)));
        Assert.Null(tracker.EvaluateRam(16 * Gb, 1 * Gb, T0.AddMinutes(2).AddSeconds(59)));
    }
}
