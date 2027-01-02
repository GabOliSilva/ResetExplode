using System;
using System.IO;
using System.Reflection;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3C-INSTALAÇÃO (o PLANO de
/// instalação/remoção como lógica pura): dado um estado observado,
/// quais passos ordenados executar. NENHUM passo executa de
/// verdade aqui — a execução real (copiar binário, criar serviço,
/// winget), o executável do serviço e a verificação no PC do
/// Gabriel (PawnIO/HVCI) são fatias seguintes. Nada instalado, PC
/// do Gabriel intocado. Desenho em hidden_files/servico-sensores/
/// MAPA.md (§2.3 instalação, §2.4 desinstalação).
///
/// Contrato que esta guarda fixa (escolhas registradas no
/// checkpoint, no mesmo espírito das fatias 1/2/3A/3B/3C-núcleo):
/// - arquivo novo SensorServiceInstallPlan.cs no projeto
///   principal, com três tipos públicos:
///   - SensorServiceInstallStep: o conjunto FECHADO de tipos de
///     passo — nenhum passo é comando livre nem texto arbitrário;
///   - SensorServiceInstallState(bool PawnIoInstalled,
///     SensorServiceStatus ServiceStatus): o estado observado,
///     reusando o SensorServiceStatus da fatia 1;
///   - SensorServiceInstallPlan (estática): PlanInstall(state) e
///     PlanRemove(state) devolvem a lista ORDENADA de passos, e as
///     constantes do plano (ServiceName, PawnIoWingetId,
///     ServiceBinaryFolder);
/// - instalação com tudo faltando: o PawnIO (winget
///   namazso.PawnIO, a rota que o app já usa hoje) entra ANTES de
///   criar o serviço; o binário é copiado pra pasta protegida
///   ANTES do registro; o serviço
///   ResetExplodeSensorService (LocalSystem, início automático)
///   é criado e iniciado POR ÚLTIMO;
/// - reparo (serviço já presente, parado ou rodando): o plano
///   NUNCA recria o serviço — no máximo para (se rodando),
///   atualiza o binário e reinicia; o passo do PawnIO só entra,
///   primeiro, quando ele falta;
/// - remoção: parar antes de apagar do SCM, apagar antes de
///   remover a pasta — e NUNCA tocar no PawnIO (é de terceiros e
///   pode servir a outros programas);
/// - segurança: o destino do binário de um serviço SYSTEM é
///   SEMPRE a pasta protegida sob Program Files, nunca pasta
///   gravável por usuário comum.
/// </summary>
public sealed class ServicoSensoresInstalacaoGuardTests
{
    private static SensorServiceInstallState Estado(
        bool pawnIoInstalado, SensorServiceStatus servico) =>
        new(pawnIoInstalado, servico);

    // 1. Tudo faltando (sem PawnIO, sem serviço): a ordem é
    //    PawnIO -> copiar binário -> criar serviço -> iniciar.
    //    O winget do PawnIO vem ANTES de criar o serviço e o
    //    início é o último passo do plano.
    [Fact]
    public void Instalacao_TudoFaltando_PawnIoAntesDeCriar_IniciarPorUltimo()
    {
        SensorServiceInstallStep[] plano = PlanoDe(
            SensorServiceInstallPlan.PlanInstall(
                Estado(false, SensorServiceStatus.NotInstalled)));

        Assert.Equal(new[]
        {
            SensorServiceInstallStep.InstallPawnIo,
            SensorServiceInstallStep.CopyServiceBinary,
            SensorServiceInstallStep.CreateService,
            SensorServiceInstallStep.StartService,
        }, plano);
        Assert.True(
            Array.IndexOf(plano, SensorServiceInstallStep.InstallPawnIo)
            < Array.IndexOf(plano, SensorServiceInstallStep.CreateService),
            "o PawnIO tem que ser instalado antes de criar o serviço");
        Assert.Equal(SensorServiceInstallStep.StartService, plano[^1]);
    }

    // 2. PawnIO presente, serviço ausente: nenhum passo de winget
    //    no plano — copiar, criar, iniciar, nessa ordem.
    [Fact]
    public void Instalacao_PawnIoPresente_SemPassoDeWinget()
    {
        SensorServiceInstallStep[] plano = PlanoDe(
            SensorServiceInstallPlan.PlanInstall(
                Estado(true, SensorServiceStatus.NotInstalled)));

        Assert.Equal(new[]
        {
            SensorServiceInstallStep.CopyServiceBinary,
            SensorServiceInstallStep.CreateService,
            SensorServiceInstallStep.StartService,
        }, plano);
        Assert.DoesNotContain(SensorServiceInstallStep.InstallPawnIo, plano);
    }

    // 3. Reparo com o serviço RODANDO: o plano não recria o
    //    serviço — para, atualiza o binário e reinicia. Sem
    //    CreateService e sem winget (PawnIO presente).
    [Fact]
    public void Instalacao_ReparoRodando_NaoRecria_AtualizaEReinicia()
    {
        SensorServiceInstallStep[] plano = PlanoDe(
            SensorServiceInstallPlan.PlanInstall(
                Estado(true, SensorServiceStatus.Running)));

        Assert.Equal(new[]
        {
            SensorServiceInstallStep.StopService,
            SensorServiceInstallStep.CopyServiceBinary,
            SensorServiceInstallStep.StartService,
        }, plano);
        Assert.DoesNotContain(SensorServiceInstallStep.CreateService, plano);
    }

    // 4. Reparo com o serviço PARADO: sem parar o que já está
    //    parado e sem recriar — atualiza o binário e inicia.
    [Fact]
    public void Instalacao_ReparoParado_AtualizaEIniciaSemRecriar()
    {
        SensorServiceInstallStep[] plano = PlanoDe(
            SensorServiceInstallPlan.PlanInstall(
                Estado(true, SensorServiceStatus.Stopped)));

        Assert.Equal(new[]
        {
            SensorServiceInstallStep.CopyServiceBinary,
            SensorServiceInstallStep.StartService,
        }, plano);
        Assert.DoesNotContain(SensorServiceInstallStep.CreateService, plano);
        Assert.DoesNotContain(SensorServiceInstallStep.StopService, plano);
    }

    // 5. Remoção com o serviço RODANDO: parar ANTES de apagar do
    //    SCM, apagar ANTES de remover a pasta — e nenhum passo
    //    toca no PawnIO.
    [Fact]
    public void Remocao_Rodando_ParaAntesDeApagar_ApagaAntesDaPasta_SemPawnIo()
    {
        SensorServiceInstallStep[] plano = PlanoDe(
            SensorServiceInstallPlan.PlanRemove(
                Estado(true, SensorServiceStatus.Running)));

        Assert.Equal(new[]
        {
            SensorServiceInstallStep.StopService,
            SensorServiceInstallStep.DeleteService,
            SensorServiceInstallStep.RemoveServiceFolder,
        }, plano);
        Assert.True(
            Array.IndexOf(plano, SensorServiceInstallStep.StopService)
            < Array.IndexOf(plano, SensorServiceInstallStep.DeleteService),
            "parar o serviço vem antes de apagar o registro");
        Assert.True(
            Array.IndexOf(plano, SensorServiceInstallStep.DeleteService)
            < Array.IndexOf(plano, SensorServiceInstallStep.RemoveServiceFolder),
            "apagar o registro vem antes de remover a pasta");
        Assert.DoesNotContain(SensorServiceInstallStep.InstallPawnIo, plano);
    }

    // 6. Remoção com o serviço PARADO dispensa o passo de parar;
    //    remoção sem serviço instalado é plano VAZIO (nada a
    //    fazer, nada inventado). Em nenhum cenário de remoção o
    //    PawnIO aparece: ele é de terceiros.
    [Fact]
    public void Remocao_ParadoSemParar_AusentePlanoVazio_PawnIoIntocado()
    {
        Assert.Equal(new[]
        {
            SensorServiceInstallStep.DeleteService,
            SensorServiceInstallStep.RemoveServiceFolder,
        }, PlanoDe(SensorServiceInstallPlan.PlanRemove(
            Estado(true, SensorServiceStatus.Stopped))));

        Assert.Empty(PlanoDe(SensorServiceInstallPlan.PlanRemove(
            Estado(false, SensorServiceStatus.NotInstalled))));

        foreach (SensorServiceStatus status in Enum.GetValues<SensorServiceStatus>())
        {
            Assert.DoesNotContain(
                SensorServiceInstallStep.InstallPawnIo,
                PlanoDe(SensorServiceInstallPlan.PlanRemove(Estado(false, status))));
        }
    }

    // 7. Segurança do plano: o destino do binário é SEMPRE a
    //    pasta protegida sob Program Files (nunca pasta de
    //    usuário), o nome do serviço é o do desenho e o pacote do
    //    winget é o PawnIO que o app já instala hoje.
    [Fact]
    public void Plano_Seguranca_DestinoProtegido_NomeEPacoteFixos()
    {
        string programFiles = Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFiles);
        string pasta = SensorServiceInstallPlan.ServiceBinaryFolder;

        Assert.StartsWith(programFiles, pasta, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(
            Path.Combine("Reset Explode", "SensorService"),
            pasta, StringComparison.OrdinalIgnoreCase);
        string perfil = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);
        Assert.False(pasta.StartsWith(perfil, StringComparison.OrdinalIgnoreCase),
            "binário de serviço SYSTEM nunca mora em pasta de usuário");

        Assert.Equal("ResetExplodeSensorService",
            SensorServiceInstallPlan.ServiceName);
        Assert.Equal("namazso.PawnIO",
            SensorServiceInstallPlan.PawnIoWingetId);
    }

    // 8. Conjunto FECHADO de passos, afirmado por reflexão: o
    //    enum tem exatamente os sete tipos do contrato — nenhum
    //    passo de texto livre pode entrar no plano — e a
    //    superfície declarada do planejador é só { PlanInstall,
    //    PlanRemove } além das constantes do plano.
    [Fact]
    public void Plano_PassosConjuntoFechado_SuperficieMinima()
    {
        string[] nomes = Array.ConvertAll(
            Enum.GetValues<SensorServiceInstallStep>(), p => p.ToString());
        Array.Sort(nomes);
        Assert.Equal(new[]
        {
            "CopyServiceBinary",
            "CreateService",
            "DeleteService",
            "InstallPawnIo",
            "RemoveServiceFolder",
            "StartService",
            "StopService",
        }, nomes);

        Assert.True(typeof(SensorServiceInstallPlan).IsAbstract);
        Assert.True(typeof(SensorServiceInstallPlan).IsSealed);

        MethodInfo[] metodos = Array.FindAll(
            typeof(SensorServiceInstallPlan).GetMethods(
                BindingFlags.Public | BindingFlags.Static
                | BindingFlags.DeclaredOnly),
            m => !m.IsSpecialName);
        string[] metodosNomes = Array.ConvertAll(metodos, m => m.Name);
        Array.Sort(metodosNomes);
        Assert.Equal(new[] { "PlanInstall", "PlanRemove" }, metodosNomes);
    }

    private static SensorServiceInstallStep[] PlanoDe(
        System.Collections.Generic.IReadOnlyList<SensorServiceInstallStep> plano)
    {
        var copia = new SensorServiceInstallStep[plano.Count];
        for (int i = 0; i < plano.Count; i++) copia[i] = plano[i];
        return copia;
    }
}
