using System;
using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 2 (transporte): o contrato mínimo do pipe
/// nomeado entre o serviço leitor e o app. Nesta fatia o "serviço" é
/// FALSO e em processo (um NamedPipeServerStream cru da BCL dentro do
/// próprio teste) — nenhum serviço Windows real, nada instalado.
/// Desenho em hidden_files/servico-sensores/MAPA.md (§2.1 e §3, risco 3).
///
/// Contrato que esta guarda fixa (escolhas registradas no checkpoint):
/// - SensorPipeCodec.PipeName == "ResetExplode.Sensors.v1" (a versão
///   mora no nome do pipe, como no desenho);
/// - serialização = texto (JSON) dos próprios registros SensorReading/
///   SensorGroupReading/SensorBatch; enquadramento: uma conexão = um
///   lote — quem publica escreve o payload e fecha, quem lê lê até o
///   fim da conexão;
/// - SensorPipeCodec.Serialize(batch) e TryDeserialize(payload, out
///   batch): payload nulo/vazio/inválido ⇒ false + null, sem exceção
///   e sem lote fabricado;
/// - na desserialização, leitura de CPU (HardwareType.Cpu) de
///   Temperature ou Power com Value == 0 chega como Value null: o
///   zero silencioso da LHM não vira leitura (mesma régua "> 0" de
///   SensorRow.CleanValue e de SensorMonitor.CpuPower). Zero
///   legítimo de outro sensor (ex.: ventoinha parada) passa intacto;
/// - SensorPipeClient: construtores () (pipe oficial) e (string
///   pipeName) (testes) e UM método só, TryReadLatest(timeout) —
///   pipe ausente, mudo ou com payload inválido dentro do prazo ⇒
///   null (nunca exceção, nunca lote fabricado): é o "sem lote" que
///   alimenta o DecideSource da fatia 1 (pipeResponds=false ⇒ Local);
/// - o canal é somente-leitura de leituras: a superfície declarada
///   dos dois tipos é exatamente a de cima — nenhuma API de comando,
///   controle ou publicação no contrato do transporte.
/// </summary>
public sealed class ServicoSensoresTransporteGuardTests
{
    private static string NomeDePipeUnico() =>
        "ResetExplode.Sensors.test." + Guid.NewGuid().ToString("N");

    private static SensorBatch LoteExemplo() => new(
        sequence: 7, collectedAtTimestamp: 987_654_321,
        readings: new[]
        {
            new SensorReading("/amdcpu/0/temperature/2", "AMD Ryzen 5 3600", "Temperatura",
                "CPU Package", SensorType.Temperature, HardwareType.Cpu, 65.5f, 40f, 82.25f),
            new SensorReading("/gpu-nvidia/0/temperature/0", "NVIDIA GeForce RTX 3060", "Temperatura",
                "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 54f, 35f, 71f),
            new SensorReading("/ram/load/0", "Memória genérica", "Carga",
                "Memory", SensorType.Load, HardwareType.Memory, 43.5f, null, null),
        },
        groups: new[]
        {
            new SensorGroupReading("AMD Ryzen 5 3600", new float?[] { 65.5f, null, 12.5f }),
            new SensorGroupReading("NVIDIA GeForce RTX 3060", new float?[] { 54f, 0f }),
        });

    private static void AssertLoteIgual(SensorBatch esperado, SensorBatch? atual)
    {
        Assert.NotNull(atual);
        Assert.Equal(esperado.Sequence, atual!.Sequence);
        Assert.Equal(esperado.CollectedAtTimestamp, atual.CollectedAtTimestamp);
        Assert.Equal(esperado.Readings, atual.Readings);
        Assert.Equal(esperado.Groups.Count, atual.Groups.Count);
        for (int i = 0; i < esperado.Groups.Count; i++)
        {
            Assert.Equal(esperado.Groups[i].Hardware, atual.Groups[i].Hardware);
            Assert.Equal(esperado.Groups[i].Values, atual.Groups[i].Values);
        }
    }

    /// <summary>O serviço falso: aceita UMA conexão, escreve o payload
    /// (se houver) e fecha — ou segura a conexão aberta sem escrever
    /// nada (pipe mudo) pelo tempo pedido.</summary>
    private static Task ServirUmaVezAsync(string pipe, byte[]? payload, TimeSpan segurarAberto) =>
        Task.Run(async () =>
        {
            using var server = new NamedPipeServerStream(pipe, PipeDirection.Out,
                1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            await server.WaitForConnectionAsync();
            if (payload is not null)
            {
                await server.WriteAsync(payload, 0, payload.Length);
                await server.FlushAsync();
            }
            if (segurarAberto > TimeSpan.Zero)
                await Task.Delay(segurarAberto);
        });

    // 1. O lote atravessa o codec íntegro: leituras, grupos e carimbos
    //    preservados na serialização/desserialização.
    [Fact]
    public void Codec_LoteSerializadoVoltaIntegro()
    {
        SensorBatch lote = LoteExemplo();
        string payload = SensorPipeCodec.Serialize(lote);
        Assert.False(string.IsNullOrWhiteSpace(payload));
        Assert.True(SensorPipeCodec.TryDeserialize(payload, out SensorBatch? volta));
        AssertLoteIgual(lote, volta);
    }

    // 1 (ponta a ponta). Publicado no pipe pelo serviço falso, o lote
    //    chega ao consumidor íntegro.
    [Fact]
    public async Task Pipe_LotePublicadoChegaIntegroAoConsumidor()
    {
        string pipe = NomeDePipeUnico();
        SensorBatch lote = LoteExemplo();
        byte[] payload = Encoding.UTF8.GetBytes(SensorPipeCodec.Serialize(lote));
        Task servidor = ServirUmaVezAsync(pipe, payload, TimeSpan.Zero);

        SensorBatch? recebido = new SensorPipeClient(pipe)
            .TryReadLatest(TimeSpan.FromSeconds(10));

        AssertLoteIgual(lote, recebido);
        await servidor;
    }

    // 2. Payload inválido não vira lote: false + null, sem exceção.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("isto nao e um lote")]
    [InlineData("{ \"Sequence\": ")]
    public void Codec_PayloadInvalidoNaoViraLote(string? payload)
    {
        Assert.False(SensorPipeCodec.TryDeserialize(payload, out SensorBatch? lote));
        Assert.Null(lote);
    }

    // 2. Pipe ausente: o consumidor devolve "sem lote" (null) dentro do
    //    prazo, sem exceção — e é esse null que faz o DecideSource da
    //    fatia 1 cair para Local mesmo com o serviço Running.
    [Fact]
    public void Pipe_Ausente_DevolveSemLoteENuncaExcecao()
    {
        var cronometro = Stopwatch.StartNew();
        SensorBatch? lote = new SensorPipeClient(NomeDePipeUnico())
            .TryReadLatest(TimeSpan.FromMilliseconds(300));
        cronometro.Stop();

        Assert.Null(lote);
        Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(10),
            $"pipe ausente estourou o prazo: {cronometro.Elapsed}");
        Assert.Equal(SensorSource.Local,
            SensorServiceRules.DecideSource(SensorServiceStatus.Running, lote is not null));
    }

    // 2. Pipe mudo (conecta, nunca publica): "sem lote" ao fim do prazo
    //    do consumidor — sem esperar o servidor e sem exceção.
    [Fact]
    public async Task Pipe_Mudo_DevolveSemLoteDentroDoPrazo()
    {
        string pipe = NomeDePipeUnico();
        Task servidor = ServirUmaVezAsync(pipe, payload: null, TimeSpan.FromSeconds(3));
        try
        {
            var cronometro = Stopwatch.StartNew();
            SensorBatch? lote = new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromMilliseconds(300));
            cronometro.Stop();

            Assert.Null(lote);
            Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(2.5),
                $"pipe mudo estourou o prazo: {cronometro.Elapsed}");
        }
        finally
        {
            await servidor;
        }
    }

    // 2. Quem atende o pipe com lixo não fabrica lote: null.
    [Fact]
    public async Task Pipe_PayloadInvalido_DevolveSemLote()
    {
        string pipe = NomeDePipeUnico();
        Task servidor = ServirUmaVezAsync(pipe,
            Encoding.UTF8.GetBytes("isto nao e um lote"), TimeSpan.Zero);

        SensorBatch? lote = new SensorPipeClient(pipe)
            .TryReadLatest(TimeSpan.FromSeconds(10));

        Assert.Null(lote);
        await servidor;
    }

    // 3. Lote do serviço com a CPU zerada (o zero silencioso da LHM
    //    quando o dispositivo não abre): temperatura e consumo da CPU
    //    chegam como AUSÊNCIA (null), nunca como leitura. O zero
    //    legítimo da ventoinha parada passa intacto — a régua é a da
    //    CPU via PawnIO, não um corte cego de zeros.
    [Fact]
    public void LoteDoServico_CpuZeradaEhAusenciaNaoLeitura()
    {
        var lote = new SensorBatch(
            sequence: 3, collectedAtTimestamp: 555_000,
            readings: new[]
            {
                new SensorReading("/amdcpu/0/temperature/2", "AMD Ryzen 5 3600", "Temperatura",
                    "CPU Package", SensorType.Temperature, HardwareType.Cpu, 0f, 0f, 0f),
                new SensorReading("/amdcpu/0/power/0", "AMD Ryzen 5 3600", "Consumo",
                    "CPU Package", SensorType.Power, HardwareType.Cpu, 0f, 0f, 0f),
                new SensorReading("/gpu-nvidia/0/fan/0", "NVIDIA GeForce RTX 3060", "Ventoinhas",
                    "GPU Fan", SensorType.Fan, HardwareType.GpuNvidia, 0f, 0f, 0f),
            },
            groups: Array.Empty<SensorGroupReading>());

        Assert.True(SensorPipeCodec.TryDeserialize(
            SensorPipeCodec.Serialize(lote), out SensorBatch? volta));
        Assert.NotNull(volta);
        Assert.All(volta!.Readings, r =>
        {
            if (r.HardwareType == HardwareType.Cpu)
                Assert.Null(r.Value);
        });
        Assert.Contains(volta.Readings, r =>
            r.Type == SensorType.Fan && r.Value == 0f);
    }

    // 3. E lote sem leitura de CPU continua sem leitura de CPU depois
    //    do transporte: ausência não é preenchida com nada fabricado.
    [Fact]
    public void LoteDoServico_SemCpu_NadaDeCpuAparece()
    {
        var lote = new SensorBatch(
            sequence: 4, collectedAtTimestamp: 556_000,
            readings: new[]
            {
                new SensorReading("/gpu-nvidia/0/temperature/0", "NVIDIA GeForce RTX 3060", "Temperatura",
                    "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 54f, 35f, 71f),
            },
            groups: Array.Empty<SensorGroupReading>());

        Assert.True(SensorPipeCodec.TryDeserialize(
            SensorPipeCodec.Serialize(lote), out SensorBatch? volta));
        Assert.NotNull(volta);
        Assert.DoesNotContain(volta!.Readings, r => r.HardwareType == HardwareType.Cpu);
    }

    // 4. Somente-leitura: a versão mora no nome oficial do pipe e a
    //    superfície declarada do transporte é exatamente ler + codec —
    //    nenhum método de comando, controle ou publicação.
    [Fact]
    public void Transporte_SuperficieSomenteLeituraDeLeituras()
    {
        FieldInfo? nome = typeof(SensorPipeCodec).GetField("PipeName",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(nome);
        Assert.Equal("ResetExplode.Sensors.v1", nome!.GetRawConstantValue());

        Assert.Equal(new[] { "Serialize", "TryDeserialize" },
            NomesDosMetodosDeclarados(typeof(SensorPipeCodec)));
        Assert.Equal(new[] { "TryReadLatest" },
            NomesDosMetodosDeclarados(typeof(SensorPipeClient)));
    }

    private static string[] NomesDosMetodosDeclarados(Type tipo)
    {
        MethodInfo[] metodos = Array.FindAll(
            tipo.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.DeclaredOnly),
            m => !m.IsSpecialName);
        string[] nomes = Array.ConvertAll(metodos, m => m.Name);
        Array.Sort(nomes);
        return nomes;
    }
}
