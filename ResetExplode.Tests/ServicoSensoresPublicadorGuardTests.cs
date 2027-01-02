using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3A (o lado SERVIDOR do transporte): o
/// contrato mínimo do publicador do pipe nomeado — quem hospeda o
/// pipe e publica os lotes que o SensorPipeClient da fatia 2 consome.
/// Tudo em processo, com o cliente REAL da fatia 2 na outra ponta:
/// nenhum serviço Windows real, nada instalado, PC do Gabriel
/// intocado. Desenho em hidden_files/servico-sensores/MAPA.md (§2.1).
///
/// Contrato que esta guarda fixa (escolhas registradas no checkpoint):
/// - SensorPipePublisher (sealed, interno, mora em
///   SensorPipeTransport.cs junto do codec e do cliente): construtores
///   () (pipe oficial, SensorPipeCodec.PipeName) e (string pipeName)
///   (testes) — o mesmo espelho do SensorPipeClient;
/// - superfície declarada EXATA, afirmada por reflexão:
///   { Start, Publish, Stop } e nada mais —
///   Start hospeda o pipe em segundo plano; Publish(SensorBatch)
///   registra o lote como a oferta mais recente; Stop para de
///   hospedar. Nenhum canal de comando de volta: o publicador só
///   publica leituras, não recebe ordem nenhuma pelo pipe;
/// - publicar é OFERTA, não empurrão: sem cliente conectado, Publish
///   devolve na hora, não bloqueia nem lança — o lote fica como a
///   oferta mais recente para quem conectar depois;
/// - "uma conexão = um lote" (o enquadramento da fatia 2) vale
///   também no servidor: cada conexão entrega exatamente um lote
///   serializado pelo SensorPipeCodec e FECHA;
/// - cliente que desconecta não derruba o publicador: a conexão
///   seguinte recebe o lote seguinte normalmente.
/// </summary>
public sealed class ServicoSensoresPublicadorGuardTests
{
    private static string NomeDePipeUnico() =>
        "ResetExplode.Sensors.test." + Guid.NewGuid().ToString("N");

    private static SensorBatch LoteExemplo(long sequence, float cpuTemp) => new(
        sequence: sequence, collectedAtTimestamp: 987_654_321,
        readings: new[]
        {
            new SensorReading("/amdcpu/0/temperature/2", "AMD Ryzen 5 3600", "Temperatura",
                "CPU Package", SensorType.Temperature, HardwareType.Cpu, cpuTemp, 40f, 82.25f),
            new SensorReading("/gpu-nvidia/0/temperature/0", "NVIDIA GeForce RTX 3060", "Temperatura",
                "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 54f, 35f, 71f),
            new SensorReading("/ram/load/0", "Memória genérica", "Carga",
                "Memory", SensorType.Load, HardwareType.Memory, 43.5f, null, null),
        },
        groups: new[]
        {
            new SensorGroupReading("AMD Ryzen 5 3600", new float?[] { cpuTemp, null, 12.5f }),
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

    // 1. Ponta a ponta contra o cliente REAL da fatia 2: lote
    //    publicado pelo publicador chega íntegro ao TryReadLatest.
    [Fact]
    public void Publicador_LotePublicadoChegaIntegroAoClienteReal()
    {
        string pipe = NomeDePipeUnico();
        SensorBatch lote = LoteExemplo(sequence: 7, cpuTemp: 65.5f);
        var publicador = new SensorPipePublisher(pipe);
        try
        {
            publicador.Start();
            publicador.Publish(lote);

            SensorBatch? recebido = new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromSeconds(10));

            AssertLoteIgual(lote, recebido);
        }
        finally
        {
            publicador.Stop();
        }
    }

    // 2. Sem cliente conectado, publicar é oferta: não bloqueia, não
    //    lança — e o lote ofertado é o que o primeiro cliente que
    //    conectar depois recebe.
    [Fact]
    public void Publicador_SemCliente_PublicarNaoBloqueiaNemLanca()
    {
        string pipe = NomeDePipeUnico();
        SensorBatch lote = LoteExemplo(sequence: 8, cpuTemp: 66f);
        var publicador = new SensorPipePublisher(pipe);
        try
        {
            publicador.Start();

            var cronometro = Stopwatch.StartNew();
            publicador.Publish(lote);
            publicador.Publish(lote);
            cronometro.Stop();

            Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(2),
                $"publicar sem cliente bloqueou: {cronometro.Elapsed}");

            SensorBatch? recebido = new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromSeconds(10));
            AssertLoteIgual(lote, recebido);
        }
        finally
        {
            publicador.Stop();
        }
    }

    // 2/3. Cliente que desconecta não derruba o publicador: a segunda
    //    conexão recebe o lote seguinte, íntegro.
    [Fact]
    public void Publicador_ClienteDesconecta_SegundaConexaoRecebeLoteSeguinte()
    {
        string pipe = NomeDePipeUnico();
        SensorBatch primeiro = LoteExemplo(sequence: 11, cpuTemp: 60f);
        SensorBatch seguinte = LoteExemplo(sequence: 12, cpuTemp: 61.5f);
        var publicador = new SensorPipePublisher(pipe);
        try
        {
            publicador.Start();

            publicador.Publish(primeiro);
            AssertLoteIgual(primeiro, new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromSeconds(10)));

            publicador.Publish(seguinte);
            AssertLoteIgual(seguinte, new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromSeconds(10)));
        }
        finally
        {
            publicador.Stop();
        }
    }

    // 3. Uma conexão = um lote, também no servidor: os bytes da
    //    conexão são EXATAMENTE a serialização do codec para o lote
    //    ofertado, e a conexão FECHA ao fim dele (a leitura crua só
    //    termina porque o servidor encerrou a conexão).
    [Fact]
    public void Publicador_UmaConexaoUmLoteSerializadoPeloCodecEFecha()
    {
        string pipe = NomeDePipeUnico();
        SensorBatch lote = LoteExemplo(sequence: 13, cpuTemp: 62f);
        var publicador = new SensorPipePublisher(pipe);
        try
        {
            publicador.Start();
            publicador.Publish(lote);

            using var clienteCru = new NamedPipeClientStream(
                ".", pipe, PipeDirection.In);
            clienteCru.Connect(10_000);
            using var memoria = new MemoryStream();
            var buffer = new byte[8192];
            int lidos;
            while ((lidos = clienteCru.Read(buffer, 0, buffer.Length)) > 0)
                memoria.Write(buffer, 0, lidos);

            string payload = Encoding.UTF8.GetString(memoria.ToArray());
            Assert.Equal(SensorPipeCodec.Serialize(lote), payload);
        }
        finally
        {
            publicador.Stop();
        }
    }

    // 2 (parar). Depois do Stop, o publicador não entrega mais lote:
    //    o cliente real devolve "sem lote" (null), sem exceção — o
    //    mesmo null que alimenta o DecideSource da fatia 1.
    [Fact]
    public void Publicador_Parado_NaoEntregaLote()
    {
        string pipe = NomeDePipeUnico();
        var publicador = new SensorPipePublisher(pipe);
        publicador.Start();
        publicador.Publish(LoteExemplo(sequence: 14, cpuTemp: 63f));
        publicador.Stop();

        SensorBatch? lote = new SensorPipeClient(pipe)
            .TryReadLatest(TimeSpan.FromMilliseconds(500));

        Assert.Null(lote);
        Assert.Equal(SensorSource.Local,
            SensorServiceRules.DecideSource(SensorServiceStatus.Running, lote is not null));
    }

    // 4. Superfície mínima e somente-publicação: os métodos
    //    declarados do publicador são exatamente hospedar, publicar
    //    e parar — nenhum método de comando, controle ou leitura de
    //    volta pelo pipe.
    [Fact]
    public void Publicador_SuperficieMinimaSomentePublicacao()
    {
        Assert.Equal(new[] { "Publish", "Start", "Stop" },
            NomesDosMetodosDeclarados(typeof(SensorPipePublisher)));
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
