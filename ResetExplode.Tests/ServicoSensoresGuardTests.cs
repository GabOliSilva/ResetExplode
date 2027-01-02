using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 1 (só lógica pura, nenhum serviço ainda):
/// a regra de fonte Service×Local, o diagnóstico v2 (a entrada
/// "serviço alimentando" vem antes do teste de elevação) e os tokens
/// novos de instalar/remover o serviço na fronteira Privilege.
/// Desenho aprovado em hidden_files/servico-sensores/MAPA.md (§2.2 e §4).
/// </summary>
public sealed class ServicoSensoresGuardTests
{
    // 1. Serviço alimentando: quem lê a CPU é o serviço (SYSTEM), então
    //    a CPU chega mesmo com o app sem elevação e com o PawnIO
    //    "ausente" pelo registro local — nada falta, diagnóstico None.
    [Fact]
    public void Diagnose_ServicoAlimentando_SemElevacaoSemPawnIO_NenhumProblema()
    {
        Assert.Equal(
            SensorMonitor.CpuSensorProblem.None,
            SensorMonitor.Diagnose(cpuTemperature: null, isElevated: false,
                pawnIoInstalled: false, serviceFeeding: true));
    }

    // Sem o serviço alimentando, o diagnóstico v2 é o v1, motivo a motivo:
    // a entrada nova não muda nenhuma degradação que já existe.
    [Theory]
    [InlineData(70f, false, false, SensorMonitor.CpuSensorProblem.None)]
    [InlineData(null, false, false, SensorMonitor.CpuSensorProblem.NotElevated)]
    [InlineData(null, true, false, SensorMonitor.CpuSensorProblem.PawnIOMissing)]
    [InlineData(null, true, true, SensorMonitor.CpuSensorProblem.ReadFailed)]
    public void Diagnose_SemServicoAlimentando_MantemRegraAtual(float? temp, bool elevated,
        bool pawn, SensorMonitor.CpuSensorProblem expected) =>
        Assert.Equal(expected, SensorMonitor.Diagnose(temp, elevated, pawn, serviceFeeding: false));

    // 2 e 4. Fonte Service só com o serviço Running E o pipe respondendo.
    //    Parado, ausente ou pipe mudo ⇒ fonte Local (a degradação de hoje,
    //    intacta — nunca leitura errada vinda de uma fonte morta).
    [Theory]
    [InlineData(SensorServiceStatus.Running, true, SensorSource.Service)]
    [InlineData(SensorServiceStatus.Running, false, SensorSource.Local)]
    [InlineData(SensorServiceStatus.Stopped, true, SensorSource.Local)]
    [InlineData(SensorServiceStatus.Stopped, false, SensorSource.Local)]
    [InlineData(SensorServiceStatus.NotInstalled, true, SensorSource.Local)]
    [InlineData(SensorServiceStatus.NotInstalled, false, SensorSource.Local)]
    public void DecideSource_SoServicoRodandoComPipeViraFonte(SensorServiceStatus status,
        bool pipeResponds, SensorSource expected) =>
        Assert.Equal(expected, SensorServiceRules.DecideSource(status: status, pipeResponds: pipeResponds));

    // 3. Tokens novos na lista fechada de Privilege, com descrição própria.
    [Fact]
    public void Tokens_InstalarERemoverServico()
    {
        Assert.Equal("install-sensor-service", Privilege.Token(AdminAction.InstallSensorService));
        Assert.Equal("remove-sensor-service", Privilege.Token(AdminAction.RemoveSensorService));
        Assert.False(string.IsNullOrWhiteSpace(Privilege.Describe(AdminAction.InstallSensorService)));
        Assert.False(string.IsNullOrWhiteSpace(Privilege.Describe(AdminAction.RemoveSensorService)));
    }

    [Fact]
    public void Parse_AceitaOsTokensNovosNoArgumentoDeRelancamento()
    {
        Assert.Equal(AdminAction.InstallSensorService,
            Privilege.ParseRelaunchAction(new[] { "--admin-action=install-sensor-service" }));
        Assert.Equal(AdminAction.RemoveSensorService,
            Privilege.ParseRelaunchAction(new[] { "--admin-action=remove-sensor-service" }));
    }

    // Texto livre continua rejeitado: token solto sem o prefixo do
    // relançamento, tradução inventada e caixa diferente não viram ação.
    [Theory]
    [InlineData("install-sensor-service")]
    [InlineData("--admin-action=instalar-servico-de-sensores")]
    [InlineData("--admin-action=INSTALL-SENSOR-SERVICE")]
    [InlineData("qualquer texto livre")]
    public void Parse_RejeitaTextoLivre(string arg) =>
        Assert.Null(Privilege.ParseRelaunchAction(new[] { arg }));
}
