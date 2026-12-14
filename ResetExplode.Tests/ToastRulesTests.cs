using Xunit;

namespace ResetExplode.Tests;

public sealed class ToastRulesTests
{
    [Fact]
    public void Duration_CurtoFicaNoMinimoELongoRespeitaTeto()
    {
        Assert.Equal(TimeSpan.FromSeconds(5), ToastRules.Duration("USB", "Conectado"));
        TimeSpan medio = ToastRules.Duration("Dispositivo conectado",
            new string('x', 100));
        Assert.True(medio > TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(15),
            ToastRules.Duration(new string('t', 500), new string('x', 500)));
        Assert.Equal(TimeSpan.FromSeconds(5), ToastRules.Duration(null, null));
    }

    [Fact]
    public void Announcement_JuntaTituloETextoSemDuplicarPonto()
    {
        Assert.Equal("USB conectado. Teclado pronto.",
            ToastRules.Announcement("USB conectado", "Teclado pronto."));
        Assert.Equal("USB conectado. Teclado pronto.",
            ToastRules.Announcement("USB conectado.", "Teclado pronto."));
        Assert.Equal("Só título", ToastRules.Announcement("Só título", ""));
        Assert.Equal("Só texto", ToastRules.Announcement("", "Só texto"));
    }

    [Fact]
    public void Fonte_ToastAnunciaPelaJanelaPrincipalSemLiveSettingNoConteiner()
    {
        string root = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(root, "ToastWindow.xaml"));
        Assert.DoesNotContain("LiveSetting", xaml);
        string main = File.ReadAllText(Path.Combine(root, "MainWindow.xaml.cs"));
        Assert.Contains("AnnounceTerminal(ToastRules.Announcement(title, text))", main);
    }
}
