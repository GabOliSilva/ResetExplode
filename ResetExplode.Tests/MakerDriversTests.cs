using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// RESET MAKER: catálogo de chips USB-seriais, reconhecimento por VID e
/// diagnóstico pelos códigos de problema do Gerenciador de Dispositivos.
/// Não enumera dispositivos nem instala driver algum.
/// </summary>
public sealed class MakerDriversTests
{
    [Fact]
    public void Chips_VidsUnicosEntreFamilias()
    {
        var vids = MakerDrivers.Chips.SelectMany(c => c.Vids).ToArray();
        Assert.Equal(vids.Length, vids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(vids, v => Assert.Equal(4, v.Length));
    }

    [Fact]
    public void Chips_InfsProvidersEUrlOficial()
    {
        Assert.All(MakerDrivers.Chips, chip =>
        {
            Assert.False(string.IsNullOrWhiteSpace(chip.Name));
            Assert.NotEmpty(chip.Infs);
            Assert.All(chip.Infs, inf => Assert.EndsWith(".inf", inf, StringComparison.OrdinalIgnoreCase));
            Assert.NotEmpty(chip.Providers);
            Assert.StartsWith("https://", chip.OfficialUrl);
        });
    }

    [Theory]
    [InlineData("1A86", "CH340/CH341")]
    [InlineData("1a86", "CH340/CH341")]
    [InlineData(" 10C4 ", "CP210x")]
    [InlineData("0403", "FTDI")]
    [InlineData("067B", "Prolific PL2303")]
    [InlineData("2341", "Arduino")]
    [InlineData("2A03", "Arduino")]
    public void ChipByVid_ReconheceFamilias(string vid, string name) =>
        Assert.Equal(name, MakerDrivers.ChipByVid(vid)?.Name);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("FFFF")]
    [InlineData("303A")] // Espressif: conhecido no USB, mas sem driver serial no catálogo
    public void ChipByVid_DesconhecidoRetornaNulo(string? vid) =>
        Assert.Null(MakerDrivers.ChipByVid(vid));

    private static UsbDevice Device(uint? problem, string? port = "COM3", string? pid = "7523") =>
        new() { Name = "USB-SERIAL", Port = port, Problem = problem, Pid = pid, Vid = "1A86" };

    [Fact]
    public void Diagnose_SemProblemaFuncionando()
    {
        var chip = MakerDrivers.ChipByVid("1A86")!;
        var (ok, verdict, advice) = MakerDrivers.Diagnose(Device(null), chip);
        Assert.True(ok);
        Assert.Equal("Funcionando na COM3", verdict);
        Assert.Equal("", advice);

        var semPorta = MakerDrivers.Diagnose(Device(null, port: null), chip);
        Assert.True(semPorta.Ok);
        Assert.Equal("Funcionando", semPorta.Verdict);
    }

    [Theory]
    [InlineData(28u, "Sem driver (código 28)")]
    [InlineData(10u, "O dispositivo não inicia (código 10)")]
    [InlineData(43u, "O Windows parou o dispositivo (código 43)")]
    [InlineData(22u, "Dispositivo desativado (código 22)")]
    [InlineData(99u, "Problema no driver (código 99)")]
    public void Diagnose_CodigosConhecidos(uint problem, string verdict)
    {
        var chip = MakerDrivers.ChipByVid("1A86")!;
        var result = MakerDrivers.Diagnose(Device(problem), chip);
        Assert.False(result.Ok);
        Assert.Equal(verdict, result.Verdict);
        Assert.False(string.IsNullOrWhiteSpace(result.Advice));
    }

    [Fact]
    public void Diagnose_FtdiPidZeroEhFalsificadoTravado()
    {
        var chip = MakerDrivers.ChipByVid("0403")!;
        var result = MakerDrivers.Diagnose(Device(null, pid: "0000"), chip);
        Assert.False(result.Ok);
        Assert.Contains("falsificado", result.Verdict);
    }

    [Fact]
    public void Linhas_FormatacaoDeEstadoEDetalhe()
    {
        var chip = MakerDrivers.ChipByVid("1A86")!;
        var row = new SerialDeviceRow
        {
            Device = new UsbDevice { Name = "CH340", Port = "COM5", Vid = "1A86", Pid = "7523" },
            Chip = chip, Ok = true,
        };
        Assert.Equal("FUNCIONANDO", row.State);
        Assert.Equal("COM5 · CH340/CH341 · VID 1A86 PID 7523", row.Detail);

        var bundled = new BundledDriver { Chip = chip, Version = "3.9", Date = "2024", Files = "4 arquivos", Installed = true };
        Assert.Equal("CH340/CH341 · versão 3.9", bundled.Title);
        Assert.Equal("JÁ INSTALADO", bundled.State);

        var package = new SerialDriverPackage
        {
            Chip = chip, Provider = "wch.cn", Version = "3.9",
            OriginalName = "ch341ser.inf", PublishedName = "oem12.inf", Date = "01/01/2024", InUse = true,
        };
        // Emenda declarada da MF-PILULA-EM-USO (#36 da S12): o "em uso"
        // saiu do texto do Detail e virou pilula visual ligada ao bool
        // InUse (template dos pacotes); o Detail fica so com a identidade.
        Assert.Equal("ch341ser.inf → oem12.inf · 01/01/2024", package.Detail);
        Assert.True(package.InUse);
        Assert.DoesNotContain("EM USO", package.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CanceladoAntes_NaoRodaPnputilNemCriaBackup()
    {
        // Token já cancelado: cada fluxo para na primeira checagem, sem
        // processo externo e sem pasta de backup criada.
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var chip = MakerDrivers.Chips[0];
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MakerDrivers.ReinstallAsync(Device(28), cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MakerDrivers.RemovePackageAsync(
                new SerialDriverPackage { Chip = chip }, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MakerDrivers.InstallBundledAsync(chip, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MakerDrivers.RestoreBackupsAsync(cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MakerDrivers.DriverPackagesAsync(
                Array.Empty<SerialDeviceRow>(), cts.Token));
    }

    [Theory]
    [InlineData("oem12.inf", true)]
    [InlineData("OEM0.INF", true)]
    [InlineData("oem12.inf /force", false)]
    [InlineData("oem.inf", false)]
    [InlineData("../oem12.inf", false)]
    [InlineData("ch341ser.inf", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPublishedName_SoOemNumerico(string? nome, bool esperado) =>
        Assert.Equal(esperado, MakerDrivers.IsPublishedName(nome));

    [Theory]
    [InlineData("2.12.36.20", "2.12.36.20")]
    [InlineData(@"1\..\..\y", "1-.-.-y")]
    [InlineData("..", "sem-versao")]
    [InlineData("", "sem-versao")]
    [InlineData(null, "sem-versao")]
    public void SafeFolderSegment_NuncaEscapaDaPasta(string? valor, string esperado) =>
        Assert.Equal(esperado, MakerDrivers.SafeFolderSegment(valor));

    [Fact]
    public async Task RemovePackage_NomeInvalidoNaoRemoveNada()
    {
        var pacote = new SerialDriverPackage
        {
            PublishedName = "oem12.inf /uninstall /force",
            OriginalName = "ch341ser.inf",
            Version = "1.0",
            Chip = MakerDrivers.Chips[0],
        };
        string resultado = await MakerDrivers.RemovePackageAsync(pacote, CancellationToken.None);
        Assert.Contains("nada foi removido", resultado);
    }

    [Theory]
    [InlineData(0, 0, "detectou o dispositivo de novo")]
    [InlineData(3010, 0, "Reinicie o PC")]
    [InlineData(0, 5, "redetecção falhou")]
    [InlineData(5, 0, "não conseguiu remover")]
    public void ReinstallVerdict_RemocaoERedetecaoSeparadas(int remove, int scan, string trecho) =>
        Assert.Contains(trecho, MakerDrivers.ReinstallVerdict(remove, scan, "erro"));

    [Fact]
    public void ReinstallVerdict_ScanFalhoNaoAfirmaRedeteccao() =>
        Assert.DoesNotContain("detectou de novo", MakerDrivers.ReinstallVerdict(0, 5, ""));

    [Theory]
    [InlineData(0, 0, "removido (backup em")]
    [InlineData(3010, 0, "Reinicie o PC")]
    [InlineData(0, 5, "redetecção falhou")]
    [InlineData(5, 0, "Não foi possível remover")]
    public void RemoveVerdict_Codigos(int delete, int scan, string trecho) =>
        Assert.Contains(trecho, MakerDrivers.RemoveVerdict(delete, scan, "CH340", "pasta", "erro"));

    [Theory]
    [InlineData(0, "Drivers restaurados.")]
    [InlineData(3010, "Reinicie o PC")]
    [InlineData(259, "serão usados quando a placa for conectada")]
    [InlineData(5, "Falhou: erro")]
    public void RestoreVerdict_Codigos(int code, string trecho) =>
        Assert.Contains(trecho, MakerDrivers.RestoreVerdict(code, "erro"));

    [Fact]
    public void HasExportedInf_PastaVaziaNaoEhBackup()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(MakerDrivers.HasExportedInf(dir));
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            Assert.False(MakerDrivers.HasExportedInf(dir));
            File.WriteAllText(Path.Combine(dir, "sub", "driver.inf"), "[Version]");
            Assert.True(MakerDrivers.HasExportedInf(dir));
            File.Delete(Path.Combine(dir, "sub", "driver.inf"));
            string fundo = Path.Combine(dir, "a", "b", "c", "d");
            Directory.CreateDirectory(fundo);
            File.WriteAllText(Path.Combine(fundo, "driver.inf"), "[Version]");
            Assert.False(MakerDrivers.HasExportedInf(dir));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void RestoreCandidate_SoBackupComCarimboEInfConhecido()
    {
        string root = Path.Combine(Path.GetTempPath(), "DriversSeriais");
        Assert.True(MakerDrivers.IsRestoreCandidate(root,
            Path.Combine(root, "20261214-120000-ch341ser-3.5", "ch341ser.inf")));
        Assert.True(MakerDrivers.IsRestoreCandidate(root,
            Path.Combine(root, "20261214-120000-ftdibus-2.12", "amd64", "ftdibus.inf")));
        // Plantados fora do padrão nunca entram na restauração elevada.
        Assert.False(MakerDrivers.IsRestoreCandidate(root,
            Path.Combine(root, "qualquer", "ch341ser.inf")));
        Assert.False(MakerDrivers.IsRestoreCandidate(root,
            Path.Combine(root, "20261214-120000-x-1", "driver-desconhecido.inf")));
        Assert.False(MakerDrivers.IsRestoreCandidate(root,
            Path.Combine(root, "ch341ser.inf")));
        Assert.False(MakerDrivers.IsRestoreCandidate(root,
            Path.Combine(root, "20261214-120000-x-1", "a", "b", "ch341ser.inf")));
    }

    [Fact]
    public void RestoreCandidates_TetoZeroENegativoNaoVarrem()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string backup = Path.Combine(dir, "20261214-120000-ch341ser-3.5");
            Directory.CreateDirectory(backup);
            File.WriteAllText(Path.Combine(backup, "ch341ser.inf"), "[Version]");
            Assert.Empty(MakerDrivers.RestoreCandidates(dir, 0));
            Assert.Empty(MakerDrivers.RestoreCandidates(dir, -1));
            // Sem manifesto e sem .cat assinado, nome/estrutura não bastam.
            Assert.Empty(MakerDrivers.RestoreCandidates(dir, 10));
            string sub = Path.Combine(dir, "20261214-120000-ftdibus-2.12", "amd64");
            Directory.CreateDirectory(sub);
            File.WriteAllText(Path.Combine(sub, "ftdibus.inf"), "[Version]");
            Assert.Empty(MakerDrivers.RestoreCandidates(dir, 10));
            // Teto de varredura para antes de examinar tudo.
            Assert.True(MakerDrivers.RestoreCandidates(dir, 1).Count <= 1);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void CatSignerAllowed_SoFabricanteDoChipOuMicrosoft()
    {
        var ch340 = MakerDrivers.ChipForInf("ch341ser.inf")!;
        Assert.True(MakerDrivers.CatSignerAllowed(ch340,
            "CN=Nanjing Qinheng Microelectronics Co., O=Nanjing Qinheng Microelectronics Co."));
        Assert.True(MakerDrivers.CatSignerAllowed(ch340,
            "CN=Microsoft Windows Hardware Compatibility Publisher, O=Microsoft Corporation"));
        Assert.False(MakerDrivers.CatSignerAllowed(ch340,
            "CN=FTDI Ltd, O=FTDI Ltd"));
        Assert.False(MakerDrivers.CatSignerAllowed(ch340,
            "CN=Nanjing Qinheng Microelectronics Fans LLC"));
        Assert.False(MakerDrivers.CatSignerAllowed(ch340, ""));
        Assert.False(MakerDrivers.CatSignerAllowed(ch340, null));
        var ftdi = MakerDrivers.ChipForInf("ftdibus.inf")!;
        Assert.True(MakerDrivers.CatSignerAllowed(ftdi,
            "CN=Future Technology Devices International Limited"));
        Assert.Null(MakerDrivers.ChipForInf("desconhecido.inf"));
        Assert.Null(MakerDrivers.ChipForInf(null));
    }

    [Fact]
    public void Embutido_SemCatVerificadoBarraInstalacao()
    {
        // C-27: a régua pura que InstallBundledAsync aplica antes do
        // pnputil — qualquer .inf sem .cat conferido barra o pacote.
        var infs = new[] { "ch341ser.inf", "ftdibus.inf", "silabser.inf" };
        Assert.Empty(MakerDrivers.BundledInfsWithoutVerifiedCat(
            infs, _ => true));
        Assert.Equal(new[] { "ftdibus.inf" },
            MakerDrivers.BundledInfsWithoutVerifiedCat(
                infs, p => p != "ftdibus.inf"));
        Assert.Equal(infs, MakerDrivers.BundledInfsWithoutVerifiedCat(
            infs, _ => false));
        Assert.Empty(MakerDrivers.BundledInfsWithoutVerifiedCat(
            Array.Empty<string>(), _ => false));
    }

    [Fact]
    public void ManifestoBackup_ConfereAdulteradoNaoRestaura()
    {
        string root = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        string backup = Path.Combine(root, "20261216-120000-ch341ser-3.5");
        try
        {
            Directory.CreateDirectory(Path.Combine(backup, "amd64"));
            File.WriteAllText(Path.Combine(backup, "ch341ser.inf"), "[Version]");
            File.WriteAllBytes(Path.Combine(backup, "amd64", "ch341ser.sys"), new byte[] { 1, 2, 3 });
            // Sem manifesto: estado null e restauração recusada.
            Assert.Null(MakerDrivers.VerifyBackupManifest(backup));
            Assert.Empty(MakerDrivers.RestoreCandidates(root, 10));
            MakerDrivers.WriteBackupManifest(backup);
            Assert.True(MakerDrivers.VerifyBackupManifest(backup));
            // Manifesto sozinho não basta: falta .cat assinado do fabricante.
            Assert.Empty(MakerDrivers.RestoreCandidates(root, 10));
            File.WriteAllText(Path.Combine(backup, "ch341ser.cat"), "falso");
            MakerDrivers.WriteBackupManifest(backup);
            Assert.Empty(MakerDrivers.RestoreCandidates(root, 10));
            File.Delete(Path.Combine(backup, "ch341ser.cat"));
            MakerDrivers.WriteBackupManifest(backup);
            // Arquivo companheiro adulterado: manifesto não confere e
            // o backup sai dos restauráveis.
            File.WriteAllBytes(Path.Combine(backup, "amd64", "ch341ser.sys"), new byte[] { 9, 9, 9 });
            Assert.False(MakerDrivers.VerifyBackupManifest(backup));
            Assert.Empty(MakerDrivers.RestoreCandidates(root, 10));
            // Arquivo sobrando também não confere.
            File.WriteAllBytes(Path.Combine(backup, "amd64", "ch341ser.sys"), new byte[] { 1, 2, 3 });
            File.WriteAllText(Path.Combine(backup, "extra.sys"), "x");
            Assert.False(MakerDrivers.VerifyBackupManifest(backup));
            File.Delete(Path.Combine(backup, "extra.sys"));
            // Arquivo faltando também não confere.
            File.Delete(Path.Combine(backup, "amd64", "ch341ser.sys"));
            Assert.False(MakerDrivers.VerifyBackupManifest(backup));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void BackupFiles_ParaNoTetoENaProfundidade()
    {
        string root = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            for (int i = 0; i < 50; i++)
                File.WriteAllText(Path.Combine(root, $"f{i}.sys"), "x");
            var files = MakerDrivers.BackupFiles(root, 2, out bool hasLink, out bool capped);
            Assert.True(capped);
            Assert.False(hasLink);
            Assert.Equal(2, files.Count);

            string deep = Path.Combine(root, "a", "b", "c");
            Directory.CreateDirectory(deep);
            File.WriteAllText(Path.Combine(deep, "fundo.sys"), "x");
            MakerDrivers.BackupFiles(root, 1_000, out _, out bool cappedDeep);
            Assert.True(cappedDeep);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sem-hash  ch341ser.inf")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz  ch341ser.inf")]
    public void ParseManifesto_Invalido(string? text) =>
        Assert.Null(MakerDrivers.ParseBackupManifest(text));

    [Fact]
    public void ParseManifesto_EscapeEDuplicadoRecusados()
    {
        string hash = new string('a', 64);
        Assert.Null(MakerDrivers.ParseBackupManifest($"{hash}  ../fora.inf\n"));
        Assert.Null(MakerDrivers.ParseBackupManifest($"{hash}  /abs.inf\n"));
        Assert.Null(MakerDrivers.ParseBackupManifest(
            $"{hash}  ch341ser.inf\n{hash}  CH341SER.INF\n"));
        Assert.NotNull(MakerDrivers.ParseBackupManifest(
            $"{hash}  amd64/ch341ser.sys\n"));
    }

    [Fact]
    public void MeasureStagingTree_SomaAninhadaTetoEBordas()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string sub = Path.Combine(dir, "pacote", "ferramenta");
            Directory.CreateDirectory(sub);
            File.WriteAllBytes(Path.Combine(dir, "a.zip"), new byte[100]);
            File.WriteAllBytes(Path.Combine(sub, "b.zip"), new byte[250]);
            var (size, hasLink, capped) =
                MakerDrivers.MeasureStagingTree(dir, 100);
            Assert.Equal(350, size);
            Assert.False(hasLink);
            Assert.False(capped);
            // Teto atingido: para e avisa, sem afirmar a árvore inteira.
            var parcial = MakerDrivers.MeasureStagingTree(dir, 1);
            Assert.True(parcial.Capped);
            Assert.True(parcial.Size <= 350);
            // Bordas: teto zero/negativo e pasta ausente não varrem.
            Assert.Equal((0L, false, false),
                MakerDrivers.MeasureStagingTree(dir, 0));
            Assert.Equal((0L, false, false),
                MakerDrivers.MeasureStagingTree(dir, -1));
            Assert.Equal((0L, false, false),
                MakerDrivers.MeasureStagingTree(
                    Path.Combine(dir, "ausente"), 100));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void MeasureStagingTree_LinkInternoNaoSegueNemConta()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        string fora = Path.Combine(Path.GetTempPath(), "re-test-" + Guid.NewGuid().ToString("N"));
        string link = Path.Combine(dir, "atalho");
        bool linkCriado = false;
        try
        {
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(fora);
            File.WriteAllBytes(Path.Combine(dir, "a.zip"), new byte[10]);
            File.WriteAllBytes(Path.Combine(fora, "grande.zip"), new byte[999]);
            try { Directory.CreateSymbolicLink(link, fora); linkCriado = true; }
            catch (Exception ex) when (ex is UnauthorizedAccessException
                or IOException or PlatformNotSupportedException)
            {
                // Sem privilégio para criar link neste ambiente: a
                // guarda de código cobre o caminho (QualityGuardTests).
                return;
            }
            var (size, hasLink, capped) =
                MakerDrivers.MeasureStagingTree(dir, 100);
            Assert.True(hasLink);
            Assert.False(capped);
            Assert.Equal(10, size); // bytes de fora nunca entram
        }
        finally
        {
            // Remove o link antes da exclusão recursiva, por segurança.
            if (linkCriado) Directory.Delete(link, false);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            if (Directory.Exists(fora)) Directory.Delete(fora, true);
        }
    }

    [Fact]
    public void LatestInfDate_ComparaComoDataNaoComoTexto()
    {
        // Como texto, dezembro de 2025 venceria fevereiro de 2026.
        Assert.Equal("02/11/2026",
            MakerDrivers.LatestInfDate(new[] { "12/01/2025", "02/11/2026" }));
        Assert.Equal("12/01/2025",
            MakerDrivers.LatestInfDate(new[] { "02/11/2025", "12/01/2025" }));
        Assert.Equal("2/3/2026",
            MakerDrivers.LatestInfDate(new[] { "12/31/2025", "2/3/2026" }));
        Assert.Equal("2026-02-11",
            MakerDrivers.LatestInfDate(new[] { "12/01/2025", "2026-02-11" }));
    }

    [Fact]
    public void LatestInfDate_SemDataLegivelNaoInventa()
    {
        Assert.Equal("", MakerDrivers.LatestInfDate(Array.Empty<string?>()));
        Assert.Equal("", MakerDrivers.LatestInfDate(new string?[] { null, "  " }));
        Assert.Equal("sem data",
            MakerDrivers.LatestInfDate(new string?[] { null, "sem data", "outra" }));
        // Data legível vence texto ilegível, mesmo vindo depois.
        Assert.Equal("01/01/2024",
            MakerDrivers.LatestInfDate(new[] { "sem data", "01/01/2024" }));
    }

    [Theory]
    [InlineData("4.0.2026.02", "4.0.2026.2", true)]
    [InlineData("1.0", "1.0.0.0", true)]
    [InlineData(" 3.9 ", "3.9.0", true)]
    [InlineData("3.9", "3.10", false)]
    [InlineData("3.9", "3.9.1", false)]
    [InlineData("", "", false)] // sem versão lida não prova já instalado
    [InlineData(null, "3.9", false)]
    [InlineData("beta", "BETA", true)]
    [InlineData("beta", "3.9", false)]
    public void SameDriverVersion_NormalizaZerosEComponentes(
        string? a, string? b, bool expected) =>
        Assert.Equal(expected, MakerDrivers.SameDriverVersion(a, b));

    [Theory]
    [InlineData("02/11/2026 4.0.2026.2", "02/11/2026", "4.0.2026.2")]
    [InlineData("02/11/2026  4.0.2026.2", "02/11/2026", "4.0.2026.2")]
    [InlineData(" 02/11/2026\t4.0.2026.2 ", "02/11/2026", "4.0.2026.2")]
    [InlineData("4.0.2026.2", "", "4.0.2026.2")]
    [InlineData("02/11/2026", "02/11/2026", "")]
    [InlineData("", "", "")]
    [InlineData(null, "", "")]
    public void SplitDriverVersion_ToleraEspacoEVersaoSozinha(
        string? value, string date, string version)
    {
        var (d, v) = MakerDrivers.SplitDriverVersion(value);
        Assert.Equal(date, d);
        Assert.Equal(version, v);
    }
    [Fact]
    public void FormatClearIdeCache_PluralDeUm()
    {
        string um = MakerDrivers.FormatClearIdeCache(1, 1, 1048576, "");
        Assert.Contains("1 índice apagado", um);
        Assert.Contains("1 item não pôde ser apagado", um);
        Assert.DoesNotContain("item(ns)", um);
        string varios = MakerDrivers.FormatClearIdeCache(3, 2, 0, "");
        Assert.Contains("3 índices apagados", varios);
        Assert.Contains("2 itens não puderam ser apagados", varios);
        Assert.DoesNotContain("não puderam",
            MakerDrivers.FormatClearIdeCache(0, 0, 0, ""));
    }

}

public sealed class MakerDriversSafeLineTests
{
    [Fact]
    public void VereditoPnputil_SaneiaCaminhoDoUsuario()
    {
        string texto = MakerDrivers.ReinstallVerdict(5, 0,
            "falha em C:\\Users\\João Silva\\AppData\\Temp\\driver.inf");
        Assert.DoesNotContain("João Silva", texto);
        Assert.Equal("", MakerDrivers.SafeLine(""));
        Assert.Equal("", MakerDrivers.SafeLine(null));
    }
}
