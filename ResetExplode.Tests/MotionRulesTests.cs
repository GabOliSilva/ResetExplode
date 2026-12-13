using Xunit;

namespace ResetExplode.Tests;

public sealed class MotionRulesTests
{
    [Fact]
    public void Fade_RespeitaMovimentoReduzido()
    {
        Assert.Equal(180, MotionRules.FadeDurationMs(clientAreaAnimation: true));
        Assert.Equal(0, MotionRules.FadeDurationMs(clientAreaAnimation: false));
    }

    [Fact]
    public void AnimacaoDeInterface_SoNoToastAtrasDaRegra()
    {
        // Animação nova sem respeitar a preferência do Windows quebra aqui.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "*.cs"))
        {
            string fonte = File.ReadAllText(arquivo);
            if (Path.GetFileName(arquivo) == "ToastWindow.xaml.cs")
            {
                Assert.Contains("MotionRules.FadeDurationMs(SystemParameters.ClientAreaAnimation)", fonte);
                continue;
            }
            Assert.DoesNotContain("DoubleAnimation", fonte);
            Assert.DoesNotContain("Storyboard", fonte);
        }
        foreach (string arquivo in Directory.GetFiles(raiz, "*.xaml"))
            Assert.DoesNotContain("Storyboard", File.ReadAllText(arquivo));
    }
}
