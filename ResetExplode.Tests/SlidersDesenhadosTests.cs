using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T4 (auditoria visual 2026-12-20, com os
/// ajustes da conferência contra o código real): os sliders são desenhados
/// pelo tema — pino em pílula vertical, preenchimento parametrizado pela
/// cadeia de DOIS saltos de TemplateBinding (o Background do Slider chega
/// ao DecreaseRepeatButton e dele ao Border de SliderFill; sem o primeiro
/// salto o preenchimento fica transparente em silêncio), canais de cor da
/// Integração por estilos nomeados BasedOn no implícito, e desabilitado
/// desenhado (trilha e preenchimento de 6px; preenchimento, trilho e
/// pino a 0,6 — nunca Visibility dentro do Track, que deslocaria o
/// pino, nunca preenchimento a 0, que deixava só o pino: correção da
/// ficha S3 #8 sobre a forma original desta guarda — e sem a antiga
/// trigger global de Opacity 0,4 que fazia o controle sumir). Como o
/// Background do Slider virou a cor do preenchimento, nenhum slider
/// individual pode declarar Background local. Só existem 6 sliders no
/// app (5 da Integração + OcPower) e valores, intervalos e handlers deles
/// não mudam nesta frente.
/// </summary>
public sealed class SlidersDesenhadosTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string Janela() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Bloco(string texto, string abertura)
    {
        var inicio = texto.IndexOf(abertura, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"bloco não encontrado: {abertura}");
        var fim = texto.IndexOf("</Style>", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, $"fim do bloco não encontrado: {abertura}");
        return texto[inicio..(fim + "</Style>".Length)];
    }

    private static string BlocoSliderImplicito(string tema) =>
        Bloco(tema, "<Style TargetType=\"Slider\">");

    private static string ElementoSlider(string janela, string nome)
    {
        var m = Regex.Match(janela, $"<Slider\\s[^>]*x:Name=\"{nome}\"[^>]*>",
            RegexOptions.Singleline);
        Assert.True(m.Success, $"slider {nome} não encontrado no MainWindow.xaml");
        return m.Value;
    }

    [Fact]
    public void Preenchimento_CadeiaDeDoisSaltosTemplateBinding()
    {
        var tema = Tema();

        // Salto 1: dentro do template do Slider, o DecreaseRepeatButton
        // recebe o Background do próprio Slider.
        var implicito = BlocoSliderImplicito(tema);
        Assert.Contains("<RepeatButton x:Name=\"sliderFillButton\" Style=\"{StaticResource SliderFill}\" Command=\"Slider.DecreaseLarge\" Background=\"{TemplateBinding Background}\"/>", implicito);

        // Salto 2: o Border de SliderFill pinta com o Background do seu
        // templated parent (o RepeatButton), não mais com Accent fixo.
        var fill = Bloco(tema, "<Style x:Key=\"SliderFill\"");
        Assert.Contains("<Border Height=\"6\" Background=\"{TemplateBinding Background}\" VerticalAlignment=\"Center\"/>", fill);
        Assert.DoesNotContain("{DynamicResource Accent}", fill);

        // A fonte da cadeia: o implícito declara Background = Accent, o que
        // preserva a cor de todos os sliders que não são canal.
        Assert.Contains("<Setter Property=\"Background\" Value=\"{DynamicResource Accent}\"/>", implicito);
    }

    [Fact]
    public void Pino_PilulaVerticalComRaioEAltura22()
    {
        var thumb = Bloco(Tema(), "<Style x:Key=\"SliderThumb\"");
        Assert.Contains("<Setter Property=\"Width\" Value=\"12\"/>", thumb);
        Assert.Contains("<Setter Property=\"Height\" Value=\"22\"/>", thumb);
        Assert.Contains("CornerRadius=\"{StaticResource RadiusPeca6}\"", thumb); // MF-PELE-CONSUMO-TOKENS: mesmo raio 6, pelo recurso RadiusPeca6
    }

    [Fact]
    public void Desabilitado_DesenhadoSemTriggerGlobal()
    {
        var implicito = BlocoSliderImplicito(Tema());

        // Trilho e preenchimento ganham nome para a trigger mirá-los.
        Assert.Contains("<Border x:Name=\"sliderTrack\" Height=\"6\"", implicito);
        Assert.Contains("x:Name=\"sliderFillButton\"", implicito);

        // Desabilitado DESENHADO (correção da ficha S3 #8, com
        // justificativa: a forma antiga afirmava o preenchimento a
        // Opacity 0 — era exatamente o defeito medido na ficha do
        // Overclock, "no print sobra só o pino". A forma nova é mais
        // forte: preenchimento, trilho e pino desenhados a 0,6 e o
        // preenchimento a 0 é REPROVADO explicitamente abaixo).
        Assert.Contains("<Trigger Property=\"IsEnabled\" Value=\"False\">", implicito);
        Assert.Contains("<Setter TargetName=\"sliderFillButton\" Property=\"Opacity\" Value=\"0.6\"/>", implicito);
        Assert.DoesNotContain("<Setter TargetName=\"sliderFillButton\" Property=\"Opacity\" Value=\"0\"/>", implicito);
        Assert.Contains("<Setter TargetName=\"sliderTrack\" Property=\"Opacity\" Value=\"0.6\"/>", implicito);
        Assert.Contains("<Setter TargetName=\"sliderThumb\" Property=\"Opacity\" Value=\"0.6\"/>", implicito);

        // Nunca Visibility="Collapsed" dentro do Track (deslocaria o pino)
        // e nada da antiga trigger global que esmaecia o controle inteiro.
        Assert.DoesNotContain("Visibility=\"Collapsed\"", implicito);
        Assert.DoesNotContain("Property=\"Visibility\"", implicito);
        Assert.DoesNotContain("<Style.Triggers>", implicito);
        Assert.DoesNotContain("<Setter Property=\"Opacity\" Value=\"0.4\"/>", implicito);
    }

    [Theory]
    [InlineData("SliderR", "#FF453A")]
    [InlineData("SliderG", "#30D158")]
    [InlineData("SliderB", "#0A84FF")]
    public void EstiloDeCanal_BasedOnNoImplicitoComACorDoCanal(string estilo, string cor)
    {
        var bloco = Bloco(Tema(), $"<Style x:Key=\"{estilo}\"");
        Assert.Contains("BasedOn=\"{StaticResource {x:Type Slider}}\"", bloco);
        Assert.Contains($"<Setter Property=\"Background\" Value=\"{cor}\"/>", bloco);
    }

    [Theory]
    [InlineData("LightR", "SliderR")]
    [InlineData("LightG", "SliderG")]
    [InlineData("LightB", "SliderB")]
    public void CanaisDaIntegracao_AdotamOsEstilosDeCanal(string slider, string estilo)
    {
        var elemento = ElementoSlider(Janela(), slider);
        Assert.Contains($"Style=\"{{StaticResource {estilo}}}\"", elemento);
    }

    [Theory]
    [InlineData("LightBright")]
    [InlineData("LightSpeed")]
    public void GrandezasDaIntegracao_SeguemNoEstiloComum(string slider)
    {
        var elemento = ElementoSlider(Janela(), slider);
        Assert.DoesNotContain("Style=", elemento);
    }

    [Fact]
    public void NenhumSlider_DeclaraBackgroundLocal()
    {
        var janela = Janela();
        var sliders = Regex.Matches(janela, "<Slider\\s[^>]*>", RegexOptions.Singleline);
        Assert.Equal(6, sliders.Count);
        foreach (Match slider in sliders)
            Assert.DoesNotContain(" Background=", slider.Value);
    }

    [Fact]
    public void Sliders_PreservamValoresIntervalosEHandlers()
    {
        var janela = Janela();

        var ocPower = ElementoSlider(janela, "OcPower");
        Assert.Contains("Minimum=\"175\"", ocPower);
        Assert.Contains("Maximum=\"300\"", ocPower);
        Assert.Contains("Value=\"175\"", ocPower);
        Assert.Contains("IsEnabled=\"False\"", ocPower);
        Assert.Contains("ValueChanged=\"OcPower_Changed\"", ocPower);

        foreach (var nome in new[] { "LightR", "LightG", "LightB" })
        {
            var canal = ElementoSlider(janela, nome);
            Assert.Contains("Minimum=\"0\"", canal);
            Assert.Contains("Maximum=\"255\"", canal);
            Assert.Contains("Value=\"255\"", canal);
            Assert.Contains("ValueChanged=\"LightColor_Changed\"", canal);
        }
    }
}
