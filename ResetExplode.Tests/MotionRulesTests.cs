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
    public void Escala_DentroDaFaixaDaSecao6()
    {
        // Secao 6.2: discreto vive entre 80 e 180 ms, em degraus fixos.
        Assert.Equal(80, MotionRules.InstantMs);
        Assert.Equal(120, MotionRules.FastMs);
        Assert.Equal(150, MotionRules.StandardMs);
        Assert.Equal(180, MotionRules.EmphasisMs);
        Assert.True(MotionRules.InstantMs < MotionRules.FastMs);
        Assert.True(MotionRules.FastMs < MotionRules.StandardMs);
        Assert.True(MotionRules.StandardMs < MotionRules.EmphasisMs);
    }

    [Fact]
    public void Efetiva_MovimentoReduzidoZeraTudo()
    {
        Assert.Equal(150, MotionRules.EffectiveMs(150, clientAreaAnimation: true));
        Assert.Equal(0, MotionRules.EffectiveMs(150, clientAreaAnimation: false));
        Assert.Equal(0, MotionRules.EffectiveMs(80, clientAreaAnimation: false));
    }

    [Fact]
    public void Selecao_DeslizePorDistancia()
    {
        // Secao 6.4.3: 1 item = 120 ms; 2-3 itens = 150 ms; salto maior
        // nao desliza (so o desvanecer de 80 ms); reduzido = 0 ms.
        Assert.True(MotionRules.SelectionSlides(1));
        Assert.True(MotionRules.SelectionSlides(3));
        Assert.False(MotionRules.SelectionSlides(4));
        Assert.False(MotionRules.SelectionSlides(0));
        Assert.Equal(120, MotionRules.SelectionDurationMs(1, clientAreaAnimation: true));
        Assert.Equal(150, MotionRules.SelectionDurationMs(-2, clientAreaAnimation: true));
        Assert.Equal(150, MotionRules.SelectionDurationMs(3, clientAreaAnimation: true));
        Assert.Equal(80, MotionRules.SelectionDurationMs(7, clientAreaAnimation: true));
        Assert.Equal(0, MotionRules.SelectionDurationMs(1, clientAreaAnimation: false));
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
