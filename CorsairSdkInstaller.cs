using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace ResetExplode;

/// <summary>
/// Baixa o SDK oficial da Corsair (github.com/CorsairOfficial/cue-sdk, última release) e extrai SOMENTE o iCUESDK.x64_2019.dll
/// para %AppData%\ResetExplode. Só roda quando o usuário confirma. A assinatura digital da DLL é verificada pelo Windows:
/// assinatura inválida, ausente ou de outro fabricante cancela a instalação.
/// </summary>
public static class CorsairSdkInstaller
{
    private const string Repo = "CorsairOfficial/cue-sdk";
    private const string DllName = "iCUESDK.x64_2019.dll";

    /// <summary>Tetos do pacote baixado e da DLL extraída (o SDK real é bem menor).</summary>
    internal const long MaxDownloadBytes = 200L * 1024 * 1024;
    internal const long MaxDllBytes = 100L * 1024 * 1024;

    /// <summary>Teto de entradas do zip: o pacote real tem poucas centenas.</summary>
    internal const int MaxZipEntries = 10_000;

    /// <summary>
    /// Só o repositório oficial: asset de release em github.com/CorsairOfficial/cue-sdk
    /// ou zipball da API para o mesmo repositório. Outro dono/repo é recusado.
    /// </summary>
    internal static bool IsAllowedDownloadUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)) return false;
        if (!uri.IsDefaultPort && uri.Port != 443) return false;
        string path = uri.AbsolutePath;
        if (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            return path.StartsWith("/CorsairOfficial/cue-sdk/", StringComparison.OrdinalIgnoreCase);
        if (uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase))
            return path.StartsWith("/repos/CorsairOfficial/cue-sdk/zipball", StringComparison.OrdinalIgnoreCase);
        return false;
    }

    /// <summary>
    /// URL final após redirects: o GitHub entrega o arquivo pelos hosts de
    /// conteúdo dele; qualquer outro destino final cancela o download.
    /// </summary>
    internal static bool IsAllowedFinalUrl(string? url) =>
        IsAllowedDownloadUrl(url)
        || (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(uri.UserInfo)
            && (uri.IsDefaultPort || uri.Port == 443)
            && (uri.Host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("codeload.github.com", StringComparison.OrdinalIgnoreCase)));

    public static string TargetPath => Path.Combine(AppSettings.Folder, DllName);

    private static readonly HttpClient Http = HttpClients.Create(
        TimeSpan.FromMinutes(5), "ResetExplode",
        accept: "application/vnd.github+json");

    /// <summary>Baixa, extrai e confere a DLL. Devolve um resumo para mostrar na tela; lança exceção com a explicação se falhar.</summary>
    public static async Task<string> InstallAsync(Action<string> progress, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        progress("Consultando a última versão do SDK no GitHub…");
        var (tag, urls) = ParseRelease(await HttpClients.GetStringCappedAsync(Http, $"https://api.github.com/repos/{Repo}/releases/latest", HttpClients.ApiMaxBytes, ct));
        if (urls.Count == 0) throw new InvalidOperationException("A release não tem nenhum arquivo .zip para baixar.");

        string tmpDir = Path.Combine(Path.GetTempPath(), "ResetExplode-cue-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            foreach (var (name, url) in urls)
            {
                ct.ThrowIfCancellationRequested();
                string zipPath = Path.Combine(tmpDir, "sdk.zip");
                progress($"Baixando {name}…");
                // Prazo total cabeçalhos+corpo (ResponseHeadersRead
                // deixa o corpo fora do Timeout do cliente).
                using var downloadDeadline =
                    CancellationTokenSource.CreateLinkedTokenSource(ct);
                downloadDeadline.CancelAfter(Http.Timeout);
                CancellationToken downloadToken = downloadDeadline.Token;
                using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, downloadToken))
                {
                    resp.EnsureSuccessStatusCode();
                    if (!IsAllowedFinalUrl(resp.RequestMessage?.RequestUri?.AbsoluteUri))
                        throw new InvalidOperationException(
                            "O download foi redirecionado para fora do GitHub; cancelado.");
                    long total = resp.Content.Headers.ContentLength ?? 0;
                    if (total > MaxDownloadBytes)
                        throw new InvalidOperationException("Pacote do SDK maior que o esperado; download cancelado.");
                    await using var src = await resp.Content.ReadAsStreamAsync(downloadToken);
                    await using var dst = File.Create(zipPath);
                    var buf = new byte[81920];
                    long done = 0; int n; long lastReport = 0;
                    while ((n = await src.ReadAsync(buf, downloadToken)) > 0)
                    {
                        done += n;
                        if (done > MaxDownloadBytes)
                            throw new InvalidOperationException("Pacote do SDK maior que o esperado; download cancelado.");
                        await dst.WriteAsync(buf.AsMemory(0, n), downloadToken);
                        if (done - lastReport > 1_000_000)
                        {
                            lastReport = done;
                            progress(FormatDownloadProgress(name, done, total));
                        }
                    }
                }

                ct.ThrowIfCancellationRequested();
                string? extracted;
                try { extracted = ExtractDll(zipPath, tmpDir); }
                catch (InvalidDataException ex)
                {
                    // Sem registro, "não achei a DLL" mascarava pacote corrompido.
                    AppLog.Warn("integracao", "Pacote do SDK Corsair corrompido; tentando o próximo candidato.", ex);
                    continue;
                }
                if (extracted == null) continue; // não está neste pacote: tenta o próximo

                ct.ThrowIfCancellationRequested();
                progress("Verificando a assinatura digital…");
                string verdict = Verify(extracted);
                // Última checagem antes de gravar: cancelar/fechar não
                // troca a DLL depois.
                ct.ThrowIfCancellationRequested();
                AppSettings.EnsureFolder();
                // DLL destino como link: a cópia gravaria no alvo.
                AppSettings.EnsureNotLinkFile(TargetPath);
                File.Copy(extracted, TargetPath, true);
                return $"SDK {tag} instalado em {TargetPath}. {verdict}";
            }
            throw new InvalidOperationException($"Não achei o {DllName} dentro da última release ({tag}). Baixe o SDK manualmente em github.com/{Repo}/releases.");
        }
        catch (OperationCanceledException ex)
        { throw HttpClients.TranslateCancellation(ex, ct); }
        finally
        {
            try { BenchTemp.DeleteTreeNoLinks(tmpDir); }
            catch (Exception ex) { AppLog.Warn("integracao", "Não foi possível apagar a pasta temporária do SDK Corsair.", ex); }
        }
    }

    /// <summary>Release do GitHub: tag e candidatos .zip (SDK primeiro, código-fonte por último). Tolera JSON malformado.</summary>
    internal static (string Tag, List<(string Name, string Url)> Candidates) ParseRelease(string? json)
    {
        var urls = new List<(string Name, string Url)>();
        string tag = "?";
        try
        {
            using var doc = JsonDocument.Parse(json ?? "");
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return (tag, urls);
            static string? Str(JsonElement obj, string name) =>
                obj.ValueKind == JsonValueKind.Object
                && obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
                    ? v.GetString() : null;
            tag = Str(root, "tag_name") ?? "?";
            // Mesma trava do atualizador: rascunho/pré-release não é
            // release pública para baixar DLL.
            static bool Flag(JsonElement obj, string name) =>
                obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
            if (Flag(root, "draft") || Flag(root, "prerelease"))
                return (tag, urls);
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                foreach (var a in assets.EnumerateArray())
                {
                    string name = Str(a, "name") ?? "";
                    string url = Str(a, "browser_download_url") ?? "";
                    string? state = Str(a, "state");
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                        && (state == null || state == "uploaded")
                        && IsAllowedDownloadUrl(url))
                        urls.Add((name, url));
                }
            urls = urls.OrderByDescending(x => x.Name.Contains("sdk", StringComparison.OrdinalIgnoreCase)).ToList();
            string? zip = Str(root, "zipball_url");
            if (zip != null && IsAllowedDownloadUrl(zip)
                && !urls.Any(u => u.Url == zip))
                urls.Add(("código-fonte " + tag, zip));
        }
        catch (JsonException ex) { AppLog.Warn("integracao", "Resposta da release do SDK Corsair ilegível.", ex); }
        return (tag, urls);
    }

    /// <summary>Escolhe a entrada da DLL no zip, preferindo x64/redist. Devolve o caminho completo ou nulo.</summary>
    internal static string? SelectDllEntry(IEnumerable<string> fullNames) =>
        fullNames
            .Where(f => string.Equals(Path.GetFileName(f), DllName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f.Contains("x64", StringComparison.OrdinalIgnoreCase)
                                 && f.Contains("redist", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();

    /// <summary>Cabeçalho mínimo de uma DLL do Windows: tamanho plausível e magic MZ.</summary>
    internal static bool CheckDllHeader(long length, ReadOnlySpan<byte> firstBytes) =>
        length >= 100_000 && firstBytes.Length >= 2 && firstBytes[0] == 'M' && firstBytes[1] == 'Z';

    internal static string FormatDownloadProgress(string name, long done, long total) =>
        total > 0
            ? $"Baixando {name}… {done / 1_048_576.0:0.0} de {total / 1_048_576.0:0.0} MB"
            : $"Baixando {name}… {done / 1_048_576.0:0.0} MB";

    internal static string? ExtractDll(string zipPath, string tmpDir)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        // Teto de entradas ANTES de varrer nomes: um zip dentro do teto
        // de download pode trazer milhões de entradas no diretório
        // central e prender a extração materializando todas. Pacote
        // assim não é o SDK: falha fechado e o chamador tenta o próximo.
        if (zip.Entries.Count > MaxZipEntries)
            throw new InvalidDataException("Pacote do SDK com entradas demais.");
        string? chosen = SelectDllEntry(zip.Entries.Select(e => e.FullName));
        var entry = chosen == null ? null : zip.Entries.First(e => e.FullName == chosen);
        if (entry == null) return null;
        if (entry.Length > MaxDllBytes)
            throw new InvalidDataException("DLL do SDK maior que o esperado.");
        string outPath = Path.Combine(tmpDir, DllName);
        // Só esta DLL é extraída, com teto DURANTE a cópia: o tamanho
        // declarado no zip pode mentir e ExtractToFile escreveria o
        // conteúdo expandido inteiro antes de qualquer conferência.
        try
        {
            using var src = entry.Open();
            using var dst = new FileStream(outPath, FileMode.Create,
                FileAccess.Write, FileShare.None);
            CopyCapped(src, dst, MaxDllBytes);
        }
        catch (InvalidDataException)
        {
            try { File.Delete(outPath); }
            catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao apagar a DLL parcial do SDK Corsair.", ex); }
            throw;
        }
        return outPath;
    }

    /// <summary>
    /// Copia no máximo <paramref name="cap"/> bytes; ao passar do teto,
    /// para sem escrever o excedente e lança InvalidDataException.
    /// </summary>
    internal static long CopyCapped(Stream src, Stream dst, long cap)
    {
        var buf = new byte[81920];
        long done = 0;
        int n;
        while ((n = src.Read(buf, 0, buf.Length)) > 0)
        {
            if (n > cap - done)
                throw new InvalidDataException("DLL do SDK maior que o esperado.");
            dst.Write(buf, 0, n);
            done += n;
        }
        return done;
    }

    /// <summary>Confere o arquivo; lança exceção se for inválido, não assinado ou de outro fabricante.</summary>
    private static string Verify(string path)
    {
        var fi = new FileInfo(path);
        if (fi.Length < 100_000) throw new InvalidOperationException("O arquivo extraído é pequeno demais para ser a DLL do SDK.");
        Span<byte> header = stackalloc byte[2];
        int lidos;
        using (var fs = File.OpenRead(path)) lidos = fs.ReadAtLeast(header, header.Length);
        if (lidos < header.Length || !CheckDllHeader(fi.Length, header)) throw new InvalidOperationException("O arquivo extraído não é uma DLL do Windows.");

        AuthenticodeSigner.Result result = AuthenticodeSigner.Verify(path, "Corsair",
            ex => AppLog.Warn("integracao", "Falha ao ler o certificado da DLL do SDK Corsair.", ex));
        if (!result.IsValid)
            throw new InvalidOperationException(result.Error + " O arquivo foi descartado.");
        return "Assinatura digital da Corsair válida.";
    }

}
