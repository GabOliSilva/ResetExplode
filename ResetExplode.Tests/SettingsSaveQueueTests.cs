using System.Text.Json;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-SETTINGS-SAVE-FILA: a gravação das configurações pelas
/// preferências frequentes roda em fila de fundo. A preferência vale
/// na memória na hora, persiste após a drenagem, marcações em rajada
/// coalescem em uma passada e falha de gravação fica contida com a
/// pendência rearmada (nunca descartada em silêncio) para a tentativa
/// final do fechamento. O destino real (%AppData%) é substituído pela
/// costura SavePathOverrideForTests, só de teste.
/// </summary>
public sealed class SettingsSaveQueueTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private AppSettings Nova()
    {
        var settings = new AppSettings { SavePathOverrideForTests = FilePath };
        return settings;
    }

    private AppSettings Relida()
    {
        Assert.True(File.Exists(FilePath), "settings.json não foi gravado");
        return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath))!;
    }

    [Fact]
    public async Task SaveQueued_PersisteAposDrenagem()
    {
        var settings = Nova();
        settings.LightTheme = true;
        settings.OverlayScale = 1.5;
        settings.SaveQueued();

        await settings.FlushQueuedSavesAsync();

        Assert.False(settings.HasPendingSave);
        var relida = Relida();
        Assert.True(relida.LightTheme);
        Assert.Equal(1.5, relida.OverlayScale);
    }

    [Fact]
    public async Task SaveQueued_RajadaCoalesceEmUmaPassada()
    {
        var settings = Nova();
        using var entrou = new ManualResetEventSlim(false);
        using var libera = new ManualResetEventSlim(false);
        int chamadas = 0;
        settings.QueuedSavePassHookForTests = () =>
        {
            if (Interlocked.Increment(ref chamadas) == 1)
            {
                entrou.Set();
                // Teto generoso: se o teste travar, a passada segue e
                // as asserções mostram o estado em vez de pendurar a CI.
                libera.Wait(TimeSpan.FromSeconds(15));
            }
        };
        settings.SaveQueued();
        Assert.True(entrou.Wait(TimeSpan.FromSeconds(15)), "o laço da fila não começou");
        for (int i = 0; i < 20; i++)
        {
            settings.OverlayScale = 0.5 + i * 0.05;
            settings.SaveQueued();
        }
        libera.Set();

        Task flush = settings.FlushQueuedSavesAsync();
        Task fim = await Task.WhenAny(flush, Task.Delay(TimeSpan.FromSeconds(30)));
        Assert.Same(flush, fim);

        Assert.False(settings.HasPendingSave);
        Assert.Equal(1, settings.QueuedSavePassesForTests);
        Assert.Equal(0.5 + 19 * 0.05, Relida().OverlayScale, precision: 10);
    }

    [Fact]
    public async Task SaveQueued_FalhaContidaRearmaPendenciaESegueViva()
    {
        var settings = Nova();
        settings.LightTheme = true;
        settings.SaveQueued();
        await settings.FlushQueuedSavesAsync();
        Assert.True(Relida().LightTheme);

        // A pasta vira arquivo: gravar passa a falhar de verdade.
        Directory.Delete(_folder, recursive: true);
        File.WriteAllText(_folder, "bloqueio");
        try
        {
            settings.LightTheme = false;
            settings.SaveQueued();
            await settings.FlushQueuedSavesAsync();

            // Contida: nada lançou, e a pendência NÃO foi descartada —
            // preferência sem rollback honesto fica marcada para a
            // tentativa final do fechamento.
            Assert.True(settings.HasPendingSave);
        }
        finally { File.Delete(_folder); }

        // Depois da falha, a fila segue viva: o próximo pedido grava.
        settings.SaveQueued();
        await settings.FlushQueuedSavesAsync();
        Assert.False(settings.HasPendingSave);
        Assert.False(Relida().LightTheme);
    }

    [Fact]
    public async Task Flush_SemNadaPendente_CompletaNaHora()
    {
        var settings = Nova();
        Task flush = settings.FlushQueuedSavesAsync();
        Assert.True(flush.IsCompleted);
        await flush;
        Assert.False(settings.HasPendingSave);
    }

    [Fact]
    public void Save_SincronoSegueGravandoNaHora()
    {
        var settings = Nova();
        settings.SentinelEnabled = true;
        settings.Save();
        Assert.True(Relida().SentinelEnabled);
    }
}
