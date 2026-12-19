using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Selo de impacto da inicialização (item 3, parte 2, da fila de
/// Otimização): só fato verificável da entrada — ativado pesa,
/// desativado ou sem arquivo não pesa, ilegível/não lido é sem
/// leitura. Nada de selo "alto/médio/baixo" chutado: o app não
/// mede tempo de boot. Precedência igual à do estado exibido
/// (StartupEntry.State). Fonte falhada aparece no resumo.
/// </summary>
public sealed class StartupImpactTests
{
    private static StartupEntry Entry(
        string name = "App", bool enabled = true, bool missing = false,
        bool unreadable = false, bool approvalUnreadable = false) =>
        new()
        {
            Name = name, Enabled = enabled, FileMissing = missing,
            Unreadable = unreadable, ApprovalUnreadable = approvalUnreadable,
        };

    [Fact]
    public void Ativado_Pesa()
    {
        var v = StartupImpact.For(Entry());
        Assert.Equal(StartupImpact.Seal.Weight, v.Seal);
        Assert.Contains("PESA", v.Text);
    }

    [Fact]
    public void Desativado_NaoPesa()
    {
        var v = StartupImpact.For(Entry(enabled: false));
        Assert.Equal(StartupImpact.Seal.NoWeight, v.Seal);
        Assert.Contains("NÃO PESA", v.Text);
    }

    [Fact]
    public void ArquivoAusente_NaoPesa()
    {
        var v = StartupImpact.For(Entry(missing: true));
        Assert.Equal(StartupImpact.Seal.NoWeight, v.Seal);
        Assert.Contains("não existe", v.Text);
    }

    [Fact]
    public void Ilegivel_SemLeitura_E_VenceAtivadoEAusente()
    {
        var v = StartupImpact.For(Entry(enabled: true, missing: true, unreadable: true));
        Assert.Equal(StartupImpact.Seal.Unknown, v.Seal);
    }

    [Fact]
    public void EstadoNaoLido_SemLeitura_E_VenceAusente()
    {
        var v = StartupImpact.For(Entry(missing: true, approvalUnreadable: true));
        Assert.Equal(StartupImpact.Seal.Unknown, v.Seal);
    }

    [Fact]
    public void Resumo_ContaPorSeloEListaQuemPesa()
    {
        var entries = new[]
        {
            Entry("Pesado", enabled: true),
            Entry("Leve", enabled: false),
            Entry("Sumido", missing: true),
            Entry("Misterio", unreadable: true),
        };
        string s = StartupImpact.Summary(entries, Array.Empty<string>());
        Assert.Contains("4 programas na lista", s);
        Assert.Contains("1 ativo (pesa na entrada)", s);
        Assert.Contains("2 não pesam", s);
        Assert.Contains("1 sem leitura", s);
        Assert.Contains("Ativos: Pesado.", s);
        Assert.Contains("página Inicialização", s);
    }

    [Fact]
    public void Resumo_SingularSemErroDeConcordancia()
    {
        string s = StartupImpact.Summary(new[] { Entry("Solo") }, null);
        Assert.Contains("1 programa na lista", s);
        Assert.Contains("1 ativo (pesa na entrada)", s);
        Assert.Contains("0 não pesam", s);
    }

    [Fact]
    public void Resumo_MuitosAtivos_ResumeComMaisN()
    {
        var entries = Enumerable.Range(1, 15).Select(i => Entry($"App{i:00}")).ToArray();
        string s = StartupImpact.Summary(entries, null);
        Assert.Contains("e mais 3", s);
    }

    [Fact]
    public void Resumo_FonteFalhada_ApareceNoTexto()
    {
        string s = StartupImpact.Summary(
            new[] { Entry("App") }, new[] { "Registro · usuário" });
        Assert.Contains("Registro · usuário", s);
        Assert.Contains("incompleta", s);
    }

    [Fact]
    public void Resumo_VazioSemFalha_NenhumPrograma()
    {
        string s = StartupImpact.Summary(Array.Empty<StartupEntry>(), Array.Empty<string>());
        Assert.Contains("nenhum programa abre junto com o Windows", s);
    }

    [Fact]
    public void Resumo_VazioComFalha_NaoAfirmaNenhum()
    {
        string s = StartupImpact.Summary(null, new[] { "Pasta Inicializar · usuário" });
        Assert.Contains("não deu para ler a lista completa", s);
        Assert.DoesNotContain("nenhum programa", s);
    }

    [Fact]
    public void Textos_SemPrecoNemLink()
    {
        string s = StartupImpact.Summary(new[] { Entry("App") }, null)
                   + StartupImpact.For(Entry()).Text;
        Assert.DoesNotContain("http", s);
        Assert.DoesNotContain("R$", s);
    }
}
