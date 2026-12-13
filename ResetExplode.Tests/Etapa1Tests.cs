using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Testes da Etapa 1 (fail-closed/persistência). Rodam no Windows/CI;
/// o ambiente de autoria (Linux, sem .NET) não executa a suíte.
/// </summary>
public sealed class Etapa1Tests : IDisposable
{
    private readonly string _dir;

    public Etapa1Tests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ResetExplodeTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        AppSettings.FolderOverride = _dir;
    }

    public void Dispose()
    {
        AppSettings.FolderOverride = null;
        try { Directory.Delete(_dir, recursive: true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    [Fact]
    public void SaveLoad_RoundTrip_PreservaBackupDeTweaks()
    {
        var s = new AppSettings();
        s.TweakBackup["gamemode"] = "1";
        s.Save();

        var loaded = AppSettings.Load();
        Assert.Equal("1", loaded.TweakBackup["gamemode"]);
        Assert.False(Directory.EnumerateFiles(_dir, "*.tmp").Any(), "temporário não pode sobrar após Save");
    }

    [Fact]
    public void Load_PrincipalCorrompido_RecuperaDoBak()
    {
        var s = new AppSettings();
        s.TweakBackup["power"] = "381b4222-f694-41f0-9685-ff5bb260df2e";
        s.Save();
        s.LightTheme = true;
        s.Save(); // segunda escrita gera o .bak com o estado anterior íntegro

        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ corrompido");
        var loaded = AppSettings.Load();
        Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", loaded.TweakBackup["power"]);
    }

    [Fact]
    public void LoadRecuperado_SaveSeguinte_NaoDestroiBakBom()
    {
        var s = new AppSettings();
        s.TweakBackup["power"] = "original";
        s.Save();
        s.LightTheme = true;
        s.Save(); // .bak = estado com "original", principal = estado novo

        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ corrompido");
        var recovered = AppSettings.Load();
        Assert.NotNull(recovered.LoadWarning);
        recovered.Save(); // não pode transformar o corrompido no novo .bak

        string bak = File.ReadAllText(Path.Combine(_dir, "settings.json.bak"));
        Assert.Contains("original", bak);
        Assert.True(Directory.EnumerateFiles(_dir, "settings.json.corrompido-*").Any(),
            "principal corrompido deve ser preservado como evidência");
        Assert.Equal("original", AppSettings.Load().TweakBackup["power"]);
    }

    [Fact]
    public void RestoreAll_FalhaParcial_MantemBackupEReporta()
    {
        var s = new AppSettings();
        s.TweakBackup["a"] = "1";
        var tweaks = new[]
        {
            new Tweak { Id = "ok", Title = "OK", Restore = _ => { } },
            new Tweak { Id = "bad", Title = "Ruim", Restore = _ => throw new InvalidOperationException("sem permissão") },
        };

        var failures = WindowsTweaks.RestoreAll(tweaks, s);

        Assert.Single(failures);
        Assert.Contains("Ruim", failures[0]);
        Assert.Equal("1", s.TweakBackup["a"]); // backup NÃO pode ser apagado após falha
    }

    [Fact]
    public void RestoreAll_SucessoTotal_LimpaBackup()
    {
        var s = new AppSettings();
        s.TweakBackup["a"] = "1";
        var tweaks = new[] { new Tweak { Id = "ok", Title = "OK", Restore = _ => { } } };

        var failures = WindowsTweaks.RestoreAll(tweaks, s);

        Assert.Empty(failures);
        Assert.Empty(s.TweakBackup);
    }
}

public sealed class HelperAllowlistTests
{
    [Theory]
    [InlineData("Ping", true)]
    [InlineData("ReadCpuSensors", true)]
    [InlineData("RestoreTweaks", true)]
    [InlineData("ApplyTweak:gamemode", true)]
    [InlineData("InstallBundledDriver:CH340", true)]
    [InlineData("ApplyTweak", false)]                 // falta argumento
    [InlineData("Ping:extra", false)]                 // argumento inesperado
    [InlineData("RunCommand:cmd.exe", false)]         // fora da allowlist
    [InlineData("ApplyTweak:C:\\evil.exe", false)]    // caminho nao e id
    [InlineData("applytweak:gamemode", false)]        // caixa importa
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Parse_SoAceitaAllowlist(string? wire, bool expected)
    {
        var parsed = global::ResetExplode.Helper.HelperRequestParser.Parse(wire);
        Assert.Equal(expected, parsed != null);
    }
}

public sealed class HelperPipeTests
{
    private static readonly byte[] Key = new byte[32];

    [Fact]
    public void HandleFrame_PingAutenticado_RespondePong()
    {
        string frame = global::ResetExplode.Helper.HelperPipe.Sign(Key, "Ping") + " Ping";
        Assert.Equal("pong", global::ResetExplode.Helper.HelperPipe.HandleFrame(Key, frame));
    }

    [Fact]
    public void HandleFrame_HmacErrado_Rejeita()
    {
        string frame = new string('0', 64) + " Ping";
        Assert.Equal("erro:hmac", global::ResetExplode.Helper.HelperPipe.HandleFrame(Key, frame));
    }

    [Fact]
    public void HandleFrame_ForaDaAllowlist_Rejeita()
    {
        string frame = global::ResetExplode.Helper.HelperPipe.Sign(Key, "RunCommand:cmd") + " RunCommand:cmd";
        Assert.Equal("erro:allowlist", global::ResetExplode.Helper.HelperPipe.HandleFrame(Key, frame));
    }

    [Fact]
    public async Task Pipe_PingIdaEVolta()
    {
        string pipe = "ResetExplode.S46." + Guid.NewGuid().ToString("N");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var server = global::ResetExplode.Helper.HelperPipe.ServeOnceAsync(pipe, Key, cts.Token);
        string reply = await global::ResetExplode.Helper.HelperPipe.SendAsync(pipe, Key, "Ping", cts.Token);
        Assert.Equal("pong", reply);
        var (serverReply, clientPid, identity) = await server;
        Assert.Equal("pong", serverReply);
        Assert.Equal((uint)Environment.ProcessId, clientPid);
        Assert.NotNull(identity);
    }
}

public sealed class HelperPipeSecurityTests
{
    [Fact]
    public void MinimalSecurity_DaclMinimaComRotuloMedium()
    {
        string sddl = global::ResetExplode.Helper.HelperPipe.MinimalSddl();
        Assert.Contains("(ML;;NW;;;ME)", sddl);
        Assert.DoesNotContain(";;;WD)", sddl); // Everyone
        Assert.DoesNotContain(";;;AU)", sddl); // Authenticated Users
        Assert.DoesNotContain(";;;AN)", sddl); // Anonymous
        Assert.DoesNotContain(";;;LW)", sddl); // rotulo Low, nunca
    }
}

public sealed class ClientIdentityTests
{
    [Fact]
    public void Resolve_ProcessoAtual_DevolveCaminhoEHash()
    {
        var identity = global::ResetExplode.Helper.ClientIdentity.Resolve(
            (uint)Environment.ProcessId);
        Assert.NotNull(identity);
        Assert.True(File.Exists(identity!.ExecutablePath));
        Assert.Equal(64, identity.Sha256Hex.Length);
        Assert.True(global::ResetExplode.Helper.ClientIdentity.Matches(
            identity, identity.ExecutablePath, identity.Sha256Hex));
        Assert.False(global::ResetExplode.Helper.ClientIdentity.Matches(
            identity, identity.ExecutablePath, new string('0', 64)));
    }

    [Fact]
    public void Resolve_PidInvalido_Rejeita()
    {
        Assert.Null(global::ResetExplode.Helper.ClientIdentity.Resolve(0));
        Assert.False(global::ResetExplode.Helper.ClientIdentity.Matches(
            null, "C:\\app.exe", new string('0', 64)));
    }
}

public sealed class MedicaoTests
{
    [Fact]
    public void Indisponivel_NuncaEhZero()
    {
        var m = global::ResetExplode.Core.Medicao.Indisponivel("cpu.temp", "C", "helper");
        Assert.Null(m.Valor);
        Assert.False(m.Disponivel);
        Assert.True(m.Valida());
    }

    [Fact]
    public void DeValor_Valida()
    {
        var m = global::ResetExplode.Core.Medicao.DeValor("cpu.temp", 61.5, "C", "helper");
        Assert.True(m.Valida());
    }
}

public sealed class HistoricoTests
{
    [Fact]
    public void GravaELê_MedicaoEIndisponivel()
    {
        string banco = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using var historico = new global::ResetExplode.Core.Historico(banco);
            long pc = historico.RegistrarComputador("pc-do-gabriel");
            historico.Registrar(pc, global::ResetExplode.Core.Medicao.DeValor("cpu.temp", 61.5, "C", "helper"));
            historico.Registrar(pc, global::ResetExplode.Core.Medicao.Indisponivel("cpu.temp", "C", "helper"));
            var ultimas = historico.Ultimas(pc, "cpu.temp");
            Assert.Equal(2, ultimas.Count);
            Assert.Contains(ultimas, m => m.Valor == 61.5);
            Assert.Contains(ultimas, m => m.Valor == null && !m.Disponivel);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(banco)) File.Delete(banco);
        }
    }
}

public sealed class CpuSensorsTests
{
    [Fact]
    public void Serialize_IndisponivelNuncaZero()
    {
        string texto = global::ResetExplode.Helper.CpuSensors.Serialize(new[]
        {
            global::ResetExplode.Core.Medicao.Indisponivel("cpu.temp", "C", "helper/lhm"),
            global::ResetExplode.Core.Medicao.DeValor("cpu.power", 65.0, "W", "helper/lhm"),
        });
        Assert.Contains("cpu.temp=indisponivelC", texto);
        Assert.Contains("cpu.power=65.0W", texto);
    }
}

public sealed class GuardasTests
{
    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Nvml.cs")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz nao encontrada.");
    }

    [Fact]
    public void Nvml_SemEscritaDeHardware_I3()
    {
        string fonte = File.ReadAllText(Path.Combine(Raiz(), "Nvml.cs"));
        Assert.DoesNotContain("nvmlDeviceSet", fonte);
        Assert.DoesNotContain("nvmlDeviceReset", fonte);
    }

    [Fact]
    public void App_AsInvoker_I1()
    {
        string manifesto = File.ReadAllText(Path.Combine(Raiz(), "app.manifest"));
        Assert.Contains("asInvoker", manifesto);
        Assert.DoesNotContain("requireAdministrator", manifesto);
    }
}

public sealed class HelperSessionTests
{
    [Fact]
    public async Task Sessao_VariasRequisicoesNaMesmaConexao()
    {
        string pipe = "ResetExplode.S46." + Guid.NewGuid().ToString("N");
        byte[] key = new byte[32];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Task<int> server = global::ResetExplode.Helper.HelperPipe.ServeSessionAsync(pipe, key, cts.Token);
        using var client = new System.IO.Pipes.NamedPipeClientStream(
            ".", pipe, System.IO.Pipes.PipeDirection.InOut,
            System.IO.Pipes.PipeOptions.Asynchronous);
        await client.ConnectAsync(cts.Token);
        for (int i = 0; i < 3; i++)
        {
            string frame = global::ResetExplode.Helper.HelperPipe.Sign(key, "Ping") + " Ping";
            await global::ResetExplode.Helper.HelperPipe.WriteFrameAsync(client, frame, cts.Token);
            string? reply = await global::ResetExplode.Helper.HelperPipe.ReadFrameAsync(client, cts.Token);
            Assert.Equal("pong", reply);
        }
        client.Dispose();
        Assert.Equal(3, await server);
    }
}

public sealed class RelatorioCsvTests
{
    [Fact]
    public void Csv_IndisponivelSemValor()
    {
        string csv = global::ResetExplode.Core.RelatorioCsv.Gerar(new[]
        {
            global::ResetExplode.Core.Medicao.Indisponivel("cpu.temp", "C", "helper"),
        });
        Assert.Contains("cpu.temp;;C;nao", csv);
    }
}

public sealed class HelperSensorReadingTests
{
    [Fact]
    public void Parse_IndisponivelLimpaValorAnterior()
    {
        long agora = System.Diagnostics.Stopwatch.GetTimestamp();
        var leitura = global::ResetExplode.HelperSensorReading.Parse(
            "cpu.core.tdie=indisponivelC;cpu.package=indisponivelW", agora);
        Assert.NotNull(leitura);
        Assert.Null(leitura!.TemperaturaFresca(agora));
        Assert.Null(leitura.PotenciaFresca(agora));
    }

    [Fact]
    public void LeituraAntiga_ExpiraENaoViraAtual()
    {
        long agora = System.Diagnostics.Stopwatch.GetTimestamp();
        var leitura = global::ResetExplode.HelperSensorReading.Parse(
            "cpu.core.tdie=57.1C;cpu.package=32.8W", agora);
        Assert.NotNull(leitura);
        Assert.Equal(57.1f, leitura!.TemperaturaFresca(agora));
        long depois = agora + 7 * System.Diagnostics.Stopwatch.Frequency;
        Assert.Null(leitura.TemperaturaFresca(depois));
        Assert.Null(leitura.PotenciaFresca(depois));
    }

    [Fact]
    public void Parse_ErroDoHelperNaoViraLeitura()
    {
        Assert.Null(global::ResetExplode.HelperSensorReading.Parse(
            "erro:sensores", System.Diagnostics.Stopwatch.GetTimestamp()));
    }
}


public sealed class HelperSensorReadingIntelTests
{
    [Fact]
    public void PackageTemperaturaEPotencia_NaoConfundeUnidade()
    {
        long agora = System.Diagnostics.Stopwatch.GetTimestamp();
        var leitura = global::ResetExplode.HelperSensorReading.Parse(
            "cpu.package=61.0C;cpu.package=65.0W", agora);
        Assert.NotNull(leitura);
        Assert.Equal(61.0f, leitura!.TemperaturaFresca(agora));
        Assert.Equal(65.0f, leitura.PotenciaFresca(agora));
    }

    [Fact]
    public void ValoresNaoFisicos_ViramIndisponiveis()
    {
        long agora = System.Diagnostics.Stopwatch.GetTimestamp();
        var leitura = global::ResetExplode.HelperSensorReading.Parse(
            "cpu.core.tdie=NaNC;cpu.package=0W", agora);
        Assert.NotNull(leitura);
        Assert.Null(leitura!.TemperaturaFresca(agora));
        Assert.Null(leitura.PotenciaFresca(agora));
    }
}

public sealed class HistoricoMonitoramentoTests
{
    [Fact]
    public async Task Amostra_GravaCpuIndisponivelComoNullEGpuComoValor()
    {
        string banco = Path.Combine(Path.GetTempPath(),
            "reset-historico-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using (var servico = new global::ResetExplode.HistoricoMonitoramento(banco))
            {
                servico.RegistrarAmostra(null, null, 55f, 120f,
                    cpuConhecida: true, gpuConhecida: true,
                    cpuOrigem: "monitoramento/helper",
                    cpuQuandoUtc: DateTimeOffset.UtcNow);
                await servico.FlushAsync(TimeSpan.FromSeconds(5));
                Assert.Null(servico.UltimoErro);
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            using var historico = new global::ResetExplode.Core.Historico(banco);
            long pc = historico.ObterOuRegistrarComputador("Este computador");
            var cpu = historico.Ultimas(pc, "cpu.temp");
            var gpu = historico.Ultimas(pc, "gpu.temp");
            Assert.Single(cpu);
            Assert.Null(cpu[0].Valor);
            Assert.False(cpu[0].Disponivel);
            Assert.Single(gpu);
            Assert.Equal(55.0, gpu[0].Valor);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (string arquivo in new[] { banco, banco + "-wal", banco + "-shm" })
                if (File.Exists(arquivo)) File.Delete(arquivo);
        }
    }

    [Fact]
    public void Computador_ReutilizaRegistroGenerico()
    {
        string banco = Path.Combine(Path.GetTempPath(),
            "reset-historico-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using var historico = new global::ResetExplode.Core.Historico(banco);
            long primeiro = historico.ObterOuRegistrarComputador("Este computador");
            long segundo = historico.ObterOuRegistrarComputador("Este computador");
            Assert.Equal(primeiro, segundo);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (string arquivo in new[] { banco, banco + "-wal", banco + "-shm" })
                if (File.Exists(arquivo)) File.Delete(arquivo);
        }
    }
}

public sealed class RelatorioCsvCompletoTests
{
    [Fact]
    public void Csv_EscapaCamposEPreservaPrecisao()
    {
        var medicao = new global::ResetExplode.Core.Medicao(
            "cpu;temp", 57.123456789, "C", true, "boa",
            "origem \"x\"", DateTimeOffset.UtcNow);
        string csv = global::ResetExplode.Core.RelatorioCsv.Gerar(
            new[] { medicao }, "Este;computador");
        Assert.Contains("computador;sensor;valor", csv);
        Assert.Contains("\"Este;computador\";\"cpu;temp\";57.123456789;C;sim", csv);
        Assert.Contains("\"origem \"\"x\"\"\"", csv);
    }
}

public sealed class RelatorioCsvSegurancaTests
{
    [Fact]
    public void Csv_NeutralizaFormulaInjection()
    {
        var medicao = new global::ResetExplode.Core.Medicao(
            "=2+2", null, "C", false, "invalida", "@origem", DateTimeOffset.UtcNow);
        string csv = global::ResetExplode.Core.RelatorioCsv.Gerar(new[] { medicao });
        Assert.Contains("'=2+2;;C;nao", csv);
        Assert.Contains("'@origem", csv);
    }
}
