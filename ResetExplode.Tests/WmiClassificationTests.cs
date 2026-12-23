using System.Management;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PROVEDOR-TRES-ESTADOS [estudo de código §2, frente 15; CHK R-13]:
/// consulta WMI que não devolve instância era ambígua — "a classe não
/// existe nesta máquina" (ausência provada, ex.: classe de bateria em
/// desktop) e "o provedor falhou" (falha real) caíam no mesmo null/erro.
/// A matriz código × veredito é função pura sobre o ManagementStatus;
/// a fiação no DiskHealth (primeiro consumidor) é provada por guarda.
/// </summary>
public sealed class WmiClassificationTests
{
    [Theory]
    [InlineData(null, 3, WmiOutcome.Ok)]
    [InlineData(null, 1, WmiOutcome.Ok)]
    [InlineData(null, 0, WmiOutcome.Ausente)]
    [InlineData(null, -1, WmiOutcome.Ausente)]
    public void SemErro_VeriditoSegueAContagem(ManagementStatus? status, int count, WmiOutcome esperado)
        => Assert.Equal(esperado, WmiClassification.Classify(status, count));

    [Theory]
    [InlineData(ManagementStatus.InvalidClass)]
    [InlineData(ManagementStatus.InvalidNamespace)]
    public void ClasseOuNamespaceInexistente_EhAusenciaNaoFalha(ManagementStatus status)
    {
        Assert.Equal(WmiOutcome.Ausente, WmiClassification.Classify(status, 0));
        Assert.Equal(WmiOutcome.Ausente, WmiClassification.Classify(status, 5));
    }

    [Theory]
    [InlineData(ManagementStatus.AccessDenied)]
    [InlineData(ManagementStatus.ProviderFailure)]
    [InlineData(ManagementStatus.Failed)]
    [InlineData(ManagementStatus.InvalidParameter)]
    [InlineData(ManagementStatus.InvalidQuery)]
    [InlineData(ManagementStatus.OutOfMemory)]
    public void ErroRealDoProvedor_EhFalha(ManagementStatus status)
        => Assert.Equal(WmiOutcome.Falha, WmiClassification.Classify(status, 0));

    [Fact]
    public void ExcecaoDeGestao_SemCodigoDeAusencia_EhFalha()
    {
        // ManagementException sem codigo injetavel: o ErrorCode padrao
        // (Failed) nao e ausencia provada, entao classifica como Falha.
        // A matriz por codigo (InvalidClass etc.) e coberta na sobrecarga
        // pura Classify(ManagementStatus?, int) acima.
        Assert.Equal(WmiOutcome.Falha, WmiClassification.Classify(new ManagementException()));
        Assert.Equal(WmiOutcome.Falha, WmiClassification.Classify(new ManagementException("falhou")));
    }

    [Fact]
    public void ExcecaoComum_EhFalha_ENulaSegueContagem()
    {
        Assert.Equal(WmiOutcome.Falha, WmiClassification.Classify(new TimeoutException()));
        Assert.Equal(WmiOutcome.Falha, WmiClassification.Classify(new InvalidOperationException("x")));
        Assert.Equal(WmiOutcome.Ok, WmiClassification.Classify((Exception?)null, 2));
        Assert.Equal(WmiOutcome.Ausente, WmiClassification.Classify((Exception?)null, 0));
    }

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void DiskHealth_DecideLogPeloClassificador()
    {
        string fonte = Fonte("DiskHealth.cs");
        Assert.Contains("WmiClassification.Classify(ex) == WmiOutcome.Falha", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Classificador_ViveJuntoDoWmiQuery()
    {
        string fonte = Fonte("WmiQuery.cs");
        Assert.Contains("internal static class WmiClassification", fonte, StringComparison.Ordinal);
        Assert.Contains("public enum WmiOutcome", fonte, StringComparison.Ordinal);
    }
}
