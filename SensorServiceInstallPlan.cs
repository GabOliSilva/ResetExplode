using System;
using System.Collections.Generic;
using System.IO;

namespace ResetExplode;

/// <summary>
/// Um passo do plano de instalação/remoção do serviço de sensores
/// (desenho em servico-sensores/MAPA.md, §2.3 e §2.4). Conjunto
/// FECHADO de tipos de passo: nenhum passo é comando livre nem
/// texto arbitrário — quem executar o plano (fatia seguinte) só
/// sabe executar estes sete passos, nesta ordem.
/// </summary>
public enum SensorServiceInstallStep
{
    InstallPawnIo,
    CopyServiceBinary,
    CreateService,
    StartService,
    StopService,
    DeleteService,
    RemoveServiceFolder,
}

/// <summary>
/// O estado observado antes de planejar: o PawnIO (driver de
/// terceiros, instalado via winget) está presente? E o nosso
/// serviço, em que estado está (vocabulário da fatia 1)?
/// </summary>
public sealed record SensorServiceInstallState(
    bool PawnIoInstalled, SensorServiceStatus ServiceStatus);

/// <summary>
/// O PLANO de instalação/remoção do serviço de sensores como
/// lógica pura: dado o estado observado, devolve a lista ORDENADA
/// de passos. NENHUM passo executa de verdade aqui — a execução
/// real (winget, cópia do binário, SCM), o executável do serviço
/// e a verificação no PC do Gabriel (PawnIO/HVCI) são fatias
/// seguintes. Regras do plano:
/// - instalação com tudo faltando: o PawnIO entra ANTES de criar
///   o serviço (sem ele, o serviço nasce sem leitura de CPU), o
///   binário é copiado pra pasta protegida ANTES do registro e o
///   serviço é iniciado POR ÚLTIMO;
/// - reparo (serviço já presente, parado ou rodando): o plano
///   NUNCA recria o serviço — no máximo para (se rodando),
///   atualiza o binário e reinicia; o passo do PawnIO só entra,
///   primeiro, quando ele falta;
/// - remoção: parar antes de apagar do SCM, apagar antes de
///   remover a pasta — e NUNCA tocar no PawnIO (é de terceiros e
///   pode servir a outros programas);
/// - segurança: o destino do binário de um serviço LocalSystem é
///   SEMPRE a pasta protegida sob Program Files, nunca pasta
///   gravável por usuário comum.
/// </summary>
public static class SensorServiceInstallPlan
{
    /// <summary>Nome do serviço no SCM (o mesmo do desenho).</summary>
    public const string ServiceName = "ResetExplodeSensorService";

    /// <summary>Pacote winget do PawnIO — a rota que o app já usa hoje.</summary>
    public const string PawnIoWingetId = "namazso.PawnIO";

    /// <summary>
    /// Pasta do binário do serviço, sob %ProgramFiles% (gravável
    /// só por administrador): binário de serviço SYSTEM em pasta
    /// de usuário seria buraco de escalada de privilégio.
    /// </summary>
    public static string ServiceBinaryFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        "Reset Explode", "SensorService");

    public static IReadOnlyList<SensorServiceInstallStep> PlanInstall(
        SensorServiceInstallState state)
    {
        var steps = new List<SensorServiceInstallStep>();

        // O PawnIO vem primeiro sempre que falta: sem o driver, o
        // serviço instalado não lê a CPU — instalar na ordem
        // errada repetiria o defeito dos dois ciclos de hoje.
        if (!state.PawnIoInstalled)
            steps.Add(SensorServiceInstallStep.InstallPawnIo);

        switch (state.ServiceStatus)
        {
            case SensorServiceStatus.NotInstalled:
                steps.Add(SensorServiceInstallStep.CopyServiceBinary);
                steps.Add(SensorServiceInstallStep.CreateService);
                steps.Add(SensorServiceInstallStep.StartService);
                break;
            case SensorServiceStatus.Running:
                // Reparo com o serviço rodando: nunca recriar —
                // parar, atualizar o binário e reiniciar.
                steps.Add(SensorServiceInstallStep.StopService);
                steps.Add(SensorServiceInstallStep.CopyServiceBinary);
                steps.Add(SensorServiceInstallStep.StartService);
                break;
            default: // Stopped
                // Reparo com o serviço parado: sem parar o que já
                // está parado e sem recriar — atualizar e iniciar.
                steps.Add(SensorServiceInstallStep.CopyServiceBinary);
                steps.Add(SensorServiceInstallStep.StartService);
                break;
        }

        return steps;
    }

    public static IReadOnlyList<SensorServiceInstallStep> PlanRemove(
        SensorServiceInstallState state)
    {
        var steps = new List<SensorServiceInstallStep>();

        // Sem serviço instalado, nada a remover (plano vazio,
        // nada inventado). O PawnIO NUNCA entra na remoção: é de
        // terceiros e pode servir a outros programas.
        if (state.ServiceStatus == SensorServiceStatus.NotInstalled)
            return steps;

        if (state.ServiceStatus == SensorServiceStatus.Running)
            steps.Add(SensorServiceInstallStep.StopService);
        steps.Add(SensorServiceInstallStep.DeleteService);
        steps.Add(SensorServiceInstallStep.RemoveServiceFolder);
        return steps;
    }
}
