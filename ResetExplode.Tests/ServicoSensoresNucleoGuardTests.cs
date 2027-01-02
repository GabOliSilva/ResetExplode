using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3C-NÚCLEO (o laço hospedável do
/// serviço leitor): o contrato mínimo do núcleo que coleta e
/// publica, em processo, com coletor falso — o executável Windows
/// Service, a instalação real e a verificação no PC do Gabriel
/// (PawnIO/HVCI) são a fatia 3C-final, DEPOIS desta. Nenhum serviço
/// Windows real, nada instalado, PC do Gabriel intocado. Desenho em
/// hidden_files/servico-sensores/MAPA.md (§2.1).
///
/// Contrato que esta guarda fixa (escolhas registradas no
/// checkpoint, no mesmo espírito das fatias 1/2/3A/3B):
/// - SensorServiceCore (sealed, interno), arquivo novo
///   SensorServiceCore.cs no projeto principal (o executável do
///   serviço é a fatia final e vai hospedar este núcleo);
/// - construção SÓ pelas costuras, num construtor único:
///   SensorServiceCore(Func&lt;SensorBatch&gt; collectBatch,
///   SensorPipePublisher publisher, TimeSpan collectInterval) —
///   o coletor é um delegado que devolve o lote da coleta (a
///   costura que a fatia final liga ao SensorMonitor local do
///   serviço), o publicador é o SensorPipePublisher REAL da
///   fatia 3A e o intervalo de coleta é parâmetro, não constante;
/// - superfície declarada EXATA, afirmada por reflexão:
///   { Start, Stop } e nada mais — Start inicia o publicador e o
///   laço de coleta→publicação; Stop encerra o laço e para o
///   publicador. A instância é de USO ÚNICO: Start depois de Stop
///   lança InvalidOperationException (reusar instância parada não
///   é contrato — a fatia final cria outra);
/// - laço vivo: iniciado, o núcleo coleta e publica
///   periodicamente — quem lê pelo SensorPipeClient real recebe
///   lotes FRESCOS ao longo do tempo (o lote ofertado é o da
///   coleta mais recente, não o primeiro);
/// - coleta que FALHA não derruba o laço nem publica lote
///   fabricado: o ciclo da exceção é pulado (nada novo é
///   publicado; a oferta continua sendo o último lote bom) e o
///   ciclo seguinte volta a publicar normalmente.
/// </summary>
public sealed class ServicoSensoresNucleoGuardTests
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(15);

    private static string NomeDePipeUnico() =>
        "ResetExplode.Sensors.test." + Guid.NewGuid().ToString("N");

    private static SensorBatch Lote(long sequence, float cpuTemp) => new(
        sequence: sequence, collectedAtTimestamp: Stopwatch.GetTimestamp(),
        readings: new[]
        {
            new SensorReading("/nucleo/cpu/temperature/0", "CPU do nucleo", "Temperatura",
                "CPU Package", SensorType.Temperature, HardwareType.Cpu, cpuTemp, 40f, 82f),
            new SensorReading("/nucleo/gpu/temperature/0", "GPU do nucleo", "Temperatura",
                "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 54f, 35f, 71f),
        },
        groups: new[]
        {
            new SensorGroupReading("CPU do nucleo", new float?[] { cpuTemp }),
            new SensorGroupReading("GPU do nucleo", new float?[] { 54f }),
        });

    // Coletor falso em processo: conta tentativas, sucessos e
    // falhas; a sequência do lote é a contagem de SUCESSOS (lote
    // fabricado pela falha apareceria com sequência que nenhum
    // sucesso produziu). A chave Falhando liga/desliga a falha por
    // ciclo, sem tocar no núcleo.
    private sealed class ColetorFalso
    {
        public int Tentativas;
        public int Sucessos;
        public int Falhas;
        public bool Falhando;

        public SensorBatch Coletar()
        {
            Interlocked.Increment(ref Tentativas);
            if (Volatile.Read(ref Falhando))
            {
                Interlocked.Increment(ref Falhas);
                throw new InvalidOperationException("falha simulada da coleta");
            }
            int n = Interlocked.Increment(ref Sucessos);
            return Lote(n, 50f + n);
        }
    }

    // Lê pelo cliente REAL até aparecer um lote com sequência
    // maior que a dada (ou qualquer lote, com minimo 0), dentro do
    // prazo generoso — espera com prazo, nunca sono fixo: a guarda
    // não pode ficar flaky por máquina lenta de CI.
    private static SensorBatch? LerAteSequenciaMaiorQue(
        string pipe, long minimoExclusivo)
    {
        var cronometro = Stopwatch.StartNew();
        while (cronometro.Elapsed < Prazo)
        {
            SensorBatch? lote = new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromSeconds(1));
            if (lote is not null && lote.Sequence > minimoExclusivo)
                return lote;
            Thread.Sleep(25);
        }
        return null;
    }

    private static bool EsperarAte(Func<bool> condicao)
    {
        var cronometro = Stopwatch.StartNew();
        while (cronometro.Elapsed < Prazo)
        {
            if (condicao()) return true;
            Thread.Sleep(25);
        }
        return condicao();
    }

    // 1. Laço vivo: com o coletor falso e o publicador real, o
    //    núcleo iniciado publica periodicamente — o cliente recebe
    //    um lote, e DEPOIS recebe um lote mais novo (o ofertado é o
    //    da coleta mais recente, não o primeiro lote para sempre).
    [Fact]
    public void Nucleo_LacoVivo_PublicaLotesFrescosAoLongoDoTempo()
    {
        string pipe = NomeDePipeUnico();
        var coletor = new ColetorFalso();
        var publicador = new SensorPipePublisher(pipe);
        var nucleo = new SensorServiceCore(
            coletor.Coletar, publicador, TimeSpan.FromMilliseconds(50));
        try
        {
            nucleo.Start();

            SensorBatch? primeiro = LerAteSequenciaMaiorQue(pipe, 0);
            Assert.NotNull(primeiro);

            SensorBatch? fresco = LerAteSequenciaMaiorQue(pipe, primeiro!.Sequence);
            Assert.NotNull(fresco);
            Assert.True(fresco!.Sequence > primeiro.Sequence,
                $"o lote ofertado não avançou: {primeiro.Sequence} -> {fresco.Sequence}");
            Assert.True(Volatile.Read(ref coletor.Sucessos) >= fresco.Sequence,
                "o lote fresco não veio do coletor");
        }
        finally
        {
            nucleo.Stop();
        }
    }

    // 2. Coleta que falha não derruba o laço nem publica lote
    //    fabricado: com a falha ligada, vários ciclos falham, a
    //    oferta continua sendo o último lote BOM (a sequência do
    //    último sucesso, nenhum lote novo) e, desligada a falha, o
    //    ciclo seguinte volta a publicar.
    [Fact]
    public void Nucleo_ColetaQueFalha_PulaCicloSemFabricarEVoltamAPublicar()
    {
        string pipe = NomeDePipeUnico();
        var coletor = new ColetorFalso();
        var publicador = new SensorPipePublisher(pipe);
        var nucleo = new SensorServiceCore(
            coletor.Coletar, publicador, TimeSpan.FromMilliseconds(50));
        try
        {
            nucleo.Start();

            SensorBatch? primeiro = LerAteSequenciaMaiorQue(pipe, 0);
            Assert.NotNull(primeiro);

            // Liga a falha e espera pelo menos 2 ciclos falhos: o
            // laço tem que sobreviver a todos eles.
            Volatile.Write(ref coletor.Falhando, true);
            Assert.True(
                EsperarAte(() => Volatile.Read(ref coletor.Falhas) >= 2),
                "os ciclos com falha não aconteceram");

            // Com a falha ligada nenhum sucesso novo é possível: a
            // oferta segue sendo exatamente o último lote bom.
            int ultimoSucesso = Volatile.Read(ref coletor.Sucessos);
            SensorBatch? durante = new SensorPipeClient(pipe)
                .TryReadLatest(TimeSpan.FromSeconds(5));
            Assert.NotNull(durante);
            Assert.Equal(ultimoSucesso, durante!.Sequence);

            // Desligada a falha, o laço (vivo) volta a publicar:
            // chega lote de sequência maior que a do último sucesso
            // da janela de falha.
            Volatile.Write(ref coletor.Falhando, false);
            SensorBatch? retomado = LerAteSequenciaMaiorQue(pipe, ultimoSucesso);
            Assert.NotNull(retomado);
        }
        finally
        {
            nucleo.Stop();
        }
    }

    // 3. Parada limpa: Stop encerra o laço e para o publicador —
    //    depois dele o cliente real devolve "sem lote" (null), o
    //    mesmo null da fatia 3A. E a instância é de uso único:
    //    Start depois de Stop é proibido pelo contrato.
    [Fact]
    public void Nucleo_ParadaLimpa_ParaPublicadorEProibeReuso()
    {
        string pipe = NomeDePipeUnico();
        var coletor = new ColetorFalso();
        var publicador = new SensorPipePublisher(pipe);
        var nucleo = new SensorServiceCore(
            coletor.Coletar, publicador, TimeSpan.FromMilliseconds(50));

        nucleo.Start();
        Assert.NotNull(LerAteSequenciaMaiorQue(pipe, 0));

        nucleo.Stop();

        SensorBatch? depois = new SensorPipeClient(pipe)
            .TryReadLatest(TimeSpan.FromMilliseconds(500));
        Assert.Null(depois);

        // Try/catch explícito (sem Assert.Throws): com o tipo do
        // contrato ainda ausente na prova, a sobrecarga do lambda
        // ficaria ambígua — o vermelho da prova tem que ser SÓ o
        // tipo que não existe.
        bool lancou = false;
        try
        {
            nucleo.Start();
        }
        catch (InvalidOperationException)
        {
            lancou = true;
        }
        Assert.True(lancou, "Start depois de Stop não lançou InvalidOperationException");
    }

    // 4. Superfície mínima por reflexão: só o necessário para
    //    construir com as costuras, iniciar e parar — um construtor
    //    com as três costuras e os métodos declarados exatamente
    //    { Start, Stop } (o laço mora fora da superfície, como a
    //    hospedagem do publicador na fatia 3A).
    [Fact]
    public void Nucleo_SuperficieMinima_ConstruirIniciarParar()
    {
        Assert.True(typeof(SensorServiceCore).IsSealed);
        Assert.True(typeof(SensorServiceCore).IsNotPublic);

        ConstructorInfo[] construtores = typeof(SensorServiceCore)
            .GetConstructors(BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Instance);
        Assert.Single(construtores);
        Assert.Equal(
            new[] { typeof(Func<SensorBatch>), typeof(SensorPipePublisher), typeof(TimeSpan) },
            Array.ConvertAll(construtores[0].GetParameters(), p => p.ParameterType));

        Assert.Equal(new[] { "Start", "Stop" },
            NomesDosMetodosDeclarados(typeof(SensorServiceCore)));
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
