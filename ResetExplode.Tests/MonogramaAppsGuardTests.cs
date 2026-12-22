using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MONOGRAMA-APPS (#26 da S14, D-S14-1) — guardas de fiação: o
/// ladrilho 36×36 raio 10 do template da linha do PageApps está ligado
/// a MonogramBrush/Initials do item, e InstallableApp delega às
/// funções puras da Biblioteca (sem função nova nem logo externo).
/// </summary>
public sealed class MonogramaAppsGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    private static string Recorte(string fonte, string inicio, string fim)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, inicio);
        int j = fonte.IndexOf(fim, i, StringComparison.Ordinal);
        Assert.True(j > i, fim);
        return fonte[i..j];
    }

    [Fact]
    public void TemplateDaLinha_LadrilhoDoMonogramaLigado()
    {
        string xaml = Ler("MainWindow.xaml");
        string recorte = Recorte(xaml, "AppsList", "BtnAppsStore");
        Assert.Contains("Width=\"36\" Height=\"36\" CornerRadius=\"10\"", recorte);
        Assert.Contains("Background=\"{Binding MonogramBrush}\"", recorte);
        Assert.Contains("Text=\"{Binding Initials}\"", recorte);
    }

    [Fact]
    public void InstallableApp_DelegaAsFuncoesDaBiblioteca()
    {
        string fonte = Ler("AppInstaller.cs");
        Assert.Contains("Initials => LauncherPresentation.Initials(Name)", fonte);
        Assert.Contains("MonogramBrush => LauncherPresentation.MonogramBrush(Name)", fonte);
    }
}
