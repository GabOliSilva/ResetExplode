using Xunit;

namespace ResetExplode.Tests;

public sealed class DiskAlertTests
{
    private static DiskHealthCard Card(DiskVerdict v, string title = "SSD X") => new()
    {
        Title = title, Verdict = v, Reasons = "Setores realocados.", Serial = "SERIE-SECRETA",
    };

    private static HistoryEvent Ev(string title, DateTimeOffset when) => new(
        "1", when, "diagnostico", title, "resumo", "erro", new Dictionary<string, double>());

    [Fact]
    public void Critico_RegistraUmaVezPorDiaSemSerial()
    {
        var now = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var recorded = new List<(string, string)>();
        int n = DiskAlerts.RecordCritical(
            new[] { Card(DiskVerdict.Critical), Card(DiskVerdict.Critical), Card(DiskVerdict.Warning, "HD Y") },
            Array.Empty<HistoryEvent>(), now, (t, s) => recorded.Add((t, s)));
        Assert.Equal(1, n);
        Assert.Equal("Disco crítico: SSD X", recorded[0].Item1);
        Assert.DoesNotContain("SERIE-SECRETA", recorded[0].Item1 + recorded[0].Item2);
        Assert.Contains("backup", recorded[0].Item2);

        // Já registrado há 2 h: não repete. Há 25 h: registra de novo.
        Assert.False(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddHours(-2)) }, "SSD X", now));
        Assert.True(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddHours(-25)) }, "SSD X", now));
        // Outro disco não é bloqueado pelo registro deste.
        Assert.True(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddHours(-2)) }, "HD Y", now));
    }

    [Fact]
    public void ShouldRecord_FronteirasDaJanelaDe24Horas()
    {
        var now = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        // Exatamente 24 h atrás ainda está dentro da janela: não repete.
        Assert.False(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddHours(-24)) }, "SSD X", now));
        // Um segundo antes da janela: registra de novo.
        Assert.True(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddHours(-24).AddSeconds(-1)) }, "SSD X", now));
        // Até 5 min no futuro (relógio adiantado) ainda conta como registrado.
        Assert.False(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddMinutes(5)) }, "SSD X", now));
        Assert.True(DiskAlerts.ShouldRecord(
            new[] { Ev("Disco crítico: SSD X", now.AddMinutes(5).AddSeconds(1)) }, "SSD X", now));
        // A caixa do título não muda o casamento.
        Assert.False(DiskAlerts.ShouldRecord(
            new[] { Ev("DISCO CRÍTICO: ssd x", now.AddHours(-1)) }, "SSD X", now));
    }

    [Fact]
    public void TitleFor_TituloAusenteNaoQuebra()
    {
        Assert.Equal("Disco crítico: disco sem nome", DiskAlerts.TitleFor(null));
        Assert.Equal("Disco crítico: disco sem nome", DiskAlerts.TitleFor("  "));
        Assert.Equal("Disco crítico: SSD X", DiskAlerts.TitleFor(" SSD X "));
    }
}
