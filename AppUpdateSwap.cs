using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace ResetExplode;

/// <summary>
/// Troca do executável com rollback real (GAB-7). Quem troca não é o
/// processo atual nem o binário novo: é uma cópia do executável atual
/// (código conhecido) lançada como ajudante com o token tipado
/// --aplicar-atualizacao, lendo um journal em
/// %AppData%\ResetExplode\atualizacao\journal.json.
///
/// Sequência: o app baixa e confere tudo, prepara o executável novo ao
/// lado do atual (hash reconferido), grava o journal, lança o ajudante e
/// fecha sem salvar mais nada. O ajudante espera o app sair (mutex
/// livre, sem corrida de configurações), renomeia o atual para
/// ".anterior", move o novo para o lugar, reconfere o hash final, abre
/// a versão nova com token de confirmação e espera o marcador
/// (nonce + pid + versão, gravado só depois da janela aberta). Sem
/// marcador em 90 s ou com o processo morto, ele mata a versão nova,
/// restaura o ".anterior" e o backup de configurações/histórico, e
/// reabre a versão anterior avisando a falha. O backup fica ao lado do
/// executável até a próxima abertura bem-sucedida — e serve de resgate
/// manual (renomear de volta) se nada mais rodar.
///
/// Recusas de segurança: nunca atualizar elevado (o filho nasceria
/// administrador e o staging gravável viraria escalada), nunca pedir
/// UAC só para atualizar (pasta sem escrita = download manual), nunca
/// em arquitetura desconhecida.
/// </summary>
internal static class AppUpdateSwap
{
    internal const string HelperArgument = "--aplicar-atualizacao";
    internal const string UpdatedArgumentPrefix = "--apos-atualizacao=";
    internal const string RevertedArgumentPrefix = "--apos-reversao=";

    internal static string UpdateFolder =>
        Path.Combine(AppSettings.Folder, "atualizacao");
    private static string JournalPath => Path.Combine(UpdateFolder, "journal.json");
    private static string MarkerPath => Path.Combine(UpdateFolder, "confirmada.txt");
    private static string HelperFolder => Path.Combine(UpdateFolder, "ajudante");

    internal sealed class Journal
    {
        public string Phase { get; set; } = ""; // preparado|trocando|aguardando|confirmado|revertido
        public string TargetExe { get; set; } = "";
        public string NewExeTemp { get; set; } = "";
        public string BackupExe { get; set; } = "";
        public string FromVersion { get; set; } = "";
        public string ToVersion { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public string Nonce { get; set; } = "";
        public int MainPid { get; set; }
        public DateTime CreatedUtc { get; set; }
    }

    // ---------- preflight ----------

    /// <summary>
    /// Tudo que pode falhar, falha antes do download: elevação, pasta sem
    /// escrita, espaço em disco, arquitetura, journal pendente. Devolve
    /// o motivo da recusa ou null se pode atualizar.
    /// </summary>
    internal static string? Preflight(long exeBytes)
    {
        string? exePath = Environment.ProcessPath;
        bool hasExe = HasExePath(exePath) && File.Exists(exePath!);
        string? dir = hasExe ? Path.GetDirectoryName(exePath!) : null;
        PreflightRefusal refusal = DecidePreflightRefusal(
            AppUpdateService.IsSupportedArchitecture,
            Privilege.IsElevated,
            hasExe,
            dir != null && IsNetworkFolder(dir),
            DataOrUpdateFolderIsLink(
                AppSettings.FolderIsLink(), AppSettings.IsLink(UpdateFolder)),
            PendingJournalBlocks(ReadJournal(), DateTime.UtcNow));
        switch (refusal)
        {
            case PreflightRefusal.UnsupportedArchitecture:
                return "A atualização automática não está disponível nesta arquitetura; " +
                       "baixe a versão nova na página de releases.";
            case PreflightRefusal.Elevated:
                return "Feche o RESET EXPLODE e abra sem administrador para atualizar: " +
                       "atualizar elevado deixaria o programa como administrador e " +
                       "enfraqueceria a segurança da troca.";
            case PreflightRefusal.NoExePath:
                return "Não foi possível localizar o executável atual para atualizar.";
            case PreflightRefusal.NetworkFolder:
                return "O programa está numa pasta de rede; atualize manualmente " +
                       "pela página de releases.";
            case PreflightRefusal.FolderIsLink:
                return "A pasta de dados (ou a subpasta de atualização) é um link " +
                       "(junction/symlink); por segurança, a atualização automática " +
                       "não grava nela. Remova o link e tente de novo.";
            case PreflightRefusal.PendingJournal:
                return "Já há uma atualização em andamento; feche e abra o programa " +
                       "antes de tentar de novo.";
        }
        try
        {
            string probe = Path.Combine(dir!,
                ProbeFileName(Guid.NewGuid().ToString("N")[..8]));
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write,
                       FileShare.None)) { }
            File.Delete(probe);
        }
        catch (Exception ex) when (PreflightLateFailureIsHandled(
                                        PreflightLateFailure.WriteProbe, ex))
        {
            AppLog.Warn("atualizacao",
                PreflightLateFailureLogText(PreflightLateFailure.WriteProbe), ex);
            return PreflightLateFailureRefusalText(
                PreflightLateFailure.WriteProbe);
        }
        try
        {
            foreach (string root in new[] { dir!, AppSettings.Folder })
            {
                string? driveRoot = Path.GetPathRoot(Path.GetFullPath(root));
                if (driveRoot == null) continue;
                var drive = new DriveInfo(driveRoot);
                if (DriveBlocksUpdate(
                        drive.IsReady, drive.AvailableFreeSpace, exeBytes))
                    return "Espaço em disco insuficiente para atualizar com " +
                           "segurança (download, cópia nova e backup da atual).";
            }
        }
        catch (Exception ex) when (PreflightLateFailureIsHandled(
                                        PreflightLateFailure.DiskSpaceCheck, ex))
        {
            AppLog.Warn("atualizacao",
                PreflightLateFailureLogText(PreflightLateFailure.DiskSpaceCheck), ex);
        }
        return null;
    }

    /// <summary>Motivo da recusa do Preflight, na ordem exata das
    /// conferências: arquitetura, elevação, executável localizado,
    /// pasta de rede, pasta atrás de link e journal pendente. A
    /// primeira recusa vence — trocar a ordem mudaria o aviso que a
    /// pessoa vê quando duas condições falham ao mesmo tempo.</summary>
    internal enum PreflightRefusal
    {
        None, UnsupportedArchitecture, Elevated, NoExePath,
        NetworkFolder, FolderIsLink, PendingJournal,
    }

    /// <summary>Decide a recusa do Preflight a partir das conferências
    /// já feitas, na ordem delas. Puro (C-39 fatia 11).</summary>
    internal static PreflightRefusal DecidePreflightRefusal(
        bool supportedArchitecture, bool elevated, bool hasExePath,
        bool networkFolder, bool folderIsLink, bool pendingJournalBlocks) =>
        !supportedArchitecture ? PreflightRefusal.UnsupportedArchitecture
        : elevated ? PreflightRefusal.Elevated
        : !hasExePath ? PreflightRefusal.NoExePath
        : networkFolder ? PreflightRefusal.NetworkFolder
        : folderIsLink ? PreflightRefusal.FolderIsLink
        : pendingJournalBlocks ? PreflightRefusal.PendingJournal
        : PreflightRefusal.None;

    /// <summary>O caminho do executável atual foi localizado? Só
    /// nulo/vazio recusa; um caminho com espaços segue para a
    /// conferência de existência, como antes. Puro (C-39 fatia 3).</summary>
    internal static bool HasExePath(string? exePath) =>
        !string.IsNullOrEmpty(exePath);

    /// <summary>A pasta do executável é de rede (UNC, começa com
    /// duas barras invertidas)? Pasta local, relativa ou com barras
    /// comuns não é rede. Puro (C-39 fatia 3).</summary>
    internal static bool IsNetworkFolder(string? folder) =>
        !string.IsNullOrEmpty(folder) &&
        folder.StartsWith(@"\\", StringComparison.Ordinal);

    /// <summary>Journal pendente que ainda bloqueia nova tentativa:
    /// só as fases em voo (preparado/trocando/aguardando) e com menos
    /// de 1 hora — depois disso a reconciliação da abertura trata o
    /// abandono. Confirmado/revertido nunca bloqueiam. Puro (C-39).</summary>
    internal static bool PendingJournalBlocks(Journal? pending, DateTime utcNow) =>
        pending != null && pending.Phase is "preparado" or "trocando" or "aguardando" &&
        utcNow - pending.CreatedUtc < TimeSpan.FromHours(1);

    /// <summary>Margem fixa de segurança do cálculo de espaço livre:
    /// além das 3 cópias do executável (download, cópia nova e backup).</summary>
    internal const long FreeSpaceMarginBytes = 64L * 1024 * 1024;

    /// <summary>Espaço livre exigido para atualizar com segurança:
    /// 3x o tamanho do executável + a margem. Saturado: tamanho
    /// implausível (zero/negativo) cai só na margem e tamanho gigante
    /// satura em long.MaxValue em vez de estourar e virar negativo —
    /// sem a saturação, o cálculo antigo (exeBytes * 3 + margem)
    /// transbordava e a conferência de espaço liberava a atualização
    /// sem espaço (falha aberta). Puro (C-39 fatia 2).</summary>
    internal static long RequiredFreeBytes(long exeBytes)
    {
        if (exeBytes <= 0) return FreeSpaceMarginBytes;
        if (exeBytes > (long.MaxValue - FreeSpaceMarginBytes) / 3)
            return long.MaxValue;
        return exeBytes * 3 + FreeSpaceMarginBytes;
    }

    /// <summary>Há espaço livre suficiente para a atualização?
    /// Fronteira exata conta como suficiente. Puro (C-39 fatia 2).</summary>
    internal static bool HasFreeSpace(long availableFreeSpace, long exeBytes) =>
        availableFreeSpace >= RequiredFreeBytes(exeBytes);

    /// <summary>A pasta de dados ou a subpasta de atualização é um
    /// link (junction/symlink)? Qualquer uma das duas recusa: gravar
    /// atrás de link escreveria no alvo, fora da pasta esperada.
    /// Puro (C-39 fatia 5).</summary>
    internal static bool DataOrUpdateFolderIsLink(
        bool dataFolderIsLink, bool updateFolderIsLink) =>
        dataFolderIsLink || updateFolderIsLink;

    /// <summary>Esta unidade bloqueia a atualização por falta de
    /// espaço? Unidade não pronta (removível fora, rede caída) não
    /// bloqueia nem é lida — só unidade pronta com espaço abaixo do
    /// exigido recusa. Puro (C-39 fatia 5).</summary>
    internal static bool DriveBlocksUpdate(
        bool isReady, long availableFreeSpace, long exeBytes) =>
        isReady && !HasFreeSpace(availableFreeSpace, exeBytes);

    /// <summary>Conferência tardia do Preflight que falhou: a prova
    /// de escrita na pasta do executável e a conferência de espaço
    /// em disco. As duas têm semânticas opostas de propósito: sem
    /// escrita não há troca possível (recusa); sem conseguir medir
    /// o espaço, a atualização segue — a medição é proteção, não
    /// portão, e unidade/rede instável não pode virar recusa
    /// permanente. Puro (C-39 fatia 18).</summary>
    internal enum PreflightLateFailure
    {
        WriteProbe, DiskSpaceCheck,
    }

    /// <summary>A exceção desta conferência é tratada pelo
    /// Preflight? A prova de escrita trata erro de arquivo e de
    /// permissão; a conferência de espaço trata também argumento
    /// inválido (raiz/caminho malformado da unidade). Qualquer outra
    /// exceção segue subindo, como antes. Puro (C-39 fatia 18).</summary>
    internal static bool PreflightLateFailureIsHandled(
        PreflightLateFailure failure, Exception ex) => failure switch
    {
        PreflightLateFailure.WriteProbe =>
            ex is IOException or UnauthorizedAccessException,
        _ => ex is IOException or UnauthorizedAccessException
                or ArgumentException,
    };

    /// <summary>A falha desta conferência recusa a atualização?
    /// Só a prova de escrita recusa; a de espaço só avisa e a
    /// atualização continua. Puro (C-39 fatia 18).</summary>
    internal static bool PreflightLateFailureBlocks(
        PreflightLateFailure failure) =>
        failure is PreflightLateFailure.WriteProbe;

    /// <summary>Texto exato do aviso de cada conferência, como
    /// sempre foi gravado no registro. Puro (C-39 fatia 18).</summary>
    internal static string PreflightLateFailureLogText(
        PreflightLateFailure failure) => failure switch
    {
        PreflightLateFailure.WriteProbe =>
            "Pasta do executável sem escrita para atualizar.",
        _ => "Não foi possível conferir o espaço em disco.",
    };

    /// <summary>Texto exato da recusa de cada conferência: a prova
    /// de escrita devolve o aviso que a pessoa vê; a conferência de
    /// espaço nunca recusa (null). Puro (C-39 fatia 18).</summary>
    internal static string? PreflightLateFailureRefusalText(
        PreflightLateFailure failure) => failure switch
    {
        PreflightLateFailure.WriteProbe =>
            "A pasta do programa não permite substituir o executável " +
            "(sem pedir administrador só para atualizar). Baixe a versão " +
            "nova na página de releases ou mova o programa para uma " +
            "pasta sua, como Documentos.",
        _ => null,
    };

    // ---------- preparação (processo atual) ----------

    /// <summary>
    /// Prepara a troca e lança o ajudante. Depois desta chamada o app
    /// deve fechar sem salvar configurações nem histórico: quem grava a
    /// partir daqui é a versão nova (ou a anterior restaurada).
    /// </summary>
    internal static void PrepareAndLaunchHelper(AppUpdateService.StagedUpdate staged)
    {
        string exePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("Executável atual não localizado.");
        string dir = Path.GetDirectoryName(exePath)!;
        string exeName = Path.GetFileName(exePath);
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string newTemp = Path.Combine(dir, NewExeTempName(exeName, suffix));
        string backup = Path.Combine(dir, BackupExeName(exeName));

        // Ajudante/journal atrás de link gravariam no alvo.
        AppSettings.EnsureSubfolder("atualizacao", "ajudante");

        // Executável novo ao lado do atual, hash reconferido já no lugar:
        // o que o ajudante move é exatamente o que foi verificado.
        CopyNew(staged.ExePath, newTemp);
        if (!HashesMatch(AppUpdateService.Sha256OfFile(newTemp), staged.Sha256))
        {
            AppUpdateService.TryDelete(newTemp);
            throw new InvalidOperationException(
                "A cópia do executável novo não conferiu; atualização cancelada " +
                "e nada foi alterado.");
        }

        // Backup de configurações/histórico: se a versão nova migrar o
        // formato e precisar voltar, a anterior lê o que ela mesma gravou.
        string dataBackup = AppSettings.EnsureSubfolder("atualizacao",
            DataBackupFolderName(AppUpdateService.CurrentVersion.ToString(3)));
        foreach (string file in new[] { "settings.json", "history.json" })
        {
            string source = Path.Combine(AppSettings.Folder, file);
            string destination = Path.Combine(dataBackup, file);
            AppSettings.EnsureNotLinkFile(destination);
            if (File.Exists(source))
                File.Copy(source, destination, overwrite: true);
        }

        // Ajudante = cópia do executável atual (código conhecido), fora da
        // pasta que será trocada.
        string helperExe = Path.Combine(HelperFolder, "ResetExplode-atualizador.exe");
        CopyNew(exePath, helperExe, overwrite: true);

        var journal = CreatePreparedJournal(
            exePath, newTemp, backup,
            AppUpdateService.CurrentVersion.ToString(3),
            staged.Release.VersionText, staged.Sha256,
            Guid.NewGuid().ToString("N"), Environment.ProcessId,
            DateTime.UtcNow);
        WriteJournal(journal);
        AppUpdateService.TryDelete(MarkerPath);

        var start = new ProcessStartInfo(helperExe, HelperArgument)
        {
            UseShellExecute = false,
            WorkingDirectory = HelperFolder,
        };
        using Process? helper = Process.Start(start);
        if (helper == null)
            throw new InvalidOperationException(
                "Não foi possível iniciar o atualizador; nada foi alterado.");
        AppLog.Info("atualizacao",
            $"Atualização preparada: v{journal.FromVersion} -> v{journal.ToVersion}; " +
            "ajudante lançado e o programa vai fechar para trocar.");
    }

    /// <summary>O que fazer quando o ajudante falha: reverter só faz
    /// sentido depois que a troca começou (backup antigo apagado e
    /// executável movido). Falha antes disso — trava, journal
    /// "trocando" — com .anterior de atualização já confirmada ainda
    /// no lugar, reverter restaurava uma versão ainda mais antiga
    /// (downgrade de duas versões). Trava ocupada é de outro ajudante:
    /// não tocar em nada nem reabrir por cima.</summary>
    internal enum HelperFailure { Revert, AbortAndRelaunch, LeaveToOtherHelper }

    internal static HelperFailure DecideHelperFailure(
        bool swapStarted, bool lockFailed) =>
        lockFailed ? HelperFailure.LeaveToOtherHelper
        : swapStarted ? HelperFailure.Revert
        : HelperFailure.AbortAndRelaunch;

    /// <summary>O que o ajudante faz ao entrar: elevado recusa sem
    /// tocar em nada (e sem nem ler o journal); sem journal acionável
    /// (ausente ou fora da fase "preparado") não há nada a fazer; só
    /// journal acionável sem elevação segue para a troca. A elevação
    /// vence mesmo com journal acionável. Puro (C-39 fatia 12).</summary>
    internal enum HelperEntry { Proceed, RefuseElevated, NothingToDo }

    internal static HelperEntry DecideHelperEntry(
        bool elevated, bool hasActionableJournal) =>
        elevated ? HelperEntry.RefuseElevated
        : !hasActionableJournal ? HelperEntry.NothingToDo
        : HelperEntry.Proceed;

    // ---------- ajudante (cópia do executável anterior) ----------

    /// <summary>
    /// Roda sem janela, com o token --aplicar-atualizacao. Devolve o
    /// código de saída: 0 confirmado, 2 revertido, 3 nada a fazer.
    /// </summary>
    internal static int RunHelper()
    {
        bool elevated = Privilege.IsElevated;
        // Elevado nem lê o journal: ReadJournal descarta journal fora
        // do formato, e o ajudante elevado não pode tocar em nada.
        Journal? journal = elevated ? null : ReadJournal();
        switch (DecideHelperEntry(elevated, HelperActsOn(journal)))
        {
            case HelperEntry.RefuseElevated:
                // O ajudante nunca roda elevado: journal mora em pasta
                // gravável pelo usuário e não pode virar
                // troca/execução como administrador.
                AppLog.Warn("atualizacao",
                    "Atualizador recusado em processo elevado; nada foi alterado.", null);
                return 3;
            case HelperEntry.NothingToDo:
                return 3;
        }
        // Proceed só existe com journal acionável (não nulo); a guarda
        // explicita isso para o compilador e para quem lê.
        if (journal == null) return 3;
        bool swapStarted = false;
        bool lockFailed = false;
        try
        {
            // Espera o app fechar de vez: mutex livre e nenhuma gravação
            // concorrente de configurações/histórico.
            if (!WaitForExit(journal.MainPid, TimeSpan.FromSeconds(30)))
            {
                // Trocar com a instância antiga viva só gera reversão por
                // cima de processo rodando: aborta com o journal intacto.
                AppLog.Warn("atualizacao",
                    "O programa não fechou a tempo; atualização adiada, nada foi alterado.", null);
                return 3;
            }

            // Trava ao lado do executável: outra sessão/usuário atualizando
            // o mesmo arquivo ao mesmo tempo é recusada aqui.
            string lockPath = HelperLockPath(journal.TargetExe);
            FileStream lockFile;
            try
            {
                lockFile = new FileStream(lockPath, FileMode.OpenOrCreate,
                    FileAccess.Write, FileShare.None);
            }
            catch (IOException)
            {
                lockFailed = true;
                throw;
            }
            using (lockFile)
            try
            {
                return SwapAndConfirm(journal, () => swapStarted = true);
            }
            finally
            {
                lockFile.Dispose();
                AppUpdateService.TryDelete(lockPath);
            }
        }
        catch (Exception ex)
        {
            switch (DecideHelperFailure(swapStarted, lockFailed))
            {
                case HelperFailure.LeaveToOtherHelper:
                    AppLog.Warn("atualizacao",
                        "Outra atualização já está em andamento; este ajudante não tocou em nada.", ex);
                    return 3;
                case HelperFailure.Revert:
                    AppLog.Error("atualizacao", "O atualizador falhou durante a troca.", ex);
                    return Revert(journal, launched: null);
                default:
                    // Nada foi trocado: limpa a preparação e reabre a
                    // versão atual, sem tocar no .anterior confirmado.
                    AppLog.Error("atualizacao",
                        "O atualizador falhou antes da troca; versão atual mantida.", ex);
                    AppUpdateService.TryDelete(journal.NewExeTemp);
                    AppUpdateService.TryDelete(JournalPath);
                    try
                    {
                        Process.Start(new ProcessStartInfo(journal.TargetExe)
                        {
                            UseShellExecute = false,
                            WorkingDirectory = Path.GetDirectoryName(journal.TargetExe)!,
                        })?.Dispose();
                    }
                    catch (Exception launchEx)
                    {
                        AppLog.Error("atualizacao",
                            "Não foi possível reabrir a versão atual.", launchEx);
                    }
                    return 3;
            }
        }
    }

    private static int SwapAndConfirm(Journal journal, Action onSwapStarted)
    {
        journal.Phase = "trocando";
        WriteJournal(journal);

        // Ponto de não retorno: a partir daqui o backup antigo sai e o
        // executável atual vira o backup — falha daqui em diante reverte.
        onSwapStarted();
        AppUpdateService.TryDelete(journal.BackupExe);
        MoveWithRetry(journal.TargetExe, journal.BackupExe);
        try
        {
            MoveWithRetry(journal.NewExeTemp, journal.TargetExe);
        }
        catch
        {
            // Sem executável no caminho é o pior estado: volta já.
            MoveWithRetry(journal.BackupExe, journal.TargetExe);
            throw;
        }
        if (!HashesMatch(AppUpdateService.Sha256OfFile(journal.TargetExe),
                journal.Sha256))
        {
            AppLog.Error("atualizacao",
                "Hash final divergiu após a troca; revertendo.", null);
            return Revert(journal, launched: null);
        }

        journal.Phase = "aguardando";
        WriteJournal(journal);
        AppUpdateService.TryDelete(MarkerPath);
        DateTime launchedAt = DateTime.UtcNow;
        Process? launched = Process.Start(new ProcessStartInfo(
            journal.TargetExe,
            UpdatedLaunchArgument(journal.ToVersion, journal.Nonce))
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(journal.TargetExe)!,
        });
        if (launched == null) return Revert(journal, launched: null);

        // Primeira abertura extrai bibliotecas e passa por antivírus:
        // prazo generoso, conferindo processo vivo e marcador exato.
        DateTime deadline = ConfirmationDeadline(launchedAt);
        while (DateTime.UtcNow < deadline)
        {
            ConfirmationStep step = DecideConfirmationStep(
                MarkerMatches(journal, launched.Id, launchedAt),
                launched.HasExited);
            if (step == ConfirmationStep.Confirmed)
            {
                journal.Phase = "confirmado";
                WriteJournal(journal);
                AppLog.Info("atualizacao",
                    $"Atualização confirmada: v{journal.ToVersion} abriu; " +
                    "backup da anterior mantido até a próxima abertura.");
                launched.Dispose();
                return 0;
            }
            if (step == ConfirmationStep.ProcessExited)
                break;
            Thread.Sleep(500);
        }
        AppLog.Error("atualizacao",
            "A versão nova não confirmou a abertura; revertendo.", null);
        return Revert(journal, launched);
    }

    private static int Revert(Journal journal, Process? launched)
    {
        try
        {
            if (launched != null &&
                RevertBlockedByRunningProcess(StopProcessForRevert(launched,
                    TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10))))
            {
                // Mover arquivos sob o processo vivo da versão que
                // falhou corromperia a restauração: adia sem tocar em
                // nada; o journal fica para a reconciliação seguinte.
                AppLog.Error("atualizacao",
                    "A versão nova continua rodando; reversão adiada sem mover arquivos.", null);
                return 2;
            }
            // Tira a versão que falhou do caminho (fica como .falhou para
            // diagnóstico, apagada na próxima abertura) e restaura a anterior.
            RevertFilePlan filePlan = DecideRevertFilePlan(
                File.Exists(journal.BackupExe), File.Exists(journal.TargetExe));
            if (filePlan == RevertFilePlan.MoveFailedThenRestore)
            {
                string failed = FailedExePath(journal.TargetExe,
                    Guid.NewGuid().ToString("N")[..8]);
                MoveWithRetry(journal.TargetExe, failed);
            }
            if (filePlan != RevertFilePlan.Nothing)
                MoveWithRetry(journal.BackupExe, journal.TargetExe);
            RestoreDataBackup(journal.FromVersion);
            journal.Phase = "revertido";
            WriteJournal(journal);
            Process.Start(new ProcessStartInfo(
                journal.TargetExe, RevertedLaunchArgument(journal.ToVersion))
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(journal.TargetExe)!,
            })?.Dispose();
            AppLog.Warn("atualizacao",
                $"Atualização para v{journal.ToVersion} revertida; " +
                $"v{journal.FromVersion} restaurada.", null);
            return 2;
        }
        catch (Exception ex)
        {
            // Último recurso documentado no LEIA-ME: renomear o .anterior
            // de volta à mão. O journal fica para a próxima abertura.
            AppLog.Error("atualizacao", "A reversão da atualização falhou.", ex);
            return 2;
        }
        finally { launched?.Dispose(); }
    }

    /// <summary>A restauração do backup de dados é bloqueada se
    /// qualquer pasta do caminho for link: pasta de dados, subpasta
    /// de atualização ou a própria pasta do backup — restaurar atrás
    /// de link traria arquivo do alvo por cima das configurações.
    /// Puro (C-39 fatia 6). Nota: o chamador agora avalia as três
    /// conferências sempre (antes havia curto-circuito no ||); são
    /// leituras sem efeito colateral e o resultado é idêntico.</summary>
    internal static bool DataRestoreBlockedByLink(
        bool dataFolderIsLink, bool updateFolderIsLink,
        bool backupFolderIsLink) =>
        dataFolderIsLink || updateFolderIsLink || backupFolderIsLink;

    /// <summary>Um arquivo do backup de dados volta na reversão?
    /// Só com fonte presente e destino fora de link: destino atrás de
    /// link escreveria no alvo, fora da pasta de dados, e fonte
    /// ausente não inventa arquivo. Puro (C-39 fatia 13). Nota: o
    /// chamador agora confere a existência da fonte sempre (antes só
    /// conferia com destino fora de link); é leitura sem efeito
    /// colateral e o resultado é idêntico.</summary>
    internal static bool DataFileShouldRestore(
        bool destinationIsLink, bool sourceExists) =>
        !destinationIsLink && sourceExists;

    private static void RestoreDataBackup(string fromVersion)
    {
        string dataBackup = Path.Combine(UpdateFolder,
            DataBackupFolderName(fromVersion));
        // Backup atrás de link traria arquivo do alvo por cima das
        // configurações; pasta de dados link idem no destino.
        if (DataRestoreBlockedByLink(AppSettings.FolderIsLink(),
                AppSettings.IsLink(UpdateFolder),
                AppSettings.IsLink(dataBackup)))
            return;
        foreach (string file in new[] { "settings.json", "history.json" })
        {
            string source = Path.Combine(dataBackup, file);
            string destination = Path.Combine(AppSettings.Folder, file);
            if (DataFileShouldRestore(AppSettings.IsLink(destination),
                    File.Exists(source)))
                File.Copy(source, destination, overwrite: true);
        }
    }

    // ---------- confirmação e limpeza (versão nova / aberturas seguintes) ----------

    /// <summary>
    /// A versão nova grava o marcador só depois da janela aberta e das
    /// configurações carregadas: processo que nasceu e caiu no construtor
    /// não conta como sucesso.
    /// </summary>
    internal static void WriteConfirmationMarker(string version, string nonce)
    {
        AppSettings.EnsureSubfolder("atualizacao");
        string temp = TempSiblingPath(MarkerPath, Guid.NewGuid().ToString("N")[..8]);
        File.WriteAllText(temp, ConfirmationMarkerText(
            nonce, Environment.ProcessId, version));
        File.Move(temp, MarkerPath, overwrite: true);
    }

    /// <summary>Texto exato do marcador de confirmação: nonce, pid
    /// (invariante) e versão, um por linha, com quebra final — o
    /// formato que MarkerTextMatches confere do outro lado. Puro
    /// (C-39 fatia 6).</summary>
    internal static string ConfirmationMarkerText(
        string nonce, int pid, string version) =>
        $"{nonce}\n{pid.ToString(System.Globalization.CultureInfo.InvariantCulture)}\n{version}\n";

    /// <summary>Argumento com que o ajudante lança a versão nova:
    /// prefixo, versão de destino, dois-pontos e nonce — o formato
    /// que a abertura da versão nova reconhece e confere contra o
    /// journal. Puro (C-39 fatia 9).</summary>
    internal static string UpdatedLaunchArgument(string toVersion, string nonce) =>
        UpdatedArgumentPrefix + toVersion + ":" + nonce;

    /// <summary>Argumento com que a reversão relança a versão
    /// anterior: prefixo e a versão que não entrou — a abertura
    /// reconhece e avisa a falha. Puro (C-39 fatia 9).</summary>
    internal static string RevertedLaunchArgument(string toVersion) =>
        RevertedArgumentPrefix + toVersion;

    /// <summary>Caminho da trava do ajudante: ao lado do executável
    /// alvo, com o sufixo ".atualizando" — outra sessão atualizando o
    /// mesmo arquivo é recusada por ela. Puro (C-39 fatia 9).</summary>
    internal static string HelperLockPath(string targetExe) =>
        targetExe + ".atualizando";

    /// <summary>Nome do backup do executável atual: o nome dele com
    /// ".anterior" — é o caminho que IsValidJournal exige ao lado do
    /// alvo e o resgate manual documentado. Puro (C-39 fatia 9).</summary>
    internal static string BackupExeName(string exeName) =>
        exeName + ".anterior";

    /// <summary>Nome do executável novo temporário ao lado do atual:
    /// ponto, nome, ".novo-" e o sufixo — o formato que
    /// IsValidJournal confere no journal. Puro (C-39 fatia 9).</summary>
    internal static string NewExeTempName(string exeName, string suffix) =>
        NewExeTempPrefix(exeName) + suffix;

    /// <summary>Prefixo do nome do executável novo temporário:
    /// ponto, nome e ".novo-" — é o começo que IsValidJournal
    /// exige no temporário citado pelo journal e o começo de
    /// NewExeTempName. Puro (C-39 fatia 15).</summary>
    internal static string NewExeTempPrefix(string exeName) =>
        "." + exeName + ".novo-";

    /// <summary>Padrão de busca das sobras de uma troca que falhou:
    /// o nome do executável com ".falhou-*" — casa exatamente os
    /// arquivos que FailedExePath grava ao lado do alvo, e só eles,
    /// na limpeza da reconciliação. Puro (C-39 fatia 15).</summary>
    internal static string FailedLeftoverPattern(string exeName) =>
        exeName + ".falhou-*";

    /// <summary>Caminho onde a versão que falhou fica para
    /// diagnóstico: o alvo com ".falhou-" e o sufixo — o padrão que a
    /// limpeza da reconciliação procura depois. Puro (C-39 fatia 9).</summary>
    internal static string FailedExePath(string targetExe, string suffix) =>
        targetExe + ".falhou-" + suffix;

    /// <summary>Nome do arquivo de prova de escrita do Preflight:
    /// prefixo fixo e o sufixo aleatório de 8 — criado e apagado na
    /// pasta do executável para provar escrita sem pedir
    /// administrador. Puro (C-39 fatia 10).</summary>
    internal static string ProbeFileName(string suffix) =>
        ".resetexplode-escrita-" + suffix;

    /// <summary>Caminho temporário irmão para escrita atômica:
    /// o caminho final mais ".tmp-" e o sufixo aleatório — usado
    /// pelo marcador de confirmação e pelo journal, que gravam no
    /// temporário e movem por cima do destino. Puro (C-39 fatia 10).</summary>
    internal static string TempSiblingPath(string path, string suffix) =>
        path + ".tmp-" + suffix;

    /// <summary>Nome da pasta do backup de dados de uma versão:
    /// "dados-" e a versão de origem — é onde a preparação guarda
    /// configurações/histórico antes da troca e onde a reversão
    /// procura para devolver. Puro (C-39 fatia 14).</summary>
    internal static string DataBackupFolderName(string fromVersion) =>
        "dados-" + fromVersion;

    /// <summary>Journal montado pela preparação, na fase inicial
    /// "preparado" e com exatamente os campos que a chamada recebeu:
    /// é o registro que o ajudante lê para trocar e que
    /// IsValidJournal confere do outro lado. Puro (C-39 fatia 14):
    /// montar aqui, sem arquivo nem processo, deixa a montagem sob
    /// teste direto — antes ela só existia inline na preparação,
    /// entre cópias de arquivo.</summary>
    internal static Journal CreatePreparedJournal(
        string targetExe, string newExeTemp, string backupExe,
        string fromVersion, string toVersion, string sha256,
        string nonce, int mainPid, DateTime createdUtc) => new()
        {
            Phase = "preparado",
            TargetExe = targetExe,
            NewExeTemp = newExeTemp,
            BackupExe = backupExe,
            FromVersion = fromVersion,
            ToVersion = toVersion,
            Sha256 = sha256,
            Nonce = nonce,
            MainPid = mainPid,
            CreatedUtc = createdUtc,
        };

    /// <summary>O ajudante só age sobre journal em "preparado": é a
    /// única fase em que a troca ainda não começou e o executável
    /// instalado está intacto. Journal ausente ou em qualquer outra
    /// fase (trocando/aguardando/confirmado/revertido) não é dele —
    /// quem trata é a reconciliação da abertura. Puro (C-39 fatia 4).</summary>
    internal static bool HelperActsOn(Journal? journal) =>
        journal != null && journal.Phase == "preparado";

    /// <summary>O marcador só vale se foi gravado nesta abertura da
    /// versão nova: escrita anterior ao lançamento (com tolerância de
    /// 2 s para a precisão do relógio do sistema de arquivos) é sinal
    /// de tentativa anterior e não confirma nada. Exatamente 2 s antes
    /// ainda conta como fresco. Puro (C-39 fatia 4).</summary>
    internal static bool MarkerIsFresh(DateTime markerWriteUtc, DateTime launchedAt) =>
        markerWriteUtc >= launchedAt.AddSeconds(-2);

    /// <summary>Prazo para a versão nova confirmar a abertura:
    /// 90 s após o lançamento — a primeira abertura extrai
    /// bibliotecas e passa por antivírus. No instante exato do
    /// prazo a espera já acabou (o laço confere "agora antes do
    /// prazo"). Puro (C-39 fatia 5).</summary>
    internal static DateTime ConfirmationDeadline(DateTime launchedAt) =>
        launchedAt.AddSeconds(90);

    /// <summary>Os hashes da troca conferem? Comparação exata,
    /// sensível à caixa (hash hexadecimal minúsculo é o formato
    /// gravado); nulo ou vazio de qualquer lado nunca confere —
    /// antes o chamador comparava com Equals direto e um hash
    /// ausente estouraria em vez de recusar (e dois vazios
    /// conferiam entre si). Usado na cópia preparada e no
    /// executável final já trocado. Puro (C-39 fatia 7).</summary>
    internal static bool HashesMatch(string? actual, string? expected) =>
        !string.IsNullOrEmpty(actual) && !string.IsNullOrEmpty(expected) &&
        string.Equals(actual, expected, StringComparison.Ordinal);

    internal enum ConfirmationStep { Confirmed, ProcessExited, KeepWaiting }

    /// <summary>Um passo da espera pela confirmação da versão nova:
    /// marcador exato confirma mesmo se o processo já tiver saído
    /// logo depois de gravar (o marcador é a prova, conferido
    /// primeiro); sem marcador, processo encerrado encerra a espera
    /// para reverter; vivo e sem marcador, segue esperando até o
    /// prazo. Puro (C-39 fatia 7). Nota: o chamador agora lê
    /// HasExited sempre (antes só lia sem marcador); é leitura sem
    /// efeito colateral e o resultado é idêntico.</summary>
    internal static ConfirmationStep DecideConfirmationStep(
        bool markerMatches, bool processExited) =>
        markerMatches ? ConfirmationStep.Confirmed
        : processExited ? ConfirmationStep.ProcessExited
        : ConfirmationStep.KeepWaiting;

    /// <summary>A reversão é bloqueada enquanto a versão que falhou
    /// continua rodando: mover arquivos sob processo vivo corromperia
    /// a restauração, então ela é adiada sem tocar em nada e o
    /// journal fica para a reconciliação seguinte. Processo parado
    /// libera a reversão. Puro (C-39 fatia 7).</summary>
    internal static bool RevertBlockedByRunningProcess(
        StopOutcome outcome) => outcome == StopOutcome.StillRunning;

    internal enum RevertFilePlan { Nothing, RestoreOnly, MoveFailedThenRestore }

    /// <summary>Plano de arquivos da reversão: sem backup da anterior,
    /// nada se move (a versão que falhou fica onde está e o journal
    /// fica para a reconciliação); com backup e executável no caminho,
    /// a versão que falhou sai primeiro como ".falhou" e só então o
    /// backup volta; com backup e caminho livre, o backup volta direto.
    /// Puro (C-39 fatia 13). Nota: o chamador agora lê a existência do
    /// executável alvo sempre (antes só lia com backup presente); são
    /// leituras sem efeito colateral e o resultado é idêntico.</summary>
    internal static RevertFilePlan DecideRevertFilePlan(
        bool backupExists, bool targetExists) =>
        !backupExists ? RevertFilePlan.Nothing
        : targetExists ? RevertFilePlan.MoveFailedThenRestore
        : RevertFilePlan.RestoreOnly;

    private static bool MarkerMatches(Journal journal, int pid, DateTime launchedAt)
    {
        try
        {
            if (!File.Exists(MarkerPath)) return false;
            if (!MarkerIsFresh(File.GetLastWriteTimeUtc(MarkerPath), launchedAt))
                return false;
            // Teto de leitura: marcador legítimo tem 3 linhas curtas;
            // arquivo gigante/adulterado na pasta gravável era relido
            // inteiro a cada 500 ms por até 90 s neste laço, prendendo
            // o ajudante e adiando a reversão.
            return MarkerTextMatches(
                LocalFiles.ReadTextCapped(MarkerPath, 4_096), journal, pid);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidDataException)
        {
            // Chamado em laço por até 90 s: WarnOnce, senão a reversão
            // acontecia sem registrar que o marcador era ilegível.
            AppLog.WarnOnce("atualizacao",
                "Marcador de confirmação da atualização ilegível; aguardando.", ex);
            return false;
        }
    }

    /// <summary>Conteúdo do marcador: nonce, pid (invariante) e versão
    /// de destino exatos nas três primeiras linhas — o que
    /// WriteConfirmationMarker grava. A idade do arquivo é conferida
    /// pelo chamador antes da leitura. Puro (C-39).</summary>
    internal static bool MarkerTextMatches(string text, Journal journal, int pid)
    {
        string[] lines = text.Split('\n', StringSplitOptions.TrimEntries);
        return lines.Length >= 3 &&
               lines[0].Equals(journal.Nonce, StringComparison.Ordinal) &&
               lines[1].Equals(pid.ToString(
                   System.Globalization.CultureInfo.InvariantCulture),
                   StringComparison.Ordinal) &&
               lines[2].Equals(journal.ToVersion, StringComparison.Ordinal);
    }

    /// <summary>
    /// Reconciliação em toda abertura normal: atualização confirmada e
    /// esta já é uma abertura seguinte bem-sucedida → backup e resíduos
    /// saem. Journal velho de preparação que nunca trocou também limpa.
    /// Nunca apaga backup de atualização ainda não confirmada.
    /// </summary>
    internal static void ReconcileOnStartup(bool justUpdated)
    {
        Journal? journal = ReadJournal();
        if (journal == null) return;
        // Limpeza só toca arquivos ao lado DESTE executável: journal
        // apontando para outra pasta (adulterado ou de instalação
        // movida) não apaga nada, nem em abertura elevada.
        if (!JournalTargetsThisExe(journal.TargetExe, Environment.ProcessPath))
            return;
        string current = AppUpdateService.CurrentVersion.ToString(3);
        ReconcileAction action = DecideReconcile(journal, current, justUpdated,
            DateTime.UtcNow);
        try
        {
            // O plano é decisão pura (DecideReconcileCleanup); aqui só
            // se executa item a item, na ordem do plano. Na preparação
            // abandonada o executável instalado nunca foi tocado —
            // por isso o plano dela não tem backup nem marcador.
            foreach (ReconcileCleanupItem item in DecideReconcileCleanup(action))
            {
                switch (item)
                {
                    case ReconcileCleanupItem.BackupExe:
                        AppUpdateService.TryDelete(journal.BackupExe);
                        break;
                    case ReconcileCleanupItem.NewExeTemp:
                        AppUpdateService.TryDelete(journal.NewExeTemp);
                        break;
                    case ReconcileCleanupItem.FailedLeftovers:
                        CleanFailedLeftovers(journal.TargetExe);
                        break;
                    case ReconcileCleanupItem.JournalFile:
                        AppUpdateService.TryDelete(JournalPath);
                        break;
                    case ReconcileCleanupItem.MarkerFile:
                        AppUpdateService.TryDelete(MarkerPath);
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("atualizacao", "Limpeza pós-atualização incompleta.", ex);
        }
    }

    /// <summary>A limpeza da reconciliação só toca arquivos ao lado
    /// DESTE executável: journal apontando para outra pasta
    /// (adulterado ou de instalação movida) não apaga nada. A
    /// comparação ignora caixa, como o caminho do Windows. Puro
    /// (C-39 fatia 6).</summary>
    internal static bool JournalTargetsThisExe(
        string? journalTarget, string? currentExePath) =>
        !string.IsNullOrEmpty(journalTarget) &&
        !string.IsNullOrEmpty(currentExePath) &&
        string.Equals(journalTarget, currentExePath,
            StringComparison.OrdinalIgnoreCase);

    internal enum ReconcileAction
    { None, CleanConfirmed, CleanReverted, CleanStalePrepared }

    /// <summary>O que a reconciliação pode limpar nesta abertura:
    /// confirmado só com a versão atual igual ao destino e fora da
    /// abertura recém-atualizada; revertido idem com a origem;
    /// preparado abandonado só com mais de 1 hora. Trocando/aguardando
    /// nunca limpam: o backup de uma atualização ainda não confirmada
    /// é intocável. Puro (C-39).</summary>
    internal static ReconcileAction DecideReconcile(
        Journal journal, string currentVersion, bool justUpdated, DateTime utcNow) =>
        journal.Phase == "confirmado" &&
        currentVersion.Equals(journal.ToVersion, StringComparison.Ordinal) &&
        !justUpdated ? ReconcileAction.CleanConfirmed
        : journal.Phase == "revertido" &&
          currentVersion.Equals(journal.FromVersion, StringComparison.Ordinal) &&
          !justUpdated ? ReconcileAction.CleanReverted
        : journal.Phase == "preparado" &&
          utcNow - journal.CreatedUtc > TimeSpan.FromHours(1)
            ? ReconcileAction.CleanStalePrepared
        : ReconcileAction.None;

    internal enum ReconcileCleanupItem
    { BackupExe, NewExeTemp, FailedLeftovers, JournalFile, MarkerFile }

    /// <summary>Arquivos que cada ação da reconciliação apaga, na
    /// ordem exata em que ReconcileOnStartup apaga. Preparação
    /// abandonada nunca apaga backup nem marcador: o executável
    /// instalado nunca foi tocado. Puro (C-39 fatia 16).</summary>
    internal static IReadOnlyList<ReconcileCleanupItem> DecideReconcileCleanup(
        ReconcileAction action) => action switch
    {
        ReconcileAction.CleanConfirmed => new[]
        {
            ReconcileCleanupItem.BackupExe, ReconcileCleanupItem.NewExeTemp,
            ReconcileCleanupItem.FailedLeftovers, ReconcileCleanupItem.JournalFile,
            ReconcileCleanupItem.MarkerFile,
        },
        ReconcileAction.CleanReverted => new[]
        {
            ReconcileCleanupItem.FailedLeftovers, ReconcileCleanupItem.NewExeTemp,
            ReconcileCleanupItem.JournalFile, ReconcileCleanupItem.MarkerFile,
        },
        ReconcileAction.CleanStalePrepared => new[]
        {
            ReconcileCleanupItem.NewExeTemp, ReconcileCleanupItem.JournalFile,
        },
        _ => Array.Empty<ReconcileCleanupItem>(),
    };

    /// <summary>Teto de sobras ".falhou-*" examinadas por limpeza
    /// (pasta do executável; o normal é zero ou uma).</summary>
    internal const int MaxLeftoverScan = 1_000;

    private static void CleanFailedLeftovers(string targetExe) =>
        CleanFailedLeftoversIn(Path.GetDirectoryName(targetExe)!,
            FailedLeftoverPattern(Path.GetFileName(targetExe)), MaxLeftoverScan);

    internal static int CleanFailedLeftoversIn(
        string dir, string pattern, int maxScan)
    {
        // GetFiles materializava todas as sobras sem teto na
        // abertura. Aqui apaga só o lote examinado (padrão exato do
        // próprio executável, seguro) e o resto sai na próxima
        // abertura; nunca prende enumerando arquivo plantado.
        var files = AppInstaller.TakeCapped(
            Directory.EnumerateFiles(dir, pattern),
            maxScan, out bool truncated);
        if (truncated)
            AppLog.WarnOnce("atualizacao",
                "Sobras de atualização demais; limpeza continua na próxima abertura.");
        foreach (string file in files)
            AppUpdateService.TryDelete(file);
        return files.Count;
    }

    // ---------- utilidades ----------

    internal static Journal? ReadJournal()
    {
        try
        {
            if (!File.Exists(JournalPath)) return null;
            // Teto de leitura: journal legítimo tem poucos campos
            // curtos; sem teto, arquivo gigante na pasta gravável era
            // alocado inteiro em toda abertura (inclusive elevada)
            // antes de qualquer validação de formato.
            Journal? journal = JsonSerializer.Deserialize<Journal>(
                LocalFiles.ReadTextCapped(JournalPath, 64_000));
            if (!IsValidJournal(journal))
            {
                // Journal fora do formato que a preparação grava é
                // descartado sem tocar em nenhum caminho que ele cite:
                // ele mora em pasta gravável pelo usuário e a limpeza
                // roda também em abertura elevada.
                JournalReadFailure failure = JournalReadFailure.InvalidFormat;
                AppLog.Warn("atualizacao",
                    JournalReadFailureLogText(failure), null);
                if (JournalReadFailureDiscardsFile(failure))
                    AppUpdateService.TryDelete(JournalPath);
                return null;
            }
            return journal;
        }
        catch (InvalidDataException ex)
        {
            // Grande demais para ser journal legítimo: descarta como o
            // formato inválido, senão toda abertura relê e avisa de novo.
            JournalReadFailure failure = ClassifyJournalReadFailure(ex);
            AppLog.Warn("atualizacao",
                JournalReadFailureLogText(failure), ex);
            if (JournalReadFailureDiscardsFile(failure))
                AppUpdateService.TryDelete(JournalPath);
            return null;
        }
        catch (Exception ex) when (ex is IOException or JsonException
                                       or UnauthorizedAccessException)
        {
            AppLog.Warn("atualizacao",
                JournalReadFailureLogText(ClassifyJournalReadFailure(ex)), ex);
            return null;
        }
    }

    /// <summary>Classe da falha de leitura do journal: formato fora
    /// do esperado e arquivo grande demais são descartados (senão toda
    /// abertura relê e avisa de novo); journal apenas ilegível no
    /// momento (arquivo em uso, JSON quebrado, sem permissão) é
    /// mantido — a falha pode ser passageira e apagar perderia a
    /// única pista da troca em andamento. Puro (C-39 fatia 17).</summary>
    internal enum JournalReadFailure
    {
        InvalidFormat, TooLarge, Unreadable,
    }

    /// <summary>Classifica a exceção da leitura do journal: o teto
    /// de leitura estourado (InvalidDataException do ReadTextCapped)
    /// é TooLarge; erro de arquivo, de JSON ou de permissão é
    /// Unreadable. Puro (C-39 fatia 17).</summary>
    internal static JournalReadFailure ClassifyJournalReadFailure(Exception ex) =>
        ex is InvalidDataException ? JournalReadFailure.TooLarge
        : JournalReadFailure.Unreadable;

    /// <summary>A falha manda apagar o arquivo do journal? Só
    /// formato inválido e grande demais — ilegível, nunca. Puro
    /// (C-39 fatia 17).</summary>
    internal static bool JournalReadFailureDiscardsFile(
        JournalReadFailure failure) =>
        failure is JournalReadFailure.InvalidFormat
            or JournalReadFailure.TooLarge;

    /// <summary>Texto exato do aviso de cada classe de falha, como
    /// sempre foi gravado no registro. Puro (C-39 fatia 17).</summary>
    internal static string JournalReadFailureLogText(
        JournalReadFailure failure) => failure switch
    {
        JournalReadFailure.InvalidFormat =>
            "Journal de atualização fora do formato esperado; descartado.",
        JournalReadFailure.TooLarge =>
            "Journal de atualização grande demais; descartado.",
        _ => "Journal de atualização ilegível.",
    };

    /// <summary>
    /// Formato fechado do journal: só o que PrepareAndLaunchHelper
    /// grava é aceito. Caminhos derivados do executável alvo
    /// (backup ".anterior", temporário ".novo-&lt;8 hex&gt;" na mesma
    /// pasta), versões estritas de três componentes com destino maior
    /// que a origem, hash e nonce hexadecimais exatos. Puro para teste.
    /// </summary>
    internal static bool IsValidJournal(Journal? journal)
    {
        if (journal == null) return false;
        if (journal.Phase is not ("preparado" or "trocando" or "aguardando"
                or "confirmado" or "revertido")) return false;
        if (journal.MainPid <= 0) return false;
        if (!IsStrictVersion(journal.FromVersion, out Version from) ||
            !IsStrictVersion(journal.ToVersion, out Version to) ||
            to <= from) return false;
        if (!IsLowerHex(journal.Sha256, 64) ||
            !IsLowerHex(journal.Nonce, 32)) return false;
        string target = journal.TargetExe ?? "";
        if (!Path.IsPathFullyQualified(target) ||
            target.StartsWith(@"\\", StringComparison.Ordinal) ||
            !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;
        string? dir = Path.GetDirectoryName(target);
        string name = Path.GetFileName(target);
        if (string.IsNullOrEmpty(dir) || name.Length <= 4) return false;
        if (!string.Equals(journal.BackupExe, target + ".anterior",
                StringComparison.OrdinalIgnoreCase)) return false;
        string tempName = Path.GetFileName(journal.NewExeTemp ?? "");
        string tempPrefix = NewExeTempPrefix(name);
        if (!string.Equals(Path.GetDirectoryName(journal.NewExeTemp ?? ""), dir,
                StringComparison.OrdinalIgnoreCase) ||
            !tempName.StartsWith(tempPrefix, StringComparison.OrdinalIgnoreCase) ||
            !IsLowerHex(tempName[tempPrefix.Length..], 8)) return false;
        return journal.CreatedUtc != default &&
               journal.CreatedUtc.Kind == DateTimeKind.Utc;
    }

    /// <summary>Versão estrita de três componentes, sem zero à
    /// esquerda, sem sinal e com no máximo 9 dígitos por componente:
    /// é o formato que a preparação grava nas versões do journal.
    /// Na recusa, devolve 0.0.0. Puro (C-39 fatia 8).</summary>
    internal static bool IsStrictVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrEmpty(text)) return false;
        string[] parts = text.Split('.');
        if (parts.Length != 3) return false;
        var numbers = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (parts[i].Length == 0 || parts[i].Length > 9 ||
                (parts[i].Length > 1 && parts[i][0] == '0') ||
                !int.TryParse(parts[i],
                    System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out numbers[i])) return false;
        }
        version = new Version(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    /// <summary>Hexadecimal minúsculo de comprimento exato: é o
    /// formato do hash (64) e do nonce (32) do journal e do sufixo
    /// do temporário (8). Maiúscula, outro comprimento ou qualquer
    /// caractere fora de 0-9/a-f recusa. Puro (C-39 fatia 8).</summary>
    internal static bool IsLowerHex(string? text, int length)
    {
        if (text == null || text.Length != length) return false;
        foreach (char c in text)
            if (c is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
                return false;
        return true;
    }

    private static void WriteJournal(Journal journal)
    {
        AppSettings.EnsureSubfolder("atualizacao");
        string temp = TempSiblingPath(JournalPath, Guid.NewGuid().ToString("N")[..8]);
        File.WriteAllText(temp, JsonSerializer.Serialize(journal));
        using (var fs = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite))
            fs.Flush(flushToDisk: true);
        File.Move(temp, JournalPath, overwrite: true);
    }

    private static void CopyNew(string source, string destination,
        bool overwrite = false)
    {
        if (overwrite && File.Exists(destination)) File.Delete(destination);
        using FileStream src = File.OpenRead(source);
        using var dst = new FileStream(destination, FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 81920);
        src.CopyTo(dst);
        dst.Flush(flushToDisk: true);
    }

    private static void MoveWithRetry(string source, string destination)
    {
        // Antivírus/pasta sincronizada pode travar por instantes o arquivo
        // recém-escrito: retry curto antes de desistir.
        for (int attempt = 0; ; attempt++)
        {
            try { File.Move(source, destination); return; }
            catch (Exception ex) when (ShouldRetryMove(ex, attempt))
            {
                Thread.Sleep(500);
            }
        }
    }

    // Teto vale para os dois tipos: sem parênteses, "IOException or
    // UnauthorizedAccessException && attempt < 10" ligava o teto só ao
    // segundo e IOException repetia para sempre.
    internal static bool ShouldRetryMove(Exception ex, int attempt) =>
        attempt < 10 && ex is IOException or UnauthorizedAccessException;

    internal enum StopOutcome { Stopped, StillRunning }

    /// <summary>Para o processo da versão nova antes da reversão, sem
    /// deixar a corrida virar aborto: se ele sair sozinho entre a
    /// espera graciosa e o Kill, o Kill lança InvalidOperationException
    /// — isso é o estado desejado, não falha (C-3; mesmo padrão do
    /// KillConfirmed do ExternalProcess). E a espera pós-Kill é
    /// conferida: quem continua vivo devolve StillRunning e a
    /// reversão não move arquivo nenhum sob processo rodando.</summary>
    internal static StopOutcome StopProcessForRevert(
        Process process, TimeSpan grace, TimeSpan killWait)
    {
        bool exited;
        try
        {
            if (process.HasExited) return StopOutcome.Stopped;
            try { process.CloseMainWindow(); }
            catch (InvalidOperationException) { return StopOutcome.Stopped; }
            exited = process.WaitForExit(
                (int)Math.Max(0, grace.TotalMilliseconds));
        }
        catch (InvalidOperationException) { return StopOutcome.Stopped; }
        if (exited) return StopOutcome.Stopped;
        try { process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException)
        {
            // Saiu sozinho entre a espera e o Kill: estado desejado.
            return StopOutcome.Stopped;
        }
        try
        {
            return process.WaitForExit(
                (int)Math.Max(0, killWait.TotalMilliseconds))
                ? StopOutcome.Stopped : StopOutcome.StillRunning;
        }
        catch (InvalidOperationException) { return StopOutcome.Stopped; }
    }

    private static bool WaitForExit(int pid, TimeSpan timeout)
    {
        try
        {
            using Process process = Process.GetProcessById(pid);
            return process.WaitForExit((int)timeout.TotalMilliseconds);
        }
        catch (ArgumentException)
        {
            // Já saiu: é o estado esperado.
            return true;
        }
    }
}








