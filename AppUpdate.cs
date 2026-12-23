using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Núcleo puro da atualização automática (GAB-7): decisão de Gabriel em
/// 2026-12-14 de que o usuário não deve rodar script para atualizar.
/// Tudo aqui é determinístico e testável sem rede nem disco: versão
/// estrita, leitura da release oficial do fork, SHA256SUMS com conjunto
/// exato, allowlist de URLs e a decisão atualizar/não atualizar.
///
/// Regras de segurança que este módulo impõe antes de qualquer download:
/// - só a release mais recente do fork GabOliSilva/ResetExplode, nunca a
///   branch main nem outro repositório;
/// - rascunho (draft) e pré-release nunca viram atualização;
/// - a versão precisa concordar em três lugares (tag, título e primeira
///   linha das notas) — divergência recusa a release inteira;
/// - só atualização para versão estritamente maior (nunca downgrade,
///   nunca reinstalar a mesma);
/// - o conjunto de assets é exato e cada URL precisa ser o endereço
///   canônico de download daquele asset naquela tag.
/// O hash SHA-256 prova que o arquivo baixado é o que a release declara
/// (integridade contra corrupção e troca no caminho); ele não substitui
/// assinatura digital, que o projeto não tem por custo zero — a origem é
/// a conta oficial do fork no GitHub, conferida pela allowlist.
/// </summary>
internal static class AppUpdate
{
    /// <summary>Fase da atualização em andamento: o botão de cancelar
    /// e o texto do cancelamento dizem a fase real — cancelar na
    /// verificação não é "download cancelado".</summary>
    internal enum Phase { Checking, Downloading }

    internal static string CancelLabel(Phase phase) => phase switch
    {
        Phase.Downloading => "CANCELAR DOWNLOAD",
        _ => "CANCELAR VERIFICAÇÃO",
    };

    internal static string CancelAccessibleName(Phase phase) => phase switch
    {
        Phase.Downloading => "CANCELAR DOWNLOAD da atualização",
        _ => "CANCELAR VERIFICAÇÃO de atualização",
    };

    internal static string CancelledText(Phase phase, bool byUser) =>
        (phase, byUser) switch
        {
            (Phase.Downloading, true) =>
                "Download da atualização cancelado; nada foi alterado.",
            (Phase.Downloading, false) =>
                "O download da atualização demorou demais e foi " +
                "interrompido; nada foi alterado. Tente de novo.",
            (_, true) =>
                "Verificação de atualização cancelada; nada foi alterado.",
            _ =>
                "A verificação de atualização demorou demais e foi " +
                "interrompida; nada foi alterado. Tente de novo.",
        };

    internal const string Repo = "GabOliSilva/ResetExplode";
    internal const string LatestReleaseUrl =
        "https://api.github.com/repos/GabOliSilva/ResetExplode/releases/latest";
    internal const string ReleasesPageUrl =
        "https://github.com/GabOliSilva/ResetExplode/releases";

    /// <summary>Intervalo mínimo entre verificações automáticas.</summary>
    internal static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);

    /// <summary>Assets que toda release oficial precisa ter, nem mais nem menos.</summary>
    internal static readonly string[] ExpectedAssets =
    {
        "ResetExplode.exe",
        "ResetExplode-x86.exe",
        "ResetExplode.zip",
        "ResetExplode-x86.zip",
        "SHA256SUMS.txt",
        "sbom.spdx.json",
    };

    /// <summary>Arquivos cobertos pelo SHA256SUMS.txt (todos menos ele mesmo).</summary>
    internal static readonly string[] HashedAssets =
    {
        "ResetExplode.exe",
        "ResetExplode-x86.exe",
        "ResetExplode.zip",
        "ResetExplode-x86.zip",
        "sbom.spdx.json",
    };


    internal sealed record Asset(string Name, string Url, long Size, string? Digest);

    internal sealed record Release(
        Version Version, string Tag, string Commit,
        IReadOnlyDictionary<string, Asset> Assets)
    {
        internal string VersionText => Version.ToString(3);
    }

    internal enum Decision
    {
        /// <summary>Release igual ou menor: nada a fazer.</summary>
        UpToDate,
        /// <summary>Versão maior disponível.</summary>
        UpdateAvailable,
    }

    // ---------- versão ----------

    /// <summary>
    /// Versão estrita maior.menor.patch, sem zeros à esquerda nem sufixo:
    /// o mesmo formato que a publicação exige do csproj. "0.17", "v0.17.0",
    /// "0.17.0-beta" e "01.2.3" são recusados aqui; quem lê tag/título
    /// extrai o trecho antes de chamar.
    /// </summary>
    internal static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrEmpty(text)) return false;
        Match m = VersionRegexPattern.Match(text);
        if (!m.Success) return false;
        version = new Version(
            int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        return true;
    }

    private static readonly Regex VersionRegexPattern = new(@"^(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})$", RegexOptions.CultureInvariant);

    internal static Decision Decide(Version current, Version release) =>
        release > current ? Decision.UpdateAvailable : Decision.UpToDate;

    /// <summary>
    /// Verificação automática vencida? Sem registro anterior, sim. Relógio
    /// que andou para trás (última verificação no futuro) também vence:
    /// travar para sempre por um carimbo futuro seria pior que conferir.
    /// </summary>
    internal static bool AutoCheckDue(DateTime? lastCheckUtc, DateTime nowUtc) =>
        lastCheckUtc is not { } last || last > nowUtc ||
        nowUtc - last >= AutoCheckInterval;

    // ---------- nomes por arquitetura ----------

    internal static string ExeAssetName(bool is64Bit) =>
        is64Bit ? "ResetExplode.exe" : "ResetExplode-x86.exe";


    // ---------- URLs ----------

    /// <summary>
    /// URL inicial de download: só o endereço canônico do asset na tag da
    /// release oficial. Qualquer outro dono, repo, caminho ou host é
    /// recusado antes da requisição.
    /// </summary>
    internal static bool IsAllowedDownloadUrl(string? url, string tag, string assetName)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo))
            return false;
        if (!uri.IsDefaultPort && uri.Port != 443) return false;
        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            return false;
        string expected = $"/{Repo}/releases/download/{tag}/{assetName}";
        return uri.AbsolutePath.Equals(expected, StringComparison.Ordinal) &&
               string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
    }

    /// <summary>
    /// URL final após redirects: o GitHub entrega o arquivo pelos hosts de
    /// conteúdo dele; qualquer outro destino final cancela o download.
    /// </summary>
    internal static bool IsAllowedFinalUrl(string? url, string tag, string assetName) =>
        IsAllowedDownloadUrl(url, tag, assetName) ||
        (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) &&
         uri.Scheme == Uri.UriSchemeHttps &&
         uri.IsDefaultPort &&
         string.IsNullOrEmpty(uri.UserInfo) &&
         (uri.Host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
          uri.Host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase)));

    // ---------- release ----------

    /// <summary>
    /// Lê a resposta de releases/latest. Devolve null (com o motivo) para
    /// qualquer coisa fora do formato oficial: rascunho, pré-release, tag
    /// estranha, versão divergente entre tag/título/notas, asset faltando,
    /// sobrando, duplicado, com tamanho inválido ou URL fora da allowlist.
    /// </summary>
    internal static Release? ParseRelease(string? json, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "A resposta da verificação veio vazia.";
            return null;
        }
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json,
                new JsonDocumentOptions { MaxDepth = 32 });
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "A resposta da verificação não é uma release.";
                return null;
            }
            if (Bool(root, "draft") || Bool(root, "prerelease"))
            {
                error = "A release mais recente é rascunho ou pré-release; ignorada.";
                return null;
            }
            string tag = Str(root, "tag_name") ?? "";
            string name = Str(root, "name") ?? "";
            string body = Str(root, "body") ?? "";

            if (!TryVersionFromTag(tag, out Version? tagVersion))
            {
                error = "A tag da release não é reconhecida; atualização ignorada.";
                return null;
            }
            if (!TryVersionFromTitle(name, out Version titleVersion) ||
                !TryVersionFromNotes(body, out Version notesVersion, out string commit))
            {
                error = "A versão da release não está declarada no formato oficial; atualização ignorada.";
                return null;
            }
            if (titleVersion != notesVersion ||
                (tagVersion != null && !TagConcorda(tagVersion, titleVersion)))
            {
                error = "A versão da release diverge entre tag, título e notas; atualização ignorada.";
                return null;
            }

            if (!root.TryGetProperty("assets", out JsonElement assets) ||
                assets.ValueKind != JsonValueKind.Array)
            {
                error = "A release não lista os arquivos para baixar.";
                return null;
            }
            var map = new Dictionary<string, Asset>(StringComparer.Ordinal);
            foreach (JsonElement item in assets.EnumerateArray())
            {
                string assetName = Str(item, "name") ?? "";
                string url = Str(item, "browser_download_url") ?? "";
                string state = Str(item, "state") ?? "";
                long size = item.ValueKind == JsonValueKind.Object &&
                            item.TryGetProperty("size", out JsonElement sizeEl) &&
                            sizeEl.ValueKind == JsonValueKind.Number &&
                            sizeEl.TryGetInt64(out long parsed) ? parsed : -1;
                string? digest = Str(item, "digest");
                if (!ExpectedAssets.Contains(assetName, StringComparer.Ordinal) ||
                    map.ContainsKey(assetName) ||
                    !state.Equals("uploaded", StringComparison.Ordinal) ||
                    size <= 0 ||
                    !IsAllowedDownloadUrl(url, tag, assetName) ||
                    (digest != null && !IsSha256Digest(digest)))
                {
                    error = "A release tem arquivo fora do conjunto oficial; atualização ignorada.";
                    return null;
                }
                map[assetName] = new Asset(assetName, url, size, digest);
            }
            if (map.Count != ExpectedAssets.Length)
            {
                error = "A release está incompleta; atualização ignorada.";
                return null;
            }
            return new Release(titleVersion, tag, commit, map);
        }
        catch (JsonException ex)
        {
            AppLog.Warn("atualizacao", "Resposta da release ilegível.", ex);
            error = "A resposta da verificação não pôde ser lida.";
            return null;
        }
    }

    /// <summary>
    /// Tag oficial: "latest" (release móvel da publicação manual) ou
    /// "vMAIOR.MENOR[.PATCH]". Com "latest", a versão vem do título/notas
    /// e tagVersion volta null; com tag de versão, ela precisa concordar.
    /// </summary>
    internal static bool TryVersionFromTag(string? tag, out Version? version)
    {
        version = null;
        if (string.Equals(tag, "latest", StringComparison.Ordinal)) return true;
        if (tag == null || !tag.StartsWith('v')) return false;
        string rest = tag[1..];
        if (TryParseVersion(rest, out Version full))
        {
            version = full;
            return true;
        }
        // v0.17 (sem patch): a tag declara só maior.menor; o patch vem do
        // título/notas (0.17.4 casa com v0.17). Build -1 marca "sem patch"
        // para a concordância não exigir .0.
        Match m = ShortTagRegexPattern.Match(rest);
        if (!m.Success) return false;
        version = new Version(
            int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
        return true;
    }

    /// <summary>
    /// Tag completa precisa ser igual à versão do título; tag curta
    /// (v0.17, Build -1) precisa concordar em maior.menor, com o patch
    /// declarado no título/notas.
    /// </summary>
    internal static bool TagConcorda(Version tagVersion, Version titleVersion) =>
        tagVersion.Build >= 0
            ? tagVersion == titleVersion
            : tagVersion.Major == titleVersion.Major &&
              tagVersion.Minor == titleVersion.Minor;

    private static readonly Regex ShortTagRegexPattern = new(@"^(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})$", RegexOptions.CultureInvariant);

    /// <summary>Título oficial: "RESET EXPLODE 0.17.0 (versão mais recente)".</summary>
    internal static bool TryVersionFromTitle(string? name, out Version version)
    {
        version = new Version(0, 0, 0);
        if (name == null) return false;
        Match m = TitleRegexPattern.Match(name.Trim());
        return m.Success && TryParseVersion(m.Groups[1].Value, out version);
    }

    private static readonly Regex TitleRegexPattern = new(@"^RESET EXPLODE (\d+\.\d+\.\d+) \(.*\)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Primeira linha das notas, gerada pela publicação:
    /// "Versao 0.17.0 - commit &lt;sha de 40 hex&gt;".
    /// </summary>
    internal static bool TryVersionFromNotes(
        string? body, out Version version, out string commit)
    {
        version = new Version(0, 0, 0);
        commit = "";
        if (string.IsNullOrEmpty(body)) return false;
        string firstLine = body.Split('\n')[0].TrimEnd('\r').Trim();
        Match m = NotesRegexPattern.Match(firstLine);
        if (!m.Success || !TryParseVersion(m.Groups[1].Value, out version))
            return false;
        commit = m.Groups[2].Value.ToLowerInvariant();
        return true;
    }

    private static readonly Regex NotesRegexPattern = new(@"^Versao (\d+\.\d+\.\d+) - commit ([0-9a-fA-F]{40})$", RegexOptions.CultureInvariant);

    internal static bool IsSha256Digest(string? digest) =>
        digest != null && DigestRegexPattern.IsMatch(digest);

    private static readonly Regex DigestRegexPattern = new(@"^sha256:[0-9a-f]{64}$", RegexOptions.CultureInvariant);

    // ---------- SHA256SUMS ----------

    /// <summary>
    /// SHA256SUMS.txt com conjunto exato: uma linha
    /// "&lt;sha256 minúsculo&gt;  &lt;nome&gt;" para cada arquivo coberto,
    /// sem faltar, sobrar, duplicar ou malformar. Linha removida ou
    /// acrescentada reprova o arquivo inteiro.
    /// </summary>
    internal static Dictionary<string, string>? ParseSha256Sums(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 64_000) return null;
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0)
            {
                // Só a quebra final do arquivo é tolerada.
                if (i != lines.Length - 1) return null;
                continue;
            }
            Match m = SumsLineRegexPattern.Match(line);
            if (!m.Success) return null;
            string name = m.Groups[2].Value;
            if (!HashedAssets.Contains(name, StringComparer.Ordinal) ||
                map.ContainsKey(name))
                return null;
            map[name] = m.Groups[1].Value;
        }
        return map.Count == HashedAssets.Length ? map : null;
    }

    private static readonly Regex SumsLineRegexPattern = new(@"^([0-9a-f]{64})  (.+)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// O digest que a API declara para o asset (quando presente) precisa
    /// concordar com o SHA256SUMS: duas declarações da mesma release
    /// divergindo é sinal de release adulterada ou quebrada.
    /// </summary>
    internal static bool DigestAgrees(Asset asset, string sumsHash) =>
        asset.Digest == null ||
        asset.Digest.Equals("sha256:" + sumsHash, StringComparison.Ordinal);

    // ---------- textos ----------

    internal static string PromptText(Version current, Release release, long exeBytes) =>
        $"Há uma versão nova do RESET EXPLODE: v{release.VersionText} " +
        $"(você está na v{current.ToString(3)}).\n\n" +
        "Atualizar agora? O programa baixa o executável oficial " +
        $"({ByteSize.Binary(exeBytes)}), confere o SHA-256 contra o " +
        "SHA256SUMS.txt da release, substitui o executável e reabre " +
        "sozinho. Suas configurações e o histórico ficam onde estão " +
        "(%AppData%\\ResetExplode) e, se a versão nova não abrir, a " +
        "atual volta automaticamente.";

    internal static string UpToDateText(Version current) =>
        $"Você já está na versão mais recente publicada (v{current.ToString(3)}).";

    internal const string NoReleaseText =
        "Ainda não há publicação oficial do RESET EXPLODE para baixar. " +
        "Quando a primeira versão for publicada, a atualização passa a " +
        "ser oferecida aqui automaticamente.";

    private static string? Str(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty(name, out JsonElement v) &&
        v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty(name, out JsonElement v) &&
        v.ValueKind == JsonValueKind.True;
}

internal static class MutanteReguaTamanho
{
    internal static string Frase(long a, long b) =>
        $"{ByteSize.Binary(a)} livres de {ByteSize.Decimal(b)}";
}
