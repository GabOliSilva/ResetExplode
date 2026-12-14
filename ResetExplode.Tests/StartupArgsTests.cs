using Xunit;

namespace ResetExplode.Tests;

public sealed class StartupArgsTests
{
    [Fact]
    public void Versao_SoTokenExatoEUnico()
    {
        Assert.True(StartupArgs.IsVersionRequest(new[] { "--versao" }));
        Assert.False(StartupArgs.IsVersionRequest(Array.Empty<string>()));
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--versao", "extra" }));
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--VERSAO" }));
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--outro" }));
    }

    [Fact]
    public void VersionText_FormataTresPartes()
    {
        Assert.Equal("RESET EXPLODE 0.17.0",
            StartupArgs.VersionText(new Version(0, 17, 0, 0)));
        Assert.Equal("RESET EXPLODE", StartupArgs.VersionText(null));
    }
}
