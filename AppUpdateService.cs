using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ResetExplode;

/// <summary>
/// Rede e download da atualização automática (GAB-7). Só conversa com a
/// release oficial do fork, com redirect manual conferido salto a salto
/// (o handler automático esconderia um salto https→http ou para fora do
/// GitHub), tetos de tamanho, hash SHA-256 em streaming e conferência
/// tripla antes de qualquer troca: SHA256SUMS.txt da release, digest que
/// a API declara e FileVersion/arquitetura do executável baixado.
///
/// Enquanto não houver primeira publicação manual, releases/latest
/// responde 404: isso é estado dormente honesto (NoRelease), não erro.
/// </summary>
internal static class AppUpdateService
{
    internal enum CheckOutcome
    {
        UpdateAvailable,
        UpToDate,
        /// <summary>Ainda não há publicação oficial (404): dormente.</summary>
        NoRelease,
        Failed,
    }

    internal sealed record CheckResult(
        CheckOutcome Outcome, AppUpdate.Release? Release, string Message);

    /// <summary>Teto absoluto do executável baixado (o real é bem menor).</summary>
    internal const long MaxExeBytes = 1024L * 1024 * 1024;
    internal const long MaxSumsBytes = 64_000;
    private const int MaxRedirects = 5;
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(30);

    // Sem redirect automático: cada salto é conferido à mão.
    private static readonly HttpClient Http = HttpClients.Create(
        Timeout.InfiniteTimeSpan, "ResetExplode",
        allowAutoRedirect: false, accept: "application/vnd.github+json");

    internal static Version CurrentVersion =>
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version
        is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build))
                 : new Version(0, 0, 0);

    internal static bool Is64BitProcess =>
        RuntimeInformation.ProcessArchitecture == Architecture.X64;

    internal static bool IsSupportedArchitecture =>
        RuntimeInformation.ProcessArchitecture is Architecture.X64 or Architecture.X86;

    /// <summary>
    /// Consulta a release oficial. Não baixa nada além do JSON da release.
    /// Falha de rede/limite vira Failed com motivo honesto; 404 vira
    /// NoRelease. Quem chama decide se mostra (manual) ou só registra
    /// (automático).
    /// </summary>
    internal static async Task<CheckResult> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            using HttpResponseMessage resp = await Http.GetAsync(
                AppUpdate.LatestReleaseUrl, HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
            if (resp.StatusCode == HttpStatusCode.NotFound)
                return new CheckResult(CheckOutcome.NoRelease, null,
                    AppUpdate.NoReleaseText);
            if (resp.StatusCode == HttpStatusCode.Forbidden ||
                resp.StatusCode == HttpStatusCode.TooManyRequests)
                return new CheckResult(CheckOutcome.Failed, null,
                    "O GitHub limitou as consultas por enquanto; tente de novo mais tarde.");
            if (!resp.IsSuccessStatusCode)
                return new CheckResult(CheckOutcome.Failed, null,
                    $"A verificação respondeu {(int)resp.StatusCode}; tente de novo mais tarde.");
            string json = await HttpClients.ReadStringCappedAsync(
                resp.Content, HttpClients.ApiMaxBytes, ct: timeout.Token);
            AppUpdate.Release? release = AppUpdate.ParseRelease(json, out string error);
            if (release == null)
                return new CheckResult(CheckOutcome.Failed, null, error);
            return AppUpdate.Decide(CurrentVersion, release.Version) ==
                   AppUpdate.Decision.UpdateAvailable
                ? new CheckResult(CheckOutcome.UpdateAvailable, release, "")
                : new CheckResult(CheckOutcome.UpToDate, release,
                    AppUpdate.UpToDateText(CurrentVersion));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new CheckResult(CheckOutcome.Failed, null,
                "A verificação demorou demais e foi cancelada.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
                                       or InvalidOperationException)
        {
            AppLog.Warn("atualizacao", "Verificação de atualização falhou.", ex);
            return new CheckResult(CheckOutcome.Failed, null,
                "Não foi possível verificar agora (sem conexão ou serviço indisponível).");
        }
    }

    internal sealed record StagedUpdate(
        AppUpdate.Release Release, string ExePath, string Sha256, long Size);

    /// <summary>
    /// Baixa SHA256SUMS.txt e o executável da arquitetura do processo,
    /// confere tudo e deixa o executável pronto na pasta de staging
    /// (%AppData%\ResetExplode\atualizacao\&lt;versão&gt;). Não toca no
    /// executável instalado: a troca é do AppUpdateSwap, depois do
    /// segundo consentimento. Qualquer divergência apaga o staging e
    /// lança InvalidOperationException com o motivo para a tela.
    /// </summary>
    internal static async Task<StagedUpdate> DownloadAndStageAsync(
        AppUpdate.Release release, Action<string> progress,
        CancellationToken ct = default, Action<double>? fraction = null)
    {
        bool is64 = Is64BitProcess;
        string exeName = AppUpdate.ExeAssetName(is64);
        AppUpdate.Asset exeAsset = release.Assets[exeName];
        AppUpdate.Asset sumsAsset = release.Assets["SHA256SUMS.txt"];
        if (exeAsset.Size > MaxExeBytes || sumsAsset.Size > MaxSumsBytes)
            throw new InvalidOperationException(
                "A release declara arquivos maiores que o esperado; download cancelado.");

        // Staging atrás de link baixaria o executável para o alvo.
        string stagingDir = AppSettings.EnsureSubfolder(
            "atualizacao", release.VersionText);
        string stagedExe = Path.Combine(stagingDir, exeName);
        string tempExe = Path.Combine(stagingDir,
            exeName + ".baixando-" + Guid.NewGuid().ToString("N")[..8]);

        try
        {
            progress("Baixando a lista de hashes da release…");
            byte[] sumsBytes = await DownloadBytesAsync(
                sumsAsset, release.Tag, MaxSumsBytes, null, ct);
            Dictionary<string, string> sums =
                AppUpdate.ParseSha256Sums(System.Text.Encoding.UTF8.GetString(sumsBytes))
                ?? throw new InvalidOperationException(
                    "O SHA256SUMS.txt da release não está no formato oficial; atualização cancelada.");
            string expectedHash = sums[exeName];
            if (!AppUpdate.DigestAgrees(exeAsset, expectedHash))
                throw new InvalidOperationException(
                    "O hash declarado pela API diverge do SHA256SUMS.txt; atualização cancelada.");

            progress($"Baixando o RESET EXPLODE v{release.VersionText} " +
                     $"({ByteSize.Binary(exeAsset.Size)})…");
            string downloadedHash = await DownloadToFileAsync(
                exeAsset, release.Tag, tempExe, MaxExeBytes,
                done =>
                {
                    progress(
                        $"Baixando o RESET EXPLODE v{release.VersionText}: " +
                        $"{ByteSize.Binary(done)} de {ByteSize.Binary(exeAsset.Size)}…");
                    // Fração só com tamanho declarado válido; sem ele,
                    // nenhum marco inventado.
                    if (exeAsset.Size > 0)
                        fraction?.Invoke(Math.Clamp(
                            (double)done / exeAsset.Size, 0, 1));
                },
                ct);
            if (!downloadedHash.Equals(expectedHash, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "O executável baixado não confere com o SHA-256 da release; " +
                    "atualização cancelada e nada foi alterado.");

            VerifyExecutable(tempExe, release.Version, is64);

            // Só depois de tudo conferido o staging ganha o nome final,
            // gravado em disco antes do rename.
            if (File.Exists(stagedExe)) File.Delete(stagedExe);
            File.Move(tempExe, stagedExe);
            return new StagedUpdate(release, stagedExe, expectedHash, exeAsset.Size);
        }
        catch
        {
            TryDelete(tempExe);
            throw;
        }
    }

    /// <summary>
    /// O executável baixado precisa ser um PE da arquitetura do processo
    /// e declarar exatamente a FileVersion da release: título/notas
    /// dizendo 0.18.0 com binário 0.17.0 (ou de outra arquitetura) é
    /// release quebrada ou adulterada, não atualização.
    /// </summary>
    internal static void VerifyExecutable(string path, Version version, bool is64Bit)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length < 1024 * 1024)
            throw new InvalidOperationException(
                "O executável baixado é pequeno demais para ser o RESET EXPLODE; atualização cancelada.");
        using (FileStream fs = File.OpenRead(path))
        {
            Span<byte> header = stackalloc byte[0x40];
            if (fs.ReadAtLeast(header, header.Length) < header.Length || header[0] != (byte)'M' || header[1] != (byte)'Z')
                throw new InvalidOperationException(
                    "O arquivo baixado não é um executável do Windows; atualização cancelada.");
            int peOffset = BitConverter.ToInt32(header[0x3C..]);
            if (peOffset <= 0 || peOffset > info.Length - 6)
                throw new InvalidOperationException(
                    "O executável baixado está malformado; atualização cancelada.");
            fs.Position = peOffset;
            Span<byte> pe = stackalloc byte[6];
            if (fs.ReadAtLeast(pe, pe.Length) < pe.Length ||
                pe[0] != (byte)'P' || pe[1] != (byte)'E' || pe[2] != 0 || pe[3] != 0)
                throw new InvalidOperationException(
                    "O executável baixado está malformado; atualização cancelada.");
            ushort machine = BitConverter.ToUInt16(pe[4..]);
            ushort expected = is64Bit ? (ushort)0x8664 : (ushort)0x014C;
            if (machine != expected)
                throw new InvalidOperationException(
                    "O executável baixado é de outra arquitetura; atualização cancelada.");
        }
        string? fileVersion = FileVersionInfo.GetVersionInfo(path).FileVersion;
        if (!string.Equals(fileVersion, version.ToString(3) + ".0",
                StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"O executável baixado declara versão {fileVersion ?? "desconhecida"}, " +
                $"mas a release anuncia v{version.ToString(3)}; atualização cancelada.");
    }

    private static async Task<byte[]> DownloadBytesAsync(
        AppUpdate.Asset asset, string tag, long cap,
        Action<long>? progress, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await DownloadCoreAsync(asset, tag, buffer, cap, progress, ct);
        return buffer.ToArray();
    }

    private static async Task<string> DownloadToFileAsync(
        AppUpdate.Asset asset, string tag, string path, long cap,
        Action<long>? progress, CancellationToken ct)
    {
        // CreateNew: nome temporário com GUID nunca reaproveita arquivo
        // pré-plantado (link ou resíduo) no staging.
        await using var file = new FileStream(path, FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 81920, useAsync: true);
        string hash = await DownloadCoreAsync(asset, tag, file, cap, progress, ct);
        await file.FlushAsync(ct);
        file.Flush(flushToDisk: true);
        return hash;
    }

    /// <summary>
    /// GET com redirect manual: no máximo 5 saltos, cada um https e em
    /// host permitido (github.com no caminho canônico, ou host de
    /// conteúdo do GitHub). Tamanho final precisa ser exatamente o que a
    /// API declarou para o asset; teto absoluto e timeout de estagnação
    /// valem durante a leitura, com hash em streaming.
    /// </summary>
    private static async Task<string> DownloadCoreAsync(
        AppUpdate.Asset asset, string tag, Stream destination, long cap,
        Action<long>? progress, CancellationToken ct)
    {
        using var overall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        overall.CancelAfter(DownloadTimeout);
        string url = asset.Url;
        for (int hop = 0; ; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            HttpResponseMessage resp;
            try
            {
                resp = await Http.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, overall.Token);
            }
            catch (HttpRequestException ex)
            {
                // Falha de rede vira texto próprio em português: a
                // mensagem crua do .NET viria no idioma do sistema e,
                // sem conversão, escapava do catch da janela deixando
                // o status preso em "Baixando…".
                throw new InvalidOperationException(
                    "Não foi possível baixar a atualização (falha de rede). " +
                    "Confira a conexão e tente de novo.", ex);
            }
            using HttpResponseMessage respGuard = resp;
            if (resp.StatusCode is HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect)
            {
                Uri? location = resp.Headers.Location;
                if (location == null || hop >= MaxRedirects)
                    throw new InvalidOperationException(
                        "O download redirecionou demais; atualização cancelada.");
                Uri next = location.IsAbsoluteUri
                    ? location
                    : new Uri(new Uri(url), location);
                if (!AppUpdate.IsAllowedFinalUrl(next.AbsoluteUri, tag, asset.Name))
                    throw new InvalidOperationException(
                        "O download foi redirecionado para fora do GitHub; atualização cancelada.");
                url = next.AbsoluteUri;
                continue;
            }
            if (resp.StatusCode == HttpStatusCode.NotFound)
                throw new InvalidOperationException(
                    "O arquivo da release não foi encontrado (a publicação pode " +
                    "estar sendo refeita); tente de novo em alguns minutos.");
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    $"O download da atualização falhou (HTTP {(int)resp.StatusCode}); " +
                    "tente de novo em alguns minutos.");
            if (resp.Content.Headers.ContentLength is long declared &&
                (declared != asset.Size || declared > cap))
                throw new InvalidOperationException(
                    "O tamanho do download diverge do declarado na release; atualização cancelada.");

            using var sha = SHA256.Create();
            await using Stream src = await resp.Content.ReadAsStreamAsync(overall.Token);
            var chunk = new byte[81920];
            long done = 0;
            long lastReport = 0;
            while (true)
            {
                int read;
                using (var stall = CancellationTokenSource.CreateLinkedTokenSource(overall.Token))
                {
                    stall.CancelAfter(StallTimeout);
                    try { read = await src.ReadAsync(chunk, stall.Token); }
                    catch (OperationCanceledException)
                        when (!ct.IsCancellationRequested && !overall.IsCancellationRequested)
                    {
                        throw new InvalidOperationException(
                            "O download parou de responder e foi cancelado; nada foi alterado.");
                    }
                }
                if (read == 0) break;
                done += read;
                if (done > cap || done > asset.Size)
                    throw new InvalidOperationException(
                        "O download passou do tamanho declarado; atualização cancelada.");
                sha.TransformBlock(chunk, 0, read, null, 0);
                await destination.WriteAsync(chunk.AsMemory(0, read), overall.Token);
                if (progress != null && done - lastReport > 2_000_000)
                {
                    lastReport = done;
                    progress(done);
                }
            }
            if (done != asset.Size)
                throw new InvalidOperationException(
                    "O download terminou incompleto; atualização cancelada e nada foi alterado.");
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
        }
    }

    internal static string Sha256OfFile(string path)
    {
        using FileStream fs = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
    }

    internal static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("atualizacao", "Não foi possível apagar arquivo temporário da atualização.", ex);
        }
    }
}
