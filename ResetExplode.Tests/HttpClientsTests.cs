using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Clientes HTTP compartilhados nascem de uma factory só, com DNS
/// revalidado e redirect desligado onde há credencial em cabeçalho.
/// </summary>
public sealed class HttpClientsTests
{
    [Fact]
    public void Handler_RedirectConfiguravelEDnsRevalidado()
    {
        using var comRedirect = HttpClients.CreateHandler(allowAutoRedirect: true);
        using var semRedirect = HttpClients.CreateHandler(allowAutoRedirect: false);

        Assert.True(comRedirect.AllowAutoRedirect);
        Assert.False(semRedirect.AllowAutoRedirect);
        Assert.Equal(HttpClients.PooledConnectionLifetime,
            comRedirect.PooledConnectionLifetime);
        Assert.Equal(HttpClients.PooledConnectionLifetime,
            semRedirect.PooledConnectionLifetime);
    }

    [Fact]
    public void Create_TimeoutEUserAgentAplicados()
    {
        using var client = HttpClients.Create(
            TimeSpan.FromSeconds(7), "ResetExplode", allowAutoRedirect: false,
            accept: "application/json");

        Assert.Equal(TimeSpan.FromSeconds(7), client.Timeout);
        Assert.Contains("ResetExplode",
            client.DefaultRequestHeaders.UserAgent.ToString());
        Assert.Contains("application/json",
            client.DefaultRequestHeaders.Accept.ToString());
    }

    [Fact]
    public void Fonte_NenhumHttpClientForaDaFactory()
    {
        string root = GuardasContencaoTests.RaizPublica();
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.TopDirectoryOnly))
        {
            if (Path.GetFileName(file) == "HttpClients.cs") continue;
            string source = File.ReadAllText(file);
            Assert.DoesNotContain("new HttpClient", source);
        }

        string fps = File.ReadAllText(Path.Combine(root, "HowManyFpsClient.cs"));
        Assert.Contains("allowAutoRedirect: false", fps);
        string drivers = File.ReadAllText(Path.Combine(root, "DriverManager.cs"));
        Assert.Contains("QueryHttp", drivers);
        Assert.Contains("DownloadHttp", drivers);
    }
}
