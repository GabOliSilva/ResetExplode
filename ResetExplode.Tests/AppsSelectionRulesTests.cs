using Xunit;

namespace ResetExplode.Tests;

public sealed class AppsSelectionRulesTests
{
    [Fact]
    public void ParadaDuranteInstalacao_NaoAfirmaQueNaoInstalou()
    {
        Assert.DoesNotContain("Não instalado", AppsSelectionRules.StoppedText);
        Assert.Contains("pode concluir", AppsSelectionRules.StoppedText);
        Assert.Contains("antes de começar", AppsSelectionRules.NotStartedText);
    }
}
