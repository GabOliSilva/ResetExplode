using Xunit;

namespace ResetExplode.Tests;

/// <summary>Plano do render de CPU do RESET BENCH.</summary>
public sealed class BenchCpuRulesTests
{
    [Fact]
    public void Modos()
    {
        var both = BenchCpuRules.PlanFor(null, null);
        Assert.True(both.RunMulti);
        Assert.True(both.RunSingle);
        Assert.False(both.Sustained);
        Assert.Equal(TimeSpan.Zero, both.MinDuration);

        var mt = BenchCpuRules.PlanFor("mt", null);
        Assert.True(mt.RunMulti);
        Assert.False(mt.RunSingle);

        var st = BenchCpuRules.PlanFor("st", null);
        Assert.False(st.RunMulti);
        Assert.True(st.RunSingle);

        var explicitBoth = BenchCpuRules.PlanFor("both", null);
        Assert.True(explicitBoth.RunMulti && explicitBoth.RunSingle);
    }

    [Fact]
    public void ModoDesconhecido_NaoRodaFase()
    {
        // Comportamento atual preservado, inclusive caixa diferente.
        var unknown = BenchCpuRules.PlanFor("MT", null);
        Assert.False(unknown.RunMulti);
        Assert.False(unknown.RunSingle);
        Assert.False(BenchCpuRules.PlanFor("", null).RunMulti);
    }

    [Fact]
    public void Sustentado_SoTagDezExata()
    {
        var sustained = BenchCpuRules.PlanFor("both", "10");
        Assert.True(sustained.Sustained);
        Assert.Equal(TimeSpan.FromMinutes(10), sustained.MinDuration);
        Assert.False(BenchCpuRules.PlanFor("both", "1").Sustained);
        Assert.False(BenchCpuRules.PlanFor("both", " 10").Sustained);
        Assert.False(BenchCpuRules.PlanFor("both", null).Sustained);
    }

    [Fact]
    public void Trim_MantemMaisRecentes()
    {
        var runs = Enumerable.Range(0, 12).ToList();
        BenchCpuRules.Trim(runs);
        Assert.Equal(Enumerable.Range(0, 10), runs);

        var exact = Enumerable.Range(0, 10).ToList();
        BenchCpuRules.Trim(exact);
        Assert.Equal(10, exact.Count);

        var small = new List<int> { 1, 2 };
        BenchCpuRules.Trim(small, keep: 5);
        Assert.Equal(new[] { 1, 2 }, small);
    }
}
