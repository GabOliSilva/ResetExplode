using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3C-F2 (o EXECUTOR do plano de
/// instalação/remoção): quem executa, passo a passo e na ordem, o
/// plano puro da fatia 3C-instalação (SensorServiceInstallPlan),
/// falando com o mundo real SÓ por primitivas injetáveis —
/// desenho em hidden_files/servico-sensores/DESENHO-3C-FINAL.md
/// (§3.1, §3.2 e §4 fatia 3C-F2). Nesta guarda TUDO é falso:
/// nenhum SCM real, nenhum arquivo real, nenhum winget, nenhuma
/// elevação — o PC do Gabriel fica intocado e a orquestração
/// inteira é provada em processo.
///
/// Contrato que esta guarda fixa (escolhas registradas no
/// checkpoint, onde o desenho não fixava nome nem formato):
/// - arquivo novo SensorServiceInstaller.cs no projeto principal,
///   só com tipos INTERNOS:
///   - ISensorServicePrimitives: a costura das primitivas, com
///     exatamente { ReadServiceStatus, BinariesMatch, CopyBinary,
///     CreateService, StartService, StopService, DeleteService,
///     RemoveFolder }. Primitiva sinaliza falha LANÇANDO exceção
///     (o motivo do passo é a mensagem dela). ReadServiceStatus
///     devolve o SensorServiceStatus observado na hora — é a
///     consulta da espera de estado (a fatia de implementação
///     liga isto à detecção SCM da 3B);
///   - SensorServiceRegistration(ServiceName, ImagePath,
///     Account, AutomaticStart): o pacote FECHADO do passo
///     CreateService — nome ResetExplodeSensorService (a
///     constante do plano), conta "LocalSystem", início
///     automático e ImagePath = "\"<ServiceBinaryFolder>\
///     ResetExplodeSensorService.exe\" --sensor-service" (a
///     cópia do próprio binário na pasta protegida, lançada com
///     o argumento fechado do modo-serviço da 3C-F1);
///   - SensorServiceStepOutcome(Step, Completed, FailureReason)
///     e SensorServiceInstallReport(Steps, FailedStep,
///     RefusalReason) com Succeeded: o relatório por passo que a
///     UI vai mostrar EXATAMENTE como ele é — passos feitos, o
///     que falhou e o motivo; recusa (abaixo) vem em
///     RefusalReason, com Steps vazio;
///   - SensorServiceInstaller (estática): superfície declarada
///     EXATA { ExecuteInstall, ExecuteRemove } — os auxiliares
///     moram em tipo aninhado, como na hospedagem da 3C-F1.
///     ExecuteInstall(plano, primitivas, caminhoDoBinarioDeOrigem,
///     prazoDeEstado) e ExecuteRemove(plano, primitivas,
///     prazoDeEstado) recebem o plano PRONTO do
///     SensorServiceInstallPlan e o executam na ordem.
/// - ordem e parada: os passos rodam NA ORDEM do plano, cada um
///   chamando a sua primitiva; passo que falha INTERROMPE a
///   execução — os seguintes NÃO rodam — e o relatório diz os
///   feitos e o falho, com o motivo. Nada de "instalado" pela
///   metade sem dizer.
/// - cópia: o passo CopyServiceBinary consulta BinariesMatch
///   (origem, destino) — mesma costura que a implementação real
///   resolve por tamanho+hash. Idênticos ⇒ CopyBinary NÃO é
///   chamada e o passo consta satisfeito; diferentes (ou destino
///   ausente) ⇒ CopyBinary(origem, destino) roda. O destino é
///   SEMPRE ServiceBinaryFolder + ResetExplodeSensorService.exe.
/// - espera de estado com prazo: depois de StartService o
///   executor só dá o passo por feito quando ReadServiceStatus
///   devolve Running (idem StopService → Stopped), consultando
///   em polling até o prazoDeEstado; prazo estourado ⇒ o passo
///   FALHA e o motivo nomeia o último estado observado — sucesso
///   nunca é presumido.
/// - recusa do InstallPawnIo (§3.2 do desenho, solução em duas
///   fases): o PawnIO é da instância COMUM (winget), nunca do
///   executor elevado. Plano contendo InstallPawnIo é RECUSADO
///   antes de qualquer primitiva rodar — nem a consulta de
///   estado roda — com o motivo nomeando o PawnIO em
///   RefusalReason.
/// </summary>
public sealed class ServicoSensoresExecutorGuardTests
{
    private const string Origem = @"C:\origem\ResetExplode.exe";

    private static readonly TimeSpan PrazoGeneroso = TimeSpan.FromSeconds(10);

    private static string DestinoEsperado => Path.Combine(
        SensorServiceInstallPlan.ServiceBinaryFolder,
        "ResetExplodeSensorService.exe");

    private static IReadOnlyList<SensorServiceInstallStep> PlanoInstalacao(
        bool pawnIoInstalado, SensorServiceStatus servico) =>
        SensorServiceInstallPlan.PlanInstall(
            new SensorServiceInstallState(pawnIoInstalado, servico));

    private static IReadOnlyList<SensorServiceInstallStep> PlanoRemocao(
        bool pawnIoInstalado, SensorServiceStatus servico) =>
        SensorServiceInstallPlan.PlanRemove(
            new SensorServiceInstallState(pawnIoInstalado, servico));

    // 1. Instalação do zero (PawnIO presente, serviço ausente):
    //    o plano [copiar, criar, iniciar] executa nessa ordem,
    //    cada passo chamando a primitiva certa, e o relatório
    //    fecha com os três passos feitos.
    [Fact]
    public void InstalacaoDoZero_OrdemExataDoPlano_RelatorioCompleto()
    {
        var falsas = new PrimitivasFalsas();
        falsas.ProgramarLeituras(SensorServiceStatus.Running);

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.NotInstalled),
            falsas, Origem, PrazoGeneroso);

        Assert.Equal(
            new[] { "BinariesMatch", "CopyBinary", "CreateService", "StartService" },
            falsas.Acoes);
        Assert.True(relatorio.Succeeded);
        Assert.Null(relatorio.FailedStep);
        Assert.Null(relatorio.RefusalReason);
        Assert.Equal(3, relatorio.Steps.Count);
        Assert.Equal(SensorServiceInstallStep.CopyServiceBinary, relatorio.Steps[0].Step);
        Assert.Equal(SensorServiceInstallStep.CreateService, relatorio.Steps[1].Step);
        Assert.Equal(SensorServiceInstallStep.StartService, relatorio.Steps[2].Step);
        foreach (SensorServiceStepOutcome passo in relatorio.Steps)
        {
            Assert.True(passo.Completed);
            Assert.Null(passo.FailureReason);
        }
    }

    // 2. Reparo com o serviço RODANDO: parar → copiar → iniciar,
    //    sem criar (o plano nunca recria) — e a espera confirma
    //    Stopped depois de parar e Running depois de iniciar.
    [Fact]
    public void ReparoRodando_ParaCopiaInicia_SemCriar()
    {
        var falsas = new PrimitivasFalsas();
        falsas.ProgramarLeituras(
            SensorServiceStatus.Stopped, SensorServiceStatus.Running);

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.Running),
            falsas, Origem, PrazoGeneroso);

        Assert.Equal(
            new[] { "StopService", "BinariesMatch", "CopyBinary", "StartService" },
            falsas.Acoes);
        Assert.DoesNotContain("CreateService", falsas.Acoes);
        Assert.True(relatorio.Succeeded);
        Assert.Equal(3, relatorio.Steps.Count);
    }

    // 3. Reparo com o serviço PARADO: copiar → iniciar, sem
    //    parar o que já está parado e sem recriar.
    [Fact]
    public void ReparoParado_CopiaInicia_SemPararNemCriar()
    {
        var falsas = new PrimitivasFalsas();
        falsas.ProgramarLeituras(SensorServiceStatus.Running);

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.Stopped),
            falsas, Origem, PrazoGeneroso);

        Assert.Equal(
            new[] { "BinariesMatch", "CopyBinary", "StartService" },
            falsas.Acoes);
        Assert.True(relatorio.Succeeded);
        Assert.Equal(2, relatorio.Steps.Count);
    }

    // 4. Remoção com o serviço RODANDO: parar → apagar → remover
    //    a pasta do plano (ServiceBinaryFolder), nessa ordem.
    [Fact]
    public void RemocaoRodando_ParaApagaRemovePastaDoPlano()
    {
        var falsas = new PrimitivasFalsas();
        falsas.ProgramarLeituras(SensorServiceStatus.Stopped);

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteRemove(
            PlanoRemocao(true, SensorServiceStatus.Running),
            falsas, PrazoGeneroso);

        Assert.Equal(
            new[] { "StopService", "DeleteService", "RemoveFolder" },
            falsas.Acoes);
        Assert.Equal(
            SensorServiceInstallPlan.ServiceBinaryFolder, falsas.PastaRemovida);
        Assert.True(relatorio.Succeeded);
        Assert.Equal(3, relatorio.Steps.Count);
    }

    // 5. Remoção sem serviço instalado: o plano é vazio, nenhuma
    //    primitiva roda (nem a consulta de estado) e o relatório
    //    é o vazio honesto — sucesso sem passo nenhum.
    [Fact]
    public void RemocaoSemServico_NenhumaPrimitiva_RelatorioVazioHonesto()
    {
        var falsas = new PrimitivasFalsas();

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteRemove(
            PlanoRemocao(true, SensorServiceStatus.NotInstalled),
            falsas, PrazoGeneroso);

        Assert.Empty(falsas.Acoes);
        Assert.Equal(0, falsas.LeiturasDeEstado);
        Assert.Empty(relatorio.Steps);
        Assert.True(relatorio.Succeeded);
        Assert.Null(relatorio.FailedStep);
    }

    // 6. Parada na primeira falha: a primitiva do CreateService
    //    lança ⇒ StartService NÃO roda, o relatório traz o passo
    //    de cópia feito, o de criação falho com o motivo da
    //    primitiva, e FailedStep nomeia quem falhou.
    [Fact]
    public void FalhaNoPasso_InterrompeErelataFeitosEFalho()
    {
        var falsas = new PrimitivasFalsas { FalharEm = "CreateService" };

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.NotInstalled),
            falsas, Origem, PrazoGeneroso);

        Assert.Equal(
            new[] { "BinariesMatch", "CopyBinary", "CreateService" },
            falsas.Acoes);
        Assert.DoesNotContain("StartService", falsas.Acoes);
        Assert.False(relatorio.Succeeded);
        Assert.Equal(SensorServiceInstallStep.CreateService, relatorio.FailedStep);
        Assert.Equal(2, relatorio.Steps.Count);
        Assert.True(relatorio.Steps[0].Completed);
        Assert.Equal(SensorServiceInstallStep.CopyServiceBinary, relatorio.Steps[0].Step);
        Assert.False(relatorio.Steps[1].Completed);
        Assert.Equal(SensorServiceInstallStep.CreateService, relatorio.Steps[1].Step);
        Assert.Contains("falha simulada", relatorio.Steps[1].FailureReason ?? "");
    }

    // 7. Criação do serviço com os parâmetros do desenho,
    //    capturados na primitiva falsa: nome do plano, conta
    //    LocalSystem, início automático e ImagePath apontando
    //    pra cópia em ServiceBinaryFolder COM o argumento
    //    --sensor-service entre aspas.
    [Fact]
    public void CriacaoDoServico_ParametrosDoDesenhoCapturados()
    {
        var falsas = new PrimitivasFalsas();
        falsas.ProgramarLeituras(SensorServiceStatus.Running);

        SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.NotInstalled),
            falsas, Origem, PrazoGeneroso);

        Assert.NotNull(falsas.RegistroCriado);
        SensorServiceRegistration registro = falsas.RegistroCriado!;
        Assert.Equal("ResetExplodeSensorService", registro.ServiceName);
        Assert.Equal(SensorServiceInstallPlan.ServiceName, registro.ServiceName);
        Assert.Equal("LocalSystem", registro.Account);
        Assert.True(registro.AutomaticStart);
        Assert.Equal(
            "\"" + DestinoEsperado + "\" --sensor-service", registro.ImagePath);
        Assert.Contains(
            SensorServiceInstallPlan.ServiceBinaryFolder, registro.ImagePath);
        Assert.Contains("--sensor-service", registro.ImagePath);
    }

    // 8. Cópia idêntica é no-op: a costura diz que origem e
    //    destino são o mesmo binário ⇒ CopyBinary NÃO é chamada,
    //    o passo consta satisfeito e o plano segue (cria e
    //    inicia normalmente).
    [Fact]
    public void CopiaIdentica_NaoCopiaEConstaSatisfeita()
    {
        var falsas = new PrimitivasFalsas { BinariosIguais = true };
        falsas.ProgramarLeituras(SensorServiceStatus.Running);

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.NotInstalled),
            falsas, Origem, PrazoGeneroso);

        Assert.Equal(
            new[] { "BinariesMatch", "CreateService", "StartService" },
            falsas.Acoes);
        Assert.DoesNotContain("CopyBinary", falsas.Acoes);
        Assert.True(relatorio.Succeeded);
        Assert.True(relatorio.Steps[0].Completed);
        Assert.Equal(
            SensorServiceInstallStep.CopyServiceBinary, relatorio.Steps[0].Step);
    }

    // 9. Cópia diferente copia de verdade: a primitiva recebe a
    //    origem passada ao executor e o destino do plano (a
    //    cópia nomeada na pasta protegida).
    [Fact]
    public void CopiaDiferente_CopiaDaOrigemProDestinoDoPlano()
    {
        var falsas = new PrimitivasFalsas { BinariosIguais = false };
        falsas.ProgramarLeituras(SensorServiceStatus.Running);

        SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.NotInstalled),
            falsas, Origem, PrazoGeneroso);

        Assert.Equal(Origem, falsas.OrigemDaCopia);
        Assert.Equal(DestinoEsperado, falsas.DestinoDaCopia);
    }

    // 10. Espera de estado por polling de verdade: a consulta
    //     devolve Stopped duas vezes antes de Running — o passo
    //     StartService só consta feito depois da terceira
    //     consulta, quando o estado-alvo aparece.
    [Fact]
    public void EsperaDeEstado_PollingAteOEstadoAlvo()
    {
        var falsas = new PrimitivasFalsas();
        falsas.ProgramarLeituras(
            SensorServiceStatus.Stopped, SensorServiceStatus.Stopped,
            SensorServiceStatus.Running);

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.Stopped),
            falsas, Origem, PrazoGeneroso);

        Assert.True(relatorio.Succeeded);
        Assert.True(falsas.LeiturasDeEstado >= 3,
            $"a espera tinha que consultar até o Running aparecer; consultou {falsas.LeiturasDeEstado}x");
    }

    // 11. Espera de estado com prazo estourado é FALHA relatada,
    //     nunca sucesso presumido: no reparo rodando, a parada
    //     nunca chega a Stopped (a consulta devolve Running para
    //     sempre) ⇒ o passo StopService falha nomeando o último
    //     estado observado e os passos seguintes NÃO rodam.
    [Fact]
    public void EsperaDeEstado_PrazoEstourado_FalhaComUltimoEstado()
    {
        var falsas = new PrimitivasFalsas
        {
            StatusAtual = SensorServiceStatus.Running,
        };

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(true, SensorServiceStatus.Running),
            falsas, Origem, TimeSpan.FromMilliseconds(600));

        Assert.False(relatorio.Succeeded);
        Assert.Equal(SensorServiceInstallStep.StopService, relatorio.FailedStep);
        Assert.Single(relatorio.Steps);
        Assert.False(relatorio.Steps[0].Completed);
        Assert.Contains("Running", relatorio.Steps[0].FailureReason ?? "");
        Assert.True(falsas.LeiturasDeEstado >= 2,
            "a espera tinha que consultar mais de uma vez antes de desistir");
        Assert.DoesNotContain("CopyBinary", falsas.Acoes);
        Assert.DoesNotContain("StartService", falsas.Acoes);
    }

    // 12. Recusa do InstallPawnIo no executor elevado (duas
    //     fases do §3.2): plano contendo o passo é recusado
    //     ANTES de qualquer primitiva — nem cópia, nem SCM, nem
    //     a consulta de estado roda — e o motivo nomeia o
    //     PawnIO. Vale pras duas entradas do executor.
    [Fact]
    public void PlanoComInstallPawnIo_RecusadoAntesDeQualquerPrimitiva()
    {
        var falsas = new PrimitivasFalsas();

        SensorServiceInstallReport relatorio = SensorServiceInstaller.ExecuteInstall(
            PlanoInstalacao(false, SensorServiceStatus.NotInstalled),
            falsas, Origem, PrazoGeneroso);

        Assert.False(relatorio.Succeeded);
        Assert.NotNull(relatorio.RefusalReason);
        Assert.Contains("PawnIO", relatorio.RefusalReason ?? "");
        Assert.Empty(relatorio.Steps);
        Assert.Null(relatorio.FailedStep);
        Assert.Empty(falsas.Acoes);
        Assert.Equal(0, falsas.LeiturasDeEstado);
        Assert.Null(falsas.RegistroCriado);

        var falsasRemocao = new PrimitivasFalsas();
        SensorServiceInstallReport remocao = SensorServiceInstaller.ExecuteRemove(
            new[] { SensorServiceInstallStep.InstallPawnIo },
            falsasRemocao, PrazoGeneroso);

        Assert.False(remocao.Succeeded);
        Assert.Contains("PawnIO", remocao.RefusalReason ?? "");
        Assert.Empty(falsasRemocao.Acoes);
        Assert.Equal(0, falsasRemocao.LeiturasDeEstado);
    }

    // 13. Superfície mínima por reflexão, no estilo das guardas
    //     anteriores: o executor é estático e interno com os
    //     métodos declarados exatamente { ExecuteInstall,
    //     ExecuteRemove } nas assinaturas do contrato; a costura
    //     é uma interface interna com exatamente as oito
    //     primitivas; registro, passo e relatório são registros
    //     internos (nenhum tipo público novo).
    [Fact]
    public void SuperficieMinima_ExecutorCosturaERelatorioPorReflexao()
    {
        Assert.True(typeof(SensorServiceInstaller).IsAbstract);
        Assert.True(typeof(SensorServiceInstaller).IsSealed);
        Assert.True(typeof(SensorServiceInstaller).IsNotPublic);
        Assert.Equal(new[] { "ExecuteInstall", "ExecuteRemove" },
            NomesDosMetodosDeclarados(typeof(SensorServiceInstaller)));

        MethodInfo install = MetodoDeclarado(
            typeof(SensorServiceInstaller), "ExecuteInstall");
        Assert.True(install.IsStatic);
        Assert.Equal(typeof(SensorServiceInstallReport), install.ReturnType);
        Assert.Equal(
            new[]
            {
                typeof(IReadOnlyList<SensorServiceInstallStep>),
                typeof(ISensorServicePrimitives),
                typeof(string),
                typeof(TimeSpan),
            },
            Array.ConvertAll(install.GetParameters(), p => p.ParameterType));

        MethodInfo remove = MetodoDeclarado(
            typeof(SensorServiceInstaller), "ExecuteRemove");
        Assert.True(remove.IsStatic);
        Assert.Equal(typeof(SensorServiceInstallReport), remove.ReturnType);
        Assert.Equal(
            new[]
            {
                typeof(IReadOnlyList<SensorServiceInstallStep>),
                typeof(ISensorServicePrimitives),
                typeof(TimeSpan),
            },
            Array.ConvertAll(remove.GetParameters(), p => p.ParameterType));

        Assert.True(typeof(ISensorServicePrimitives).IsInterface);
        Assert.True(typeof(ISensorServicePrimitives).IsNotPublic);
        Assert.Equal(
            new[]
            {
                "BinariesMatch", "CopyBinary", "CreateService",
                "DeleteService", "ReadServiceStatus", "RemoveFolder",
                "StartService", "StopService",
            },
            NomesDosMetodosDeclarados(typeof(ISensorServicePrimitives)));

        Assert.True(typeof(SensorServiceRegistration).IsClass);
        Assert.True(typeof(SensorServiceRegistration).IsNotPublic);
        Assert.True(typeof(SensorServiceStepOutcome).IsClass);
        Assert.True(typeof(SensorServiceStepOutcome).IsNotPublic);
        Assert.True(typeof(SensorServiceInstallReport).IsClass);
        Assert.True(typeof(SensorServiceInstallReport).IsNotPublic);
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

    /// <summary>
    /// As primitivas falsas da guarda: gravam cada chamada de
    /// ação em ordem, contam as consultas de estado (que devolvem
    /// a fila programada e depois o estado atual) e podem falhar
    /// numa primitiva nomeada. Nenhum SCM, arquivo ou processo
    /// real é tocado.
    /// </summary>
    private sealed class PrimitivasFalsas : ISensorServicePrimitives
    {
        private readonly Queue<SensorServiceStatus> _leiturasProgramadas = new();

        public List<string> Acoes { get; } = new();

        public int LeiturasDeEstado { get; private set; }

        public bool BinariosIguais { get; set; }

        public string? FalharEm { get; set; }

        public SensorServiceStatus StatusAtual { get; set; }
            = SensorServiceStatus.NotInstalled;

        public string? OrigemDaCopia { get; private set; }

        public string? DestinoDaCopia { get; private set; }

        public SensorServiceRegistration? RegistroCriado { get; private set; }

        public string? PastaRemovida { get; private set; }

        public void ProgramarLeituras(params SensorServiceStatus[] estados)
        {
            foreach (SensorServiceStatus estado in estados)
                _leiturasProgramadas.Enqueue(estado);
        }

        public SensorServiceStatus ReadServiceStatus()
        {
            LeiturasDeEstado++;
            if (_leiturasProgramadas.Count > 0)
                StatusAtual = _leiturasProgramadas.Dequeue();
            return StatusAtual;
        }

        public bool BinariesMatch(string sourcePath, string destinationPath)
        {
            Acoes.Add("BinariesMatch");
            return BinariosIguais;
        }

        public void CopyBinary(string sourcePath, string destinationPath)
        {
            Acoes.Add("CopyBinary");
            OrigemDaCopia = sourcePath;
            DestinoDaCopia = destinationPath;
            TalvezFalhar("CopyBinary");
        }

        public void CreateService(SensorServiceRegistration registration)
        {
            Acoes.Add("CreateService");
            RegistroCriado = registration;
            TalvezFalhar("CreateService");
        }

        public void StartService()
        {
            Acoes.Add("StartService");
            TalvezFalhar("StartService");
        }

        public void StopService()
        {
            Acoes.Add("StopService");
            TalvezFalhar("StopService");
        }

        public void DeleteService()
        {
            Acoes.Add("DeleteService");
            TalvezFalhar("DeleteService");
        }

        public void RemoveFolder(string folderPath)
        {
            Acoes.Add("RemoveFolder");
            PastaRemovida = folderPath;
            TalvezFalhar("RemoveFolder");
        }

        private void TalvezFalhar(string primitiva)
        {
            if (string.Equals(FalharEm, primitiva, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "falha simulada em " + primitiva);
        }
    }
}
