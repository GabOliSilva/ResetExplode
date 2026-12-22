using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MONOGRAMA-APPS (#26 da S14, D-S14-1): cada app do catálogo ganha
/// o monograma permanente da casa — iniciais e degradê por hash do
/// nome, pelas mesmas funções puras da Biblioteca. Nunca logo/capa de
/// terceiro. O comportamento é provado aqui; a fiação do ladrilho no
/// template é provada em MonogramaAppsGuardTests.
/// </summary>
public sealed class MonogramaAppsTests
{
    [Fact]
    public void Iniciais_SeguemAsMesmasFuncoesDaBiblioteca()
    {
        Assert.Equal("VS", new InstallableApp { Name = "Visual Studio Code" }.Initials);
        Assert.Equal("CH", new InstallableApp { Name = "Chrome" }.Initials);
        Assert.Equal("?", new InstallableApp { Name = "" }.Initials);
        Assert.Equal(LauncherPresentation.Initials("Elden Ring"),
            new InstallableApp { Name = "Elden Ring" }.Initials);
    }

    [Fact]
    public void Cor_MesmoNomeMesmaCorSempre()
    {
        var a = new InstallableApp { Name = "Firefox" };
        var b = new InstallableApp { Name = "Firefox" };
        Assert.Same(a.MonogramBrush, b.MonogramBrush);
        Assert.Same(LauncherPresentation.MonogramBrush("Firefox"), a.MonogramBrush);
    }
}
