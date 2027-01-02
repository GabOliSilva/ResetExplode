using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3C-F1 (a HOSPEDAGEM do núcleo como
/// serviço Windows): o contrato mínimo do modo-serviço no PRÓPRIO
/// binário — desenho em hidden_files/servico-sensores/
/// DESENHO-3C-FINAL.md (§1.1 rota (b), §2 e §4 fatia 3C-F1). O
/// despachante SCM (StartServiceCtrlDispatcherW) NÃO roda nesta
/// guarda — o runner de CI não registra serviço; ele é afirmado
/// só pela ESTRUTURA (P/Invokes declarados, ver o teste 5) e a
/// validação de verdade é manual, no PC do Gabriel. Todo o resto
/// é em processo: nenhum serviço Windows real, nada instalado,
/// PC do Gabriel intocado.
///
/// Contrato que esta guarda fixa (escolhas registradas no
/// checkpoint, onde o desenho não fixava o nome exato):
/// - StartupArgs (a lista fechada dos modos sem janela) ganha a
///   constante SensorServiceArgument = "--sensor-service" e o
///   parse IsSensorServiceRequest(args) no molde EXATO de
///   IsUpdateHelperRequest: exatamente 1 argumento, comparação
///   ordinal — token parecido, caixa diferente, argumento a mais
///   ou texto livre NÃO entram no modo-serviço, e o token novo
///   não vira nenhum dos modos que já existem;
/// - SensorMonitor ganha a fábrica interna estática
///   CreateForServiceHost(): o monitor do serviço coleta SEMPRE
///   local (costuras forçadas: detecção devolve NotInstalled e a
///   leitura de pipe devolve null, então a DecideSource nunca
///   escolhe Service) — senão o serviço detectaria o PRÓPRIO
///   serviço rodando e leria o próprio pipe. O lote de cada ciclo
///   sai com a sequência que o PRÓPRIO monitor recebeu
///   (CollectCycleBatch carimba a pedida) e ServiceFeeding fica
///   false em todo ciclo;
/// - SensorServiceHost (estático, interno, arquivo novo
///   SensorServiceHost.cs): superfície declarada EXATA
///   { Run, RunBody }. Run() é a entrada do modo-serviço que o
///   App.OnStartup chama (devolve o código de saída do processo;
///   por dentro, despachante SCM — não exercitado aqui);
///   RunBody(SensorMonitor, SensorPipePublisher,
///   CancellationToken, TimeSpan) é o corpo em processo: monta o
///   SensorServiceCore REAL ligando o coletor a
///   monitor.CollectCycleBatch com sequência própria do serviço
///   (começa em 1 e sobe a cada ciclo), inicia o núcleo e bloqueia
///   até o sinal de parada; ao parar, para o núcleo (e com ele o
///   publicador: quem lê pelo pipe passa a receber null). RunBody
///   NÃO descarta o monitor nem o publicador — quem criou, dispõe.
/// </summary>
public sealed class ServicoSensoresHospedagemGuardTests
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(15);

    private static string NomeDePipeUnico() =>
        "ResetExplode.Sensors.test." + Guid.NewGuid().ToString("N");

    private static SensorBatch Lote(long sequence) => new(
        sequence: sequence, collectedAtTimestamp: Stopwatch.GetTimestamp(),
        readings: new[]
        {
            new SensorReading("/hospedagem/cpu/temperature/0", "CPU da hospedagem", "Temperatura",
                "CPU Package", SensorType.Temperature, HardwareType.Cpu, 52f, 40f, 82f),
            new SensorReading("/hospedagem/gpu/temperature/0", "GPU da hospedagem", "Temperatura",
                "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 54f, 35f, 71f),
        },
        groups: new[]
        {
            new SensorGroupReading("CPU da hospedagem", new float?[] { 52f }),
            new SensorGroupReading("GPU da hospedagem", new float?[] { 54f }),
        });

    // Lê pelo cliente REAL até aparecer um lote com sequência
    // maior que a dada (ou qualquer lote, com mínimo 0), dentro do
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

    // 1. Parse ESTRITO do token do modo-serviço: só o token exato,
    //    sozinho, entra. Parecido, com caixa diferente, com
    //    argumento a mais ou com espaço sobrando NÃO entra — e o
    //    token novo não é confundido com nenhum modo existente.
    [Fact]
    public void Parse_TokenDoServico_SoExatoESozinho()
    {
        Assert.Equal("--sensor-service", StartupArgs.SensorServiceArgument);

        Assert.True(StartupArgs.IsSensorServiceRequest(
            new[] { "--sensor-service" }));
        Assert.True(StartupArgs.IsSensorServiceRequest(
            new[] { StartupArgs.SensorServiceArgument }));

        Assert.False(StartupArgs.IsSensorServiceRequest(Array.Empty<string>()));
        Assert.False(StartupArgs.IsSensorServiceRequest(
            new[] { "--sensor-service", "extra" }));
        Assert.False(StartupArgs.IsSensorServiceRequest(
            new[] { "--SENSOR-SERVICE" }));
        Assert.False(StartupArgs.IsSensorServiceRequest(
            new[] { "--sensor-service " }));
        Assert.False(StartupArgs.IsSensorServiceRequest(
            new[] { "--sensor-servico" }));
        Assert.False(StartupArgs.IsSensorServiceRequest(
            new[] { "--sensor-service=true" }));
        Assert.False(StartupArgs.IsSensorServiceRequest(
            new[] { "--versao" }));

        // O token do serviço não entra em nenhum modo que já existe.
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--sensor-service" }));
        Assert.False(StartupArgs.IsUpdateHelperRequest(new[] { "--sensor-service" }));
    }

    // 2. A fábrica do serviço: o monitor de CreateForServiceHost
    //    coleta LOCAL em todo ciclo — o lote sai com a sequência
    //    pedida ao próprio monitor (a coleta local carimba a
    //    sequência que recebeu; a fonte Service preservaria a
    //    sequência ALHEIA) e ServiceFeeding fica false, mesmo com
    //    a detecção real do SCM disponível na máquina (as costuras
    //    forçadas nunca consultam SCM nem pipe).
    [Fact]
    public void FabricaDoServico_MonitorColetaSempreLocal()
    {
        using var monitor = SensorMonitor.CreateForServiceHost();

        SensorBatch primeiro = monitor.CollectCycleBatch(4242);
        Assert.Equal(4242, primeiro.Sequence);
        Assert.False(monitor.ServiceFeeding);

        SensorBatch segundo = monitor.CollectCycleBatch(4243);
        Assert.Equal(4243, segundo.Sequence);
        Assert.False(monitor.ServiceFeeding);
    }

    // 3. Corpo do serviço em processo, com costuras falsas no
    //    monitor (detecção ausente, pipe mudo, coleta local
    //    marcante): RunBody monta o núcleo REAL sobre o publicador
    //    REAL — o cliente real recebe lotes do monitor, com a
    //    sequência do serviço subindo; dado o sinal de parada,
    //    RunBody volta e o cliente passa a receber "sem lote"
    //    (null), o mesmo null das fatias 3A/3B.
    [Fact]
    public async Task CorpoDoServico_PublicaLotesDoMonitorEAoPararClienteRecebeNull()
    {
        string pipe = NomeDePipeUnico();
        using var monitor = new SensorMonitor(
            detectServiceStatus: () => SensorServiceStatus.NotInstalled,
            readServiceBatch: _ => null,
            collectLocal: sequence => Lote(sequence));
        var publicador = new SensorPipePublisher(pipe);
        using var parada = new CancellationTokenSource();

        Task corpo = Task.Run(() => SensorServiceHost.RunBody(
            monitor, publicador, parada.Token, TimeSpan.FromMilliseconds(50)));
        try
        {
            SensorBatch? primeiro = LerAteSequenciaMaiorQue(pipe, 0);
            Assert.NotNull(primeiro);
            Assert.Contains(primeiro!.Readings,
                r => r.Id == "/hospedagem/cpu/temperature/0");

            SensorBatch? fresco = LerAteSequenciaMaiorQue(pipe, primeiro.Sequence);
            Assert.NotNull(fresco);
            Assert.True(fresco!.Sequence > primeiro.Sequence,
                $"a sequência do serviço não avançou: {primeiro.Sequence} -> {fresco.Sequence}");
        }
        finally
        {
            parada.Cancel();
        }

        Task vencedor = await Task.WhenAny(corpo, Task.Delay(Prazo));
        Assert.True(ReferenceEquals(corpo, vencedor),
            "RunBody não voltou depois do sinal de parada");
        await corpo;

        SensorBatch? depois = new SensorPipeClient(pipe)
            .TryReadLatest(TimeSpan.FromMilliseconds(500));
        Assert.Null(depois);
    }

    // 4. Superfície mínima por reflexão: o host é estático e
    //    interno, sem tipo público novo, com os métodos declarados
    //    exatamente { Run, RunBody } nas assinaturas do contrato —
    //    o despachante, o ServiceMain e o handler moram FORA da
    //    superfície (tipos aninhados), como o laço do núcleo e a
    //    hospedagem do publicador nas fatias anteriores. A fábrica
    //    do monitor é um método estático interno sem parâmetros
    //    que devolve SensorMonitor.
    [Fact]
    public void SuperficieMinima_HostEfabricaNasAssinaturasDoContrato()
    {
        Assert.True(typeof(SensorServiceHost).IsAbstract);
        Assert.True(typeof(SensorServiceHost).IsSealed);
        Assert.True(typeof(SensorServiceHost).IsNotPublic);
        Assert.Equal(new[] { "Run", "RunBody" },
            NomesDosMetodosDeclarados(typeof(SensorServiceHost)));

        MethodInfo run = MetodoDeclarado(typeof(SensorServiceHost), "Run");
        Assert.True(run.IsStatic);
        Assert.Equal(typeof(int), run.ReturnType);
        Assert.Empty(run.GetParameters());

        MethodInfo runBody = MetodoDeclarado(typeof(SensorServiceHost), "RunBody");
        Assert.True(runBody.IsStatic);
        Assert.Equal(typeof(void), runBody.ReturnType);
        Assert.Equal(
            new[]
            {
                typeof(SensorMonitor), typeof(SensorPipePublisher),
                typeof(CancellationToken), typeof(TimeSpan),
            },
            Array.ConvertAll(runBody.GetParameters(), p => p.ParameterType));

        MethodInfo fabrica = MetodoDeclarado(typeof(SensorMonitor), "CreateForServiceHost");
        Assert.True(fabrica.IsStatic);
        Assert.Equal(typeof(SensorMonitor), fabrica.ReturnType);
        Assert.Empty(fabrica.GetParameters());
    }

    // 5. Estrutura do despachante SCM (o que a CI NÃO exercita):
    //    os P/Invokes da hospedagem estão declarados, na advapi32,
    //    com os pontos de entrada do desenho — despachante,
    //    registro do handler e publicação de estado. Sem isto, o
    //    Run() não teria como falar com o SCM; com isto, a
    //    validação que falta é a manual, no PC do Gabriel.
    [Fact]
    public void EstruturaDoDespachante_PInvokesAdvapi32Declarados()
    {
        var pontos = new HashSet<string>(StringComparer.Ordinal);
        foreach (Type tipo in TiposDoHost())
        {
            foreach (MethodInfo metodo in tipo.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.DeclaredOnly))
            {
                foreach (CustomAttributeData atributo in
                    CustomAttributeData.GetCustomAttributes(metodo))
                {
                    if (atributo.AttributeType.FullName
                        != "System.Runtime.InteropServices.DllImportAttribute")
                        continue;
                    string dll = atributo.ConstructorArguments.Count > 0
                        ? atributo.ConstructorArguments[0].Value as string ?? ""
                        : "";
                    string entrada = metodo.Name;
                    foreach (CustomAttributeNamedArgument nomeado in atributo.NamedArguments)
                    {
                        if (nomeado.MemberName == "EntryPoint"
                            && nomeado.TypedValue.Value is string nome)
                            entrada = nome;
                    }
                    if (string.Equals(dll, "advapi32.dll",
                        StringComparison.OrdinalIgnoreCase))
                        pontos.Add(entrada);
                }
            }
        }

        Assert.Contains("StartServiceCtrlDispatcherW", pontos);
        Assert.Contains("RegisterServiceCtrlHandlerExW", pontos);
        Assert.Contains("SetServiceStatus", pontos);

        // A tabela do despachante se monta com o nome do plano de
        // instalação (a constante que a detecção da 3B já usa).
        Assert.Equal("ResetExplodeSensorService", SensorServiceInstallPlan.ServiceName);
    }

    private static IEnumerable<Type> TiposDoHost()
    {
        var fila = new Queue<Type>();
        fila.Enqueue(typeof(SensorServiceHost));
        while (fila.Count > 0)
        {
            Type tipo = fila.Dequeue();
            yield return tipo;
            foreach (Type aninhado in tipo.GetNestedTypes(
                BindingFlags.Public | BindingFlags.NonPublic))
                fila.Enqueue(aninhado);
        }
    }

    private static MethodInfo MetodoDeclarado(Type tipo, string nome)
    {
        MethodInfo? metodo = tipo.GetMethod(nome,
            BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.DeclaredOnly);
        Assert.NotNull(metodo);
        return metodo!;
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
