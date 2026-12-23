using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-HISTORICO-CATEGORIA-ATUALIZACAO (E2-11): a categoria "atualizacao"
/// nao existia no conjunto fechado do HistoryStore e os eventos de
/// atualizacao caiam em silencio para "sistema" — nenhuma leitura do
/// historico conseguia filtra-los. Estas guardas fixam a categoria no
/// conjunto, o rotulo legivel dela e a varredura de TODOS os chamadores
/// de RecordSafe contra o conjunto fechado, para a classe de erro
/// (categoria fora do conjunto rebaixada em silencio) nao voltar em
/// nenhum chamador, presente ou futuro.
/// </summary>
public sealed class HistoryCategoryGuardTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(), "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "history.json");

    public void Dispose()
    {
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static HashSet<string> ConjuntoFechado()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "HistoryStore.cs"));
        int i = fonte.IndexOf("HashSet<string> Categories", StringComparison.Ordinal);
        Assert.True(i >= 0, "conjunto de categorias nao encontrado");
        int abre = fonte.IndexOf('{', i);
        int fecha = fonte.IndexOf('}', abre);
        string bloco = fonte[abre..(fecha + 1)];
        return Regex.Matches(bloco, "\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConjuntoFechado_ContemAtualizacao()
    {
        Assert.Contains("atualizacao", ConjuntoFechado());
    }

    [Fact]
    public void TodoChamadorDeRecordSafe_UsaCategoriaDoConjuntoFechado()
    {
        HashSet<string> conjunto = ConjuntoFechado();
        string raiz = GuardasContencaoTests.RaizPublica();
        var fora = new List<string>();
        foreach (string arquivo in Directory.GetFiles(raiz, "*.cs"))
        {
            string fonte = File.ReadAllText(arquivo);
            foreach (Match m in Regex.Matches(fonte,
                         "RecordSafe\\(\\s*\"([^\"]+)\""))
            {
                if (!conjunto.Contains(m.Groups[1].Value))
                    fora.Add($"{Path.GetFileName(arquivo)}: \"{m.Groups[1].Value}\"");
            }
        }
        Assert.True(fora.Count == 0,
            "Categorias fora do conjunto fechado (seriam rebaixadas para " +
            "\"sistema\" em silencio): " + string.Join("; ", fora));
    }

    [Fact]
    public void Append_AtualizacaoSobreviveENaoViraSistema()
    {
        var store = new HistoryStore(FilePath);
        HistoryEvent item = store.Append(
            "atualizacao", "Programa atualizado", "Versao nova instalada.");
        Assert.Equal("atualizacao", item.Category);
        var reopened = new HistoryStore(FilePath);
        Assert.Single(reopened.Query("atualizacao"));
        Assert.Empty(reopened.Query("sistema"));
    }

    [Fact]
    public void Append_CategoriaDesconhecidaSegueRebaixadaParaSistema()
    {
        // O conjunto continua fechado: categoria nova so entra pela
        // lista declarada, nunca por um chamador solto.
        var store = new HistoryStore(FilePath);
        HistoryEvent item = store.Append(
            "categoria-que-nao-existe", "Evento", "Resumo");
        Assert.Equal("sistema", item.Category);
    }

    [Fact]
    public void RotuloDaCategoriaAtualizacao_EhLegivel()
    {
        Assert.Equal("atualizações",
            HistoryPresentation.CategoryLabel("atualizacao"));
    }
}
