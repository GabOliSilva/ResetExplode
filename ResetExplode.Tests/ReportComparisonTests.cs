using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Comparar com o relatório de outro PC sem mesclar no histórico: o arquivo
/// importado é tratado como hostil (teto, esquema, privacidade) e só chave
/// igual dos dois lados ganha variação.
/// </summary>
public sealed class ReportComparisonTests
{
    private static string Relatorio(string comparacoes) =>
        $$"""
        { "esquema": 1, "gerado_em": "2026-12-13T10:00:00",
          "versao_do_programa": "0.17.0", "comparacoes": [ {{comparacoes}} ] }
        """;

    private static MetricComparison Local(string key, double current, bool lower = false) =>
        new(key, key, current, current, current, 1, DateTimeOffset.UnixEpoch, lower);

    [Fact]
    public void Parse_RelatorioValido_LeMetricas()
    {
        var report = ReportComparison.Parse(Relatorio(
            """{ "chave": "bench:cpu-multi", "titulo": "CPU multi", "atual": 1200.5, "menor_e_melhor": false }"""),
            out string error);
        Assert.Equal("", error);
        Assert.NotNull(report);
        Assert.Equal("0.17.0", report!.AppVersion);
        var metric = Assert.Single(report.Metrics);
        Assert.Equal(1200.5, metric.Value);
        Assert.False(metric.LowerIsBetter);
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("""{ "esquema": 2, "comparacoes": [] }""")]
    [InlineData("""{ "comparacoes": [] }""")]
    [InlineData("""{ "esquema": 1 }""")]
    [InlineData("""{ "esquema": 1, "comparacoes": [ { "chave": "x", "titulo": "X", "atual": "dez" } ] }""")]
    public void Parse_Invalido_RecusaComMotivo(string json)
    {
        Assert.Null(ReportComparison.Parse(json, out string error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Parse_Gigante_Recusa()
    {
        string json = Relatorio("") + new string(' ', ReportComparison.MaxJsonChars);
        Assert.Null(ReportComparison.Parse(json, out string error));
        Assert.Contains("grande", error);
    }

    [Fact]
    public void Parse_DescartaSensivelInfinitoERepetida()
    {
        var report = ReportComparison.Parse(Relatorio("""
            { "chave": "ok", "titulo": "OK", "atual": 10 },
            { "chave": "ok", "titulo": "OK de novo", "atual": 99 },
            { "chave": "mac", "titulo": "AA:BB:CC:DD:EE:FF", "atual": 1 },
            { "chave": "serial", "titulo": "Número de série", "atual": 1 },
            { "chave": "inf", "titulo": "Infinito", "atual": 1e999 }
            """), out _);
        Assert.NotNull(report);
        var metric = Assert.Single(report!.Metrics);
        Assert.Equal("ok", metric.Key);
        Assert.Equal(10, metric.Value);
    }

    [Fact]
    public void Compare_MaiorEMelhorEOutroMaior_OutroMelhor()
    {
        var other = ReportComparison.Parse(Relatorio(
            """{ "chave": "bench:cpu-multi", "titulo": "CPU", "atual": 1200 }"""), out _)!;
        var rows = ReportComparison.Compare(new[] { Local("bench:cpu-multi", 1000) }, other);
        var row = Assert.Single(rows);
        Assert.Equal(20, row.DeltaPercent!.Value, 6);
        Assert.Equal("outro PC melhor", row.Verdict);
    }

    [Fact]
    public void Compare_MenorEMelhorEOutroMaior_EsteMelhor()
    {
        var other = ReportComparison.Parse(Relatorio(
            """{ "chave": "temp:cpu", "titulo": "Temp", "atual": 90, "menor_e_melhor": true }"""), out _)!;
        var rows = ReportComparison.Compare(new[] { Local("temp:cpu", 80, lower: true) }, other);
        Assert.Equal("este PC melhor", Assert.Single(rows).Verdict);
    }

    [Fact]
    public void Compare_SemPar_NaoInventaVariacao()
    {
        var other = ReportComparison.Parse(Relatorio(
            """{ "chave": "so-outro", "titulo": "Só outro", "atual": 5 }"""), out _)!;
        var rows = ReportComparison.Compare(new[] { Local("so-local", 7) }, other);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Null(r.DeltaPercent));
        Assert.Contains(rows, r => r.Verdict == "sem par neste PC");
        Assert.Contains(rows, r => r.Verdict == "sem par no relatório");
    }

    [Fact]
    public void Rows_TextoDaTelaComOsDoisLados()
    {
        var rows = ReportComparison.Rows(new[]
        {
            new ReportCompareRow("bench:cpu", "CPU", 1000, 1200, 20, "outro PC melhor"),
            new ReportCompareRow("so-outro", "Só outro", null, 5, null, "sem par neste PC"),
        }, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains("este PC 1,000.0", rows[0].Detail);
        Assert.Contains("+20.0% no outro PC", rows[0].Detail);
        Assert.Contains("este PC —", rows[1].Detail);
        Assert.Equal("sem par neste PC", rows[1].Direction);
    }

    [Fact]
    public void Compare_IgualEZeroLocal_SemDivisaoPorZero()
    {
        var other = ReportComparison.Parse(Relatorio("""
            { "chave": "a", "titulo": "A", "atual": 100 },
            { "chave": "b", "titulo": "B", "atual": 50 }
            """), out _)!;
        var rows = ReportComparison.Compare(new[] { Local("a", 100), Local("b", 0) }, other);
        Assert.Equal("praticamente igual", rows.Single(r => r.Key == "a").Verdict);
        Assert.Null(rows.Single(r => r.Key == "b").DeltaPercent);
        // Local 0 contra 50 no outro: sem percentual, mas o veredito
        // sai dos valores — não é "praticamente igual".
        Assert.Equal("outro PC melhor", rows.Single(r => r.Key == "b").Verdict);
    }

    [Fact]
    public void Parse_MetadadosHostisViramAusencia()
    {
        string json = """
            { "esquema": 1,
              "gerado_em": "C:\\Users\\nome\\relatorio.json",
              "versao_do_programa": "AA:BB:CC:DD:EE:FF",
              "comparacoes": [ { "chave": "ok", "titulo": "OK", "atual": 10 } ] }
            """;
        var report = ReportComparison.Parse(json, out _);
        Assert.NotNull(report);
        Assert.Equal("", report!.GeneratedAt);
        Assert.Equal("", report.AppVersion);
    }

    [Theory]
    [InlineData("2026-12-13T10:00:00", "0.17.0", "Relatório de 2026-12-13T10:00:00 (versão 0.17.0)")]
    [InlineData("2026-12-13T10:00:00", "", "Relatório de 2026-12-13T10:00:00 (versão não informada no arquivo)")]
    [InlineData("", "0.17.0", "Relatório sem data informada no arquivo (versão 0.17.0)")]
    [InlineData("", "", "Relatório sem data nem versão informadas no arquivo")]
    [InlineData(" ", " ", "Relatório sem data nem versão informadas no arquivo")]
    public void OriginText_MetadadoAusente_DeclaradoSemBuraco(
        string generatedAt, string appVersion, string esperado)
    {
        var other = new ImportedReport(generatedAt, appVersion, Array.Empty<ImportedMetric>());
        Assert.Equal(esperado, ReportComparison.OriginText(other));
    }

    [Fact]
    public void OriginText_RelatorioComMetadadosHostis_NaoMostraBuraco()
    {
        // O Parse já provou que metadado hostil vira ausência; o cabeçalho
        // precisa dizer essa ausência em vez de "Relatório de  (versão ):".
        var report = ReportComparison.Parse("""
            { "esquema": 1,
              "gerado_em": "C:\\Users\\nome\\relatorio.json",
              "versao_do_programa": "AA:BB:CC:DD:EE:FF",
              "comparacoes": [ { "chave": "ok", "titulo": "OK", "atual": 10 } ] }
            """, out _);
        Assert.NotNull(report);
        Assert.Equal("Relatório sem data nem versão informadas no arquivo",
            ReportComparison.OriginText(report!));
    }

    [Fact]
    public void Guarda_TelaUsaOriginText_SemMontarCabecalhoNaMao()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "MainWindow.History.cs"));
        Assert.Contains("ReportComparison.OriginText(other)", cs);
        Assert.DoesNotContain("Relatório de {other.GeneratedAt}", cs);
    }

    [Fact]
    public void Compare_ImportadoExtremo_NaoGeraInfinito()
    {
        // Frente P: a chave do cenário virou "rede:pingInternetMs"
        // (chave real com rótulo fechado) porque Rows não gera mais
        // linha para título igual à chave crua — a asserção sobre o
        // detalhe exibido segue a mesma, agora sobre a linha humana.
        var other = ReportComparison.Parse(Relatorio(
            """{ "chave": "rede:pingInternetMs", "titulo": "Ping", "atual": 1e308, "menor_e_melhor": true }"""), out _)!;
        var rows = ReportComparison.Compare(new[] { Local("rede:pingInternetMs", 10, lower: true) }, other);
        var row = Assert.Single(rows);
        Assert.NotNull(row.DeltaPercent);
        Assert.True(double.IsFinite(row.DeltaPercent!.Value));
        Assert.DoesNotContain("∞",
            ReportComparison.Rows(rows)[0].Detail);
    }

    [Fact]
    public void Parse_ImportadoNegativo_Descartado()
    {
        var report = ReportComparison.Parse(Relatorio("""
            { "chave": "rede:ping", "titulo": "Ping", "atual": -50, "menor_e_melhor": true },
            { "chave": "ok", "titulo": "OK", "atual": 10 }
            """), out _);
        Assert.NotNull(report);
        Assert.Equal("ok", Assert.Single(report!.Metrics).Key);
    }

    [Fact]
    public void Parse_MetadadosLegitimosPreservados()
    {
        var report = ReportComparison.Parse(Relatorio(
            """{ "chave": "ok", "titulo": "OK", "atual": 10 }"""), out _);
        Assert.Equal("2026-12-13T10:00:00", report!.GeneratedAt);
        Assert.Equal("0.17.0", report.AppVersion);
    }

    [Fact]
    public void Compare_DirecaoImportadaAdulterada_NaoInverteVeredito()
    {
        var other = ReportComparison.Parse(Relatorio(
            """{ "chave": "bench:cpu-multi", "titulo": "CPU", "atual": 1200, "menor_e_melhor": true }"""), out _)!;
        var rows = ReportComparison.Compare(
            new[] { Local("bench:cpu-multi", 1000) }, other);
        Assert.Equal("outro PC melhor", Assert.Single(rows).Verdict);
    }
}
