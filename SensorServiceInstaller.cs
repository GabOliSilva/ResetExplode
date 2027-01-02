using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace ResetExplode;

/// <summary>
/// A costura das primitivas do executor do plano de instalação/
/// remoção do serviço de sensores (fatia 3C-F2 — desenho em
/// servico-sensores/DESENHO-3C-FINAL.md §3.1): o executor fala
/// com o mundo real SÓ por estas oito primitivas, então a
/// orquestração inteira é provada em processo com primitivas
/// falsas, sem SCM, sem arquivo e sem elevação. Primitiva
/// sinaliza falha LANÇANDO exceção — o motivo do passo é a
/// mensagem dela. ReadServiceStatus é a consulta da espera de
/// estado: devolve o SensorServiceStatus observado na hora (a
/// implementação real liga isto à detecção SCM da fatia 3B).
/// </summary>
internal interface ISensorServicePrimitives
{
    SensorServiceStatus ReadServiceStatus();

    bool BinariesMatch(string sourcePath, string destinationPath);

    void CopyBinary(string sourcePath, string destinationPath);

    void CreateService(SensorServiceRegistration registration);

    void StartService();

    void StopService();

    void DeleteService();

    void RemoveFolder(string folderPath);
}

/// <summary>
/// O pacote FECHADO do passo CreateService: nome do serviço (a
/// constante do plano), ImagePath apontando pra cópia do próprio
/// binário na pasta protegida, lançada com o argumento fechado
/// do modo-serviço da fatia 3C-F1, conta LocalSystem e início
/// automático. Nenhum campo é texto livre de quem chama: o
/// executor monta este registro a partir do plano.
/// </summary>
internal sealed record SensorServiceRegistration(
    string ServiceName, string ImagePath, string Account, bool AutomaticStart);

/// <summary>O desfecho de UM passo executado: feito, ou falho
/// com o motivo (a mensagem da primitiva, saneada pra tela).</summary>
internal sealed record SensorServiceStepOutcome(
    SensorServiceInstallStep Step, bool Completed, string? FailureReason);

/// <summary>
/// O relatório da execução do plano, por passo — é EXATAMENTE
/// isto que a tela mostra, nada além: os passos na ordem, cada
/// um feito ou falho com o motivo; FailedStep nomeia quem
/// interrompeu a execução; RefusalReason nomeia a recusa que
/// impediu qualquer passo de rodar (Steps vazio). Succeeded só
/// é verdade sem passo falho e sem recusa — sucesso nunca é
/// presumido.
/// </summary>
internal sealed record SensorServiceInstallReport(
    IReadOnlyList<SensorServiceStepOutcome> Steps,
    SensorServiceInstallStep? FailedStep,
    string? RefusalReason)
{
    internal bool Succeeded => FailedStep is null && RefusalReason is null;
}

/// <summary>
/// O EXECUTOR do plano de instalação/remoção do serviço de
/// sensores (fatia 3C-F2 — desenho §3.1, §3.2 e §4): recebe o
/// plano PRONTO do SensorServiceInstallPlan e o executa passo a
/// passo, NA ORDEM, falando com o mundo real só pelas
/// primitivas injetadas. Quem roda é a instância ELEVADA do app
/// (a fiação na tela é a fatia 3C-F3); aqui nenhum chamador de
/// UI existe ainda. Regras da execução:
/// - parada na primeira falha: passo que falha interrompe o
///   plano, os seguintes NÃO rodam e o relatório diz os feitos,
///   o falho e o motivo. Sem rollback inventado: o estado
///   parcial é legível pelo próprio plano (rodar de novo produz
///   o plano de reparo);
/// - cópia idêntica é no-op: o passo CopyServiceBinary consulta
///   BinariesMatch (a implementação real resolve por tamanho +
///   hash) e só chama CopyBinary quando os binários diferem —
///   o destino é SEMPRE ServiceBinaryFolder +
///   ResetExplodeSensorService.exe;
/// - espera de estado com prazo: depois de StartService/
///   StopService o passo só consta feito quando a consulta
///   devolve o estado-alvo (Running/Stopped), em polling até o
///   prazo; prazo estourado é FALHA com o último estado
///   observado no motivo;
/// - recusa do InstallPawnIo (§3.2, solução em duas fases): o
///   PawnIO é instalado pela instância COMUM (winget), nunca
///   pelo executor elevado — plano contendo o passo é RECUSADO
///   antes de qualquer primitiva rodar, nas duas entradas.
/// Superfície declarada exata { ExecuteInstall, ExecuteRemove }:
/// os auxiliares moram no tipo aninhado, como na hospedagem da
/// fatia 3C-F1.
/// </summary>
internal static class SensorServiceInstaller
{
    internal static SensorServiceInstallReport ExecuteInstall(
        IReadOnlyList<SensorServiceInstallStep> plan,
        ISensorServicePrimitives primitives,
        string sourceBinaryPath,
        TimeSpan stateTimeout)
    {
        ArgumentNullException.ThrowIfNull(sourceBinaryPath);
        return PlanExecutor.Run(plan, primitives, sourceBinaryPath, stateTimeout);
    }

    internal static SensorServiceInstallReport ExecuteRemove(
        IReadOnlyList<SensorServiceInstallStep> plan,
        ISensorServicePrimitives primitives,
        TimeSpan stateTimeout) =>
        PlanExecutor.Run(plan, primitives, sourceBinaryPath: null, stateTimeout);

    // A máquina de execução do plano: recusa do InstallPawnIo,
    // laço de passos com parada na primeira falha, o passo de
    // cópia com a costura de identidade, a montagem do registro
    // fechado e a espera de estado por polling com prazo. Vive
    // aninhada para a superfície do executor continuar
    // exatamente { ExecuteInstall, ExecuteRemove }.
    private static class PlanExecutor
    {
        // O motivo da recusa do §3.2, no espírito do texto que o
        // app já mostra hoje ao recusar winget elevado: o PawnIO
        // é pré-requisito com dono (a instância comum), nunca um
        // comando que o executor elevado rode.
        private const string PawnIoRefusal =
            "Falta o PawnIO, e ele não é instalado por esta instância elevada: "
            + "feche, abra o RESET EXPLODE sem administrador e instale o PawnIO "
            + "pelo instalador de pacotes; depois repita a instalação do serviço.";

        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

        internal static SensorServiceInstallReport Run(
            IReadOnlyList<SensorServiceInstallStep> plan,
            ISensorServicePrimitives primitives,
            string? sourceBinaryPath,
            TimeSpan stateTimeout)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentNullException.ThrowIfNull(primitives);

            // A recusa vem ANTES de qualquer primitiva — nem a
            // consulta de estado roda com o PawnIO no plano.
            foreach (SensorServiceInstallStep step in plan)
            {
                if (step == SensorServiceInstallStep.InstallPawnIo)
                {
                    return new SensorServiceInstallReport(
                        Array.Empty<SensorServiceStepOutcome>(),
                        FailedStep: null, PawnIoRefusal);
                }
            }

            var outcomes = new List<SensorServiceStepOutcome>();
            foreach (SensorServiceInstallStep step in plan)
            {
                string? failure = ExecuteStep(
                    step, primitives, sourceBinaryPath, stateTimeout);
                outcomes.Add(failure is null
                    ? new SensorServiceStepOutcome(step, Completed: true, FailureReason: null)
                    : new SensorServiceStepOutcome(step, Completed: false, failure));
                if (failure is not null)
                {
                    return new SensorServiceInstallReport(
                        outcomes, step, RefusalReason: null);
                }
            }
            return new SensorServiceInstallReport(
                outcomes, FailedStep: null, RefusalReason: null);
        }

        // Executa UM passo e devolve null (feito) ou o motivo da
        // falha. A exceção da primitiva vira o motivo pelo padrão
        // de texto seguro da casa (UserErrorText): a tela mostra
        // frase curta, sem caminho do PC nem texto gigante do
        // sistema.
        private static string? ExecuteStep(
            SensorServiceInstallStep step,
            ISensorServicePrimitives primitives,
            string? sourceBinaryPath,
            TimeSpan stateTimeout)
        {
            try
            {
                switch (step)
                {
                    case SensorServiceInstallStep.CopyServiceBinary:
                    {
                        string source = sourceBinaryPath
                            ?? throw new InvalidOperationException(
                                "O plano pede copiar o binário do serviço, mas nenhum caminho de origem foi informado.");
                        string destination = DestinationBinaryPath;
                        if (!primitives.BinariesMatch(source, destination))
                            primitives.CopyBinary(source, destination);
                        return null;
                    }
                    case SensorServiceInstallStep.CreateService:
                        primitives.CreateService(BuildRegistration());
                        return null;
                    case SensorServiceInstallStep.StartService:
                        primitives.StartService();
                        return WaitForStatus(
                            primitives, SensorServiceStatus.Running, stateTimeout);
                    case SensorServiceInstallStep.StopService:
                        primitives.StopService();
                        return WaitForStatus(
                            primitives, SensorServiceStatus.Stopped, stateTimeout);
                    case SensorServiceInstallStep.DeleteService:
                        primitives.DeleteService();
                        return null;
                    case SensorServiceInstallStep.RemoveServiceFolder:
                        primitives.RemoveFolder(
                            SensorServiceInstallPlan.ServiceBinaryFolder);
                        return null;
                    default:
                        // InstallPawnIo nunca chega aqui (a recusa
                        // é antes do laço); qualquer passo fora do
                        // conjunto fechado falha nomeado, nunca é
                        // ignorado em silêncio.
                        return "Passo desconhecido do plano: " + step + ".";
                }
            }
            catch (Exception ex)
            {
                return UserErrorText.From(ex);
            }
        }

        // O destino da cópia do serviço: SEMPRE a pasta
        // protegida do plano + o nome do binário do serviço.
        private static string DestinationBinaryPath => Path.Combine(
            SensorServiceInstallPlan.ServiceBinaryFolder,
            "ResetExplodeSensorService.exe");

        // O registro fechado do CreateService: nome do plano,
        // ImagePath = a cópia entre aspas COM o argumento
        // --sensor-service, conta LocalSystem, início automático.
        private static SensorServiceRegistration BuildRegistration() => new(
            SensorServiceInstallPlan.ServiceName,
            "\"" + DestinationBinaryPath + "\" --sensor-service",
            "LocalSystem",
            AutomaticStart: true);

        // Espera de estado por polling: consulta já, confere o
        // alvo e só desiste quando o prazo estoura — aí o passo
        // FALHA nomeando o último estado observado. Sucesso
        // nunca é presumido.
        private static string? WaitForStatus(
            ISensorServicePrimitives primitives,
            SensorServiceStatus target,
            TimeSpan timeout)
        {
            var watch = Stopwatch.StartNew();
            SensorServiceStatus last;
            while (true)
            {
                last = primitives.ReadServiceStatus();
                if (last == target)
                    return null;
                if (watch.Elapsed >= timeout)
                {
                    return "O serviço não chegou ao estado " + target
                        + " dentro do prazo; último estado observado: " + last + ".";
                }
                Thread.Sleep(PollInterval);
            }
        }
    }
}
