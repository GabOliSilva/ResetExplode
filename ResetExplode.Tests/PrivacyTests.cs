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
            string source = File.ReadAllText(file).Replace(@"\.", ".", StringComparison.Ordinal);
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

    [Fact]
    public void Privacy_CobreContatosSemUrlEDadosForaDoAppData()
    {
        // Contato de rede sem URL no código (ping por IP, DNS, serviço do
        // Windows Update) e dado fora do %AppData% (backup em Documentos,
        // temporários de benchmark) também precisam estar no inventário:
        // a guarda de hosts por URL não enxerga nenhum deles.
        string raiz = GuardasContencaoTests.RaizPublica();
        string privacy = File.ReadAllText(Path.Combine(raiz, "PRIVACY.md"));
        string rede = File.ReadAllText(Path.Combine(raiz, "NetworkTest.cs"));
        foreach (Match m in Regex.Matches(rede, @"IPAddress\.Parse\(""(\d+\.\d+\.\d+\.\d+)""\)"))
            Assert.Contains("`" + m.Groups[1].Value + "`", privacy);
        foreach (Match m in Regex.Matches(rede, @"GetHostAddressesAsync\(""([a-z0-9.-]+)"""))
            Assert.Contains("`" + m.Groups[1].Value + "`", privacy);
        Assert.Contains("Microsoft.Update.Session",
            File.ReadAllText(Path.Combine(raiz, "DriverManager.cs")));
        Assert.Contains("Windows Update", privacy);
        Assert.Contains(@"Documentos\ResetExplode-Drivers", privacy);
        Assert.Contains("ResetExplodeBench", privacy);
        Assert.Contains("%TEMP%", privacy);
        // Nada de "tudo fica" no AppData: backup e temporários ficam fora.
        Assert.DoesNotContain("Tudo fica em", privacy);
        // Alterações fora da pasta (Steam, registro, Arduino) inventariadas.
        Assert.Contains("localconfig.vdf.resetexplode.bak", privacy);
        Assert.Contains("Registro do Windows", privacy);
        Assert.Contains("ComDB", privacy);
        Assert.Contains(@"%LocalAppData%\Arduino15", privacy);
    }

    [Fact]
    public void Privacy_CobreLojasAbertasPeloPrograma()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string privacy = File.ReadAllText(Path.Combine(raiz, "PRIVACY.md"));
        Assert.Contains("ms-windows-store://", privacy);
        Assert.Contains("steam://rungameid/", privacy);
        string readme = File.ReadAllText(Path.Combine(raiz, "README.md"));
        Assert.Contains("iCUESDK.x64_2019.dll", readme);
        Assert.Contains("CORRIGIR", readme);
    }

    [Fact]
    public void Privacy_DeclaraGatilhosAutomaticosEApiSoNaPagina()
    {
        // Contato que começa ao abrir uma página (drivers, integração,
        // jogos) precisa estar declarado como gatilho; prometer "só
        // quando você clica" seria falso. E a API de FPS não pode voltar
        // a consultar na abertura do programa: a busca fica atrás da
        // página de jogos aberta.
        string raiz = GuardasContencaoTests.RaizPublica();
        string privacy = File.ReadAllText(Path.Combine(raiz, "PRIVACY.md"));
        Assert.Contains("ao abrir a página de jogos", privacy);
        Assert.Contains("ao abrir a página de drivers", privacy);
        Assert.Contains("ao abrir a página de integração", privacy);
        Assert.Contains("modelo da placa-mãe vai no endereço", privacy);
        Assert.DoesNotContain("só quando você clica", privacy);
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("_fpsApi.Configured && _gamesOpened", janela);
        string readme = File.ReadAllText(Path.Combine(raiz, "README.md"));
        Assert.DoesNotContain("só sob ação do usuário", readme);
    }

    [Theory]
    [InlineData("Serial: ABC123XYZ")]
    [InlineData("hostname=PC-SECRETO")]
    [InlineData("usuário: pessoa-secreta")]
    [InlineData("IP público: 203.0.113.9")]
    [InlineData("falha ao ler, nº de série: XYZ-999")]
    public void ValorRotuladoSensivel_Detectado(string value) =>
        Assert.True(ReportBuilder.HasSensitiveValue(value));

    [Fact]
    public void ColetaDoSistema_NaoEmbuteMensagemCruaDaExcecao()
    {
        // Guarda estática: ex.Message pode trazer hostname/usuário/serial
        // para a tela e para o relatório anonimizado.
        string raiz = GuardasContencaoTests.RaizPublica();
        string fonte = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.DoesNotContain("ex.Message", fonte);
        Assert.Contains("detalhe no log local", fonte);
    }
}
