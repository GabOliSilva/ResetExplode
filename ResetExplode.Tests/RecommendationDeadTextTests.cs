using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P-28 da auditoria de 2026-12-18: o texto "Nenhuma recomendação no
/// momento" (RecommendationEmpty) era inalcançável — o motor de
/// recomendações nunca devolve lista vazia, pois ele mesmo adiciona o
/// item "Nada pendente pelo histórico" quando nada pede atenção, e é
/// esse item que o usuário vê na lista. Texto morto e a atribuição de
/// visibilidade que nunca disparava foram removidos; o comportamento
/// visível não muda (a guarda do meio trava que o item do motor, que
/// cumpre o papel, continua existindo).
/// </summary>
public sealed class RecommendationDeadTextTests
{
    private static string Fonte(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    [Fact]
    public void TextoMortoNaoVolta_AoXamlNemAoCodeBehind()
    {
        Assert.DoesNotContain("RecommendationEmpty", Fonte("MainWindow.xaml"));
        Assert.DoesNotContain("RecommendationEmpty", Fonte("MainWindow.History.cs"));
    }

    [Fact]
    public void ItemQueCumpreOPapel_ContinuaNoMotor()
    {
        Assert.Contains("Nada pendente pelo histórico", Fonte("RecommendationEngine.cs"));
    }
}
