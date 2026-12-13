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
            // Ponto escapado em regex do código (drivers\.amd\.com) é o
            // mesmo host: normaliza antes de capturar.
            string source = File.ReadAllText(file).Replace(@"\.", ".");
            foreach (Match m in Regex.Matches(source, @"https?://([a-z0-9.-]+)"))
                hosts.Add(m.Groups[1].Value.TrimEnd('.').ToLowerInvariant());
            // Host de allowlist sem esquema na URL (Host.Equals) é contato
            // de rede do mesmo jeito: entra no inventário também.
            foreach (Match m in Regex.Matches(source, "Host\\.Equals\\(\"([a-z0-9.-]+)\""))
                hosts.Add(m.Groups[1].Value.TrimEnd('.').ToLowerInvariant());
        }
        Assert.NotEmpty(hosts);
        // Host exato: subdomínio novo (ex.: outro host de download) precisa
        // entrar no inventário, não basta o domínio pai já constar.
        foreach (string host in hosts)
            Assert.True(
                privacy.Contains("`" + host + "`", StringComparison.OrdinalIgnoreCase),
                $"host {host} fora do PRIVACY.md");
    }
}
