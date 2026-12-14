using System.IO;
using System.Diagnostics;
using System.Text;

namespace ResetExplode;

/// <summary>Resultado de processo externo com saída limitada.</summary>
internal sealed record ExternalProcessResult(
    int ExitCode, string Output, string Error, bool TimedOut, bool Truncated);

/// <summary>
/// Runner único para processos externos com saída redirecionada: drena
/// stdout e stderr ao mesmo tempo (sem deadlock de pipe), limita o que é
/// guardado em memória, aplica timeout/cancelamento matando a árvore e
/// nunca deixa filho órfão segurando a operação.
/// </summary>
internal static class ExternalProcess
{
    internal const int DefaultMaxOutputChars = 200_000;

    internal static async Task<ExternalProcessResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        int maxOutputChars = DefaultMaxOutputChars,
        Action<string>? onOutputLine = null,
        Encoding? encoding = null,
        CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = encoding ?? Encoding.UTF8,
            StandardErrorEncoding = encoding ?? Encoding.UTF8,
        };
        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Não foi possível iniciar {fileName}.");

        var output = new CappedText(maxOutputChars);
        var error = new CappedText(maxOutputChars);
        Task drainOut = DrainAsync(process.StandardOutput, output, onOutputLine);
        Task drainErr = DrainAsync(process.StandardError, error, null);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (timeout != Timeout.InfiniteTimeSpan)
            timeoutCts.CancelAfter(timeout);

        bool timedOut = false;
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            timedOut = !ct.IsCancellationRequested;
            try { process.Kill(entireProcessTree: true); }
            catch (Exception ex)
            {
                AppLog.Warn("processo",
                    $"Não foi possível encerrar {fileName} após timeout/cancelamento.", ex);
            }
            try { await process.WaitForExitAsync(CancellationToken.None); }
            catch (Exception ex)
            {
                AppLog.Warn("processo", $"Falha ao aguardar {fileName} encerrar.", ex);
            }
            await DrainWithCapAsync(drainOut, drainErr, fileName);
            if (ct.IsCancellationRequested) throw;
        }
        await DrainWithCapAsync(drainOut, drainErr, fileName);
        int exitCode;
        try { exitCode = process.ExitCode; }
        catch (Exception ex)
        {
            // Sem código de saída não é sucesso: -1 e registro, nunca 0
            // (pnputil/winget/powercfg seriam dados como concluídos).
            exitCode = -1;
            AppLog.Warn("processo",
                $"Não foi possível ler o código de saída de {fileName}; tratado como falha.", ex);
        }
        return new ExternalProcessResult(
            exitCode, output.Text, error.Text, timedOut,
            output.Truncated || error.Truncated);
    }

    /// <summary>Teto do dreno: neto que herdou o pipe e não fecha
    /// travaria timeout/cancelamento para sempre no WhenAll.</summary>
    private static async Task DrainWithCapAsync(Task drainOut, Task drainErr, string fileName)
    {
        Task drains = Task.WhenAll(drainOut, drainErr);
        Task winner = await Task.WhenAny(drains, Task.Delay(TimeSpan.FromSeconds(5)));
        if (winner != drains)
            AppLog.Warn("processo",
                $"Saída de {fileName} não fechou em 5 s após o encerramento; seguindo sem o restante.");
        else
            await drains; // propaga falha real do dreno
    }

    /// <summary>Versão síncrona curta (powercfg e afins).</summary>
    internal static ExternalProcessResult Run(
        string fileName, string arguments, TimeSpan timeout) =>
        RunAsync(fileName, arguments, timeout).GetAwaiter().GetResult();

    private static async Task DrainAsync(
        StreamReader reader, CappedText target, Action<string>? onLine)
    {
        var buffer = new char[4096];
        var line = new StringBuilder();
        int read;
        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            target.Append(buffer, read);
            if (onLine == null) continue;
            for (int i = 0; i < read; i++)
            {
                if (buffer[i] == '\n')
                {
                    onLine(line.ToString().TrimEnd('\r'));
                    line.Clear();
                }
                else if (line.Length < 4096)
                {
                    line.Append(buffer[i]);
                }
            }
        }
        if (onLine != null && line.Length > 0)
            onLine(line.ToString().TrimEnd('\r'));
    }

    private sealed class CappedText
    {
        private readonly int _max;
        private readonly StringBuilder _text = new();
        internal bool Truncated { get; private set; }
        internal string Text => _text.ToString();

        internal CappedText(int max) => _max = Math.Max(0, max);

        internal void Append(char[] buffer, int count)
        {
            int room = _max - _text.Length;
            if (room <= 0)
            {
                Truncated = true;
                return;
            }
            int take = Math.Min(room, count);
            _text.Append(buffer, 0, take);
            if (take < count) Truncated = true;
        }
    }
}
