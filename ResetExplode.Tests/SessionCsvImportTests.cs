using Xunit;

namespace ResetExplode.Tests;

public sealed class SessionCsvImportTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 2, 0, 0, TimeSpan.FromHours(-3));

    private static string Exported()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        for (int i = 0; i < 60; i++)
            recorder.Add(new SensorSample(
                T0.AddSeconds(i), 55, 65, 30, 90, 40, 120));
        recorder.Mark("=1+1", T0.AddSeconds(30));
        recorder.Stop(T0.AddSeconds(60));
        return recorder.ToCsv();
    }

    [Fact]
    public void IdaEVolta_PreservaAmostrasEMarcadorNeutralizado()
    {
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(Exported()));
        Assert.Equal(60, imported.Samples.Count);
        Assert.Equal(90, imported.Samples[0].GpuLoad);
        Assert.Single(imported.Markers);
        Assert.Equal(0, imported.IgnoredLines);
    }

    [Fact]
    public void CabecalhoDiferenteOuVazio_Recusado()
    {
        Assert.Null(SessionCsvImport.Parse(null));
        Assert.Null(SessionCsvImport.Parse("a;b;c\n1;2;3"));
        Assert.Null(SessionCsvImport.Parse(SessionCsvImport.Header + "\n"));
    }

    [Fact]
    public void LinhaInvalidaEImplausivel_ContadaEAusencia()
    {
        string csv = SessionCsvImport.Header + "\n" +
            "2026-12-14T02:00:00-03:00;9999;65;30;90;40;120;\n" +
            "lixo\n" +
            "2026-12-14T02:00:01-03:00;55;65;30;90;40;120;\n";
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(csv));
        Assert.Equal(2, imported.Samples.Count);
        Assert.Null(imported.Samples[0].CpuTemperature);
        Assert.Equal(1, imported.IgnoredLines);
    }

    [Fact]
    public void LinhaSoComLixo_NaoViraAmostraEMarcadorSobrevive()
    {
        // "abc" na temperatura não é leitura: a linha não vira amostra
        // vazia, o marcador da mesma linha é preservado e a linha com
        // leitura válida + marcador gera os dois.
        string csv = SessionCsvImport.Header + "\n" +
            "2026-12-14T02:00:00-03:00;abc;;;;;;[travamento] travou\n" +
            "2026-12-14T02:00:01-03:00;55;65;30;90;40;120;[travamento] de novo\n" +
            "2026-12-14T02:00:02-03:00;xyz;;;;;;\n";
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(csv));
        Assert.Single(imported.Samples);
        Assert.Equal(2, imported.Markers.Count);
        Assert.Equal(1, imported.IgnoredLines);
        // Só lixo + marcador, sem nenhuma amostra: recusado inteiro,
        // não "1 amostra" vazia.
        Assert.Null(SessionCsvImport.Parse(SessionCsvImport.Header + "\n" +
            "2026-12-14T02:00:00-03:00;abc;;;;;;[travamento] travou\n"));
    }

    [Fact]
    public void Comparacao_MostraOsDoisLadosERessalva()
    {
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(Exported()));
        string text = SessionCsvImport.Compare(
            imported.Samples, imported.Samples);
        Assert.Contains("Antes:", text);
        Assert.Contains("Depois:", text);
        Assert.Contains("Ressalva:", text);
        Assert.DoesNotContain("Marcadores por tipo", text);
    }

    [Fact]
    public void ComparacaoComMarcadores_MostraTiposDosDoisLados()
    {
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(Exported()));
        var markers = new[]
        {
            new SessionMarker(imported.Samples[30].At, "travou",
                SessionMarkerKind.Travamento),
        };
        string text = SessionCsvImport.Compare(
            imported.Samples, imported.Samples, markers, markers);
        Assert.Contains("Antes — Marcadores por tipo: Travamento: 1", text);
        Assert.Contains("Depois — Marcadores por tipo: Travamento: 1", text);
        Assert.Contains("Ressalva:", text);
    }

    [Fact]
    public void Parse_ToleranciaDeFuturo_UsaInstanteInjetado()
    {
        // Âncora fixa em 2030: com o relógio real (2026), as DUAS linhas
        // seriam futuras e ignoradas; com o instante injetado, a de
        // +5 min exatos entra e a de +5 min e 1 s é ignorada — a borda
        // da tolerância só é provável com o relógio injetado (P-44).
        var agoraFixo = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        string csv = SessionCsvImport.Header + "\n" +
            "2030-01-01T00:05:00+00:00;55;65;30;90;40;120;\n" +
            "2030-01-01T00:05:01+00:00;55;65;30;90;40;120;\n";
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(csv, agoraFixo));
        Assert.Single(imported.Samples);
        Assert.Equal(1, imported.IgnoredLines);
    }

    [Fact]
    public void Parse_DataExtremaEhIgnoradaSemDerrubarComparacao()
    {
        string csv = SessionCsvImport.Header + "\n" +
            "0001-01-01T00:00:30+00:00;55;65;30;90;40;120;\n" +
            "9999-12-31T23:59:59+00:00;;;;;;;travou\n" +
            "2026-12-14T02:00:00-03:00;55;65;30;90;40;120;\n" +
            "2026-12-14T02:00:01-03:00;56;66;31;91;41;121;\n";
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(csv));
        Assert.Equal(2, imported.Samples.Count);
        Assert.Empty(imported.Markers);
        Assert.Equal(2, imported.IgnoredLines);
        string text = SessionCsvImport.Compare(imported.Samples, imported.Samples);
        Assert.Contains("Antes:", text);
    }
}
