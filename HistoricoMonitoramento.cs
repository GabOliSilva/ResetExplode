using System.Diagnostics;
using System.IO;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using ResetExplode.Core;

namespace ResetExplode;

/// <summary>
/// Alimenta o histórico SQLite a partir do monitoramento sem bloquear a UI.
/// Amostras são limitadas a uma a cada 10 segundos e gravadas em lote por uma
/// tarefa de fundo. Falha de banco degrada o histórico, nunca o monitoramento,
/// mas fica explícita em UltimoErro/Descartadas.
/// </summary>
internal sealed class HistoricoMonitoramento : IDisposable
{
    internal static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(10);

    private sealed record FlushRequest(TaskCompletionSource Conclusao);

    private readonly string _caminhoBanco;
    private readonly Channel<object> _fila = Channel.CreateBounded<object>(
        new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    private readonly Task _trabalhador;
    private long _ultimaAmostraTimestamp;
    private int _descartadas;
    private int _disposed;
    private volatile string? _ultimoErro;

    internal string? UltimoErro => _ultimoErro;
    internal int Descartadas => Volatile.Read(ref _descartadas);

    internal HistoricoMonitoramento(string? caminhoBanco = null)
    {
        _caminhoBanco = caminhoBanco ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ResetExplode", "historico.db");
        _trabalhador = Task.Run(ProcessarAsync);
    }

    internal void RegistrarAmostra(
        float? cpuTemperatura,
        float? cpuPotencia,
        float? gpuTemperatura,
        float? gpuPotencia,
        bool cpuConhecida,
        bool gpuConhecida,
        string cpuOrigem,
        DateTimeOffset cpuQuandoUtc)
    {
        DateTimeOffset agoraUtc = DateTimeOffset.UtcNow;
        var medicoes = new List<Medicao>(4);
        if (cpuConhecida)
        {
            medicoes.Add(Criar("cpu.temp", cpuTemperatura, "C", cpuOrigem, cpuQuandoUtc));
            medicoes.Add(Criar("cpu.power", cpuPotencia, "W", cpuOrigem, cpuQuandoUtc));
        }
        if (gpuConhecida)
        {
            medicoes.Add(Criar("gpu.temp", gpuTemperatura, "C", "monitoramento/gpu", agoraUtc));
            medicoes.Add(Criar("gpu.power", gpuPotencia, "W", "monitoramento/gpu", agoraUtc));
        }
        if (medicoes.Count == 0)
            return;

        long agora = Stopwatch.GetTimestamp();
        long anterior = Volatile.Read(ref _ultimaAmostraTimestamp);
        if (anterior != 0 &&
            agora - anterior < Intervalo.TotalSeconds * Stopwatch.Frequency)
            return;
        if (Interlocked.CompareExchange(ref _ultimaAmostraTimestamp, agora, anterior) != anterior)
            return;

        foreach (Medicao medicao in medicoes)
        {
            if (!_fila.Writer.TryWrite(medicao))
            {
                Interlocked.Increment(ref _descartadas);
                _ultimoErro = "Fila do historico cheia; amostra descartada e contabilizada.";
            }
        }
    }

    private static Medicao Criar(
        string sensor, float? valor, string unidade, string origem, DateTimeOffset quando) =>
        valor is float v && float.IsFinite(v) && v > 0
            ? new Medicao(sensor, v, unidade, true, "boa", origem, quando)
            : new Medicao(sensor, null, unidade, false, "invalida", origem, quando);

    private async Task ProcessarAsync()
    {
        Historico? historico = null;
        long computadorId = 0;
        var lote = new List<Medicao>(100);
        var flushes = new List<FlushRequest>();

        void GravarLote()
        {
            if (lote.Count == 0)
                return;
            for (int tentativa = 0; tentativa < 2; tentativa++)
            {
                try
                {
                    historico ??= new Historico(_caminhoBanco);
                    if (computadorId == 0)
                        computadorId = historico.ObterOuRegistrarComputador("Este computador");
                    historico.RegistrarLote(computadorId, lote);
                    _ultimoErro = null;
                    lote.Clear();
                    return;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _ultimoErro = ex.GetType().Name + ": " + ex.Message;
                    historico?.Dispose();
                    historico = null;
                    computadorId = 0;
                    bool transitorio = ex is SqliteException sqlite &&
                        sqlite.SqliteErrorCode is 5 or 6; // BUSY / LOCKED
                    if (!transitorio || tentativa == 1)
                    {
                        Interlocked.Add(ref _descartadas, lote.Count);
                        lote.Clear();
                        return;
                    }
                    Thread.Sleep(250);
                }
            }
        }

        try
        {
            while (await _fila.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                while (_fila.Reader.TryRead(out object? item))
                {
                    if (item is Medicao medicao)
                    {
                        lote.Add(medicao);
                        if (lote.Count >= 100)
                            GravarLote();
                    }
                    else if (item is FlushRequest flush)
                    {
                        GravarLote();
                        flush.Conclusao.TrySetResult();
                    }
                }
                GravarLote();
            }
            GravarLote();
        }
        finally
        {
            historico?.Dispose();
        }
    }

    internal async Task FlushAsync(TimeSpan timeout)
    {
        var conclusao = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_fila.Writer.TryWrite(new FlushRequest(conclusao)))
            throw new InvalidOperationException("Fila do historico cheia ou encerrada.");
        await conclusao.Task.WaitAsync(timeout).ConfigureAwait(false);
    }

    internal async Task<bool> DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return true;
        _fila.Writer.TryComplete();
        try
        {
            await _trabalhador.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or AggregateException)
        {
            _ultimoErro = "Historico nao confirmou encerramento em 2s.";
            return false;
        }
    }

    public void Dispose() => _ = DisposeAsync();
}
