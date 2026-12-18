using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

public sealed class NotebookProfileTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    [Theory]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("System Product Name")]
    [InlineData("Default string")]
    [InlineData("Not Applicable")]
    [InlineData("System Manufacturer")]
    [InlineData("Type1ProductConfigId")]
    [InlineData("Notebook")]
    [InlineData("0123456789")]
    [InlineData("N/A")]
    [InlineData("1.0")]
    [InlineData("2.3.1")]
    [InlineData("XXXX")]
    [InlineData("OEM Notebook")]
    [InlineData("Unknown Model")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Clean_PlaceholderDeOemViraAusencia(string? value) =>
        Assert.Null(NotebookProfile.Clean(value));

    [Theory]
    [InlineData("INTEL", "Intel")]
    [InlineData("intel", "Intel")]
    [InlineData("LENOVO", "Lenovo")]
    [InlineData("Gigabyte Technology Co., Ltd.", "Gigabyte")]
    [InlineData("ASUSTeK Computer Inc.", "ASUS")]
    [InlineData("Empresa Desconhecida", "Empresa Desconhecida")]
    public void DisplayMaker_CaixaCanonicaDeFabricanteConhecido(
        string maker, string expected) =>
        Assert.Equal(expected, NotebookProfile.DisplayMaker(maker));

    [Fact]
    public void Clean_ModeloRealAparadoEEspacosColapsados() =>
        Assert.Equal("Nitro AN515-57",
            NotebookProfile.Clean("  Nitro   AN515-57 "));

    [Fact]
    public void Clean_ModeloComNotebookNoNomeNaoSome() =>
        Assert.Equal("Notebook Gamer X15",
            NotebookProfile.Clean("Notebook Gamer X15"));

    [Fact]
    public void PickModel_PulaPlaceholderECaiNoNomeDoProduto() =>
        Assert.Equal("Aspire 5 A515-57",
            NotebookProfile.PickModel("To be filled by O.E.M.", "Aspire 5 A515-57"));

    [Fact]
    public void PickModel_CodigoCurtoPerdeParaNomeAmigavelDaFamilia()
    {
        // Validação real: Lenovo Model="82MG", família/versão com o
        // nome comercial — o cartão mostrava só o código MT.
        Assert.Equal("IdeaPad Gaming 3 15IHU6",
            NotebookProfile.PickModel("82MG", "82MG",
                "IdeaPad Gaming 3 15IHU6", "IdeaPad Gaming 3 15IHU6"));
        // Modelo real com espaço nunca é trocado por família genérica.
        Assert.Equal("Nitro AN515-57",
            NotebookProfile.PickModel("Nitro AN515-57", "Nitro"));
        // Sem nome amigável, o código continua valendo (não some).
        Assert.Equal("82MG", NotebookProfile.PickModel("82MG", null));
    }

    [Fact]
    public void DisplayName_NaoRepeteFabricante()
    {
        Assert.Equal("Acer Nitro AN515-57",
            new NotebookIdentity(NotebookKind.Notebook, "Acer", "Nitro AN515-57").DisplayName);
        Assert.Equal("Acer Nitro AN515-57",
            new NotebookIdentity(NotebookKind.Notebook, "Acer", "Acer Nitro AN515-57").DisplayName);
        Assert.Null(new NotebookIdentity(NotebookKind.Notebook, "Acer", null).DisplayName);
    }

    [Theory]
    [InlineData("Dell Inc.", "Dell G15 5530", "Dell G15 5530")]
    [InlineData("ASUSTeK COMPUTER INC.", "ASUS TUF Gaming F15", "ASUS TUF Gaming F15")]
    [InlineData("Hewlett-Packard", "HP Pavilion 15", "HP Pavilion 15")]
    [InlineData("LENOVO", "Lenovo Legion 5", "Lenovo Legion 5")]
    [InlineData("Samsung Electronics", "Galaxy Book4", "Samsung Galaxy Book4")]
    [InlineData("Micro-Star International", "Katana 15", "MSI Katana 15")]
    [InlineData("Positivo Tecnologia S.A.", "Positivo Vision R15", "Positivo Vision R15")]
    [InlineData("LG Electronics Inc.", "LG gram 16", "LG gram 16")]
    [InlineData("Gigabyte Technology Co., Ltd.", "GIGABYTE G5", "GIGABYTE G5")]
    [InlineData("Positivo Tecnologia S.A.", "Vision R15", "Positivo Vision R15")]
    public void DisplayName_RazaoSocialNaoDuplicaMarca(
        string maker, string model, string expected) =>
        Assert.Equal(expected,
            new NotebookIdentity(NotebookKind.Notebook, maker, model).DisplayName);

    [Fact]
    public void DisplayName_ModeloIgualAoFabricanteNaoIdentifica() =>
        Assert.Null(new NotebookIdentity(
            NotebookKind.Notebook, "Dell Inc.", "Dell").DisplayName);

    [Theory]
    [InlineData(new[] { 10 }, 0, false, NotebookKind.Notebook)]   // notebook
    [InlineData(new[] { 9 }, 0, false, NotebookKind.Notebook)]    // laptop
    [InlineData(new[] { 31 }, 0, false, NotebookKind.Notebook)]   // conversível
    [InlineData(new[] { 3 }, 2, true, NotebookKind.Desktop)]      // desktop manda
    [InlineData(new[] { 7 }, 0, true, NotebookKind.Desktop)]      // torre com bateria (nobreak)
    [InlineData(new int[0], 2, false, NotebookKind.Notebook)]     // PCSystemType móvel
    [InlineData(new int[0], 1, true, NotebookKind.Desktop)]       // PCSystemType mesa
    [InlineData(new int[0], 0, true, NotebookKind.Notebook)]      // só bateria
    [InlineData(new int[0], 0, false, NotebookKind.Unknown)]      // nada: sem chute
    [InlineData(new int[0], 8, false, NotebookKind.Notebook)]     // slate
    [InlineData(new int[0], 4, true, NotebookKind.Desktop)]       // servidor
    public void DetectKind_ChassisMandaDepoisTipoDepoisBateria(
        int[] chassis, int pcSystemType, bool hasBattery, NotebookKind expected) =>
        Assert.Equal(expected,
            NotebookProfile.DetectKind(chassis, pcSystemType, hasBattery));

    [Fact]
    public void OnlyIntegratedGpu_IntegradaSemDedicada()
    {
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "Intel(R) Iris(R) Xe Graphics" }));
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "AMD Radeon Graphics" }));
        Assert.False(NotebookProfile.OnlyIntegratedGpu(
            new[] { "Intel(R) UHD Graphics", "NVIDIA GeForce RTX 4050 Laptop GPU" }));
        Assert.False(NotebookProfile.OnlyIntegratedGpu(Array.Empty<string>()));
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "AMD Radeon(TM) Graphics" }));
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "Intel(R) Arc(TM) Graphics" }));
        Assert.False(NotebookProfile.OnlyIntegratedGpu(
            new[] { "AMD Radeon RX Vega 56" }));
        Assert.False(NotebookProfile.OnlyIntegratedGpu(
            new[] { "Intel(R) Arc(TM) A370M Graphics" }));
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "AMD Radeon(TM) 780M Graphics" }));
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "AMD Radeon 680M" }));
        Assert.True(NotebookProfile.OnlyIntegratedGpu(
            new[] { "Intel(R) Arc(TM) 140V GPU" }));
        Assert.False(NotebookProfile.OnlyIntegratedGpu(
            new[] { "AMD Radeon RX 6600M" }));
    }

    private static NotebookSpecs Specs(
        double ram = 16, string[]? gpus = null, double free = 50,
        double? wear = null) => new(
        "Intel Core i5-12450H",
        gpus ?? new[] { "NVIDIA GeForce RTX 4050 Laptop GPU" },
        ram, "SSD 512 GB", free, "1920x1080 @ 144 Hz", wear);

    private static NotebookEvidence Evidence(
        double? gpuFps = null, double? cpuMulti = null, double? sim = null,
        double? maxCpu = null, double? maxGpu = null) => new(
        cpuMulti, null, gpuFps, gpuFps == null ? null : 1080,
        sim, null, null, maxCpu, maxGpu);

    [Fact]
    public void Verdict_SemTestesNaoAfirmaCapacidade()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(ram: 4, gpus: new[] { "Intel(R) UHD Graphics" }),
            Evidence(), Pt);
        Assert.Contains("Ainda sem testes", v.Headline);
        Assert.Empty(v.Capacities);
        Assert.Contains(v.Limits, l => l.Contains("GPU integrada"));
        Assert.Contains(v.Limits, l => l.Contains("Pouca memória RAM"));
    }

    [Fact]
    public void Verdict_JogoMedidoViraCapacidadeSemInventarFps()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(), Evidence(gpuFps: 72, cpuMulti: 9000), Pt);
        Assert.Contains(v.Capacities, c => c.Contains("Jogos leves e competitivos"));
        Assert.Contains(v.Measurements, m => m.Contains("72 FPS"));
        Assert.Contains(v.Measurements, m => m.Contains("9.000 pts"));
    }

    [Fact]
    public void Verdict_FpsBaixoEDiscoCheioEBateriaViramLimite()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(free: 5, wear: 55), Evidence(gpuFps: 22), Pt);
        Assert.Contains(v.Limits, l => l.Contains("22 FPS"));
        Assert.Contains(v.Limits, l => l.Contains("quase cheio"));
        Assert.Contains(v.Limits, l => l.Contains("Bateria bem desgastada"));
        Assert.DoesNotContain(v.Capacities, c => c.Contains("Jogos leves e competitivos"));
    }

    [Fact]
    public void Verdict_DesgasteETemperaturaNaReguaExibida()
    {
        // 49,6% exibe "50%": faixa de bem desgastada, igual à página
        // de bateria; 94,6 °C exibe "95 °C" e gera o limite dos 95.
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(wear: 49.6), Evidence(cpuMulti: 8000, maxCpu: 94.6), Pt);
        Assert.Contains(v.Limits, l => l.Contains("Bateria bem desgastada (50%"));
        Assert.Contains(v.Limits, l => l.Contains("95 °C ou mais"));

        NotebookVerdict leve = NotebookProfile.Verdict(
            Specs(wear: 29.6), Evidence(cpuMulti: 8000), Pt);
        Assert.Contains(leve.Limits, l => l.Contains("Bateria desgastada (30%"));
    }

    [Fact]
    public void Verdict_TemperaturaDeStressViraLimite()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(), Evidence(cpuMulti: 8000, maxCpu: 97, maxGpu: 90), Pt);
        Assert.Contains(v.Limits, l => l.Contains("95 °C"));
        Assert.Contains(v.Limits, l => l.Contains("88 °C"));
    }

    [Fact]
    public void EvidenceFrom_LeBenchmarksEHistoricoIgnorandoZero()
    {
        var records = new[]
        {
            new BenchRecord(DateTime.Now, "gpu", 720, "720 pts · 72 FPS · 1080p"),
            new BenchRecord(DateTime.Now, "gpu", 0, "0 pts · 0 FPS · 1080p"),
            new BenchRecord(DateTime.Now, "sim", 85, "85 FPS · 1% low 60"),
            new BenchRecord(DateTime.Now, "disk", 0, "—"),
        };
        var events = new[]
        {
            new HistoryEvent("1", DateTimeOffset.UtcNow, "benchmark",
                "Render de CPU", "", "sucesso",
                new Dictionary<string, double> { ["multi"] = 9000, ["single"] = 0 }),
            new HistoryEvent("2", DateTimeOffset.UtcNow, "diagnostico",
                "Stress test", "", "info",
                new Dictionary<string, double> { ["tempMaxCpu"] = 96 }),
        };
        NotebookEvidence e = NotebookProfile.EvidenceFrom(records, events);
        Assert.Equal(72, e.GpuFps);
        Assert.Equal(1080, e.GpuHeight);
        Assert.Equal(85, e.SimFps);
        Assert.Null(e.DiskScore);
        Assert.Equal(9000, e.CpuMulti);
        Assert.Null(e.CpuSingle);
        Assert.Equal(96, e.MaxCpuTemp);
        Assert.True(e.HasAnyTest);
    }

    [Theory]
    [InlineData("Parsec Virtual Display Adapter", true)]
    [InlineData("Microsoft Remote Display Adapter", true)]
    [InlineData("Citrix Indirect Display Adapter", true)]
    [InlineData("Microsoft Basic Display Adapter", true)]
    [InlineData("MS Idd Device", true)]
    [InlineData("NVIDIA GeForce RTX 4050 Laptop GPU", false)]
    [InlineData("Intel(R) Iris(R) Xe Graphics", false)]
    public void IsVirtualAdapter_AdapterRemotoNaoEPlacaDoNotebook(
        string name, bool expected) =>
        Assert.Equal(expected, NotebookProfile.IsVirtualAdapter(name));

    [Theory]
    [InlineData(1920, 1080, 144, "1920x1080 @ 144 Hz")]
    [InlineData(1920, 1080, 0, "1920x1080")]
    [InlineData(0, 0, 60, null)]
    [InlineData(99999, 99999, 60, null)]
    [InlineData(1920, 1080, 99999, "1920x1080")]
    public void ScreenText_ResolucaoAbsurdaViraAusencia(
        int w, int h, int hz, string? expected) =>
        Assert.Equal(expected, NotebookProfile.ScreenText(w, h, hz));

    [Fact]
    public void StoreSearches_ModeloCodificadoSemAfiliado()
    {
        var identity = new NotebookIdentity(
            NotebookKind.Notebook, "Acer", "Nitro 5 AN515-57");
        IReadOnlyList<StoreSearch> stores = NotebookProfile.StoreSearches(identity);
        Assert.Equal(4, stores.Count);
        Assert.Equal(
            "https://lista.mercadolivre.com.br/notebook-acer-nitro-5-an515-57",
            stores[0].Url);
        Assert.Contains("amazon.com.br/s?k=notebook%20Acer%20Nitro%205%20AN515-57",
            stores[1].Url);
        Assert.Contains("kabum.com.br/busca/notebook-acer-nitro-5-an515-57",
            stores[2].Url);
        Assert.Contains("pichau.com.br/search?q=notebook%20Acer%20Nitro%205%20AN515-57",
            stores[3].Url);
        Assert.All(stores, s =>
        {
            Assert.DoesNotContain("tag=", s.Url);
            Assert.DoesNotContain("aff", s.Url, StringComparison.OrdinalIgnoreCase);
            Assert.True(OfficialUrl.IsAllowed(s.Url));
        });
    }

    [Fact]
    public void Verdict_RamIntermediariaLimiteComValorReal()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(ram: 10), Evidence(cpuMulti: 8000), Pt);
        Assert.Contains(v.Limits, l => l.Contains("10 GB de RAM"));
    }

    [Fact]
    public void StoreSearches_PcDeMesaNenhumaBusca() =>
        Assert.Empty(NotebookProfile.StoreSearches(
            new NotebookIdentity(NotebookKind.Desktop, "Dell Inc.", "Dell G15")));

    [Fact]
    public void StoreSearches_TipoDesconhecidoNenhumaBuscaDeNotebook()
    {
        // PC montado com chassis ilegível cai em Unknown: buscar
        // "notebook <placa-mãe>" em loja seria busca errada (C-10).
        var identity = new NotebookIdentity(
            NotebookKind.Unknown, "ASUS", "PRIME A320M-K");
        Assert.Null(NotebookProfile.SearchTerm(identity));
        Assert.Empty(NotebookProfile.StoreSearches(identity));
    }

    [Fact]
    public void ShareText_PcDeMesaNaoSeChamaNotebook()
    {
        var identity = new NotebookIdentity(
            NotebookKind.Desktop, "Dell Inc.", "Dell G15");
        NotebookSpecs specs = Specs();
        string text = NotebookProfile.ShareText(identity, specs,
            NotebookProfile.Verdict(specs, Evidence(cpuMulti: 8000), Pt), Pt);
        Assert.Contains("Meu PC: Dell G15", text);
        Assert.DoesNotContain("mercadolivre", text);
    }

    [Fact]
    public void StoreSearches_SemModeloNenhumaBusca() =>
        Assert.Empty(NotebookProfile.StoreSearches(
            new NotebookIdentity(NotebookKind.Notebook, "Acer", null)));

    [Fact]
    public void Slug_RemoveAcentoECaractereEspecial() =>
        Assert.Equal("notebook-positivo-visao-r15",
            NotebookProfile.Slug("notebook Positivo Visão R15!"));

    [Fact]
    public void ShareText_ModeloConfigCapacidadesLimitesEBuscaSemSerial()
    {
        var identity = new NotebookIdentity(
            NotebookKind.Notebook, "Acer", "Nitro 5 AN515-57");
        NotebookSpecs specs = Specs();
        NotebookVerdict verdict = NotebookProfile.Verdict(
            specs, Evidence(gpuFps: 72, cpuMulti: 9000), Pt);
        string text = NotebookProfile.ShareText(identity, specs, verdict, Pt);
        Assert.Contains("Meu notebook: Acer Nitro 5 AN515-57", text);
        Assert.Contains("16 GB de RAM", text);
        Assert.Contains("72 FPS", text);
        Assert.Contains("Aguenta bem:", text);
        Assert.Contains("lista.mercadolivre.com.br", text);
        Assert.Contains("configurações diferentes", text);
        Assert.DoesNotContain("série", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C:\\", text);
    }

    [Fact]
    public void Verdict_SoStressTermicoGeraLimiteSemDizerSemTestes()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(), Evidence(maxCpu: 97, maxGpu: 90), Pt);
        Assert.DoesNotContain("Ainda sem testes", v.Headline);
        Assert.Contains(v.Limits, l => l.Contains("95 °C"));
        Assert.Contains(v.Limits, l => l.Contains("88 °C"));
        Assert.Empty(v.Capacities);
    }

    [Fact]
    public void Verdict_SoDiscoNaoDestravaCapacidadeDeCpuEGpu()
    {
        var evidence = new NotebookEvidence(
            null, null, null, null, null, 5000, null, null, null);
        NotebookVerdict v = NotebookProfile.Verdict(Specs(), evidence, Pt);
        Assert.Empty(v.Capacities);
        Assert.DoesNotContain("bem equipado", v.Headline);
    }

    [Fact]
    public void Verdict_PcDeMesaNaoEChamadoDeNotebook()
    {
        NotebookVerdict v = NotebookProfile.Verdict(
            Specs(wear: 80), Evidence(gpuFps: 72, cpuMulti: 9000, maxCpu: 97),
            Pt, NotebookKind.Desktop);
        Assert.StartsWith("PC equilibrado", v.Headline);
        Assert.DoesNotContain(v.Limits, l => l.Contains("Bateria"));
        Assert.DoesNotContain(v.Limits, l => l.Contains("superfície firme"));
    }

    [Fact]
    public void ShareText_IncluiSecaoUsbSemIdentificador()
    {
        var identity = new NotebookIdentity(
            NotebookKind.Notebook, "Acer", "Nitro 5 AN515-57");
        NotebookSpecs specs = Specs();
        UsbSection usb = UsbConnectors.Build(new UsbRawReading(
            new[] { "Intel(R) USB 3.1 eXtensible Host Controller" },
            Array.Empty<UsbHubReading>(),
            new[] { new UsbDeviceReading("USB Receiver", "USB 3.1") },
            new[] { "UCM-UCSI ACPI Device" }));
        string text = NotebookProfile.ShareText(identity, specs,
            NotebookProfile.Verdict(specs, Evidence(cpuMulti: 9000), Pt),
            Pt, usb);
        Assert.Contains("USB e USB-C:", text);
        Assert.Contains("pelo menos uma porta USB-C", text);
        Assert.Contains("USB Receiver", text);
        Assert.DoesNotContain(@"USB\VID", text);
    }

    [Theory]
    [InlineData("Samsung SSD 980 1TB", "SCSI", 1000000000000UL, true)]
    [InlineData("SanDisk Ultra", "USB", 64000000000UL, false)]
    [InlineData("Msft Virtual Disk", "SCSI", 500000000000UL, false)]
    [InlineData("Microsoft Storage Spaces", "SCSI", 500000000000UL, false)]
    [InlineData("Generic SD Card Reader", "SCSI", 0UL, false)]
    [InlineData("KINGSTON SNV2S500G", "SCSI", 0UL, false)]
    public void IsInternalStorage_SoDiscoInternoComTamanho(
        string model, string iface, ulong size, bool expected) =>
        Assert.Equal(expected,
            NotebookProfile.IsInternalStorage(model, iface, size));

    [Fact]
    public void Pagina_NasceSemBotaoMortoNemPainelVazio()
    {
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        foreach (string panel in new[]
                 {
                     "NotebookCapacitiesPanel", "NotebookLimitsPanel",
                     "NotebookMeasurementsPanel", "NotebookStoresPanel",
                 })
            Assert.Contains(
                $"x:Name=\"{panel}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"BtnNotebookCopy\" IsEnabled=\"False\"",
            xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"BtnNotebookPng\" IsEnabled=\"False\"",
            xaml, StringComparison.Ordinal);
        // Painéis da página nascem colapsados (sem título vazio).
        foreach (string panel in new[]
                 {
                     "NotebookCapacitiesPanel", "NotebookLimitsPanel",
                     "NotebookMeasurementsPanel", "NotebookStoresPanel",
                 })
        {
            int at = xaml.IndexOf($"x:Name=\"{panel}\"",
                StringComparison.Ordinal);
            int end = xaml.IndexOf('>', at);
            Assert.Contains("Visibility=\"Collapsed\"",
                xaml[at..end], StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(11, true)]   // DisplayPort embutido (eDP)
    [InlineData(13, true)]   // UDI embutido
    [InlineData(-2147483648, true)]  // bandeira de tela interna sozinha
    [InlineData(-2147483637, true)]  // bandeira + DisplayPort embutido
    [InlineData(-2147483635, true)]  // bandeira + UDI embutido
    [InlineData(10, false)]  // DisplayPort externo
    [InlineData(5, false)]   // HDMI
    [InlineData(6, false)]   // LVDS: conector, nao prova de painel
    [InlineData(15, false)]  // Miracast
    [InlineData(-2147483644, false)] // bandeira + HDMI nao e interno
    [InlineData(0, false)]   // VGA
    [InlineData(-1, false)]  // outro
    [InlineData(-2, false)]  // nao inicializado
    public void IsInternalOutputTechnology_SoEmbutidoOuBandeiraLimpa(
        long technology, bool expected) =>
        Assert.Equal(expected,
            NotebookProfile.IsInternalOutputTechnology(technology));

    [Theory]
    [InlineData(@"DISPLAY\BOE0905\5&ABC&0&UID256_0", @"DISPLAY\BOE0905\5&ABC&0&UID256")]
    [InlineData(@"DISPLAY\DELA0E6\1&XYZ&0&UID0", @"DISPLAY\DELA0E6\1&XYZ&0&UID0")]
    [InlineData(@"display\abc\1_x", @"DISPLAY\ABC\1_X")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void MonitorInstanceKey_SemSufixoNumerico(
        string? instance, string? expected) =>
        Assert.Equal(expected, NotebookProfile.MonitorInstanceKey(instance));

    [Fact]
    public void PickInternalScreen_MonitorExternoMaiorNaoVence()
    {
        var readings = new[]
        {
            new MonitorReading(false, 3840, 2160, 60),
            new MonitorReading(true, 1920, 1080, 60),
        };
        Assert.Equal("1920x1080 @ 60 Hz",
            NotebookProfile.PickInternalScreen(readings));
    }

    [Fact]
    public void PickInternalScreen_SemPainelInternoEAusencia()
    {
        Assert.Null(NotebookProfile.PickInternalScreen(new[]
            { new MonitorReading(false, 3840, 2160, 60) }));
        Assert.Null(NotebookProfile.PickInternalScreen(null));
        Assert.Null(NotebookProfile.PickInternalScreen(new[]
            { new MonitorReading(true, 99999, 99999, 60) }));
    }

    [Fact]
    public void PickInternalScreen_EntreInternosValeOMaior()
    {
        var readings = new[]
        {
            new MonitorReading(true, 1366, 768, 60),
            new MonitorReading(true, 2560, 1440, 165),
        };
        Assert.Equal("2560x1440 @ 165 Hz",
            NotebookProfile.PickInternalScreen(readings));
    }

    [Fact]
    public void Tela_reserva_so_com_uma_leitura_aproveitavel()
    {
        // F06-1: com duas saidas, a maior resolucao atual pode ser a
        // do monitor externo; a reserva nao pode virar "Tela".
        Assert.Equal("1920x1080 @ 60 Hz",
            NotebookProfile.PickFallbackScreen(new string?[] { "1920x1080 @ 60 Hz" }));
        Assert.Null(NotebookProfile.PickFallbackScreen(
            new string?[] { "1920x1080", "3840x2160" }));
        Assert.Null(NotebookProfile.PickFallbackScreen(
            new string?[] { "1920x1080", "1920x1080" }));
        Assert.Null(NotebookProfile.PickFallbackScreen(null));
        Assert.Null(NotebookProfile.PickFallbackScreen(
            new string?[] { null, " " }));
        Assert.Equal("1366x768",
            NotebookProfile.PickFallbackScreen(new string?[] { null, "1366x768" }));
    }

    [Fact]
    public void Tela_final_painel_provado_vence_em_qualquer_tipo()
    {
        Assert.Equal("1920x1080 @ 60 Hz", NotebookProfile.ResolveScreen(
            NotebookKind.Notebook, "1920x1080 @ 60 Hz", "3840x2160"));
        Assert.Equal("1920x1080 @ 60 Hz", NotebookProfile.ResolveScreen(
            NotebookKind.Desktop, "1920x1080 @ 60 Hz", "3840x2160"));
        Assert.Equal("1920x1080 @ 60 Hz", NotebookProfile.ResolveScreen(
            NotebookKind.Unknown, "1920x1080 @ 60 Hz", null));
    }

    [Fact]
    public void Tela_final_notebook_sem_painel_provado_e_ausencia()
    {
        // C-9: notebook de tampa fechada em monitor externo tem
        // uma unica leitura de video — a do externo. Sem painel
        // interno provado, ela nao pode virar "Tela".
        Assert.Null(NotebookProfile.ResolveScreen(
            NotebookKind.Notebook, null, "3840x2160 @ 60 Hz"));
        Assert.Null(NotebookProfile.ResolveScreen(
            NotebookKind.Notebook, " ", "1920x1080"));
        Assert.Null(NotebookProfile.ResolveScreen(
            NotebookKind.Notebook, null, null));
    }

    [Fact]
    public void Tela_final_fora_de_notebook_reserva_continua_valendo()
    {
        Assert.Equal("1920x1080", NotebookProfile.ResolveScreen(
            NotebookKind.Desktop, null, "1920x1080"));
        Assert.Equal("1920x1080", NotebookProfile.ResolveScreen(
            NotebookKind.Unknown, null, "1920x1080"));
        Assert.Null(NotebookProfile.ResolveScreen(
            NotebookKind.Desktop, null, null));
    }
}
