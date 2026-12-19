using Xunit;

namespace ResetExplode.Tests;

/// <summary>Tendência de saúde: janelas de 7 dias, sem base inventada.</summary>
public sealed class HealthTrendTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static HistoryEvent Event(double daysAgo, string severity = "aviso",
        string category = "diagnostico") => new(
        Guid.NewGuid().ToString("N"), Now.AddDays(-daysAgo), category,
        "Evento", "Resumo", severity, new Dictionary<string, double>());

    [Fact]
    public void SemRegistros_NaoAfirmaTendencia()
    {
        HealthTrendResult trend = HealthTrend.Build(Array.Empty<HistoryEvent>(), Now);
        Assert.Equal("sem registros", trend.Direction);
        Assert.Equal(0, trend.RecentProblems);
    }

    [Fact]
    public void SoSemanaRecente_SemBaseAnterior()
    {
        var events = new[] { Event(1), Event(2, "erro") };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("sem base anterior", trend.Direction);
        Assert.Equal(2, trend.RecentProblems);
        Assert.Equal(1, trend.RecentErrors);
        Assert.Equal(0, trend.PreviousProblems);
    }

    [Fact]
    public void MelhorandoPiorandoEstavel()
    {
        var improving = new[] { Event(1), Event(8), Event(9), Event(10, "erro") };
        Assert.Equal("melhorando", HealthTrend.Build(improving, Now).Direction);

        var worsening = new[] { Event(1), Event(2), Event(3), Event(8) };
        HealthTrendResult trend = HealthTrend.Build(worsening, Now);
        Assert.Equal("piorando", trend.Direction);
        Assert.Equal(3, trend.RecentProblems);
        Assert.Equal(1, trend.PreviousProblems);

        var stable = new[] { Event(1), Event(8) };
        Assert.Equal("estável", HealthTrend.Build(stable, Now).Direction);
    }

    [Fact]
    public void ForaDaJanelaEFuturoNaoContam()
    {
        var events = new[]
        {
            Event(15), Event(30, "erro"),
            new HistoryEvent("f", Now.AddHours(2), "diagnostico", "Futuro", "x",
                "erro", new Dictionary<string, double>()),
            Event(1, "info"),
            Event(1, "erro", "benchmark"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("sem registros", trend.Direction);
    }

    // ---------------------------------------------------------------
    // F11.2: menos problemas com menos diagnósticos registrados não
    // é melhora — pode ser só menos observação. Evento "info" de
    // diagnóstico (ex.: sessão de sensores gravada) é a observação.
    // ---------------------------------------------------------------

    [Fact]
    public void MenosProblemasComMenosDiagnosticos_NaoAfirmaMelhora()
    {
        // Regressão do F11.2: problemas caem de 3 para 1, mas os
        // diagnósticos sem problema também caem de 3 para 1. Sem a
        // correção, a direção era "melhorando".
        var events = new[]
        {
            Event(1), Event(1, "info"),
            Event(8), Event(9), Event(10, "erro"),
            Event(8, "info"), Event(9, "info"), Event(10, "info"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal(1, trend.RecentProblems);
        Assert.Equal(3, trend.PreviousProblems);
        Assert.Equal("inconclusivo", trend.Direction);
        Assert.NotEqual("melhorando", trend.Direction);
    }

    [Fact]
    public void ProblemasZeradosComObservacaoMenor_NaoAfirmaMelhora()
    {
        // Borda: problema some por completo, mas a semana recente
        // quase não teve diagnóstico registrado (1 contra 4).
        var events = new[]
        {
            Event(2, "info"),
            Event(8), Event(9),
            Event(8, "info"), Event(9, "info"), Event(10, "info"), Event(11, "info"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal(0, trend.RecentProblems);
        Assert.Equal(2, trend.PreviousProblems);
        Assert.Equal("inconclusivo", trend.Direction);
    }

    [Fact]
    public void MenosProblemasComDiagnosticosMantidos_AfirmaMelhora()
    {
        // Contrato: observação igual nas duas janelas (2 e 2) e
        // problemas caindo de 3 para 1 — aí sim é "melhorando".
        var events = new[]
        {
            Event(1), Event(1, "info"), Event(2, "info"),
            Event(8), Event(9), Event(10, "erro"),
            Event(8, "info"), Event(9, "info"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("melhorando", trend.Direction);
    }

    [Fact]
    public void MenosProblemasComMaisDiagnosticos_AfirmaMelhora()
    {
        // Contrato: observação até subiu (1 para 4) e problemas
        // caíram de 2 para 1 — melhora com observação maior vale.
        var events = new[]
        {
            Event(1), Event(1, "info"), Event(2, "info"), Event(3, "info"), Event(4, "info"),
            Event(8), Event(9), Event(8, "info"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("melhorando", trend.Direction);
    }

    [Fact]
    public void MenosProblemasSemObservacaoNasDuasSemanas_AfirmaMelhora()
    {
        // Borda degenerada: nenhum diagnóstico sem problema em
        // nenhuma janela (0 contra 0, observação não caiu) — o
        // comportamento anterior se preserva.
        var events = new[] { Event(1), Event(8), Event(9), Event(10, "erro") };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("melhorando", trend.Direction);
    }

    [Fact]
    public void ObservacaoDeOutraCategoriaNaoConta()
    {
        // Borda: evento "info" de OUTRA categoria (sistema) não é
        // diagnóstico e não pode virar observação que bloqueia a
        // melhora: observação de diagnóstico é 0 nas duas janelas.
        var events = new[]
        {
            Event(1), Event(1, "info", "sistema"), Event(2, "info", "sistema"),
            Event(8), Event(9), Event(10, "erro"),
            Event(8, "info", "sistema"), Event(9, "info", "sistema"), Event(10, "info", "sistema"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("melhorando", trend.Direction);
    }

    [Fact]
    public void FronteiraDeSeteDias_VaiParaSemanaRecente()
    {
        var events = new[] { Event(7), Event(14) };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal(1, trend.RecentProblems);
        Assert.Equal(1, trend.PreviousProblems);
        Assert.Equal("estável", trend.Direction);
    }
}

