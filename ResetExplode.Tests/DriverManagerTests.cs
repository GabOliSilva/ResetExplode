using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Drivers: comparação de versões, filtro do inventário, detecção de GPU,
/// páginas AMD/NVIDIA/placa-mãe e resultado do Windows Update. Sem WMI/rede.
/// </summary>
public sealed class DriverManagerTests
{
    [Theory]
    [InlineData("546.10", "546.9", 1)]
    [InlineData("566.36", "566.36", 0)]
    [InlineData("24.10.1", "24.9.2", 1)]
    [InlineData("24.9.2", "24.10.1", -1)]
    [InlineData("", "1.0", -1)]
    [InlineData(null, null, 0)]
    [InlineData("abc", "1.0", -1)]
    [InlineData("1.0.0", "1.0", 0)]
    [InlineData("99999999999999999999.0", "1.0", 1)] // overflow não inverte
    [InlineData("546.10-beta", "546.9", 1)]          // sufixo não vira 0
    [InlineData("546.-5", "546.0", 0)]               // sinal não é dígito
    [InlineData("0546.010", "546.10", 0)]            // zeros à esquerda
    public void CompareVersions_PorPartesNumericas(string? a, string? b, int expected) =>
        Assert.Equal(expected, Math.Sign(GpuDriverStatus.CompareVersions(a, b)));

    [Fact]
    public void HashMatches_VinculoDoInstalador()
    {
        Assert.True(DriverManager.HashMatches("AB12", "ab12"));
        Assert.False(DriverManager.HashMatches("AB12", "CD34"));
        Assert.False(DriverManager.HashMatches("", ""));
        Assert.False(DriverManager.HashMatches(null, "AB12"));
        Assert.False(DriverManager.HashMatches("AB12", null));
    }

    [Fact]
    public void HoldForLaunch_BloqueiaEscritaEExclusaoAteSoltar()
    {
        string path = Path.Combine(Path.GetTempPath(),
            "reset-explode-hold-" + Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllText(path, "original");
        try
        {
            using (DriverManager.HoldForLaunch(path))
            {
                // Leitura compartilhada segue possível (hash/assinatura)…
                Assert.Equal("original", File.ReadAllText(path));
                // …mas trocar ou apagar entre conferir e lançar, não.
                Assert.Throws<IOException>(() => File.WriteAllText(path, "trocado"));
                Assert.Throws<IOException>(() => File.Delete(path));
            }
            File.WriteAllText(path, "depois");
            Assert.Equal("depois", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CleanupDownloadFolder_ApagaSoPastaPropria()
    {
        string own = Path.Combine(Path.GetTempPath(),
            "ResetExplode-driver-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(own, "sub"));
        File.WriteAllText(Path.Combine(own, "driver.exe"), "parcial");
        File.WriteAllText(Path.Combine(own, "sub", "x"), "y");
        Assert.True(DriverManager.CleanupDownloadFolder(own));
        Assert.False(Directory.Exists(own));
        // Já apagada: sucesso idempotente, sem erro.
        Assert.True(DriverManager.CleanupDownloadFolder(own));

        string alheia = Path.Combine(Path.GetTempPath(),
            "outra-pasta-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(alheia);
        try
        {
            Assert.False(DriverManager.CleanupDownloadFolder(alheia));
            Assert.True(Directory.Exists(alheia));
            Assert.False(DriverManager.IsOwnDriverFolderName(null));
            Assert.False(DriverManager.IsOwnDriverFolderName("ResetExplode-driver-curto"));
            Assert.False(DriverManager.IsOwnDriverFolderName(
                "ResetExplode-driver-" + new string('z', 32)));
        }
        finally { Directory.Delete(alheia, recursive: true); }
    }

    [Fact]
    public void UpdateAvailable_SoNvidiaComVersaoMaior()
    {
        var g = new GpuDriverStatus { Vendor = "NVIDIA", Installed = "546.9", Latest = "546.10", DownloadUrl = "https://x" };
        Assert.True(g.UpdateAvailable);
        Assert.True(g.CanAutoInstall);
        g.Vendor = "AMD";
        Assert.False(g.UpdateAvailable);
        Assert.True(g.CanAutoInstall);
        g.Latest = null!;
        Assert.False(g.UpdateAvailable);
        g.DownloadUrl = null!;
        Assert.False(g.CanAutoInstall);
    }

    [Theory]
    [InlineData("31.0.15.4601", "546.01")]
    [InlineData("32.0.15.6636", "566.36")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("a.b.cdef.g", "a.b.cdef.g")]
    public void NvidiaFriendly_ConverteVersaoWmi(string? input, string expected) =>
        Assert.Equal(expected, DriverManager.NvidiaFriendly(input));

    [Theory]
    [InlineData("GPU", "DISPLAY", "Microsoft", true)]
    [InlineData("Rede", "net", "Microsoft", true)]
    [InlineData("Chipset", "SYSTEM", "Microsoft", false)]
    [InlineData("Chipset", "SYSTEM", "AMD", true)]
    [InlineData("Algo", "Display", "NVIDIA", true)]
    [InlineData("", "DISPLAY", "NVIDIA", false)]
    [InlineData("Algo", "PRINTER", "HP", false)]
    [InlineData(null, null, null, false)]
    public void ShouldInclude_ClassesEGenericos(string? name, string? cls, string? maker, bool expected) =>
        Assert.Equal(expected, DriverManager.ShouldInclude(name, cls, maker));

    [Theory]
    [InlineData("DISPLAY", "Vídeo")]
    [InlineData("net", "Rede")]
    [InlineData("MEDIA", "Áudio e mídia")]
    [InlineData("HDC", "Armazenamento")]
    [InlineData("SCSIAdapter", "Armazenamento")]
    [InlineData("SYSTEM", "Sistema")]
    [InlineData("PRINTER", "Outros")]
    [InlineData("", "Outros")]
    [InlineData(null, "Outros")]
    public void ClassName_TraduzClasseDoWmi(string? cls, string expected) =>
        Assert.Equal(expected, DriverManager.ClassName(cls));

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070", "NVIDIA")]
    [InlineData("AMD Radeon RX 7800 XT", "AMD")]
    [InlineData("Advanced Micro Devices", "AMD")]
    [InlineData("Intel UHD Graphics", "Intel")]
    [InlineData("Outra", "")]
    [InlineData(null, "")]
    public void DetectVendor_PorNome(string? input, string expected) =>
        Assert.Equal(expected, DriverManager.DetectVendor(input));

    [Fact]
    public void AmdSupportPage_Modelos()
    {
        Assert.Contains("amd-radeon-rx-7900-xtx.html", DriverManager.AmdSupportPage("AMD Radeon RX 7900 XTX"));
        Assert.True(DriverManager.IsPlausibleNvidiaVersion("546.01"));
        Assert.False(DriverManager.IsPlausibleNvidiaVersion("99999.99"));
        Assert.False(DriverManager.IsPlausibleNvidiaVersion("546.01\ntexto"));
        Assert.False(DriverManager.IsPlausibleNvidiaVersion(new string('9', 100_000)));
        Assert.False(DriverManager.IsPlausibleNvidiaVersion(null));
        Assert.Equal("650 MB", DriverManager.PlausibleSizeText(" 650 MB "));
        Assert.Equal("", DriverManager.PlausibleSizeText(new string('9', 100)));
        Assert.Contains("radeon-rx-7000-series", DriverManager.AmdSupportPage("RX 7600"));
        Assert.Contains("amd-radeon-rx-6800-xt.html", DriverManager.AmdSupportPage("rx 6800 xt"));
        Assert.Equal(
            "https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-600-500-400/radeon-rx-500-series/radeon-rx-570.html",
            DriverManager.AmdSupportPage("AMD Radeon RX 570"));
        Assert.Contains("radeon-rx-400-series/radeon-rx-480.html",
            DriverManager.AmdSupportPage("Radeon RX 480"));
        Assert.Contains("radeon-rx-vega-series/radeon-rx-vega-64.html",
            DriverManager.AmdSupportPage("Radeon RX Vega 64"));
        Assert.Contains("radeon-rx-vega-56.html",
            DriverManager.AmdSupportPage("Radeon RX Vega 56"));
        // RX 5700 não pode cair na página legada da RX 570.
        Assert.Contains("amd-radeon-rx-5700-xt.html",
            DriverManager.AmdSupportPage("AMD Radeon RX 5700 XT"));
        Assert.Null(DriverManager.AmdSupportPage("RX 12345"));
        Assert.Null(DriverManager.AmdSupportPage("GeForce RTX 4070"));
        Assert.Null(DriverManager.AmdSupportPage(null));
    }

    [Fact]
    public void ExtractAmdInstaller_PrefereWin11()
    {
        string html = "<a href=\"https://drivers.amd.com/drivers/amd-software-win10.exe\">a</a>"
                    + "<a href=\"https://drivers.amd.com/drivers/amd-software-adrenalin-edition-24.10.1-win11.exe\">b</a>";
        string? url = DriverManager.ExtractAmdInstaller(html);
        Assert.Contains("win11", url);
        Assert.Equal("24.10.1", DriverManager.AmdVersionFromUrl(url));
        Assert.Null(DriverManager.ExtractAmdInstaller("<p>sem link</p>"));
        Assert.Null(DriverManager.ExtractAmdInstaller(null));
        Assert.Equal("", DriverManager.AmdVersionFromUrl(null));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070 Laptop GPU", "RTX 40 Series", true)]
    [InlineData("GeForce GTX 1660 Ti", "16 Series", false)]
    [InlineData("GeForce GTX 1080", "10 Series", false)]
    [InlineData("GeForce GT 1030", "10 Series", false)]
    [InlineData("Radeon RX 7800", null, false)]
    [InlineData(null, null, false)]
    public void NvidiaSeriesEMobile(string? name, string? series, bool mobile)
    {
        Assert.Equal(series, DriverManager.NvidiaSeries(name));
        Assert.Equal(mobile, DriverManager.IsMobileGpu(name));
    }

    [Fact]
    public void ClassifyBoard_Marcas()
    {
        Assert.Equal("ASUS", DriverManager.ClassifyBoard("ASUSTeK COMPUTER INC.", "", "ROG STRIX", "").Brand);
        var msi = DriverManager.ClassifyBoard("Micro-Star International", "", "MAG B650 TOMAHAWK", "");
        Assert.Equal("MSI", msi.Brand);
        Assert.Contains("MAG%20B650", msi.SupportUrl);
        Assert.Equal("HP", DriverManager.ClassifyBoard("", "HP", "Default string", "EliteDesk").Brand);
        Assert.Equal("", DriverManager.ClassifyBoard("CHPC", "", "X", "").Brand);
        Assert.Equal("", DriverManager.ClassifyBoard(null, null, null, null).Brand);
    }

    [Theory]
    [InlineData(2, false, "Instalação concluída.")]
    [InlineData(2, true, "Instalação concluída. Reinicie o PC para finalizar.")]
    [InlineData(3, true, "Instalação concluída com erros: parte dos drivers pode não ter sido instalada. Reinicie o PC para finalizar.")]
    [InlineData(4, false, "A instalação falhou (código 4 do Windows Update).")]
    [InlineData(5, false, "A instalação foi abortada pelo Windows Update (código 5).")]
    [InlineData(0, false, "Instalação terminou com código 0 do Windows Update.")]
    public void FormatWuResult_Codigos(int code, bool reboot, string expected) =>
        Assert.Equal(expected, DriverManager.FormatWuResult(code, reboot));

    [Theory]
    [InlineData(2, null)]
    [InlineData(3, "O download dos drivers terminou com erros (código 3 do Windows Update); nada foi instalado.")]
    [InlineData(4, "O download dos drivers falhou (código 4 do Windows Update); nada foi instalado.")]
    [InlineData(5, "O download dos drivers foi abortado pelo Windows Update (código 5); nada foi instalado.")]
    public void WuDownloadFailure_SoCodigo2Segue(int code, string? expected) =>
        Assert.Equal(expected, DriverManager.WuDownloadFailure(code));

    [Fact]
    public async Task WindowsUpdate_CanceladoAntes_NaoTocaNoCom()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => DriverManager.SearchWindowsUpdateAsync(cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => DriverManager.InstallWindowsUpdateAsync(
                new List<WuDriver>(), (_, _) => { }, cts.Token));
    }

    [Fact]
    public void ReleaseCom_NuloENaoComNaoLancam()
    {
        DriverManager.ReleaseCom(null);
        DriverManager.ReleaseCom(new object());
        DriverManager.ReleaseCom("texto");
        DriverManager.ReleaseWuDrivers(null);
        DriverManager.ReleaseWuDrivers(new[]
        {
            new WuDriver { Title = "x" },
            new WuDriver { Title = "y", Update = new object() },
        });
    }

    [Theory]
    [InlineData(0, false, 12, "12 drivers salvos")]
    [InlineData(1, false, 12, "Backup parcial")]
    [InlineData(5, false, 0, "código 5")]
    [InlineData(0, true, 3, "backup parcial")]
    [InlineData(0, true, 0, "demorou demais")]
    public void FormatBackupResult_CodigoManda(int code, bool timedOut, int folders, string trecho) =>
        Assert.Contains(trecho, DriverManager.FormatBackupResult(code, timedOut, folders, "pasta"));

    [Fact]
    public void FormatBackupResult_UmDriverSingular()
    {
        Assert.Contains("1 driver salvo em pasta",
            DriverManager.FormatBackupResult(0, false, 1, "pasta"));
        Assert.DoesNotContain("1 drivers",
            DriverManager.FormatBackupResult(1, false, 1, "pasta"));
        Assert.Contains("backup parcial com 1 driver em pasta",
            DriverManager.FormatBackupResult(0, true, 1, "pasta"));
    }

    [Fact]
    public void FormatBackupResult_FalhaSemPastasNaoPresumeAdministrador() =>
        Assert.DoesNotContain("administrador", DriverManager.FormatBackupResult(5, false, 0, "pasta"));

    [Fact]
    public void BackupExportado_ContagemComTetoHonesto()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "reset-explode-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            for (int i = 0; i < 5; i++)
                Directory.CreateDirectory(Path.Combine(dir, "drv" + i));
            File.WriteAllText(Path.Combine(dir, "solto.inf"), "x");
            Assert.Equal(5, DriverManager.CountExportedFolders(dir, 10, out bool inteiro));
            Assert.False(inteiro);
            Assert.Equal(3, DriverManager.CountExportedFolders(dir, 3, out bool truncado));
            Assert.True(truncado);
            Assert.Equal(0, DriverManager.CountExportedFolders(dir, 0, out _));
            Assert.Equal(0, DriverManager.CountExportedFolders(
                Path.Combine(dir, "nao-existe"), 10, out bool semPasta));
            Assert.False(semPasta);
            // Truncado é piso no texto, nunca total exato.
            Assert.Contains("mais de 3 drivers salvos",
                DriverManager.FormatBackupResult(0, false, 3, truncated: true, "pasta"));
            Assert.Contains("3 drivers salvos",
                DriverManager.FormatBackupResult(0, false, 3, truncated: false, "pasta"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }


    [Fact]
    public void BackupFolderName_UnicoMesmoNoMesmoSegundo()
    {
        var now = new DateTime(2026, 12, 16, 21, 30, 5);
        Assert.Equal("20261216-213005",
            DriverManager.UniqueBackupFolderName(now, _ => false));
        var taken = new HashSet<string> { "20261216-213005", "20261216-213005-2" };
        Assert.Equal("20261216-213005-3",
            DriverManager.UniqueBackupFolderName(now, taken.Contains));
        // Tudo ocupado até 99: sufixo imprevisível, nunca reutiliza.
        string fallback = DriverManager.UniqueBackupFolderName(now, _ => true);
        Assert.StartsWith("20261216-213005-", fallback);
        Assert.NotEqual("20261216-213005-99", fallback);
    }

    [Fact]
    public void BackupIncompleto_MarcadorGravaESai()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "reset-explode-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.True(DriverManager.MarkBackupIncomplete(dir));
            string marker = Path.Combine(dir, DriverManager.IncompleteMarkerName);
            Assert.Contains("NÃO foi concluído", File.ReadAllText(marker));
            Assert.True(DriverManager.ClearBackupIncomplete(dir));
            Assert.False(File.Exists(marker));
            // Limpar sem marcador não é erro.
            Assert.True(DriverManager.ClearBackupIncomplete(dir));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }


    [Fact]
    public void Nvidia_InstaladoDesconhecidoNaoAfirmaAtualidade()
    {
        Assert.Contains("Não consegui ler a versão instalada",
            DriverManager.NvidiaUpdateMessage("", "566.36", false));
        Assert.Contains("Não consegui ler a versão instalada",
            DriverManager.NvidiaUpdateMessage("desconhecida", "566.36", false));
        Assert.Contains("mais recente (566.36)",
            DriverManager.NvidiaUpdateMessage("566.36", "566.36", false));
        Assert.Contains("mais novo: 566.36 (instalado: 546.01)",
            DriverManager.NvidiaUpdateMessage("546.01", "566.36", true));
    }

    [Fact]
    public void TempDriver_VarreduraSoApagaPropriaVelha()
    {
        string root = Path.Combine(Path.GetTempPath(),
            "reset-explode-temp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var now = DateTime.UtcNow;
            string Own(DateTime written)
            {
                string d = Path.Combine(root,
                    "ResetExplode-driver-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(d);
                File.WriteAllText(Path.Combine(d, "driver.exe"), "x");
                Directory.SetLastWriteTimeUtc(d, written);
                return d;
            }
            string old = Own(now - TimeSpan.FromDays(3));
            string recent = Own(now - TimeSpan.FromHours(1));
            string alien = Path.Combine(root, "OutraCoisa-velha");
            Directory.CreateDirectory(alien);
            Directory.SetLastWriteTimeUtc(alien, now - TimeSpan.FromDays(30));
            string ownFile = Path.Combine(root,
                "ResetExplode-driver-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(ownFile, "x");
            File.SetLastWriteTimeUtc(ownFile, now - TimeSpan.FromDays(30));

            Assert.Equal(1, DriverManager.CleanupStaleDownloadFolders(root, now));
            Assert.False(Directory.Exists(old));
            Assert.True(Directory.Exists(recent));
            Assert.True(Directory.Exists(alien));
            Assert.True(File.Exists(ownFile));
            Assert.Equal(0, DriverManager.CleanupStaleDownloadFolders(
                Path.Combine(root, "nao-existe"), now));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void TempProprio_VarreduraCobreTodosOsPrefixosEAchaAlemDe200Pastas()
    {
        // Fechar/crash no meio de bench, Maker ou SDK Corsair deixava a
        // pasta para sempre: a varredura só conhecia o prefixo do
        // download de driver. E o teto de 200 pastas examinadas contava
        // pasta alheia, escondendo a própria num Temp cheio.
        string root = Path.Combine(Path.GetTempPath(),
            "reset-explode-temp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var now = DateTime.UtcNow;
            string Own(string prefix, DateTime written)
            {
                string d = Path.Combine(root,
                    prefix + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(d);
                File.WriteAllText(Path.Combine(d, "residuo.bin"), "x");
                Directory.SetLastWriteTimeUtc(d, written);
                return d;
            }
            var velhas = new[]
            {
                Own("ResetExplode-drivers-", now - TimeSpan.FromDays(3)),
                Own("ResetExplode-cue-", now - TimeSpan.FromDays(3)),
                Own("ResetExplodeBench-", now - TimeSpan.FromDays(3)),
            };
            string recente = Own("ResetExplodeBench-", now - TimeSpan.FromHours(1));
            string quasePropria = Path.Combine(root, "ResetExplodeBench-velha");
            Directory.CreateDirectory(quasePropria);
            Directory.SetLastWriteTimeUtc(quasePropria, now - TimeSpan.FromDays(30));
            for (int i = 0; i < 250; i++)
                Directory.CreateDirectory(Path.Combine(root, $"Alheia-{i:D3}"));

            Assert.Equal(3, DriverManager.CleanupStaleDownloadFolders(root, now));
            foreach (string d in velhas) Assert.False(Directory.Exists(d), d);
            Assert.True(Directory.Exists(recente));
            Assert.True(Directory.Exists(quasePropria));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Theory]
    [InlineData("ASUSTeK COMPUTER INC.", "PRIME A320M-K/BR", "ASUS", "PRIME A320M-K/BR")]
    [InlineData("Advanced Micro Devices, Inc.", "B550", "Advanced Micro Devices", "B550")]
    [InlineData("Gigabyte Technology Co., Ltd.", "To be filled by O.E.M.", "Gigabyte", "")]
    [InlineData(null, "Default string", "", "")]
    [InlineData("", "", "", "")]
    public void BoardName_MarcaSemRazaoSocialEModeloSemPlaceholder(
        string? maker, string? model, string expectedMaker, string expectedModel)
    {
        (string m, string mod) = DriverManager.BoardName(maker, model);
        Assert.Equal(expectedMaker, m);
        Assert.Equal(expectedModel, mod);
    }

    [Theory]
    [InlineData("Advanced Micro Devices, Inc.", "Advanced Micro Devices")]
    [InlineData("ASUSTeK Computer Inc.", "ASUS")]
    [InlineData("Realtek Semiconductor Corp.", "Realtek")]
    [InlineData("Fornecedor Desconhecido", "Fornecedor Desconhecido")]
    [InlineData(null, "")]
    public void VendorName_RazaoSocialViraMarca(string? maker, string expected) =>
        Assert.Equal(expected, DriverManager.VendorName(maker));


    [Theory]
    [InlineData("NVIDIA GeForce RTX 4060", true)]
    [InlineData("AMD Radeon RX 570 Series", true)]
    [InlineData("Microsoft Basic Display Adapter", false)]
    [InlineData("Parsec Virtual Display Adapter", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsListedGpu_VirtualForaDaListaDeDrivers(string? name, bool expected) =>
        Assert.Equal(expected, DriverManager.IsListedGpu(name));
}
