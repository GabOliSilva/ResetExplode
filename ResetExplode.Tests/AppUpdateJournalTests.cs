using System.Diagnostics;
using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Journal da atualização automática (GAB-2): ele mora em pasta
/// gravável pelo usuário e a limpeza roda também em abertura elevada,
/// então só o formato fechado que a preparação grava é aceito.
/// Journal adulterado apontando para arquivo fora da pasta do
/// executável nunca pode virar exclusão/troca.
/// </summary>
public sealed class AppUpdateJournalTests
{
    private static AppUpdateSwap.Journal Valid() => new()
    {
        Phase = "confirmado",
        TargetExe = @"C:\Users\Gabriel\Documentos\ResetExplode.exe",
        NewExeTemp = @"C:\Users\Gabriel\Documentos\.ResetExplode.exe.novo-0123abcd",
        BackupExe = @"C:\Users\Gabriel\Documentos\ResetExplode.exe.anterior",
        FromVersion = "0.17.5",
        ToVersion = "0.17.6",
        Sha256 = new string('a', 64),
        Nonce = new string('b', 32),
        MainPid = 1234,
        CreatedUtc = new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc),
    };

    [Fact]
    public void Journal_NoFormatoDaPreparacaoEhAceito()
    {
        Assert.True(AppUpdateSwap.IsValidJournal(Valid()));
        foreach (string phase in new[]
                 { "preparado", "trocando", "aguardando", "revertido" })
        {
            var journal = Valid();
            journal.Phase = phase;
            Assert.True(AppUpdateSwap.IsValidJournal(journal));
        }
    }

    [Fact]
    public void Journal_BackupForaDaPastaDoExecutavelEhRecusado()
    {
        var journal = Valid();
        journal.BackupExe = @"C:\Windows\System32\arquivo-protegido.exe.anterior";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.BackupExe = @"C:\Users\Gabriel\Documentos\outro.exe.anterior";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));
    }

    [Fact]
    public void Journal_TemporarioForaDoPadraoEhRecusado()
    {
        foreach (string temp in new[]
                 {
                     @"C:\Temp\.ResetExplode.exe.novo-0123abcd",
                     @"C:\Users\Gabriel\Documentos\ResetExplode.exe.novo-0123abcd",
                     @"C:\Users\Gabriel\Documentos\.ResetExplode.exe.novo-xyz",
                     @"C:\Users\Gabriel\Documentos\.ResetExplode.exe.novo-0123ABCDE",
                     @"C:\Users\Gabriel\Documentos\..\.ResetExplode.exe.novo-0123abcd",
                 })
        {
            var journal = Valid();
            journal.NewExeTemp = temp;
            Assert.False(AppUpdateSwap.IsValidJournal(journal), temp);
        }
    }

    [Fact]
    public void Journal_VersoesHashNonceEFaseEstritos()
    {
        var journal = Valid();
        journal.ToVersion = "0.17.5"; // sem avanço
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.FromVersion = @"..\..\0.17.5"; // travessia no backup de dados
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.ToVersion = "0.17";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.Sha256 = new string('A', 64);
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.Nonce = "curto";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.Phase = "apagar-tudo";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.MainPid = 0;
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.CreatedUtc = default;
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        Assert.False(AppUpdateSwap.IsValidJournal(null));
    }

    [Fact]
    public void Journal_AlvoDeRedeOuSemExeEhRecusado()
    {
        var journal = Valid();
        journal.TargetExe = @"\\servidor\pasta\ResetExplode.exe";
        journal.BackupExe = journal.TargetExe + ".anterior";
        journal.NewExeTemp = @"\\servidor\pasta\.ResetExplode.exe.novo-0123abcd";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));

        journal = Valid();
        journal.TargetExe = @"C:\Users\Gabriel\Documentos\ResetExplode";
        journal.BackupExe = journal.TargetExe + ".anterior";
        Assert.False(AppUpdateSwap.IsValidJournal(journal));
    }

    [Fact]
    public void UrlFinalDaAtualizacao_PortaForaDoPadraoEhRecusada()
    {
        Assert.True(AppUpdate.IsAllowedFinalUrl(
            "https://objects.githubusercontent.com/arquivo", "latest", "ResetExplode.exe"));
        Assert.False(AppUpdate.IsAllowedFinalUrl(
            "https://objects.githubusercontent.com:8443/arquivo", "latest", "ResetExplode.exe"));
        Assert.False(AppUpdate.IsAllowedFinalUrl(
            "https://release-assets.githubusercontent.com:8443/arquivo", "latest", "ResetExplode.exe"));
    }

    [Fact]
    public void SobrasFalhou_LimpezaComTetoENuncaAlheio()
    {
        string folder = Path.Combine(Path.GetTempPath(),
            "reset-explode-sobras-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            for (int i = 1; i <= 4; i++)
                File.WriteAllText(Path.Combine(folder,
                    $"ResetExplode.exe.falhou-{i}"), "x");
            string alheio = Path.Combine(folder, "outro.txt");
            File.WriteAllText(alheio, "x");
            // Teto 2: apaga só o lote examinado, resto fica.
            Assert.Equal(2, AppUpdateSwap.CleanFailedLeftoversIn(
                folder, "ResetExplode.exe.falhou-*", maxScan: 2));
            Assert.Equal(2, Directory.GetFiles(
                folder, "ResetExplode.exe.falhou-*").Length);
            Assert.True(File.Exists(alheio));
            // Sem teto apertado: limpa o restante, alheio intacto.
            Assert.Equal(2, AppUpdateSwap.CleanFailedLeftoversIn(
                folder, "ResetExplode.exe.falhou-*", maxScan: 10));
            Assert.Empty(Directory.GetFiles(
                folder, "ResetExplode.exe.falhou-*"));
            Assert.True(File.Exists(alheio));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void RetryDaTroca_TemTetoParaIOExceptionTambem()
    {
        Assert.True(AppUpdateSwap.ShouldRetryMove(new IOException(), 0));
        Assert.True(AppUpdateSwap.ShouldRetryMove(
            new UnauthorizedAccessException(), 9));
        Assert.False(AppUpdateSwap.ShouldRetryMove(new IOException(), 10));
        Assert.False(AppUpdateSwap.ShouldRetryMove(
            new UnauthorizedAccessException(), 10));
        Assert.False(AppUpdateSwap.ShouldRetryMove(
            new InvalidOperationException(), 0));
    }
    [Fact]
    public void PararParaReverter_ProcessoJaSaidoNaoLanca()
    {
        using Process process = Process.Start(new ProcessStartInfo(
            "cmd.exe", "/c exit") { UseShellExecute = false })!;
        Assert.True(process.WaitForExit(10000));
        // A corrida do C-3: sair sozinho antes do Kill não pode abortar
        // a reversão com exceção.
        Assert.Equal(AppUpdateSwap.StopOutcome.Stopped,
            AppUpdateSwap.StopProcessForRevert(process,
                TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void PararParaReverter_ProcessoVivoEhMortoEConfirmado()
    {
        using Process process = Process.Start(new ProcessStartInfo(
            "cmd.exe", "/c ping -n 30 127.0.0.1 > nul")
        { UseShellExecute = false })!;
        Assert.Equal(AppUpdateSwap.StopOutcome.Stopped,
            AppUpdateSwap.StopProcessForRevert(process,
                TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(10)));
        Assert.True(process.HasExited);
    }

    [Theory]
    [InlineData(false, false, "AbortAndRelaunch")]
    [InlineData(true, false, "Revert")]
    [InlineData(false, true, "LeaveToOtherHelper")]
    [InlineData(true, true, "LeaveToOtherHelper")]
    public void FalhaDoAjudante_SoReverteDepoisDaTroca(
        bool swapStarted, bool lockFailed, string expected) =>
        Assert.Equal(expected,
            AppUpdateSwap.DecideHelperFailure(swapStarted, lockFailed).ToString());

    // ---------- C-39 fatia 1: decisões puras do AppUpdateSwap ----------

    private static readonly DateTime NowUtc =
        new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("preparado", 0, true)]
    [InlineData("trocando", 30, true)]
    [InlineData("aguardando", 59, true)]
    [InlineData("preparado", 60, false)] // exatamente 1h: não bloqueia mais
    [InlineData("aguardando", 120, false)]
    [InlineData("confirmado", 0, false)]
    [InlineData("revertido", 0, false)]
    public void JournalPendente_BloqueiaSoEmVooERecente(
        string phase, int ageMinutes, bool expected)
    {
        var journal = Valid();
        journal.Phase = phase;
        journal.CreatedUtc = NowUtc.AddMinutes(-ageMinutes);
        Assert.Equal(expected,
            AppUpdateSwap.PendingJournalBlocks(journal, NowUtc));
        Assert.False(AppUpdateSwap.PendingJournalBlocks(null, NowUtc));
    }

    [Fact]
    public void Marcador_ExigeNoncePidEVersaoExatos()
    {
        var journal = Valid();
        string texto = $"{journal.Nonce}\n1234\n{journal.ToVersion}\n";
        Assert.True(AppUpdateSwap.MarkerTextMatches(texto, journal, 1234));
        Assert.False(AppUpdateSwap.MarkerTextMatches(
            $"{new string('c', 32)}\n1234\n{journal.ToVersion}\n", journal, 1234));
        Assert.False(AppUpdateSwap.MarkerTextMatches(
            $"{journal.Nonce}\n9999\n{journal.ToVersion}\n", journal, 1234));
        Assert.False(AppUpdateSwap.MarkerTextMatches(
            $"{journal.Nonce}\n1234\n0.17.9\n", journal, 1234));
        Assert.False(AppUpdateSwap.MarkerTextMatches(
            $"{journal.Nonce}\n1234\n", journal, 1234));
        Assert.False(AppUpdateSwap.MarkerTextMatches("", journal, 1234));
    }

    [Theory]
    [InlineData("confirmado", "0.17.6", false, "CleanConfirmed")]
    [InlineData("confirmado", "0.17.6", true, "None")] // abertura recém-atualizada não limpa
    [InlineData("confirmado", "0.17.5", false, "None")] // versão atual não é o destino
    [InlineData("revertido", "0.17.5", false, "CleanReverted")]
    [InlineData("revertido", "0.17.5", true, "None")]
    [InlineData("revertido", "0.17.6", false, "None")]
    [InlineData("trocando", "0.17.6", false, "None")] // em voo: backup intocável
    [InlineData("aguardando", "0.17.6", false, "None")]
    public void Reconciliacao_MatrizDeLimpeza(
        string phase, string current, bool justUpdated, string expected)
    {
        var journal = Valid();
        journal.Phase = phase;
        journal.CreatedUtc = NowUtc.AddHours(-3);
        Assert.Equal(expected, AppUpdateSwap.DecideReconcile(
            journal, current, justUpdated, NowUtc).ToString());
    }

    // ---------- C-39 fatia 2: espaço livre do Preflight ----------

    [Theory]
    [InlineData(0L, 67108864L)] // sem tamanho: só a margem de 64 MB
    [InlineData(-1L, 67108864L)] // negativo idem (nunca vira exigência menor)
    [InlineData(100L, 67109164L)] // 3 cópias + margem
    [InlineData(1048576L, 70254592L)] // 1 MB -> 3 MB + margem
    public void EspacoExigido_TresCopiasMaisMargem(long exeBytes, long expected) =>
        Assert.Equal(expected, AppUpdateSwap.RequiredFreeBytes(exeBytes));

    [Fact]
    public void EspacoExigido_TamanhoGiganteSaturaSemEstourar()
    {
        // Sem saturação, long.MaxValue * 3 transbordava para negativo e
        // a conferência de espaço liberava a atualização (falha aberta).
        Assert.Equal(long.MaxValue, AppUpdateSwap.RequiredFreeBytes(long.MaxValue));
        long fronteira = (long.MaxValue - AppUpdateSwap.FreeSpaceMarginBytes) / 3;
        Assert.Equal(fronteira * 3 + AppUpdateSwap.FreeSpaceMarginBytes,
            AppUpdateSwap.RequiredFreeBytes(fronteira));
        Assert.Equal(long.MaxValue,
            AppUpdateSwap.RequiredFreeBytes(fronteira + 1));
    }

    [Theory]
    [InlineData(67109164L, 100L, true)] // exatamente o exigido: suficiente
    [InlineData(67109163L, 100L, false)] // 1 byte a menos: insuficiente
    [InlineData(0L, 100L, false)]
    [InlineData(-1L, 100L, false)] // leitura negativa nunca é suficiente
    [InlineData(67108864L, 0L, true)] // sem tamanho, a margem basta
    public void EspacoLivre_FronteiraExata(
        long available, long exeBytes, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.HasFreeSpace(available, exeBytes));

    // ---------- C-39 fatia 3: caminho do executável e pasta de rede ----------

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", true)] // só nulo/vazio recusa; existência é outra conferência
    [InlineData(@"C:\Apps\ResetExplode.exe", true)]
    public void CaminhoDoExecutavel_SoNuloOuVazioRecusa(string? path, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.HasExePath(path));

    [Theory]
    [InlineData(@"\\servidor\pasta", true)]
    [InlineData(@"\\", true)]
    [InlineData(@"\\?\C:\Apps", true)] // UNC estendido também é caminho de rede
    [InlineData(@"C:\Apps", false)]
    [InlineData(@"\Apps", false)] // uma barra só não é UNC
    [InlineData("//servidor/pasta", false)] // barras comuns não contam
    [InlineData("Apps", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void PastaDeRede_SoUncComDuasBarrasInvertidas(string? folder, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.IsNetworkFolder(folder));

    [Fact]
    public void Reconciliacao_PreparadoSoLimpaDepoisDeUmaHora()
    {
        var journal = Valid();
        journal.Phase = "preparado";
        journal.CreatedUtc = NowUtc.AddHours(-1);
        Assert.Equal(AppUpdateSwap.ReconcileAction.None,
            AppUpdateSwap.DecideReconcile(journal, "0.17.5", false, NowUtc));
        journal.CreatedUtc = NowUtc.AddHours(-1).AddSeconds(-1);
        Assert.Equal(AppUpdateSwap.ReconcileAction.CleanStalePrepared,
            AppUpdateSwap.DecideReconcile(journal, "0.17.5", false, NowUtc));
    }

    // ---------- C-39 fatia 16: plano de limpeza da reconciliação ----------

    [Fact]
    public void PlanoDeLimpeza_ConfirmadoApagaTudoNaOrdem()
    {
        Assert.Equal(new[]
        {
            AppUpdateSwap.ReconcileCleanupItem.BackupExe,
            AppUpdateSwap.ReconcileCleanupItem.NewExeTemp,
            AppUpdateSwap.ReconcileCleanupItem.FailedLeftovers,
            AppUpdateSwap.ReconcileCleanupItem.JournalFile,
            AppUpdateSwap.ReconcileCleanupItem.MarkerFile,
        }, AppUpdateSwap.DecideReconcileCleanup(
            AppUpdateSwap.ReconcileAction.CleanConfirmed));
    }

    [Fact]
    public void PlanoDeLimpeza_RevertidoNaoApagaBackup()
    {
        var plan = AppUpdateSwap.DecideReconcileCleanup(
            AppUpdateSwap.ReconcileAction.CleanReverted);
        Assert.Equal(new[]
        {
            AppUpdateSwap.ReconcileCleanupItem.FailedLeftovers,
            AppUpdateSwap.ReconcileCleanupItem.NewExeTemp,
            AppUpdateSwap.ReconcileCleanupItem.JournalFile,
            AppUpdateSwap.ReconcileCleanupItem.MarkerFile,
        }, plan);
        Assert.DoesNotContain(
            AppUpdateSwap.ReconcileCleanupItem.BackupExe, plan);
    }

    [Fact]
    public void PlanoDeLimpeza_PreparadoAbandonadoSoTempEJournal()
    {
        // Preparação abandonada nunca apaga backup nem marcador:
        // o executável instalado nunca foi tocado.
        var plan = AppUpdateSwap.DecideReconcileCleanup(
            AppUpdateSwap.ReconcileAction.CleanStalePrepared);
        Assert.Equal(new[]
        {
            AppUpdateSwap.ReconcileCleanupItem.NewExeTemp,
            AppUpdateSwap.ReconcileCleanupItem.JournalFile,
        }, plan);
        Assert.DoesNotContain(
            AppUpdateSwap.ReconcileCleanupItem.BackupExe, plan);
        Assert.DoesNotContain(
            AppUpdateSwap.ReconcileCleanupItem.MarkerFile, plan);
    }

    [Fact]
    public void PlanoDeLimpeza_NenhumaAcaoOuValorForaDoEnumEVazio()
    {
        Assert.Empty(AppUpdateSwap.DecideReconcileCleanup(
            AppUpdateSwap.ReconcileAction.None));
        Assert.Empty(AppUpdateSwap.DecideReconcileCleanup(
            (AppUpdateSwap.ReconcileAction)999));
    }

    // ---------- C-39 fatia 4: portão do ajudante e frescor do marcador ----------

    [Fact]
    public void Ajudante_SemJournalNaoAge() =>
        Assert.False(AppUpdateSwap.HelperActsOn(null));

    [Theory]
    [InlineData("preparado", true)] // única fase em que a troca não começou
    [InlineData("trocando", false)]
    [InlineData("aguardando", false)]
    [InlineData("confirmado", false)]
    [InlineData("revertido", false)]
    [InlineData("", false)]
    public void Ajudante_SoAgeNoPreparado(string phase, bool expected)
    {
        var journal = Valid();
        journal.Phase = phase;
        Assert.Equal(expected, AppUpdateSwap.HelperActsOn(journal));
    }

    [Fact]
    public void Marcador_EscritoNoLancamentoEhFresco()
    {
        var launchedAt = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(AppUpdateSwap.MarkerIsFresh(launchedAt, launchedAt));
        Assert.True(AppUpdateSwap.MarkerIsFresh(
            launchedAt.AddSeconds(30), launchedAt));
    }

    [Fact]
    public void Marcador_FronteiraDeDoisSegundos()
    {
        var launchedAt = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        // Exatamente 2 s antes: dentro da tolerância, ainda fresco.
        Assert.True(AppUpdateSwap.MarkerIsFresh(
            launchedAt.AddSeconds(-2), launchedAt));
        // Um instante antes da tolerância: marcador de tentativa
        // anterior, não confirma esta abertura.
        Assert.False(AppUpdateSwap.MarkerIsFresh(
            launchedAt.AddSeconds(-2).AddTicks(-1), launchedAt));
        Assert.False(AppUpdateSwap.MarkerIsFresh(
            launchedAt.AddMinutes(-5), launchedAt));
    }

    // ---------- C-39 fatia 5: link das pastas, unidade e prazo ----------

    [Theory]
    [InlineData(false, false, false)] // nenhuma é link: segue
    [InlineData(true, false, true)]   // pasta de dados é link: recusa
    [InlineData(false, true, true)]   // subpasta de atualização é link: recusa
    [InlineData(true, true, true)]
    public void Pastas_LinkEmQualquerUmaRecusa(
        bool dataFolderIsLink, bool updateFolderIsLink, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.DataOrUpdateFolderIsLink(
            dataFolderIsLink, updateFolderIsLink));

    [Fact]
    public void Unidade_NaoProntaNaoBloqueiaNemSemEspaco() =>
        // Removível fora ou rede caída: não bloqueia, mesmo com zero.
        Assert.False(AppUpdateSwap.DriveBlocksUpdate(false, 0, 1_000_000));

    [Fact]
    public void Unidade_ProntaSoBloqueiaAbaixoDoExigido()
    {
        long exigido = AppUpdateSwap.RequiredFreeBytes(1_000_000);
        // Fronteira exata: espaço suficiente, não bloqueia.
        Assert.False(AppUpdateSwap.DriveBlocksUpdate(true, exigido, 1_000_000));
        // Um byte a menos: bloqueia.
        Assert.True(AppUpdateSwap.DriveBlocksUpdate(true, exigido - 1, 1_000_000));
        Assert.True(AppUpdateSwap.DriveBlocksUpdate(true, 0, 1_000_000));
    }

    [Fact]
    public void Confirmacao_PrazoDeNoventaSegundos()
    {
        var launchedAt = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(launchedAt.AddSeconds(90),
            AppUpdateSwap.ConfirmationDeadline(launchedAt));
        // Um instante antes do prazo a espera continua; no prazo, acabou.
        Assert.True(launchedAt.AddSeconds(90).AddTicks(-1) <
                    AppUpdateSwap.ConfirmationDeadline(launchedAt));
        Assert.False(launchedAt.AddSeconds(90) <
                     AppUpdateSwap.ConfirmationDeadline(launchedAt));
    }

    // ---------- C-39 fatia 6: alvo do journal, link da restauração e texto do marcador ----------

    [Theory]
    [InlineData(@"C:\Apps\ResetExplode.exe", @"C:\Apps\ResetExplode.exe", true)]
    [InlineData(@"C:\Apps\ResetExplode.exe", @"c:\apps\resetexplode.exe", true)] // caixa não importa
    [InlineData(@"C:\Apps\ResetExplode.exe", @"D:\Outra\ResetExplode.exe", false)]
    [InlineData(@"C:\Apps\ResetExplode.exe", null, false)]
    [InlineData(null, @"C:\Apps\ResetExplode.exe", false)]
    [InlineData("", "", false)]
    public void Journal_SoLimpaAoLadoDesteExecutavel(
        string? journalTarget, string? currentExePath, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.JournalTargetsThisExe(
            journalTarget, currentExePath));

    [Theory]
    [InlineData(false, false, false, false)] // nenhum link: restaura
    [InlineData(true, false, false, true)]   // pasta de dados é link: bloqueia
    [InlineData(false, true, false, true)]   // subpasta de atualização é link: bloqueia
    [InlineData(false, false, true, true)]   // pasta do backup é link: bloqueia
    [InlineData(true, true, true, true)]
    public void Restauracao_LinkEmQualquerPastaBloqueia(
        bool dataFolderIsLink, bool updateFolderIsLink,
        bool backupFolderIsLink, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.DataRestoreBlockedByLink(
            dataFolderIsLink, updateFolderIsLink, backupFolderIsLink));

    [Fact]
    public void Marcador_TextoExatoEIdaEVolta()
    {
        var journal = Valid();
        string text = AppUpdateSwap.ConfirmationMarkerText(
            journal.Nonce, 4242, journal.ToVersion);
        // Formato gravado: nonce, pid e versão, um por linha.
        Assert.Equal(journal.Nonce + "\n4242\n" + journal.ToVersion + "\n", text);
        // E o conferente do ajudante aceita exatamente esse texto,
        // com o pid certo — e recusa com outro pid.
        Assert.True(AppUpdateSwap.MarkerTextMatches(text, journal, 4242));
        Assert.False(AppUpdateSwap.MarkerTextMatches(text, journal, 4243));
    }

    // ---------- C-39 fatia 7: hash da troca, passo da confirmação e bloqueio da reversão ----------

    [Theory]
    [InlineData("abcdef", "abcdef", true)]
    [InlineData("abcdef", "abcdeg", false)]
    [InlineData("ABCDEF", "abcdef", false)] // hash é minúsculo: caixa importa
    [InlineData(null, "abcdef", false)]
    [InlineData("abcdef", null, false)]
    [InlineData(null, null, false)]
    [InlineData("", "", false)]
    public void HashDaTroca_ExatoENuncaNulo(
        string? actual, string? expected, bool result) =>
        Assert.Equal(result, AppUpdateSwap.HashesMatch(actual, expected));

    [Theory]
    [InlineData(true, true, "Confirmed")]  // marcador vence mesmo com processo já saído
    [InlineData(true, false, "Confirmed")]
    [InlineData(false, true, "ProcessExited")]
    [InlineData(false, false, "KeepWaiting")]
    public void Confirmacao_MarcadorPrimeiroDepoisSaida(
        bool markerMatches, bool processExited, string expected) =>
        Assert.Equal(expected, AppUpdateSwap.DecideConfirmationStep(
            markerMatches, processExited).ToString());

    [Theory]
    [InlineData(true, true)]   // ainda rodando: bloqueia
    [InlineData(false, false)] // parado: libera
    public void Reversao_BloqueadaSoComProcessoVivo(
        bool stillRunning, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.RevertBlockedByRunningProcess(
            stillRunning ? AppUpdateSwap.StopOutcome.StillRunning
                         : AppUpdateSwap.StopOutcome.Stopped));

    // ---------- C-39 fatia 8: versão estrita e hexadecimal do journal ----------

    [Theory]
    [InlineData("0.17.158", "0.17.158")]
    [InlineData("1.0.0", "1.0.0")]
    [InlineData("0.0.1", "0.0.1")]
    [InlineData("10.20.30", "10.20.30")]
    [InlineData("123456789.0.0", "123456789.0.0")] // 9 dígitos: no teto
    public void VersaoEstrita_FormatoDaPreparacaoEhAceito(
        string text, string expected) =>
        Assert.True(AppUpdateSwap.IsStrictVersion(text, out Version version)
                    && version.ToString() == expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.17")]          // componentes a menos
    [InlineData("0.17.1.2")]      // componentes a mais
    [InlineData("01.2.3")]        // zero à esquerda
    [InlineData("1.02.3")]
    [InlineData("1..3")]          // componente vazio
    [InlineData(".1.2")]
    [InlineData("1.2.")]
    [InlineData("a.b.c")]
    [InlineData("-1.2.3")]        // sinal não entra
    [InlineData("+1.2.3")]
    [InlineData(" 1.2.3")]        // espaço não entra
    [InlineData("1.2.3 ")]
    [InlineData("1234567890.0.0")] // 10 dígitos: acima do teto
    public void VersaoEstrita_ForaDoFormatoEhRecusada(string? text)
    {
        Assert.False(AppUpdateSwap.IsStrictVersion(text, out Version version));
        // Recusa nunca devolve versão parcial: sai sempre 0.0.0.
        Assert.Equal(new Version(0, 0, 0), version);
    }

    [Theory]
    [InlineData("0123abcd", 8, true)]
    [InlineData("0123ABCD", 8, false)] // maiúscula não é o formato gravado
    [InlineData("0123abcg", 8, false)] // fora de 0-9/a-f
    [InlineData("0123abc", 8, false)]  // curto demais
    [InlineData("0123abcde", 8, false)] // longo demais
    [InlineData(null, 8, false)]
    [InlineData("", 8, false)]
    [InlineData("", 0, true)] // comprimento zero: nada a recusar (usos reais: 64/32/8)
    public void HexMinusculo_ComprimentoExato(
        string? text, int length, bool expected) =>
        Assert.Equal(expected, AppUpdateSwap.IsLowerHex(text, length));

    // ---------- C-39 fatia 9: argumentos de lançamento e caminhos derivados da troca ----------

    [Fact]
    public void ArgumentoPosAtualizacao_FormatoQueAAberturaReconhece()
    {
        string arg = AppUpdateSwap.UpdatedLaunchArgument("0.17.160", "0123abcd");
        Assert.Equal("--apos-atualizacao=0.17.160:0123abcd", arg);
        Assert.StartsWith(AppUpdateSwap.UpdatedArgumentPrefix, arg);
    }

    [Fact]
    public void ArgumentoPosReversao_FormatoQueAAberturaReconhece()
    {
        string arg = AppUpdateSwap.RevertedLaunchArgument("0.17.160");
        Assert.Equal("--apos-reversao=0.17.160", arg);
        Assert.StartsWith(AppUpdateSwap.RevertedArgumentPrefix, arg);
    }

    [Fact]
    public void CaminhosDerivados_SufixosExatosDaTroca()
    {
        Assert.Equal(@"C:\app\ResetExplode.exe.atualizando",
            AppUpdateSwap.HelperLockPath(@"C:\app\ResetExplode.exe"));
        Assert.Equal("ResetExplode.exe.anterior",
            AppUpdateSwap.BackupExeName("ResetExplode.exe"));
        Assert.Equal(".ResetExplode.exe.novo-0123abcd",
            AppUpdateSwap.NewExeTempName("ResetExplode.exe", "0123abcd"));
        Assert.Equal(@"C:\app\ResetExplode.exe.falhou-89abcdef",
            AppUpdateSwap.FailedExePath(@"C:\app\ResetExplode.exe", "89abcdef"));
    }

    // ---------- C-39 fatia 15: prefixo do temporário e padrão das sobras ----------

    [Fact]
    public void PrefixoDoTemporarioNovo_FormatoExatoECasaComONomeCompleto()
    {
        Assert.Equal(".ResetExplode.exe.novo-",
            AppUpdateSwap.NewExeTempPrefix("ResetExplode.exe"));
        Assert.StartsWith(AppUpdateSwap.NewExeTempPrefix("ResetExplode.exe"),
            AppUpdateSwap.NewExeTempName("ResetExplode.exe", "0123abcd"));
    }

    [Fact]
    public void PadraoDasSobras_FormatoExatoECasaComOCaminhoDaFalha()
    {
        Assert.Equal("ResetExplode.exe.falhou-*",
            AppUpdateSwap.FailedLeftoverPattern("ResetExplode.exe"));
        string failed = System.IO.Path.GetFileName(
            AppUpdateSwap.FailedExePath(@"C:\app\ResetExplode.exe", "89abcdef"));
        Assert.Equal("ResetExplode.exe.falhou-89abcdef", failed);
        Assert.StartsWith(
            AppUpdateSwap.FailedLeftoverPattern("ResetExplode.exe")[..^1], failed);
    }

    // ---------- C-39 fatia 10: prova de escrita e temporários irmãos ----------

    [Fact]
    public void ArquivoDeProvaDoPreflight_PrefixoExato()
    {
        Assert.Equal(".resetexplode-escrita-0123abcd",
            AppUpdateSwap.ProbeFileName("0123abcd"));
    }

    [Fact]
    public void TemporarioIrmao_SufixoExatoNosDoisUsos()
    {
        Assert.Equal(@"C:\dados\atualizacao\confirmada.txt.tmp-0123abcd",
            AppUpdateSwap.TempSiblingPath(@"C:\dados\atualizacao\confirmada.txt", "0123abcd"));
        Assert.Equal(@"C:\dados\atualizacao\journal.json.tmp-89abcdef",
            AppUpdateSwap.TempSiblingPath(@"C:\dados\atualizacao\journal.json", "89abcdef"));
    }

    // ---------- C-39 fatia 11: ordem das recusas do Preflight ----------

    [Fact]
    public void Preflight_SemRecusaQuandoTudoPassa()
    {
        Assert.Equal(AppUpdateSwap.PreflightRefusal.None,
            AppUpdateSwap.DecidePreflightRefusal(
                true, false, true, false, false, false));
    }

    [Theory]
    // Cada conferência sozinha recusa pelo seu motivo.
    [InlineData(false, false, true, false, false, false, "UnsupportedArchitecture")]
    [InlineData(true, true, true, false, false, false, "Elevated")]
    [InlineData(true, false, false, false, false, false, "NoExePath")]
    [InlineData(true, false, true, true, false, false, "NetworkFolder")]
    [InlineData(true, false, true, false, true, false, "FolderIsLink")]
    [InlineData(true, false, true, false, false, true, "PendingJournal")]
    // Com duas falhas ao mesmo tempo, a primeira da ordem vence.
    [InlineData(false, true, false, true, true, true, "UnsupportedArchitecture")]
    [InlineData(true, true, false, true, true, true, "Elevated")]
    [InlineData(true, false, false, true, true, true, "NoExePath")]
    [InlineData(true, false, true, true, true, true, "NetworkFolder")]
    [InlineData(true, false, true, false, true, true, "FolderIsLink")]
    public void Preflight_PrimeiraRecusaDaOrdemVence(
        bool arquitetura, bool elevado, bool temExe, bool rede,
        bool link, bool pendente, string esperado)
    {
        Assert.Equal(esperado, AppUpdateSwap.DecidePreflightRefusal(
            arquitetura, elevado, temExe, rede, link, pendente).ToString());
    }

    // ---------- C-39 fatia 12: decisão de entrada do ajudante ----------

    [Theory]
    // Elevado recusa sempre, mesmo com journal acionável.
    [InlineData(true, true, "RefuseElevated")]
    [InlineData(true, false, "RefuseElevated")]
    // Sem elevação e sem journal acionável, nada a fazer.
    [InlineData(false, false, "NothingToDo")]
    // Só journal acionável sem elevação segue para a troca.
    [InlineData(false, true, "Proceed")]
    public void EntradaDoAjudante_ElevacaoVenceEJournalAcionavelSegue(
        bool elevado, bool acionavel, string esperado)
    {
        Assert.Equal(esperado, AppUpdateSwap.DecideHelperEntry(
            elevado, acionavel).ToString());
    }

    // ---------- C-39 fatia 13: plano de arquivos da reversão e restauração de dados ----------

    [Theory]
    // Sem backup da anterior, nada se move — nem com executável no caminho.
    [InlineData(false, false, "Nothing")]
    [InlineData(false, true, "Nothing")]
    // Com backup e caminho livre, o backup volta direto.
    [InlineData(true, false, "RestoreOnly")]
    // Com backup e executável no caminho, ele sai como ".falhou" antes.
    [InlineData(true, true, "MoveFailedThenRestore")]
    public void Reversao_PlanoDeArquivosExigeBackup(
        bool backupExiste, bool alvoExiste, string esperado)
    {
        Assert.Equal(esperado, AppUpdateSwap.DecideRevertFilePlan(
            backupExiste, alvoExiste).ToString());
    }

    [Theory]
    // Destino atrás de link nunca recebe o arquivo, mesmo com fonte presente.
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    // Sem fonte, nada volta; só fonte presente e destino limpo restauram.
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    public void RestauracaoDeDados_SoComFonteEDestinoForaDeLink(
        bool destinoEhLink, bool fonteExiste, bool esperado)
    {
        Assert.Equal(esperado, AppUpdateSwap.DataFileShouldRestore(
            destinoEhLink, fonteExiste));
    }

    [Fact]
    public void PastaDeBackupDeDados_NomeExatoDaVersao()
    {
        Assert.Equal("dados-0.17.5",
            AppUpdateSwap.DataBackupFolderName("0.17.5"));
        Assert.Equal("dados-",
            AppUpdateSwap.DataBackupFolderName(""));
    }

    [Fact]
    public void JournalPreparado_MontagemExataEValida()
    {
        var esperado = Valid();
        var journal = AppUpdateSwap.CreatePreparedJournal(
            esperado.TargetExe, esperado.NewExeTemp, esperado.BackupExe,
            esperado.FromVersion, esperado.ToVersion, esperado.Sha256,
            esperado.Nonce, esperado.MainPid, esperado.CreatedUtc);
        Assert.Equal("preparado", journal.Phase);
        Assert.Equal(esperado.TargetExe, journal.TargetExe);
        Assert.Equal(esperado.NewExeTemp, journal.NewExeTemp);
        Assert.Equal(esperado.BackupExe, journal.BackupExe);
        Assert.Equal(esperado.FromVersion, journal.FromVersion);
        Assert.Equal(esperado.ToVersion, journal.ToVersion);
        Assert.Equal(esperado.Sha256, journal.Sha256);
        Assert.Equal(esperado.Nonce, journal.Nonce);
        Assert.Equal(esperado.MainPid, journal.MainPid);
        Assert.Equal(esperado.CreatedUtc, journal.CreatedUtc);
        // A montagem da preparação passa na conferência fechada que
        // a abertura faz do outro lado.
        Assert.True(AppUpdateSwap.IsValidJournal(journal));
    }

    [Fact]
    public void NomeDoTemporario_ConfereComOQueOJournalExige()
    {
        // Ida e volta: o nome que a preparação monta tem de passar na
        // validação fechada do journal (prefixo + sufixo hex de 8).
        var journal = Valid();
        journal.NewExeTemp = @"C:\Users\Gabriel\Documentos\" + AppUpdateSwap.NewExeTempName(
            "ResetExplode.exe", "0123abcd");
        Assert.True(AppUpdateSwap.IsValidJournal(journal));
        journal.BackupExe = @"C:\Users\Gabriel\Documentos\" + AppUpdateSwap.BackupExeName(
            "ResetExplode.exe");
        Assert.True(AppUpdateSwap.IsValidJournal(journal));
    }

    // ---------- C-39 fatia 17: classificação das falhas do ReadJournal ----------

    [Fact]
    public void FalhaDoJournal_TetoEstouradoEhGrandeDemaisEDescarta()
    {
        var failure = AppUpdateSwap.ClassifyJournalReadFailure(
            new InvalidDataException("grande demais"));
        Assert.Equal(AppUpdateSwap.JournalReadFailure.TooLarge, failure);
        Assert.True(AppUpdateSwap.JournalReadFailureDiscardsFile(failure));
        Assert.Equal("Journal de atualização grande demais; descartado.",
            AppUpdateSwap.JournalReadFailureLogText(failure));
    }

    [Fact]
    public void FalhaDoJournal_IlegivelNaoDescarta()
    {
        // Erro de arquivo, de JSON e de permissão: a falha pode ser
        // passageira, então o journal fica — apagar perderia a pista
        // da troca em andamento.
        foreach (Exception ex in new Exception[]
                 {
                     new IOException("em uso"),
                     new System.Text.Json.JsonException("quebrado"),
                     new UnauthorizedAccessException("sem permissão"),
                 })
        {
            var failure = AppUpdateSwap.ClassifyJournalReadFailure(ex);
            Assert.Equal(AppUpdateSwap.JournalReadFailure.Unreadable, failure);
            Assert.False(AppUpdateSwap.JournalReadFailureDiscardsFile(failure));
            Assert.Equal("Journal de atualização ilegível.",
                AppUpdateSwap.JournalReadFailureLogText(failure));
        }
    }

    [Fact]
    public void FalhaDoJournal_FormatoInvalidoDescarta()
    {
        var failure = AppUpdateSwap.JournalReadFailure.InvalidFormat;
        Assert.True(AppUpdateSwap.JournalReadFailureDiscardsFile(failure));
        Assert.Equal(
            "Journal de atualização fora do formato esperado; descartado.",
            AppUpdateSwap.JournalReadFailureLogText(failure));
    }
    // ---------- C-39 fatia 18: falhas tardias do Preflight ----------

    [Fact]
    public void FalhaTardiaDoPreflight_ProvaDeEscritaRecusaComTextosExatos()
    {
        var failure = AppUpdateSwap.PreflightLateFailure.WriteProbe;
        Assert.True(AppUpdateSwap.PreflightLateFailureBlocks(failure));
        Assert.Equal("Pasta do executável sem escrita para atualizar.",
            AppUpdateSwap.PreflightLateFailureLogText(failure));
        Assert.Equal(
            "A pasta do programa não permite substituir o executável " +
            "(sem pedir administrador só para atualizar). Baixe a versão " +
            "nova na página de releases ou mova o programa para uma " +
            "pasta sua, como Documentos.",
            AppUpdateSwap.PreflightLateFailureRefusalText(failure));
    }

    [Fact]
    public void FalhaTardiaDoPreflight_EspacoEmDiscoSoAvisaENuncaRecusa()
    {
        var failure = AppUpdateSwap.PreflightLateFailure.DiskSpaceCheck;
        Assert.False(AppUpdateSwap.PreflightLateFailureBlocks(failure));
        Assert.Equal("Não foi possível conferir o espaço em disco.",
            AppUpdateSwap.PreflightLateFailureLogText(failure));
        Assert.Null(AppUpdateSwap.PreflightLateFailureRefusalText(failure));
    }

    [Fact]
    public void FalhaTardiaDoPreflight_ExcecoesTratadasPorConferencia()
    {
        var escrita = AppUpdateSwap.PreflightLateFailure.WriteProbe;
        var espaco = AppUpdateSwap.PreflightLateFailure.DiskSpaceCheck;
        // Erro de arquivo e de permissão: as duas conferências tratam.
        foreach (Exception ex in new Exception[]
                 {
                     new IOException("em uso"),
                     new UnauthorizedAccessException("sem permissão"),
                 })
        {
            Assert.True(AppUpdateSwap.PreflightLateFailureIsHandled(escrita, ex));
            Assert.True(AppUpdateSwap.PreflightLateFailureIsHandled(espaco, ex));
        }
        // Argumento inválido (raiz malformada): só a conferência de
        // espaço trata; na prova de escrita a exceção segue subindo.
        var argumento = new ArgumentException("raiz inválida");
        Assert.False(AppUpdateSwap.PreflightLateFailureIsHandled(escrita, argumento));
        Assert.True(AppUpdateSwap.PreflightLateFailureIsHandled(espaco, argumento));
        // Qualquer outra exceção não é tratada por nenhuma das duas.
        var outra = new InvalidOperationException("inesperado");
        Assert.False(AppUpdateSwap.PreflightLateFailureIsHandled(escrita, outra));
        Assert.False(AppUpdateSwap.PreflightLateFailureIsHandled(espaco, outra));
    }
}
