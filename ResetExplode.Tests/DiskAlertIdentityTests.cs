using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ALERTA-DISCO-IDENTIDADE (item 13 da rodada 2 do Codex): a
/// deduplicação do alerta de disco crítico era só pelo título
/// (modelo). Dois discos físicos do mesmo modelo: o segundo nunca
/// ganhava registro próprio — nem na mesma passada, nem em 24 h.
/// A identidade que separa os registros é o índice físico do disco;
/// o número de série nunca entra no evento.
/// </summary>
public sealed class DiskAlertIdentityTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static DiskHealthCard Card(int index, string serial) => new()
    {
        Index = index,
        Title = "SSD X",
        Serial = serial,
        Verdict = DiskVerdict.Critical,
        Reasons = "Setores realocados.",
    };

    private static HistoryEvent Ev(string title, DateTimeOffset when) => new(
        "1", when, "diagnostico", title, "resumo", "erro",
        new Dictionary<string, double>());

    [Fact]
    public void DoisDiscosDoMesmoModelo_RegistramSeparados()
    {
        var recorded = new List<(string, string)>();
        int n = DiskAlerts.RecordCritical(
            new[] { Card(0, "SERIE-UM"), Card(1, "SERIE-DOIS") },
            Array.Empty<HistoryEvent>(), Now, (t, s) => recorded.Add((t, s)));

        Assert.Equal(2, n);
        Assert.NotEqual(recorded[0].Item1, recorded[1].Item1);
        Assert.DoesNotContain("SERIE", recorded[0].Item1 + recorded[0].Item2);
        Assert.DoesNotContain("SERIE", recorded[1].Item1 + recorded[1].Item2);
    }

    [Fact]
    public void MesmoDiscoDuasVezesNaMesmaPassada_UmRegistroSo()
    {
        var recorded = new List<(string, string)>();
        int n = DiskAlerts.RecordCritical(
            new[] { Card(1, "SERIE-UM"), Card(1, "SERIE-UM") },
            Array.Empty<HistoryEvent>(), Now, (t, s) => recorded.Add((t, s)));

        Assert.Equal(1, n);
    }

    [Fact]
    public void JanelaDe24Horas_EhPorDiscoNaoPorModelo()
    {
        // Passada 1: os dois discos registram; guardo os títulos reais.
        var first = new List<(string, string)>();
        DiskAlerts.RecordCritical(
            new[] { Card(0, "SERIE-UM"), Card(1, "SERIE-DOIS") },
            Array.Empty<HistoryEvent>(), Now, (t, s) => first.Add((t, s)));
        Assert.Equal(2, first.Count);

        // 2 h depois, com os dois eventos no histórico: nenhum repete.
        var both = new[] { Ev(first[0].Item1, Now.AddHours(-2)), Ev(first[1].Item1, Now.AddHours(-2)) };
        var second = new List<(string, string)>();
        Assert.Equal(0, DiskAlerts.RecordCritical(
            new[] { Card(0, "SERIE-UM"), Card(1, "SERIE-DOIS") },
            both, Now, (t, s) => second.Add((t, s))));

        // Só o evento do disco 0 no histórico: o disco 1 registra o dele.
        var third = new List<(string, string)>();
        Assert.Equal(1, DiskAlerts.RecordCritical(
            new[] { Card(0, "SERIE-UM"), Card(1, "SERIE-DOIS") },
            new[] { Ev(first[0].Item1, Now.AddHours(-2)) }, Now,
            (t, s) => third.Add((t, s))));
        Assert.Equal(first[1].Item1, third[0].Item1);
    }
}
