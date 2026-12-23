using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MICROCOPIA-VEREDITOS (E2-05): os padroes de voz travados —
/// sigla com traducao na primeira aparicao (DDU no guia de limpeza,
/// BIOS na introducao do guia de overclock), "API" fora da tela de
/// drivers e a saude do disco na escala boa/atencao/critica, sem
/// disputar com o "esta tudo bem" do veredito geral.
/// </summary>
public sealed class MicrocopiaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void Ddu_PrimeiraAparicaoNoTextoTemTraducao()
    {
        Assert.Contains("Display Driver Uninstaller", DduGuide.WhenToUse);
        Assert.Contains("limpeza completa do driver", DduGuide.WhenToUse);
    }

    [Fact]
    public void GuiaDeOverclock_IntroducaoTraduzBios()
    {
        var guia = OcGuideBuilder.Build(
            "Gigabyte", "B450", "AMD Ryzen 5 3600", "Ryzen 5 3600");
        Assert.Contains(
            "tela de configuração básica da placa-mãe", guia.Intro);
    }

    [Fact]
    public void TelaDeDrivers_SemApiSemTraducao()
    {
        string janela = Fonte("MainWindow.xaml");
        Assert.DoesNotContain("API pública", janela);
        Assert.Contains("consulta automática de versões", janela);
    }

    [Fact]
    public void SaudeDoDisco_NaEscalaBoaAtencaoCritica()
    {
        string fonte = Fonte("DiskHealth.cs");
        Assert.DoesNotContain("\"Saudável\"", fonte);
        Assert.DoesNotContain("\"Não saudável\"", fonte);
        Assert.DoesNotContain("NÃO saudável", fonte);
        Assert.Contains("0 => \"Boa\"", fonte);
        Assert.Contains("2 => \"Crítica\"", fonte);
        Assert.Contains(
            "classifica a saúde do disco como crítica", fonte);
    }
}
