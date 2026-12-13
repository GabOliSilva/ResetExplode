using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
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
            && (uri.Host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("codeload.github.com", StringComparison.OrdinalIgnoreCase)));

    public static string TargetPath => Path.Combine(AppSettings.Folder, DllName);

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("ResetExplode");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Baixa, extrai e confere a DLL. Devolve um resumo para mostrar na tela; lança exceção com a explicação se falhar.</summary>
    public static async Task<string> InstallAsync(Action<string> progress, CancellationToken ct = default)
    {
        progress("Consultando a última versão do SDK no GitHub…");
        var (tag, urls) = ParseRelease(await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct));
        if (urls.Count == 0) throw new InvalidOperationException("A release não tem nenhum arquivo .zip para baixar.");

        string tmpDir = Path.Combine(Path.GetTempPath(), "ResetExplode-cue-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            foreach (var (name, url) in urls)
            {
                string zipPath = Path.Combine(tmpDir, "sdk.zip");
                progress($"Baixando {name}…");
                using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
                {
                    resp.EnsureSuccessStatusCode();
                    if (!IsAllowedFinalUrl(resp.RequestMessage?.RequestUri?.AbsoluteUri))
                        throw new InvalidOperationException(
                            "O download foi redirecionado para fora do GitHub; cancelado.");
                    long total = resp.Content.Headers.ContentLength ?? 0;
                    if (total > MaxDownloadBytes)
                        throw new InvalidOperationException("Pacote do SDK maior que o esperado; download cancelado.");
                    await using var src = await resp.Content.ReadAsStreamAsync(ct);
                    await using var dst = File.Create(zipPath);
                    var buf = new byte[81920];
                    long done = 0; int n; long lastReport = 0;
                    while ((n = await src.ReadAsync(buf, ct)) > 0)
                    {
                        done += n;
                        if (done > MaxDownloadBytes)
                            throw new InvalidOperationException("Pacote do SDK maior que o esperado; download cancelado.");
                        await dst.WriteAsync(buf.AsMemory(0, n), ct);
                        if (done - lastReport > 1_000_000)
                        {
                            lastReport = done;
                            progress(FormatDownloadProgress(name, done, total));
                        }
                    }
                }

                string? extracted;
                try { extracted = ExtractDll(zipPath, tmpDir); }
                catch (InvalidDataException) { continue; } // pacote corrompido: tenta o próximo candidato
                if (extracted == null) continue; // não está neste pacote: tenta o próximo

                progress("Verificando a assinatura digital…");
                string verdict = Verify(extracted);
                Directory.CreateDirectory(AppSettings.Folder);
                File.Copy(extracted, TargetPath, true);
                return $"SDK {tag} instalado em {TargetPath}. {verdict}";
            }
            throw new InvalidOperationException($"Não achei o {DllName} dentro da última release ({tag}). Baixe o SDK manualmente em github.com/{Repo}/releases.");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); }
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
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                foreach (var a in assets.EnumerateArray())
                {
                    string name = Str(a, "name") ?? "";
                    string url = Str(a, "browser_download_url") ?? "";
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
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

    /// <summary>
    /// Assinante esperado só nos campos CN ou O do subject (palavra inteira):
    /// o nome do fabricante em outro campo (ex.: OU, L) não vale como prova.
    /// </summary>
    internal static bool SignerMatches(string? signer, string publisher)
    {
        if (string.IsNullOrWhiteSpace(signer)) return false;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                     signer, @"(?:^|,)\s*(?:CN|O)\s*=\s*(""[^""]*""|[^,]*)",
                     System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            string value = m.Groups[1].Value.Trim().Trim('"');
            if (System.Text.RegularExpressions.Regex.IsMatch(value,
                    @"(?<![A-Za-z])" + System.Text.RegularExpressions.Regex.Escape(publisher) + @"(?![A-Za-z])",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return true;
        }
        return false;
    }

    internal static string FormatDownloadProgress(string name, long done, long total) =>
        total > 0
            ? $"Baixando {name}… {done / 1_048_576.0:0.0} de {total / 1_048_576.0:0.0} MB"
            : $"Baixando {name}… {done / 1_048_576.0:0.0} MB";

    private static string? ExtractDll(string zipPath, string tmpDir)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        string? chosen = SelectDllEntry(zip.Entries.Select(e => e.FullName));
        var entry = chosen == null ? null : zip.Entries.First(e => e.FullName == chosen);
        if (entry == null) return null;
        if (entry.Length > MaxDllBytes)
            throw new InvalidDataException("DLL do SDK maior que o esperado.");
        string outPath = Path.Combine(tmpDir, DllName);
        entry.ExtractToFile(outPath, true); // só esta DLL é extraída; nenhum outro arquivo do pacote toca o disco
        if (new FileInfo(outPath).Length > MaxDllBytes)
        {
            File.Delete(outPath);
            throw new InvalidDataException("DLL do SDK maior que o esperado.");
        }
        return outPath;
    }

    /// <summary>Confere o arquivo; lança exceção se for inválido, não assinado ou de outro fabricante.</summary>
    private static string Verify(string path)
    {
        var fi = new FileInfo(path);
        if (fi.Length < 100_000) throw new InvalidOperationException("O arquivo extraído é pequeno demais para ser a DLL do SDK.");
        Span<byte> header = stackalloc byte[2];
        using (var fs = File.OpenRead(path)) _ = fs.Read(header);
        if (!CheckDllHeader(fi.Length, header)) throw new InvalidOperationException("O arquivo extraído não é uma DLL do Windows.");

        int trust = WinVerifyTrustFile(path);
        if (trust != 0) throw new InvalidOperationException($"A assinatura digital da DLL é inválida ou ausente (0x{trust:X8}). O arquivo foi descartado.");

        string signer = "";
        try
        {
#pragma warning disable SYSLIB0057
            using var cert = X509Certificate.CreateFromSignedFile(path);
            signer = new X509Certificate2(cert).Subject;
#pragma warning restore SYSLIB0057
        }
        catch (Exception ex) { AppLog.Warn("integracao", "Falha ao ler o certificado da DLL do SDK Corsair.", ex); }
        if (!SignerMatches(signer, "Corsair"))
            throw new InvalidOperationException($"A DLL está assinada por outro fabricante ({signer}). O arquivo foi descartado.");
        return "Assinatura digital da Corsair válida.";
    }

    // ---- WinVerifyTrust (verificação de assinatura Authenticode feita pelo próprio Windows) ----
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

    internal static int WinVerifyTrustFile(string path)
    {
        var file = new WINTRUST_FILE_INFO { pcwszFilePath = path };
        file.cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>();
        IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(file, pFile, false);
            var data = new WINTRUST_DATA
            {
                dwUIChoice = 2,          // WTD_UI_NONE
                fdwRevocationChecks = 1, // WTD_REVOKE_WHOLECHAIN
                dwUnionChoice = 1,       // WTD_CHOICE_FILE
                pFile = pFile,
                dwStateAction = 0,       // WTD_STATEACTION_IGNORE
                dwProvFlags = 0x40,      // WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT
            };
            data.cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>();
            return WinVerifyTrust(new IntPtr(-1), new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"), ref data);
        }
        finally
        {
            Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile);
            Marshal.FreeHGlobal(pFile);
        }
    }
}

