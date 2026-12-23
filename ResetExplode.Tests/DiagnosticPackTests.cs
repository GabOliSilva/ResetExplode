using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PACOTE-DIAGNOSTICO: comportamento do pacote geral — secoes
/// honestas sem registro, resumo de falhas por area/excecao com
/// contagem, teto da cauda mostrada e redacao na saida.
/// </summary>
public sealed class DiagnosticPackTests
{
    private static readonly DateTimeOffset Agora =
        new(2026, 12, 23, 15, 0, 0, TimeSpan.FromHours(-3));

    private static string Linha(string nivel, string area, string msg) =>
        $"2026-12-23T10:00:00.000-03:00 [{nivel}] [{area}] {msg}";

    [Fact]
    public void SemRegistros_SecoesDizemQueNaoHa()
    {
        string pack = DiagnosticPack.Build(
            "0.17.202", "Windows 11", Agora, Array.Empty<string>());
        Assert.Contains("Versão do programa: 0.17.202", pack);
        Assert.Contains("Sistema: Windows 11", pack);
        Assert.Contains("Nenhuma falha registrada", pack);
        Assert.Contains("Sem registros recentes para resumir", pack);
        Assert.Contains("Sem registros recentes para incluir", pack);
    }

    [Fact]
    public void SemVersaoNemSistema_DizNaoIdentificado()
    {
        string pack = DiagnosticPack.Build("", null, Agora,
            Array.Empty<string>());
        Assert.Contains("não identificada nesta abertura", pack);
        Assert.Contains("não identificado nesta abertura", pack);
    }

    [Fact]
    public void Falhas_AgrupadasPorAreaEExcecaoComContagem()
    {
        var linhas = new[]
        {
            Linha("ERROR", "sensores", "falha | IOException: disco"),
            Linha("INFO", "sensores", "ok"),
            Linha("ERROR", "sensores", "outra | IOException: disco"),
            Linha("ERROR", "rede", "falha sem tipo"),
            Linha("WARN", "sensores", "aviso | IOException: nao conta"),
        };
        var resumo = DiagnosticPack.FailureSummary(linhas);
        Assert.Equal(2, resumo.Count);
        Assert.Contains("sensores", resumo[0]);
        Assert.Contains("IOException", resumo[0]);
        Assert.Contains("2 vezes", resumo[0]);
        Assert.Contains("rede", resumo[1]);
        Assert.Contains("sem exceção nomeada", resumo[1]);
    }

    [Fact]
    public void Areas_ContadasEmOrdemDeFrequencia()
    {
        var linhas = new[]
        {
            Linha("INFO", "rede", "a"),
            Linha("INFO", "sensores", "b"),
            Linha("WARN", "sensores", "c"),
            "linha fora do formato",
        };
        var areas = DiagnosticPack.AreaSummary(linhas);
        Assert.Equal(2, areas.Count);
        Assert.Contains("sensores", areas[0]);
        Assert.Contains("2 registros", areas[0]);
        Assert.Contains("rede", areas[1]);
    }

    [Fact]
    public void CaudaMostrada_TemTetoEAvisa()
    {
        var linhas = Enumerable.Range(1, 150)
            .Select(i => Linha("INFO", "area", "linha " + i)).ToArray();
        string pack = DiagnosticPack.Build("1.0.0", "Windows", Agora, linhas);
        Assert.Contains("mostrando as últimas 100 de 150", pack);
        Assert.DoesNotContain("linha 49", pack);
        Assert.DoesNotContain("linha 50", pack);
        Assert.Contains("linha 150", pack);
    }

    [Fact]
    public void Saida_RedigeDadoSensivelPlantado()
    {
        var linhas = new[]
        {
            Linha("ERROR", "rede", "falha em C:\\Users\\Gabriel Silva\\arquivo.txt"),
        };
        string pack = DiagnosticPack.Build("1.0.0", "Windows", Agora, linhas);
        Assert.DoesNotContain("Gabriel Silva", pack);
        Assert.DoesNotContain("C:\\Users", pack);
    }

    [Fact]
    public void LerCauda_ArquivoAusenteDevolveVazio()
    {
        string caminho = Path.Combine(Path.GetTempPath(),
            "reset-diagnostico-ausente-" + Guid.NewGuid().ToString("N") + ".log");
        Assert.Empty(DiagnosticPack.ReadRecentLogLines(caminho, 10));
        Assert.Empty(DiagnosticPack.ReadRecentLogLines("", 10));
        Assert.Empty(DiagnosticPack.ReadRecentLogLines(caminho, 0));
    }

    [Fact]
    public void LerCauda_DevolveSoAsUltimas()
    {
        string caminho = Path.Combine(Path.GetTempPath(),
            "reset-diagnostico-" + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            File.WriteAllLines(caminho,
                Enumerable.Range(1, 20).Select(i => "linha " + i));
            var cauda = DiagnosticPack.ReadRecentLogLines(caminho, 5);
            Assert.Equal(
                new[] { "linha 16", "linha 17", "linha 18", "linha 19", "linha 20" },
                cauda);
        }
        finally
        {
            if (File.Exists(caminho)) File.Delete(caminho);
        }
    }
}
