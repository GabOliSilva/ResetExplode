using System.IO;
using System.Diagnostics;
using System.Text;

namespace ResetExplode;

/// <summary>Resultado de processo externo com saída limitada.
/// <paramref name="KillConfirmed"/> falso só quando timeout/cancelamento
/// pediu a morte da árvore e ela não foi confirmada no teto: quem chama
/// não pode afirmar "encerrado/parado" sem essa prova.</summary>
/// <summary>Cancelamento de processo externo com a prova de
/// encerramento junto: ao cancelar, RunAsync não devolve o
/// resultado, então o KillConfirmed viaja nesta exceção — que
/// continua sendo OperationCanceledException para quem já
/// captura cancelamento.</summary>
internal sealed class ExternalProcessCanceledException : OperationCanceledException
{
    internal ExternalProcessCanceledException(bool killConfirmed, CancellationToken token)
        : base(token) => KillConfirmed = killConfirmed;

    internal bool KillConfirmed { get; }
}

internal sealed record ExternalProcessResult(
    int ExitCode, string Output, string Error, bool TimedOut, bool Truncated,
    bool KillConfirmed = true);

/// <summary>
/// Runner único para processos externos com saída redirecionada: drena
/// stdout e stderr ao mesmo tempo (sem deadlock de pipe), limita o que é
/// guardado em memória, aplica timeout/cancelamento matando a árvore e
/// nunca deixa filho órfão segurando a operação.
/// </summary>
internal static class ExternalProcess
{
    internal const int DefaultMaxOutputChars = 200_000;

    /// <summary>
    /// Resolve ferramenta do Windows para caminho absoluto. Nome nu na
    /// ordem de busca do CreateProcess acha primeiro a pasta do app e o
    /// diretório atual: um pnputil.exe/powercfg.exe plantado ao lado do
    /// programa rodaria com o privilégio dele (inclusive elevado).
    /// Caminho absoluto já conferido pelo chamador passa intacto; nome
    /// nu fora da lista fechada é recusado em vez de buscado.
    /// </summary>
    internal static string ResolveSystemTool(string fileName, string? systemDirectory = null)
    {
        if (Path.IsPathFullyQualified(fileName)) return fileName;
        if (fileName.Contains('\\', StringComparison.Ordinal) || fileName.Contains('/', StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Ferramenta sem caminho absoluto recusada: {fileName}.");
        string system32 = systemDirectory ?? Environment.SystemDirectory;
        string name = Path.GetFileName(fileName);
        if (name.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(system32, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (name.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Path.GetDirectoryName(system32) ?? system32, "explorer.exe");
        if (name.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("pnputil.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("powercfg.exe", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(system32, name.ToLowerInvariant());
        throw new InvalidOperationException(
            $"Ferramenta sem caminho absoluto recusada: {fileName}.");
    }

    internal static async Task<ExternalProcessResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        int maxOutputChars = DefaultMaxOutputChars,
        Action<string>? onOutputLine = null,
        Encoding? encoding = null,
        CancellationToken ct = default)
    {
        // Validar antes de iniciar: timeout inválido lançava no
        // CancelAfter depois do Process.Start, deixando filho órfão.
        if (timeout != Timeout.InfiniteTimeSpan &&
            (timeout < TimeSpan.Zero || timeout.TotalMilliseconds > int.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout,
                "Timeout deve ser infinito ou entre zero e o teto do temporizador.");
        var psi = new ProcessStartInfo(ResolveSystemTool(fileName), arguments)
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
        bool killConfirmed = true;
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
            // Espera pós-kill com teto: processo que não morre não pode
            // prender timeout/cancelamento para sempre.
            try
            {
                Task exited = process.WaitForExitAsync(CancellationToken.None);
                if (await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None)) != exited)
                {
                    killConfirmed = false;
                    AppLog.Warn("processo",
                        $"{fileName} não encerrou em 5 s após o kill; seguindo sem aguardar.");
                }
                else
                    await exited;
            }
            catch (Exception ex)
            {
                killConfirmed = false;
                AppLog.Warn("processo", $"Falha ao aguardar {fileName} encerrar.", ex);
            }
            await DrainWithCapAsync(drainOut, drainErr, fileName);
            if (ct.IsCancellationRequested)
                throw new ExternalProcessCanceledException(killConfirmed, ct);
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
            output.Truncated || error.Truncated, killConfirmed);
    }

    /// <summary>Texto de timeout honesto: só afirma encerramento
    /// com a morte da árvore confirmada.</summary>
    internal static string TimeoutText(string name, bool killConfirmed) =>
        killConfirmed
            ? $"{name} demorou demais e foi encerrado."
            : $"{name} demorou demais; pedi o encerramento, mas ele não foi confirmado e o processo pode ainda estar aberto.";

    /// <summary>Texto de cancelamento honesto: só afirma processo
    /// encerrado com a morte da árvore confirmada.</summary>
    internal static string CancelText(string name, bool killConfirmed) =>
        killConfirmed
            ? $"{name} foi cancelado e o processo foi encerrado."
            : $"{name} foi cancelado; pedi o encerramento do processo, mas ele não foi confirmado e ele pode ainda estar aberto.";

    /// <summary>Teto do dreno: neto que herdou o pipe e não fecha
    /// travaria timeout/cancelamento para sempre no WhenAll.</summary>
    private static async Task DrainWithCapAsync(Task drainOut, Task drainErr, string fileName)
    {
        Task drains = Task.WhenAll(drainOut, drainErr);
        Task winner = await Task.WhenAny(drains, Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None));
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
                    NotifyLine(onLine, line.ToString().TrimEnd('\r'));
                    line.Clear();
                }
                else if (line.Length < 4096)
                {
                    line.Append(buffer[i]);
                }
            }
        }
        if (onLine != null && line.Length > 0)
            NotifyLine(onLine, line.ToString().TrimEnd('\r'));
    }

    /// <summary>Callback de linha contido: exceção dele não mata o dreno
    /// (pipe cheio travaria o filho e mascararia o desfecho).</summary>
    private static void NotifyLine(Action<string> onLine, string line)
    {
        try { onLine(line); }
        catch (Exception ex)
        {
            AppLog.WarnOnce("processo", "Falha no acompanhamento de saída do processo externo.", ex);
        }
    }

    private sealed class CappedText
    {
        // Trava própria: após o teto do dreno, o neto que herdou o
        // pipe pode seguir escrevendo enquanto RunAsync lê o texto;
        // StringBuilder sem trava corrompia a leitura.
        private readonly object _gate = new();
        private readonly int _max;
        private readonly StringBuilder _text = new();
        private bool _truncated;
        internal bool Truncated { get { lock (_gate) return _truncated; } }
        internal string Text { get { lock (_gate) return _text.ToString(); } }

        internal CappedText(int max) => _max = Math.Max(0, max);

        internal void Append(char[] buffer, int count)
        {
            lock (_gate)
            {
                int room = _max - _text.Length;
                if (room <= 0)
                {
                    _truncated = true;
                    return;
                }
                int take = Math.Min(room, count);
                _text.Append(buffer, 0, take);
                if (take < count) _truncated = true;
            }
        }
    }
}

