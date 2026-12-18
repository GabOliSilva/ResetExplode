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

    private static string Ler(params string[] partes) =>
        File.ReadAllText(Path.Combine(new[] { Raiz }.Concat(partes).ToArray()));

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
    public void Avisos_CobremTransitivosDoLockfile()
    {
        // Todo pacote que embarca (direto ou transitivo, fora a ferramenta
        // de build e runtime de outro sistema) consta nome+versão nos
        // avisos: transitivo novo sem aviso quebra o CI.
        string notices = Ler("THIRD-PARTY-NOTICES.txt");
        using var lockDoc = System.Text.Json.JsonDocument.Parse(Ler("packages.lock.json"));
        var vistos = new HashSet<string>();
        foreach (var tfm in lockDoc.RootElement.GetProperty("dependencies").EnumerateObject())
            foreach (var dep in tfm.Value.EnumerateObject())
            {
                string nome = dep.Name;
                if (nome == "Microsoft.NET.ILLink.Tasks") continue;
                if (nome.StartsWith("runtime.", StringComparison.Ordinal) && !nome.StartsWith("runtime.win-", StringComparison.Ordinal)) continue;
                string versao = dep.Value.GetProperty("resolved").GetString()!;
                if (!vistos.Add(nome + "@" + versao)) continue;
                Assert.Contains($"{nome} {versao}", notices);
            }
        Assert.True(vistos.Count >= 40, $"pacotes conferidos: {vistos.Count}");
    }

    [Fact]
    public void Pacotes_IncluemAvisosDeTerceiros()
    {
        string publicar = File.ReadAllText(
            Path.Combine(Raiz, ".github", "workflows", "publicar.yml"));
        Assert.Contains("montar-pacotes.ps1", publicar);
        Assert.Contains("THIRD-PARTY-NOTICES.txt", Ler("scripts", "distribuicao", "montar-pacotes.ps1"));
        Assert.Contains("\"THIRD-PARTY-NOTICES.txt\"", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));
        Assert.Contains("\"PRIVACY.md\", \"SECURITY.md\")", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));

        // SECURITY viaja nos zips e no pacote local, como o PRIVACY:
        // usuário offline não fica só com o link do repositório.
        Assert.Contains("SECURITY.md", Ler("scripts", "distribuicao", "montar-pacotes.ps1"));
        Assert.Contains("\"SECURITY.md\"", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));
        Assert.Contains("dist/SECURITY.md", publicar);

        string bat = File.ReadAllText(Path.Combine(Raiz, "publicar.bat"));
        Assert.Contains("THIRD-PARTY-NOTICES.txt", bat);
        Assert.Contains("SECURITY.md", bat);
        // Argumento extra recusado e fechamento forçado avisado antes.
        Assert.Contains("%~2", bat);
        Assert.Contains("FECHADO A FORCA", bat);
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

    [Fact]
    public void ActionsFixadasPorShaEDependabotConfigurado()
    {
        foreach (var nome in new[] { "ci.yml", "publicar.yml" })
        {
            var texto = Ler(".github", "workflows", nome);
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(texto, @"uses:\s*(\S+)"))
                Assert.Matches(@"^[\w.-]+/[\w.-]+@[0-9a-f]{40}$", m.Groups[1].Value);
            Assert.Contains("timeout-minutes:", texto);
        }
        var dep = Ler(".github", "dependabot.yml");
        Assert.Contains("package-ecosystem: \"nuget\"", dep);
        Assert.Contains("package-ecosystem: \"github-actions\"", dep);
        Assert.Contains("directory: \"/ResetExplode.Tests\"", dep);
    }

    [Fact]
    public void AuditoriaNuGetAtivaNoProjetoENoCi()
    {
        string csproj = Ler("ResetExplode.csproj");
        Assert.Contains("<NuGetAudit>true</NuGetAudit>", csproj);
        Assert.Contains("<NuGetAuditMode>all</NuGetAuditMode>", csproj);
        Assert.Contains("NU1903", csproj);
        Assert.Contains("auditoria-nuget.ps1", Ler(".github", "workflows", "ci.yml"));
        // Publicação por tag não passa pelo CI: a auditoria também roda
        // no publicar.yml, pelo mesmo script testado com fixtures.
        Assert.Contains("auditoria-nuget.ps1", Ler(".github", "workflows", "publicar.yml"));
        Assert.Contains("--vulnerable --include-transitive",
            Ler("scripts", "distribuicao", "auditoria-nuget.ps1"));
    }

    [Fact]
    public void Publicacao_BuildSemEscritaEReleaseSeparada()
    {
        string publicar = Ler(".github", "workflows", "publicar.yml");
        // Só o job release escreve; build roda com leitura.
        Assert.Equal(1, publicar.Split("contents: write").Length - 1);
        Assert.Contains("needs: build", publicar);
        Assert.Contains("pacotes-release", publicar);
        Assert.Contains("simulacao-release:", publicar);
        Assert.Contains("if: inputs.modo == 'simular'", publicar);
        Assert.Contains("Reconferir hashes e pacotes antes de publicar", publicar);
    }

    [Fact]
    public void LockfileNuGetVersionadoERestoreTravadoNoCi()
    {
        Assert.Contains("RestorePackagesWithLockFile", Ler("ResetExplode.csproj"));
        Assert.Contains("RestorePackagesWithLockFile", Ler("ResetExplode.Tests", "ResetExplode.Tests.csproj"));
        Assert.Contains("\"LibreHardwareMonitorLib\"", Ler("packages.lock.json"));
        Assert.Contains("\"xunit\"", Ler("ResetExplode.Tests", "packages.lock.json"));
        Assert.Contains("--locked-mode", Ler(".github", "workflows", "ci.yml"));
    }

    [Fact]
    public void Publicacao_GeraSbomDoLockfile()
    {
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("sbom.spdx.json", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("SPDX-2.3", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("packages.lock.json", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        // Sem duplicar as seções por RID, sem ferramenta de build nem
        // runtime de outro sistema, com pacote-raiz e relações DEPENDS_ON.
        Assert.Contains("Microsoft.NET.ILLink.Tasks", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("runtime.win-*", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("SPDXRef-Package-RESET-EXPLODE", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("DEPENDS_ON", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("Select-Object -Unique", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));
    }

    [Fact]
    public void DriversEmbutidos_ManifestoConfereComOsArquivos()
    {
        // Manifesto SHA-256 dos 41 arquivos de driver: trocar, corromper,
        // acrescentar ou remover qualquer arquivo sem atualizar o
        // manifesto quebra o CI. Só .inf/.cat/.sys/.dll podem embarcar.
        string pasta = Path.Combine(Raiz, "Drivers");
        var esperado = File.ReadAllLines(Path.Combine(pasta, "SHA256SUMS.txt"))
            .Where(l => l.Trim().Length > 0)
            .Select(l => l.Split("  ", 2))
            .ToDictionary(p => p[1], p => p[0]);
        var arquivos = Directory.GetFiles(pasta, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(pasta, f).Replace('\\', '/'))
            .Where(f => f is not ("LEIA-ME.md" or "SHA256SUMS.txt"))
            .ToArray();
        Assert.Equal(esperado.Keys.OrderBy(k => k), arquivos.OrderBy(k => k));
        foreach (string rel in arquivos)
        {
            Assert.Contains(Path.GetExtension(rel).ToLowerInvariant(),
                new[] { ".inf", ".cat", ".sys", ".dll" });
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var fs = File.OpenRead(Path.Combine(pasta, rel));
            string hash = Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
            Assert.Equal(esperado[rel], hash);
        }
    }

    [Fact]
    public void DriversEmbutidos_QuatroChipsComInfEVersao()
    {
        // Se o LogicalName do csproj divergir do prefixo Drivers/, o chip
        // some da tela em silêncio: aqui os 4 pacotes precisam aparecer.
        var bundled = MakerDrivers.Bundled(Array.Empty<SerialDriverPackage>());
        Assert.Equal(4, bundled.Count);
        foreach (var b in bundled)
        {
            Assert.NotEmpty(b.Files);
            Assert.Contains(".inf", b.Files, StringComparison.OrdinalIgnoreCase);
            Assert.NotEmpty(b.Version);
        }
    }

    [Fact]
    public void Publicacao_AtestaProvenienciaNoJobRelease()
    {
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("attest-build-provenance@", publicar);
        Assert.Contains("attestations: write", publicar);
        Assert.Contains("id-token: write", publicar);
    }

    [Fact]
    public void PublicarBat_NaoApagaOutraArquiteturaNemAceitaArgumentoErrado()
    {
        string bat = Ler("publicar.bat");
        string local = Ler("scripts", "distribuicao", "publicar-local.ps1");
        Assert.Contains("Uso: publicar.bat", bat);
        Assert.DoesNotContain("(ResetExplode.exe ResetExplode-x86.exe", bat);
        // A casca chama o script em staging; sem ExecutionPolicy Bypass
        // (so neste processo) o Restricted bloquearia o .ps1 local.
        Assert.Contains("publicar-local.ps1", bat);
        Assert.Contains("-ExecutionPolicy Bypass", bat);
        // Fechamento forcado so da arquitetura pedida, no fim da troca.
        Assert.Contains("/f\", \"/im\", $exe", local);
        Assert.DoesNotContain("taskkill /f /im ResetExplode-x86.exe", bat + local);
        Assert.Contains("nao roda testes nem gera zip/SBOM", bat);
        string atributos = Ler(".gitattributes");
        Assert.Contains("*.bat text eol=crlf", atributos);
        Assert.Contains("*.ps1 text eol=crlf", atributos);
        Assert.Contains("sem zip nem SBOM", bat);
    }

    [Fact]
    public void Publicacao_ReleaseConferidaEReparavel()
    {
        string publicar = Ler(".github", "workflows", "publicar.yml");
        // Erro de consulta nao vira "sem release anterior"; tag orfa fora;
        // mesmo commit repara (asset estranho fora, --clobber) em vez de
        // no-op; pos-publicacao confere alvo e assets; release de tag
        // parcial e reparada e a tag precisa apontar para o commit do job.
        Assert.Contains("release not found", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("git/refs/tags/$Tag", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("latest-candidato", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("--tag latest --draft=false --latest", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("delete-asset $Tag", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        
        // SBOM descreve o runtime .NET embutido (deps.json dos publishes),
        // nao so os pacotes NuGet do lockfile.
        Assert.Contains("runtimepack.Microsoft.NETCore.App", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));
        Assert.Contains("runtimepack.Microsoft.WindowsDesktop.App", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));
        Assert.Contains("ResetExplode.deps.json", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("win-x(64|86)", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        // Inventario de privacidade viaja dentro dos zips.
        Assert.Contains("PRIVACY.md", Ler("scripts", "distribuicao", "montar-pacotes.ps1"));
        // SBOM lista os drivers seriais embutidos com hash do manifesto.
        Assert.Contains("Drivers/SHA256SUMS.txt", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("CONTAINS", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("git/ref/tags/$RefName", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("targetCommitish", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("upload $Tag", Ler("scripts", "distribuicao", "publicar-release.ps1"));
        Assert.Contains("--clobber", Ler("scripts", "distribuicao", "publicar-release.ps1"));
    }

    [Fact]
    public void RestoreTravadoEFonteUnicaEmTodosOsWorkflows()
    {
        foreach (string nome in new[] { "ci.yml", "publicar.yml", "lockfile.yml" })
            Assert.Contains("persist-credentials: false", Ler(".github", "workflows", nome));
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("--locked-mode", publicar);
        Assert.Contains("-p:RestoreLockedMode=true", publicar);
        string ci = Ler(".github", "workflows", "ci.yml");
        // Auditoria fail-closed: erro ou saída estranha reprova, no
        // script compartilhado exercitado por fixtures no CI.
        string auditoria = Ler("scripts", "distribuicao", "auditoria-nuget.ps1");
        Assert.Contains("Auditoria falhou", auditoria);
        Assert.Contains("Auditoria inconclusiva", auditoria);
        Assert.Contains("testar-auditoria-nuget.ps1", ci);
        Assert.Contains("relatar-falhas-trx.ps1", ci);
        Assert.Contains("testar-relatar-falhas-trx.ps1", ci);
        Assert.Contains("relatar-falhas-trx.ps1",
            Ler(".github", "workflows", "publicar.yml"));
        string nuget = Ler("nuget.config");
        Assert.Contains("https://api.nuget.org/v3/index.json", nuget);
        Assert.Contains("<clear />", nuget);
        Assert.Contains("packageSourceMapping", nuget);
    }

    [Fact]
    public void Publicacao_TemModoSimularSemRelease()
    {
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("options: [simular, publicar]", publicar);
        Assert.Contains("default: simular", publicar);
        Assert.Contains("if: inputs.modo == 'publicar'", publicar);
        Assert.Contains("hasDescribes", Ler("scripts", "distribuicao", "verificar-pacotes.ps1"));
        // O arquivo de hashes também entra na atestação de proveniência.
        int atestacao = publicar.IndexOf("attest-build-provenance@", StringComparison.Ordinal);
        Assert.True(publicar.IndexOf("SHA256SUMS.txt", atestacao, StringComparison.Ordinal) > atestacao);
    }

    [Fact]
    public void Ci_TemSmokeDePublishSemPublicar()
    {
        string ci = Ler(".github", "workflows", "ci.yml");
        Assert.Contains("smoke-publish:", ci);
        Assert.Contains("dotnet publish ResetExplode.csproj -c Release -r win-x64", ci);
        Assert.Contains("dotnet publish ResetExplode.csproj -c Release -r win-x86", ci);
        Assert.Contains("--versao", ci);
        // O modo headless tambem executa nos dois binarios (ci e publicar).
        Assert.Contains("--resumo-historico", ci);
        Assert.Contains("--resumo-historico",
            Ler(".github", "workflows", "publicar.yml"));
        // O binario x86 tambem executa no smoke (ci e publicar).
        Assert.Contains("./dist32/ResetExplode-x86.exe", ci);
        Assert.Contains("./dist32/ResetExplode-x86.exe",
            Ler(".github", "workflows", "publicar.yml"));
        // Smoke nao sobe artefato nem publica: upload so no publicar.yml.
        string smoke = ci[ci.IndexOf("smoke-publish:", StringComparison.Ordinal)..];
        Assert.DoesNotContain("upload-artifact", smoke);
        Assert.DoesNotContain("gh release", smoke);
    }

    [Fact]
    public void Lockfile_CobreRidsDaPublicacao()
    {
        // Sem os RIDs no lockfile, o publish travado falha com NU1004
        // (provado na simulação da publicação).
        Assert.Contains("<RuntimeIdentifiers>win-x64;win-x86</RuntimeIdentifiers>", Ler("ResetExplode.csproj"));
        string lockfile = Ler("packages.lock.json");
        Assert.Contains("net8.0-windows7.0/win-x64", lockfile);
        Assert.Contains("net8.0-windows7.0/win-x86", lockfile);
        // Arquivo único declarado: ILLink.Tasks implícito consta no lockfile.
        Assert.Contains("<PublishSingleFile>true</PublishSingleFile>", Ler("ResetExplode.csproj"));
        Assert.Contains("Microsoft.NET.ILLink.Tasks", lockfile);
    }

    [Fact]
    public void PublicarBat_ParidadeComRelease()
    {
        // A logica saiu do .bat para o publicar-local.ps1 em staging:
        // falha de build/prova nao apaga mais o pacote anterior.
        string local = Ler("scripts", "distribuicao", "publicar-local.ps1");
        Assert.Contains("--locked-mode", local);
        Assert.Contains("-p:RestoreLockedMode=true", local);
        Assert.Contains("Residuo desconhecido", local);
        Assert.Contains("Hash divergente", local);
        Assert.Contains("staging", local);
        Assert.Contains("ficou intacto", local);
        // Prova do binário: --versao exato do csproj antes dos hashes,
        // outra arquitetura conferida e subpasta recusada.
        Assert.Contains("--versao", local);
        Assert.Contains("RESET EXPLODE ' + $versao", local);
        Assert.Contains("Subpasta inesperada", local);
        Assert.True(local.IndexOf("--versao", StringComparison.Ordinal) <
                    local.IndexOf("SHA256SUMS.txt') -Encoding ascii", StringComparison.Ordinal));
        // A fixture do staging roda nos dois workflows.
        Assert.Contains("testar-publicar-local.ps1", Ler(".github", "workflows", "ci.yml"));
        Assert.Contains("testar-publicar-local.ps1", Ler(".github", "workflows", "publicar.yml"));
    }

    [Fact]
    public void LeiaMe_ExplicaHashSeparadoEAtestacao()
    {
        // O SHA256SUMS.txt não vai dentro do zip: o LEIA-ME precisa dizer
        // que é download separado da mesma release e como verificar a
        // atestação de proveniência.
        string leiaMe = Ler("LEIA-ME.txt");
        Assert.Contains("download separado, não vem", leiaMe);
        Assert.Contains("gh attestation verify", leiaMe);
    }

    [Fact]
    public void Publicacao_ValidaSbomAlemDoBasico()
    {
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("verificar-pacotes.ps1", publicar);
        string verificar = Ler("scripts", "distribuicao", "verificar-pacotes.ps1");
        Assert.Contains("idsArquivosUnicos", verificar);
        Assert.Contains("idsTodosUnicos", verificar);
        Assert.Contains("checksumsRuins", verificar);
        Assert.Contains("[0-9a-f]{128}", verificar);
        Assert.Contains("[0-9a-f]{64}", verificar);
        Assert.Contains("documentNamespace -cne", verificar);
        Assert.Contains("sbom/$Sha", verificar);
        Assert.Contains("[0-9a-f]{40}", verificar);
        // Fail-opens fechados: zip pela entrada completa, PE com
        // assinatura e FileVersion com fronteira de ponto.
        Assert.Contains("FullName", verificar);
        Assert.Contains("sem assinatura MZ", verificar);
        Assert.Contains("testar-verificar-pacotes.ps1",
            Ler(".github", "workflows", "ci.yml"));
    }

    [Fact]
    public void MapaDeLicencas_CobreLockfileEDrivers()
    {
        // SBOM com licenca/supplier: mapa curado precisa cobrir exatamente
        // os pacotes que embarcam e as pastas de drivers embutidos.
        using var mapa = System.Text.Json.JsonDocument.Parse(
            Ler("scripts", "distribuicao", "licencas.json"));
        var noMapa = mapa.RootElement.GetProperty("packages")
            .EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var pacote in mapa.RootElement.GetProperty("packages").EnumerateObject())
        {
            Assert.False(string.IsNullOrWhiteSpace(
                pacote.Value.GetProperty("licenseConcluded").GetString()), pacote.Name);
            Assert.False(string.IsNullOrWhiteSpace(
                pacote.Value.GetProperty("supplier").GetString()), pacote.Name);
        }
        using var lockDoc = System.Text.Json.JsonDocument.Parse(Ler("packages.lock.json"));
        var noLock = new HashSet<string>();
        foreach (var tfm in lockDoc.RootElement.GetProperty("dependencies").EnumerateObject())
            foreach (var dep in tfm.Value.EnumerateObject())
            {
                if (dep.Name == "Microsoft.NET.ILLink.Tasks") continue;
                if (dep.Name.StartsWith("runtime.", StringComparison.Ordinal) && !dep.Name.StartsWith("runtime.win-", StringComparison.Ordinal)) continue;
                noLock.Add(dep.Name);
            }
        Assert.Equal(noLock.OrderBy(n => n), noMapa.OrderBy(n => n));
        var pastas = File.ReadAllLines(Path.Combine(Raiz, "Drivers", "SHA256SUMS.txt"))
            .Select(l => l.Split("  ", 2)[1].Split('/')[0]).Distinct().OrderBy(n => n);
        var driversNoMapa = mapa.RootElement.GetProperty("drivers")
            .EnumerateObject().Select(p => p.Name).OrderBy(n => n);
        Assert.Equal(pastas, driversNoMapa);
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("scripts/distribuicao/licencas.json", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
        Assert.Contains("licenseConcluded = $licenca.licenseConcluded", Ler("scripts", "distribuicao", "gerar-sbom.ps1"));
    }

    [Fact]
    public void Publicacao_SbomAvisaDriverSemLicencaConcluida()
    {
        // Driver embutido com licenseConcluded NOASSERTION (estado real
        // dos 4 grupos em licencas.json) nao pode passar em silencio:
        // o gerador sinaliza com ::warning e continua gerando.
        string gerar = Ler("scripts", "distribuicao", "gerar-sbom.ps1");
        Assert.Contains("licenseConcluded = $licencaDriver.licenseConcluded", gerar);
        Assert.Contains("$licencaDriver.licenseConcluded -eq \"NOASSERTION\"", gerar);
        Assert.Contains("::warning title=SBOM driver sem licenca concluida", gerar);
        Assert.Contains("driver NOASSERTION avisa e gera",
            Ler("scripts", "distribuicao", "testar-gerar-sbom.ps1"));
    }

    [Fact]
    public void Publicacao_ConferenciaDeOrigemEmScriptTestavel()
    {
        // A conferência de confirmação/origem/versão saiu do YAML para
        // script versionado, exercitado por fixtures no CI: recusas
        // (confirmação, branch, tag, NOVIDADES, README) provadas sem
        // publicar nada.
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("scripts/distribuicao/conferir-origem.ps1", publicar);
        string script = Ler("scripts", "distribuicao", "conferir-origem.ps1");
        Assert.Contains("PUBLICAR", script);
        Assert.Contains("SIMULAR", script);
        Assert.Contains("refs/heads/main", script);
        Assert.Contains("Novidades divergentes", script);
        string ci = Ler(".github", "workflows", "ci.yml");
        Assert.Contains("testar-conferir-origem.ps1", ci);
        string fixtures = Ler("scripts", "distribuicao", "testar-conferir-origem.ps1");
        Assert.Contains("branch qualquer recusa", fixtures);
        Assert.Contains("tag divergente recusa", fixtures);
    }

    [Fact]
    public void Versao_UnicaEntreCsprojReadmeNovidadesETela()
    {
        // Identidade de versão única: csproj manda; README e NOVIDADES
        // falam da mesma versão curta e a tela deriva da assembly, sem
        // versão hardcoded no XAML para divergir num bump futuro.
        XDocument csproj = XDocument.Load(Path.Combine(Raiz, "ResetExplode.csproj"));
        string versao = csproj.Descendants("Version").First().Value;
        string curta = string.Join(".", versao.Split('.').Take(2));
        Assert.Contains($"# RESET EXPLODE — v{curta}",
            File.ReadLines(Path.Combine(Raiz, "README.md")).First());
        Assert.Equal($"## Novidades da v{curta}",
            File.ReadLines(Path.Combine(Raiz, "NOVIDADES.md")).First().Trim());
        string xaml = Ler("MainWindow.xaml");
        Assert.DoesNotContain($"Text=\"v{curta}\"", xaml);
        Assert.Contains("SideVersion.Text", Ler("MainWindow.xaml.cs"));
        // Interface do README lista a página Histórico (22 páginas).
        Assert.Contains("Histórico, Sistema", Ler("README.md"));
    }

    [Fact]
    public void NovidadesDaVersaoAtual_ExplicamPrimeiraPublicacaoDoFork()
    {
        // As notas da release são só a seção atual: sem este bloco quem
        // baixa não sabe que é o fork, de quem é o original, por que o
        // SmartScreen avisa nem como conferir hash/SBOM/atestação.
        string novidades = Ler("NOVIDADES.md");
        string atual = novidades.Split("## Novidades da v")[1];
        foreach (string marcador in new[]
        {
            "Primeira publicação deste fork", "Gustavo", "SmartScreen",
            "SHA256SUMS.txt", "sbom.spdx.json", "PawnIO", "experimental",
        })
            Assert.Contains(marcador, atual);
    }

    [Fact]
    public void Hashes_ConjuntoExatoEmScriptTestavel()
    {
        // Reconferência antiga só olhava linhas presentes: apagar uma
        // linha do SHA256SUMS passava. Agora gerar/conferir é script
        // único com conjunto exato, exercitado por fixtures no CI, e o
        // job release faz checkout esparso só dos scripts para reusá-lo.
        string publicar = Ler(".github", "workflows", "publicar.yml");
        Assert.Contains("hashes.ps1 -Modo gerar", publicar);
        // Build, job release e simulacao-release reconferem os hashes.
        Assert.Equal(3, publicar.Split("hashes.ps1 -Modo conferir").Length - 1);
        Assert.Contains("sparse-checkout-cone-mode: false", publicar);
        Assert.Contains("packages.lock.json", publicar);
        Assert.Equal(3, publicar.Split("-RaizFonte .").Length - 1);
        string script = Ler("scripts", "distribuicao", "hashes.ps1");
        Assert.Contains("Hash ausente", script);
        Assert.Contains("Hash duplicado", script);
        Assert.Contains("Hash estranho", script);
        Assert.Contains("testar-hashes.ps1", Ler(".github", "workflows", "ci.yml"));
        // Publicar (inclusive por tag fora da main) roda as mesmas
        // fixtures de distribuição do CI antes de empacotar.
        foreach (string fixture in new[]
                 {
                     "testar-conferir-origem.ps1", "testar-auditoria-nuget.ps1",
                     "testar-hashes.ps1", "testar-verificar-pacotes.ps1",
                     "testar-montar-pacotes.ps1", "testar-gerar-sbom.ps1",
                     "testar-publicar-release.ps1", "testar-publicar-local.ps1",
                     "testar-relatar-falhas-trx.ps1",
                 })
            Assert.Contains(fixture, publicar);
        // Build, job release e simulação verificam pacotes/notas com o
        // commit: o job que publica não reconfere menos que a simulação.
        Assert.Equal(3, publicar.Split(
            "verificar-pacotes.ps1 -Versao $env:VERSAO -Sha $env:GITHUB_SHA").Length - 1);
        int reconferencia = publicar.IndexOf(
            "Reconferir hashes e pacotes antes de publicar", StringComparison.Ordinal);
        int atestar = publicar.IndexOf("Atestar proveniência", StringComparison.Ordinal);
        Assert.True(reconferencia >= 0 && reconferencia < atestar);
        string verificar = Ler("scripts", "distribuicao", "verificar-pacotes.ps1");
        Assert.Contains("NOTAS-RELEASE.md", verificar);
        Assert.Contains("Notas divergentes", verificar);
        // Atestacao entre preparar e finalizar, so dos seis assets
        // recebidos: NOTAS-RELEASE.md vira o corpo, nao e asset.
        int preparar = publicar.IndexOf("-Fase preparar", StringComparison.Ordinal);
        int finalizar = publicar.IndexOf("-Fase finalizar", StringComparison.Ordinal);
        Assert.True(preparar >= 0 && preparar < atestar && atestar < finalizar);
        int atestacao = publicar.IndexOf("attest-build-provenance@", StringComparison.Ordinal);
        string sujeitos = publicar[atestacao..publicar.IndexOf(
            "- name: Atualizar release", atestacao, StringComparison.Ordinal)];
        Assert.DoesNotContain("NOTAS-RELEASE.md", sujeitos);
        Assert.Contains("SHA256SUMS.txt", sujeitos);
    }

    [Fact]
    public void RitualPosPublicacao_CitaDownloadSecurityENovidades()
    {
        // Documentos em tempo neutro: publicar nao exige reescrever
        // Download/SECURITY; so a secao da versao no NOVIDADES muda.
        string readme = Ler("README.md");
        Assert.Contains("atualize a seção da versão no `NOVIDADES.md`", readme);
        Assert.DoesNotContain("ainda não publicou uma release", readme);
        Assert.Contains("Primeira publicação deste fork", readme);
        Assert.DoesNotContain("primeira release deste fork não sai",
            Ler("SECURITY.md"));
        string leiame = Ler("LEIA-ME.txt");
        Assert.Contains("--versao", leiame);
        Assert.Contains("--resumo-historico", leiame);
        Assert.Contains("%AppData%\\ResetExplode", leiame);
    }

    [Fact]
    public void SegurancaESuporte_HonestosPreRelease()
    {
        // Sem release publicada ainda, o SECURITY não pode apontar para
        // releases/latest como se existisse, nem prometer SLA de equipe.
        string security = Ler("SECURITY.md");
        Assert.DoesNotContain("releases/latest", security);
        Assert.Contains("meta de boa-fé", security);
        Assert.Contains("Report a vulnerability", security);
        string bug = Ler(".github", "ISSUE_TEMPLATE", "bug.yml");
        Assert.Contains("Relatar um problema", bug);
        Assert.Contains("Não inclua dados pessoais", bug);
        string config = Ler(".github", "ISSUE_TEMPLATE", "config.yml");
        Assert.Contains("blank_issues_enabled: false", config);
        Assert.Contains("security/advisories/new", config);
    }

    [Fact]
    public void Sdk_FaixaFixadaEmGlobalJson()
    {
        // SDK flutuante (8.0.x) fazia simulação e publicação em dias
        // diferentes embutirem runtime packs diferentes: a faixa fica
        // fixada no global.json e os três workflows leem dele.
        string global = Ler("global.json");
        Assert.Contains("\"version\": \"8.0.100\"", global);
        Assert.Contains("latestFeature", global);
        foreach (string nome in new[] { "ci.yml", "publicar.yml", "lockfile.yml" })
        {
            string workflow = Ler(".github", "workflows", nome);
            Assert.Contains("global-json-file: global.json", workflow);
            Assert.DoesNotContain("dotnet-version:", workflow);
        }
    }

    [Fact]
    public void Download_GuiaDeArquivoEChecklistNasNotas()
    {
        string readme = Ler("README.md");
        Assert.Contains("ResetExplode.zip", readme);
        Assert.Contains("sem os documentos do zip", readme);
        Assert.Contains("arquivo separado, não vem no zip", readme);
        string novidades = Ler("NOVIDADES.md");
        Assert.Contains("Qual arquivo baixar", novidades);
        Assert.Contains("Windows 10/11 de 64 bits", novidades);
    }

    [Fact]
    public void TemplateDeBug_PedeArquiteturaWindowsOrigemESensores()
    {
        string bug = Ler(".github", "ISSUE_TEMPLATE", "bug.yml");
        foreach (string id in new[] { "id: arquitetura", "id: windows", "id: origem", "id: sensores" })
            Assert.Contains(id, bug);
        Assert.Contains("x86 experimental", bug);
        Assert.Contains("PawnIO", bug);
    }
}
