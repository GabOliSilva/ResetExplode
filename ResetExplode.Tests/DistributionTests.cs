using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Distribuição verificável: os avisos de terceiros acompanham os pacotes
/// e cobrem cada pacote NuGet do projeto, para um pacote novo não entrar
/// sem aviso de licença. Guarda estática sobre os arquivos do repositório;
/// a publicação continua manual e não é executada aqui.
/// </summary>
public sealed class DistributionTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    [Fact]
    public void Avisos_CobremCadaPacoteDoProjetoComVersao()
    {
        XDocument csproj = XDocument.Load(Path.Combine(Raiz, "ResetExplode.csproj"));
        string notices = File.ReadAllText(Path.Combine(Raiz, "THIRD-PARTY-NOTICES.txt"));
        var packages = csproj.Descendants("PackageReference")
            .Select(e => (Name: e.Attribute("Include")!.Value,
                          Version: e.Attribute("Version")!.Value))
            .ToArray();
        Assert.NotEmpty(packages);
        foreach ((string name, string version) in packages)
        {
            Assert.Contains(name, notices);
            Assert.Contains($"{name} {version}", notices);
        }
        // Licença copyleft da biblioteca de sensores precisa estar nomeada.
        Assert.Contains("Mozilla Public License 2.0", notices);
    }

    [Fact]
    public void Pacotes_IncluemAvisosDeTerceiros()
    {
        string publicar = File.ReadAllText(
            Path.Combine(Raiz, ".github", "workflows", "publicar.yml"));
        Assert.Contains("Copy-Item THIRD-PARTY-NOTICES.txt", publicar);
        Assert.Contains("\"THIRD-PARTY-NOTICES.txt\")", publicar);

        string bat = File.ReadAllText(Path.Combine(Raiz, "publicar.bat"));
        Assert.Contains("THIRD-PARTY-NOTICES.txt", bat);
    }

    [Fact]
    public void Publicacao_SegueManualComConfirmacao()
    {
        string publicar = File.ReadAllText(
            Path.Combine(Raiz, ".github", "workflows", "publicar.yml"));
        Assert.Contains("workflow_dispatch", publicar);
        Assert.Contains("PUBLICAR", publicar);
        Assert.DoesNotContain("push:", publicar);
    }
}
