using System.Text.Json;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Atualização automática (GAB-7), núcleo puro: só a release oficial do
/// fork, versão concordando em tag/título/notas, conjunto exato de
/// assets e de hashes, nunca downgrade. Nenhum teste aqui toca rede ou
/// disco: a release é JSON montado na mão, como a API do GitHub entrega.
/// </summary>
public sealed class AppUpdateTests
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private static string ReleaseJson(
        string tag = "latest",
        string name = "RESET EXPLODE 0.18.0 (versão mais recente)",
        string body = "Versao 0.18.0 - commit " + Commit + "\n\nNotas.",
        bool draft = false, bool prerelease = false,
        Func<List<Dictionary<string, object>>, List<Dictionary<string, object>>>? mutate = null)
    {
        var assets = AppUpdate.ExpectedAssets.Select(assetName =>
            new Dictionary<string, object>
            {
                ["name"] = assetName,
                ["state"] = "uploaded",
                ["size"] = 123456L,
                ["browser_download_url"] =
                    $"https://github.com/GabOliSilva/ResetExplode/releases/download/{tag}/{assetName}",
                ["digest"] = "sha256:" + Hash,
            }).ToList();
        if (mutate != null) assets = mutate(assets);
        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["tag_name"] = tag,
            ["name"] = name,
            ["body"] = body,
            ["draft"] = draft,
            ["prerelease"] = prerelease,
            ["assets"] = assets,
        });
    }

    [Theory]
    [InlineData("0.17.0", true)]
    [InlineData("1.0.0", true)]
    [InlineData("10.20.30", true)]
    [InlineData("0.17", false)]
    [InlineData("v0.17.0", false)]
    [InlineData("0.17.0-beta", false)]
    [InlineData("01.2.3", false)]
    [InlineData("0.17.0 ", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Versao_Estrita(string? text, bool ok) =>
        Assert.Equal(ok, AppUpdate.TryParseVersion(text, out _));

    [Fact]
    public void Decisao_SoVersaoMaiorAtualiza()
    {
        var current = new Version(0, 17, 0);
        Assert.Equal(AppUpdate.Decision.UpdateAvailable,
            AppUpdate.Decide(current, new Version(0, 17, 1)));
        Assert.Equal(AppUpdate.Decision.UpdateAvailable,
            AppUpdate.Decide(current, new Version(1, 0, 0)));
        Assert.Equal(AppUpdate.Decision.UpToDate,
            AppUpdate.Decide(current, new Version(0, 17, 0)));
        // Downgrade nunca: release menor que a instalada é ignorada.
        Assert.Equal(AppUpdate.Decision.UpToDate,
            AppUpdate.Decide(current, new Version(0, 16, 9)));
    }

    [Fact]
    public void VerificacaoAutomatica_RespeitaIntervaloERelogio()
    {
        var now = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(AppUpdate.AutoCheckDue(null, now));
        Assert.False(AppUpdate.AutoCheckDue(now.AddHours(-23), now));
        Assert.True(AppUpdate.AutoCheckDue(now.AddHours(-24), now));
        Assert.True(AppUpdate.AutoCheckDue(now.AddDays(2), now)); // carimbo futuro não trava
    }

    [Fact]
    public void ReleaseOficialLatest_EhAceita()
    {
        AppUpdate.Release? release = AppUpdate.ParseRelease(ReleaseJson(), out string error);
        Assert.Equal("", error);
        Assert.NotNull(release);
        Assert.Equal(new Version(0, 18, 0), release!.Version);
        Assert.Equal("latest", release.Tag);
        Assert.Equal(Commit, release.Commit);
        Assert.Equal(AppUpdate.ExpectedAssets.Length, release.Assets.Count);
    }

    [Fact]
    public void ReleaseComTagDeVersao_ConcordandoEhAceita()
    {
        Assert.NotNull(AppUpdate.ParseRelease(ReleaseJson(tag: "v0.18.0"), out _));
        Assert.NotNull(AppUpdate.ParseRelease(ReleaseJson(tag: "v0.18"), out _));
    }

    [Fact]
    public void ReleaseDeTagCurtaComPatch_TituloDoPublicadorEhAceita()
    {
        // Formato real do publicar-release.ps1 no modo tag: tag curta
        // v0.18, versão completa 0.18.4 no título e nas notas. Antes a
        // tag curta virava 0.18.0 e a release era recusada inteira.
        AppUpdate.Release? release = AppUpdate.ParseRelease(ReleaseJson(
            tag: "v0.18",
            name: "RESET EXPLODE 0.18.4 (versão v0.18)",
            body: "Versao 0.18.4 - commit " + Commit + "\n\nNotas."), out string error);
        Assert.Equal("", error);
        Assert.NotNull(release);
        Assert.Equal(new Version(0, 18, 4), release!.Version);
    }

    [Theory]
    [InlineData("v0.19.0")] // tag diverge do título/notas
    [InlineData("v0.19")] // tag curta de outra linha também diverge
    [InlineData("v0.18.1")]
    [InlineData("main")]
    [InlineData("latest-candidato")]
    [InlineData("")]
    public void TagEstranhaOuDivergente_Recusa(string tag) =>
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(tag: tag), out _));

    [Fact]
    public void TituloOuNotasDivergentes_Recusam()
    {
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(
            name: "RESET EXPLODE 0.19.0 (versão mais recente)"), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(
            body: "Versao 0.19.0 - commit " + Commit), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(name: "Nova versão!"), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(body: "Notas sem cabeçalho."), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(
            body: "Versao 0.18.0 - commit xyz"), out _));
    }

    [Fact]
    public void RascunhoEPreRelease_NuncaAtualizam()
    {
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(draft: true), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(prerelease: true), out _));
    }

    [Fact]
    public void AssetFaltandoSobrandoDuplicadoOuEstranho_Recusa()
    {
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
            a.Take(a.Count - 1).ToList()), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
        {
            a.Add(new Dictionary<string, object>(a[0]) { ["name"] = "extra.exe" });
            return a;
        }), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
        {
            a.Add(new Dictionary<string, object>(a[0]));
            return a;
        }), out _));
        // Mesmo nome, outro repositório: URL fora da allowlist.
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
        {
            a[0]["browser_download_url"] =
                "https://github.com/GustavoReset/ResetExplode/releases/download/latest/ResetExplode.exe";
            return a;
        }), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
        {
            a[0]["state"] = "starter";
            return a;
        }), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
        {
            a[0]["size"] = 0L;
            return a;
        }), out _));
        Assert.Null(AppUpdate.ParseRelease(ReleaseJson(mutate: a =>
        {
            a[0]["digest"] = "md5:abc";
            return a;
        }), out _));
    }

    [Theory]
    [InlineData("https://github.com/GabOliSilva/ResetExplode/releases/download/latest/ResetExplode.zip", true)]
    [InlineData("http://github.com/GabOliSilva/ResetExplode/releases/download/latest/ResetExplode.zip", false)]
    [InlineData("https://github.com/GabOliSilva/ResetExplode/releases/download/latest/ResetExplode-x86.zip", false)]
    [InlineData("https://github.com/GabOliSilva/ResetExplode/releases/download/v0.18.0/ResetExplode.zip", false)]
    [InlineData("https://github.com/GabOliSilva/ResetExplode/archive/refs/heads/main.zip", false)]
    [InlineData("https://evil.example/GabOliSilva/ResetExplode/releases/download/latest/ResetExplode.zip", false)]
    [InlineData("https://user@github.com/GabOliSilva/ResetExplode/releases/download/latest/ResetExplode.zip", false)]
    [InlineData("https://github.com:8443/GabOliSilva/ResetExplode/releases/download/latest/ResetExplode.zip", false)]
    [InlineData(null, false)]
    public void UrlDeDownload_SoCanonicoDoFork(string? url, bool ok) =>
        Assert.Equal(ok, AppUpdate.IsAllowedDownloadUrl(url, "latest", "ResetExplode.zip"));

    [Theory]
    [InlineData("https://objects.githubusercontent.com/github-production-release-asset/1/abc", true)]
    [InlineData("https://release-assets.githubusercontent.com/github-production-release-asset/1/abc", true)]
    [InlineData("https://codeload.github.com/GabOliSilva/ResetExplode/zip/main", false)]
    [InlineData("http://objects.githubusercontent.com/abc", false)]
    [InlineData("https://objects.githubusercontent.com.evil.example/abc", false)]
    public void UrlFinal_SoHostsDeConteudoDoGitHub(string url, bool ok) =>
        Assert.Equal(ok, AppUpdate.IsAllowedFinalUrl(url, "latest", "ResetExplode.zip"));

    private static string SumsText(params string[] omit) =>
        string.Join("\r\n", AppUpdate.HashedAssets
            .Where(n => !omit.Contains(n))
            .Select(n => Hash + "  " + n)) + "\r\n";

    [Fact]
    public void Sha256Sums_ConjuntoExato()
    {
        Dictionary<string, string>? sums = AppUpdate.ParseSha256Sums(SumsText());
        Assert.NotNull(sums);
        Assert.Equal(AppUpdate.HashedAssets.Length, sums!.Count);
        Assert.Equal(Hash, sums["ResetExplode.zip"]);
        // Linha removida reprova o arquivo inteiro.
        Assert.Null(AppUpdate.ParseSha256Sums(SumsText("sbom.spdx.json")));
        // Linha extra, duplicada, maiúscula ou com um espaço só: reprova.
        Assert.Null(AppUpdate.ParseSha256Sums(SumsText() + Hash + "  extra.txt\r\n"));
        Assert.Null(AppUpdate.ParseSha256Sums(SumsText() + Hash + "  ResetExplode.zip\r\n"));
        Assert.Null(AppUpdate.ParseSha256Sums(SumsText().Replace(Hash, Hash.ToUpperInvariant())));
        Assert.Null(AppUpdate.ParseSha256Sums(SumsText().Replace("  ", " ")));
        Assert.Null(AppUpdate.ParseSha256Sums(""));
        Assert.Null(AppUpdate.ParseSha256Sums(null));
    }

    [Fact]
    public void DigestDaApi_PrecisaConcordarComSums()
    {
        var withDigest = new AppUpdate.Asset("ResetExplode.zip", "https://x", 1, "sha256:" + Hash);
        Assert.True(AppUpdate.DigestAgrees(withDigest, Hash));
        Assert.False(AppUpdate.DigestAgrees(withDigest,
            "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"));
        var without = new AppUpdate.Asset("ResetExplode.zip", "https://x", 1, null);
        Assert.True(AppUpdate.DigestAgrees(without, Hash));
    }

    [Fact]
    public void NomesPorArquitetura()
    {
        Assert.Equal("ResetExplode.exe", AppUpdate.ExeAssetName(true));
        Assert.Equal("ResetExplode-x86.exe", AppUpdate.ExeAssetName(false));
    }

    [Fact]
    public void Textos_SaoHonestosSobreOrigemERollback()
    {
        AppUpdate.Release release = AppUpdate.ParseRelease(ReleaseJson(), out _)!;
        string prompt = AppUpdate.PromptText(new Version(0, 17, 0), release, 150_000_000);
        Assert.Contains("v0.18.0", prompt);
        Assert.Contains("v0.17.0", prompt);
        Assert.Contains("SHA-256", prompt);
        Assert.Contains("volta automaticamente", prompt);
        Assert.Contains("v0.17.0", AppUpdate.UpToDateText(new Version(0, 17, 0)));
        Assert.Contains("Ainda não há publicação oficial", AppUpdate.NoReleaseText);
    }
    [Fact]
    public void Cancelamento_DizAFaseReal()
    {
        Assert.Equal("CANCELAR VERIFICAÇÃO",
            AppUpdate.CancelLabel(AppUpdate.Phase.Checking));
        Assert.Equal("CANCELAR DOWNLOAD",
            AppUpdate.CancelLabel(AppUpdate.Phase.Downloading));
        Assert.Contains("Verificação de atualização cancelada",
            AppUpdate.CancelledText(AppUpdate.Phase.Checking, byUser: true));
        Assert.Contains("Download da atualização cancelado",
            AppUpdate.CancelledText(AppUpdate.Phase.Downloading, byUser: true));
        Assert.Contains("verificação de atualização demorou demais",
            AppUpdate.CancelledText(AppUpdate.Phase.Checking, byUser: false));
        Assert.Contains("download da atualização demorou demais",
            AppUpdate.CancelledText(AppUpdate.Phase.Downloading, byUser: false));
    }

}
