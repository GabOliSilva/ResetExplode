using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Privacidade: relatório omite valor sensível mesmo sob título inocente e
/// o inventário PRIVACY.md cobre cada host citado no código, para contato
/// de rede novo não entrar sem documentação.
/// </summary>
public sealed class PrivacyTests
{
    [Theory]
    [InlineData("AA:BB:CC:DD:EE:FF")]
    [InlineData("aa-bb-cc-dd-ee-ff")]
    [InlineData("{12345678-1234-1234-1234-1234567890AB}")]
    [InlineData("192.168.0.10")]
    [InlineData("10.0.0.5")]
    [InlineData("172.16.4.2")]
    [InlineData("adaptador 169.254.1.1 ativo")]
    public void ValorSensivel_Detectado(string value) =>
        Assert.True(ReportBuilder.HasSensitiveValue(value));

    [Theory]
    [InlineData("32.0.15.6094")] // versão de driver não é IP
    [InlineData("546.10")]
    [InlineData("RTX 4070 12 GB")]
    [InlineData("")]
    [InlineData(null)]
    public void ValorComum_NaoEhSensivel(string? value) =>
        Assert.False(ReportBuilder.HasSensitiveValue(value));

    [Fact]
    public void ToNode_ValorSensivelSobTituloInocente_EhOmitido()
    {
        var node = new InfoNode { Header = "Adaptador de rede", Value = "AA:BB:CC:DD:EE:FF" };
        ReportNode? result = ReportBuilder.ToNode(node);
        Assert.NotNull(result);
        Assert.Equal("[omitido por privacidade]", result!.Value);

        var comum = new InfoNode { Header = "Driver", Value = "32.0.15.6094" };
        Assert.Equal("32.0.15.6094", ReportBuilder.ToNode(comum)!.Value);
    }

    [Fact]
    public void Privacy_CobreCadaHostCitadoNoCodigo()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string privacy = File.ReadAllText(Path.Combine(raiz, "PRIVACY.md"));
        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(raiz, "*.cs"))
        {
            string source = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(source, @"https?://([a-z0-9.-]+)"))
                hosts.Add(m.Groups[1].Value.ToLowerInvariant());
        }
        Assert.NotEmpty(hosts);
        foreach (string host in hosts)
        {
            string[] labels = host.Split('.');
            string domain = labels.Length >= 2
                ? string.Join(".", labels[^2], labels[^1])
                : host;
            Assert.True(
                privacy.Contains(host, StringComparison.OrdinalIgnoreCase)
                || privacy.Contains(domain, StringComparison.OrdinalIgnoreCase),
                $"host {host} fora do PRIVACY.md");
        }
    }
}
