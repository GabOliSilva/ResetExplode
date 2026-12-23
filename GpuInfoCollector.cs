using System.IO;
using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Uma placa de vídeo com os dados no estilo da aba "Graphics Card" do GPU-Z.</summary>
public sealed class GpuInfo
{
    public string Name { get; init; } = "";

    /// <summary>Nome para exibicao (titulo da pagina e secao
    /// IDENTIFICACAO): sem "(R)"/"(TM)", como a pagina Sistema e o
    /// Meu notebook ja mostravam. O Name cru segue interno: e com ele
    /// que os sensores do LibreHardwareMonitor casam por hardware.</summary>
    public string DisplayName => GameCatalog.DisplayGpuName(Name);
    public string Subtitle { get; set; } = "";
    public string Vendor { get; init; } = "";
    public List<InfoNode> Sections { get; } = new();
    internal IntPtr NvmlHandle { get; set; }
    internal ulong VramBytes { get; set; }

    /// <summary>Leituras dinâmicas que o LibreHardwareMonitor não traz (P-state, PerfCap...).</summary>
    public List<KeyValuePair<string, string>> LiveExtras()
    {
        var list = new List<KeyValuePair<string, string>>();
        var h = NvmlHandle;
        if (h == IntPtr.Zero) return list;

        // Leitura implausível da NVML vira ausência, nunca número
        // inventado na tela (mesma régua dos sensores, Qualidade 99).
        if (Nvml.PState(h) is int p && PStatePlausivel(p)) list.Add(new("Estado de desempenho", $"P{p}"));
        if (Nvml.ThrottleReasons(h) is ulong r) list.Add(new("PerfCap (limitador)", PerfCap(r)));
        // MF-ANCORA-NVML-LIMIARES (E1-03): a ancora termica real da
        // placa NVIDIA — limiares que a propria placa informa via
        // NVML, com a margem ate a desaceleracao. Sem leitura, as
        // linhas somem (nunca a regua generica no lugar).
        uint? slowdown = Nvml.TemperatureThresholdC(h, Nvml.ThresholdSlowdown);
        uint? shutdown = Nvml.TemperatureThresholdC(h, Nvml.ThresholdShutdown);
        if (Nvml.ThermalLimitText(slowdown, shutdown) is string limites)
            list.Add(new("Limites térmicos da placa", limites));
        if (Nvml.MarginText((double?)Nvml.GpuTemperatureC(h), slowdown) is string margem)
            list.Add(new("Margem térmica", margem));
        if (Nvml.PowerUsageMw(h) is uint pw && PowerMwPlausivel(pw) && Nvml.PowerLimitMw(h) is uint lim && PowerMwPlausivel(lim) && pw <= 2UL * lim)
            list.Add(new("Consumo / limite", $"{pw / 1000.0:0.0} W · {100.0 * pw / lim:0} %"));
        if (Nvml.Util(h) is Nvml.Utilization u && PercentPlausivel(u.Memory)) list.Add(new("Controlador de memória", $"{u.Memory} %"));
        if (Nvml.EncoderUtil(h) is uint enc && PercentPlausivel(enc)) list.Add(new("Encoder (NVENC)", $"{enc} %"));
        if (Nvml.DecoderUtil(h) is uint dec && PercentPlausivel(dec)) list.Add(new("Decoder (NVDEC)", $"{dec} %"));
        if (Nvml.CurPcieGen(h) is uint g && Nvml.CurPcieWidth(h) is uint w && PciePlausivel(g, w)) list.Add(new("PCIe em uso", $"{PcieName(g)} x{w}"));
        return list;
    }

    internal static bool PercentPlausivel(uint v) => v <= 100;
    internal static bool PStatePlausivel(int p) => p is >= 0 and <= 15;
    internal static bool PciePlausivel(uint gen, uint width) =>
        gen is >= 1 and <= 6 && width is 1 or 2 or 4 or 8 or 16 or 32;

    // Mesma régua fora dos extras ao vivo (ficha, overlay, OC): leitura
    // implausível da NVML vira ausência, nunca número inventado. Tetos
    // generosos para hardware futuro, sem deixar passar lixo de driver.
    internal static bool ClockPlausivel(uint mhz) => mhz is >= 1 and <= 100_000;
    internal static bool PowerMwPlausivel(uint mw) => mw is >= 1 and <= 2_000_000;
    internal static bool CoresPlausivel(uint cores) => cores is >= 1 and <= 1_000_000;
    internal static bool BusWidthPlausivel(uint bits) =>
        bits is >= 32 and <= 16_384 && bits % 32 == 0;
    internal static bool VramTotalPlausivel(ulong bytes) =>
        bytes is >= 1 and <= (1UL << 40);

    /// <summary>Vídeo integrado: Intel (VEN 8086) não tem VRAM própria
    /// — a reserva DXGI é memória do sistema, nunca "GB GDDR" de placa
    /// dedicada, mesmo quando a GPU está fora do banco de fábrica
    /// (C-8). APU de outro fabricante entra pelo tipo de memória do
    /// banco ("Memória do sistema"). Dedicada de verdade (ex.: AMD
    /// 1002 com GDDR) não é integrada.</summary>
    internal static bool IsIntegrated(string? ven, string? memType) =>
        ven == "8086" ||
        memType?.StartsWith("Memória do sistema", StringComparison.Ordinal) == true;

    /// <summary>ID PCI no formato bruto do PNPDeviceID (fabricante,
    /// dispositivo, subfabricante e subdispositivo), para diagnostico.</summary>
    internal static string PciIdText(string ven, string dev, string subVen, string subDev)
    {
        string deviceId = $"{ven} {dev} · {subVen} {subDev}".Trim(' ', '·');
        return deviceId.Length > 0 ? deviceId : "—";
    }

    internal static string PerfCap(ulong r)
    {
        var parts = new List<string>();
        if ((r & 0x4) != 0) parts.Add("Energia");
        if ((r & 0x60) != 0) parts.Add("Térmico");
        if ((r & 0x8) != 0) parts.Add("Redução de velocidade por hardware");
        if ((r & 0x80) != 0) parts.Add("Freio de energia");
        if ((r & 0x2) != 0) parts.Add("Ajuste de clock do aplicativo");
        if ((r & 0x10) != 0) parts.Add("Boost sincronizado");
        if ((r & 0x100) != 0) parts.Add("Ajuste de clock de display");
        ulong unknown = r & ~0x1FFUL;
        // Bit fora da tabela (driver futuro): a tela diz so "outro
        // limitador"; o hexadecimal e detalhe de diagnostico, nao nome.
        if (unknown != 0) parts.Add("Outro limitador");
        if (parts.Count == 0) return (r & 0x1) != 0 ? "Ociosa" : "Nenhum";
        return string.Join(" + ", parts);
    }

    internal static string PcieName(uint gen) => gen switch
    {
        1 => "PCIe 1.1", 2 => "PCIe 2.0", 3 => "PCIe 3.0", 4 => "PCIe 4.0", 5 => "PCIe 5.0", 6 => "PCIe 6.0",
        _ => $"PCIe gen {gen}"
    };
}

public static class GpuInfoCollector
{
    public static List<GpuInfo> Collect()
    {
        var result = new List<GpuInfo>();
        var adapters = Dxgi.Enumerate();
        var nvDevices = Nvml.Devices();

        // Nome do processador, lido uma vez: é ele que desempata o
        // modelo da integrada Intel Sandy/Ivy quando o driver expõe
        // só o nome genérico (IntelIgpuReference, item I-11).
        string cpuName = "";
        try
        {
            using var cpuSearcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
            foreach (ManagementObject cpu in WmiQuery.Objects(cpuSearcher))
            {
                cpuName = cpu["Name"]?.ToString() ?? "";
                if (cpuName.Length > 0) break;
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu-cpu", "Falha ao ler o nome do processador para a ficha da GPU.", ex); }

        using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController");
        foreach (ManagementObject vc in WmiQuery.Objects(searcher))
        {
            // Display virtual/indireto (MS Idd Device) não é GPU.
            if (NotebookProfile.IsVirtualAdapter(
                    vc["Name"]?.ToString())) continue;
            try { result.Add(Build(vc, adapters, nvDevices, cpuName)); }
            catch (Exception ex)
            {
                var g = new GpuInfo { Name = DisplayNameOrFallback(vc["Name"]?.ToString()) };
                g.Sections.Add(new InfoNode { Header = "ERRO" }.Also(n => n.Add("Falha ao ler", UserErrorText.From(ex))));
                result.Add(g);
            }
        }
        // Placa dedicada primeiro (mais VRAM).
        return result.OrderByDescending(g => g.VramBytes).ToList();
    }

    private static InfoNode Also(this InfoNode n, Action<InfoNode> a) { a(n); return n; }

    /// <summary>Pareamento DXGI honesto (G-01 da auditoria de GPU):
    /// VEN/DEV iguais em 2+ adaptadores tornam o casamento ambiguo —
    /// atribuir VRAM/feature level do primeiro a todas as fichas
    /// mostraria dado da outra placa. Ambiguidade vira ausencia e a
    /// ficha cai para NVML/registro.</summary>
    internal static Dxgi.Adapter? PickDxgiAdapter(List<Dxgi.Adapter> adapters, string? ven, string? dev)
    {
        var matches = adapters.Where(a =>
            a.VendorId.ToString("X4", CultureInfo.InvariantCulture) == ven &&
            a.DeviceId.ToString("X4", CultureInfo.InvariantCulture) == dev).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>Pareamento NVML honesto (G-02): DeviceId igual em 2+
    /// dispositivos tornaria o handle ambiguo (sensores/limites da
    /// outra placa). Ambiguidade vira handle zero (ausencia honesta).
    /// </summary>
    internal static IntPtr PickNvmlHandle(List<(IntPtr Handle, Nvml.PciInfo Pci)> devices, uint pciId)
    {
        var matches = devices.Where(d => d.Pci.PciDeviceId == pciId).ToList();
        return matches.Count == 1 ? matches[0].Handle : IntPtr.Zero;
    }

    private static GpuInfo Build(ManagementObject vc, List<Dxgi.Adapter> adapters, List<(IntPtr Handle, Nvml.PciInfo Pci)> nvDevices, string cpuName)
    {
        string name = DisplayNameOrFallback(vc["Name"]?.ToString());
        string pnp = vc["PNPDeviceID"]?.ToString() ?? "";
        var (ven, dev, subDev, subVen, rev) = ParsePnp(pnp);
        string vendor = VendorName(ven);
        var spec = GpuSpecDb.Find(ven, dev, name);
        var dx = PickDxgiAdapter(adapters, ven, dev);

        IntPtr h = IntPtr.Zero;
        if (ven == "10DE")
        {
            uint pciId = (Convert.ToUInt32(dev, 16) << 16) | 0x10DE;
            h = PickNvmlHandle(nvDevices, pciId);
        }

        var pnpProps = PnpProperties(pnp);
        var reg = DriverRegistry(pnpProps.GetValueOrDefault("DEVPKEY_Device_Driver") as string);

        var gpu = new GpuInfo { Name = name, Vendor = vendor, NvmlHandle = h };

        // ---------- Identificação ----------
        var id = Section(gpu, "IDENTIFICAÇÃO");
        id.Add("Nome", GameCatalog.DisplayGpuName(name));
        // Integrada Intel fora do banco de especificações: o modelo
        // de referência (ID PCI ou processador Sandy/Ivy) é melhor
        // que o nome genérico do driver — sem prova, traço (I-11).
        if (ven == "8086" && spec == null)
            id.Add("Modelo integrado (referência)", IntelIgpuReference.Label(name, ven, dev, cpuName) ?? "—");
        id.Add("Chip (referência)", spec?.Chip ?? "—");
        id.Add("Arquitetura (referência)", spec?.Arch ?? "—");
        id.Add("Revisão", RevisionText(rev));
        id.Add("Fabricante da placa", subVen.Length > 0 ? GpuSpecDb.SubvendorName(subVen) : "—");
        // Hexadecimal do PCI fica, mas rotulado como o que e: detalhe
        // tecnico, nao nome de hardware.
        id.Add("ID PCI (técnico)", GpuInfo.PciIdText(ven, dev, subVen, subDev));
        id.Add("Processo (referência)", spec?.Process ?? "—");
        id.Add("Área do die (referência)", spec != null ? $"{spec.DieMm2} mm²" : "—");
        id.Add("Transistores (referência)", spec != null ? $"{spec.TransistorsBi:0.#} bilhões" : "—");
        id.Add("Lançamento (referência)", spec?.Release ?? "—");

        // ---------- Unidades e desempenho teórico ----------
        uint? cores = h != IntPtr.Zero && Nvml.Cores(h) is uint nc && GpuInfo.CoresPlausivel(nc) ? nc : null;
        int shaders = (int)(cores ?? (uint)(spec?.Shaders ?? 0));
        var units = Section(gpu, "UNIDADES DE PROCESSAMENTO");
        if (shaders > 0)
        {
            bool nv = ven == "10DE";
            bool intel = ven == "8086";
            // Shaders por unidade: SM Turing tem 64 CUDA cores (demais NVIDIA, 128);
            // CU AMD tem 64 stream processors; Xe-core Intel tem 128 shaders FP32.
            int perUnit = intel ? 128 : nv && spec?.Arch != "Turing" ? 128 : 64;
            units.Add(nv ? "CUDA cores" : intel ? "Shaders (FP32)" : "Stream processors", $"{shaders:N0}");
            units.Add(nv ? "SMs" : intel ? "Xe-cores" : "Compute units", $"{shaders / perUnit}");
            if (nv && spec != null && spec.Arch is "Blackwell" or "Ada Lovelace" or "Ampere")
            {
                units.Add("Tensor cores", $"{shaders / perUnit * 4}");
                units.Add("RT cores", $"{shaders / perUnit}");
            }
            else if (nv && spec?.Arch == "Turing" && shaders >= 1920)
            {
                // Só as RTX (TU102/104/106) têm RT/Tensor; GTX 16 (TU116/117) não.
                units.Add("Tensor cores", $"{shaders / perUnit * 8}");
                units.Add("RT cores", $"{shaders / perUnit}");
            }
            else if (!nv && !intel && spec != null && (spec.Arch?.StartsWith("RDNA", StringComparison.Ordinal) ?? false))
                units.Add("Ray accelerators", $"{shaders / perUnit}");
            else if (intel && spec?.Arch == "Alchemist")
                units.Add("Unidades de ray tracing", $"{shaders / perUnit}");
        }
        if (spec != null)
        {
            units.Add("ROPs / TMUs (referência)", $"{spec.Rops} / {spec.Tmus}");
            units.Add("Pixel fillrate (referência)", $"{spec.Rops * spec.BoostMHz / 1000.0:0.0} GPixel/s");
            units.Add("Texture fillrate (referência)", $"{spec.Tmus * spec.BoostMHz / 1000.0:0.0} GTexel/s");
            units.Add("FP32 (teórico)", $"{(shaders > 0 ? shaders : spec.Shaders) * 2.0 * spec.BoostMHz / 1e6:0.00} TFLOPS");
        }
        if (units.Children.Count == 0) units.Add("Sem dados", "GPU fora do banco de especificações");

        // ---------- Memória ----------
        var mem = Section(gpu, "MEMÓRIA");
        ulong nvmlVram = h != IntPtr.Zero && Nvml.MemoryInfo(h) is Nvml.Memory nm ? nm.Total : 0;
        ulong regVram = reg.TryGetValue("HardwareInformation.qwMemorySize", out var q) ? AsULong(q) ?? 0 : 0;
        ulong vram = EscolherVram(nvmlVram, dx?.DedicatedVideo ?? 0, regVram);
        gpu.VramBytes = vram;
        bool igpu = GpuInfo.IsIntegrated(ven, spec?.MemType);
        if (igpu || vram < 1UL << 30) mem.Add(igpu ? "Reservada (dedicada)" : "Tamanho", Bytes(vram));
        else
        {
            // Driver reserva parte da VRAM: 12227 MiB reportados = placa de 12 GB (como mostra o GPU-Z).
            mem.Add("Tamanho", $"{NominalVramGb(vram):0} GB ({vram >> 20:N0} MB utilizáveis)");
        }
        if (dx != null && GpuInfo.VramTotalPlausivel(dx.SharedSystem)) mem.Add("Compartilhada do sistema", Bytes(dx.SharedSystem));
        mem.Add("Tipo (referência)", spec?.MemType ?? "—");

        uint? bus = h != IntPtr.Zero && Nvml.BusWidth(h) is uint nb && GpuInfo.BusWidthPlausivel(nb) ? nb : null;
        uint? memClock = h != IntPtr.Zero && Nvml.MaxClock(h, Nvml.ClockMem) is uint nmc && GpuInfo.ClockPlausivel(nmc) ? nmc : null;
        if (bus is uint b) mem.Add("Barramento", $"{b} bits");
        if (memClock is uint mc)
        {
            // A NVML reporta metade da taxa efetiva (GDDR6/6X/7): 14001 MHz → 28 Gbps.
            double gbps = EffectiveGbps(mc);
            mem.Add("Clock da memória", $"{mc} MHz ({gbps:0.0} Gbps efetivos)");
            if (bus is uint bw) mem.Add("Largura de banda", $"{MemoryBandwidthGBs(mc, bw):0.0} GB/s");
        }
        if (h != IntPtr.Zero && Nvml.Bar1(h) is Nvml.Memory bar && GpuInfo.VramTotalPlausivel(bar.Total))
            mem.Add("Resizable BAR", bar.Total > 256UL * 1024 * 1024 ? $"Ativado (BAR1 {Bytes(bar.Total)})" : "Desativado");

        // ---------- Clocks ----------
        var clk = Section(gpu, "CLOCKS");
        if (spec != null)
        {
            clk.Add("Base (referência)", $"{spec.BaseMHz} MHz");
            clk.Add("Boost (referência)", $"{spec.BoostMHz} MHz");
        }
        if (h != IntPtr.Zero)
        {
            if (Nvml.MaxClock(h, Nvml.ClockGraphics) is uint g && GpuInfo.ClockPlausivel(g)) clk.Add("Máximo (curva V/F)", $"{g} MHz");
            if (Nvml.MaxClock(h, Nvml.ClockVideo) is uint v && GpuInfo.ClockPlausivel(v)) clk.Add("Video engine máx.", $"{v} MHz");
        }
        if (clk.Children.Count == 0) clk.Add("Sem dados", "—");

        // ---------- Barramento ----------
        var pcie = Section(gpu, "BARRAMENTO");
        uint? maxGen = h != IntPtr.Zero ? Nvml.MaxPcieGen(h) : null;
        uint? maxW = h != IntPtr.Zero ? Nvml.MaxPcieWidth(h) : null;
        maxGen ??= AsUInt(pnpProps.GetValueOrDefault("DEVPKEY_PciDevice_MaxLinkSpeed"));
        maxW ??= AsUInt(pnpProps.GetValueOrDefault("DEVPKEY_PciDevice_MaxLinkWidth"));
        uint? curGen = h != IntPtr.Zero ? Nvml.CurPcieGen(h) : AsUInt(pnpProps.GetValueOrDefault("DEVPKEY_PciDevice_CurrentLinkSpeed"));
        uint? curW = h != IntPtr.Zero ? Nvml.CurPcieWidth(h) : AsUInt(pnpProps.GetValueOrDefault("DEVPKEY_PciDevice_CurrentLinkWidth"));
        if (maxGen is uint mg && maxW is uint mw && GpuInfo.PciePlausivel(mg, mw)) pcie.Add("Interface", $"{GpuInfo.PcieName(mg)} x{mw}");
        if (curGen is uint cg && curW is uint cw && GpuInfo.PciePlausivel(cg, cw))
            pcie.Add("Em uso agora", $"{GpuInfo.PcieName(cg)} x{cw}" + (maxGen > curGen ? " (economia de energia em repouso)" : ""));
        // A string do Windows vem em inglês e em jargão de barramento
        // ("PCI bus 1, device 0, function 0"): só entra traduzida e
        // formatada; fora do formato esperado, a linha é omitida.
        if (pnpProps.GetValueOrDefault("DEVPKEY_Device_LocationInfo") is string loc &&
            LocationText(loc) is string locationText) pcie.Add("Localização", locationText);

        // ---------- Energia (NVIDIA) ----------
        if (h != IntPtr.Zero || spec?.TdpW > 0)
        {
            var pwr = Section(gpu, "ENERGIA");
            if (spec?.TdpW > 0) pwr.Add("TDP (referência)", $"{spec.TdpW} W");
            if (h != IntPtr.Zero)
            {
                if (Nvml.PowerLimitMw(h) is uint lim && GpuInfo.PowerMwPlausivel(lim)) pwr.Add("Limite atual", $"{lim / 1000.0:0} W");
                if (Nvml.PowerDefaultMw(h) is uint def && GpuInfo.PowerMwPlausivel(def)) pwr.Add("Limite padrão da placa", $"{def / 1000.0:0} W");
                if (Nvml.PowerConstraintsMw(h) is { } pc && GpuInfo.PowerMwPlausivel(pc.Min) && GpuInfo.PowerMwPlausivel(pc.Max) && pc.Min <= pc.Max)
                    pwr.Add("Faixa ajustável", $"{pc.Min / 1000.0:0} – {pc.Max / 1000.0:0} W");
            }
        }

        // ---------- Driver e BIOS ----------
        var drv = Section(gpu, "DRIVER E BIOS");
        string? vbios = h != IntPtr.Zero ? Nvml.Vbios(h) : null;
        vbios ??= RegString(reg, "HardwareInformation.BiosString");
        drv.Add("BIOS (VBIOS)", vbios ?? "—");
        string wmiVer = vc["DriverVersion"]?.ToString() ?? "—";
        string? nvVer = h != IntPtr.Zero ? Nvml.DriverVersion() : null;
        drv.Add("Versão do driver", nvVer != null ? $"{nvVer} ({wmiVer})" : wmiVer);
        if (vc["DriverDate"] is string dd && dd.Length >= 8)
            drv.Add("Data do driver", SystemInfoCollector.WmiDate(dd));
        drv.Add("Assinatura digital", DriverSigner(pnp));
        if (h != IntPtr.Zero)
        {
            if (Nvml.CudaVersion() is string cuda) drv.Add("Versão CUDA", cuda);
            if (Nvml.ComputeCapability(h) is string cc) drv.Add("Compute capability", cc);
        }

        // ---------- Tecnologias ----------
        var tech = Section(gpu, "TECNOLOGIAS");
        string? fl = dx?.FeatureLevel;
        string directX = DirectXName(fl);
        if (directX == "—")
            directX = ReferenceDirectXName(gpu.Name, ven, dev) ?? "—";
        tech.Add("DirectX", directX);
        var apis = new List<string>();
        if (ven == "10DE" && File.Exists(Path.Combine(Environment.SystemDirectory, "nvcuda.dll"))) apis.Add("CUDA");
        if (File.Exists(Path.Combine(Environment.SystemDirectory, "OpenCL.dll"))) apis.Add("OpenCL");
        if (File.Exists(Path.Combine(Environment.SystemDirectory, "vulkan-1.dll"))) apis.Add("Vulkan");
        if (fl != null) { apis.Add("DirectCompute"); apis.Add("DirectML"); }
        if (ven == "10DE") apis.Add("PhysX");
        tech.Add("APIs", apis.Count > 0 ? string.Join(" · ", apis) : "—");
        if (spec?.Arch != null && GpuSpecDb.ArchFeatures.TryGetValue(spec.Arch, out var feats)) tech.Add("Recursos da arquitetura", feats);

        string memLabel = spec?.MemType?.StartsWith("GDDR", StringComparison.Ordinal) == true ? spec.MemType : "";
        gpu.Subtitle = string.Join("  ·  ", new[]
        {
            spec?.Chip, spec?.Arch, spec?.Process,
            vram >= 1UL << 30 && !igpu ? $"{NominalVramGb(vram):0} GB {memLabel}".Trim() : null,
            subVen.Length > 0 ? GpuSpecDb.SubvendorName(subVen) : null
        }.Where(s => !string.IsNullOrEmpty(s)));
        return gpu;
    }

    private static InfoNode Section(GpuInfo g, string title)
    {
        var n = new InfoNode { Header = title };
        g.Sections.Add(n);
        return n;
    }

    /// <summary>Propriedades de dispositivo (link PCIe, chave do driver...) via Win32_PnPEntity.GetDeviceProperties.</summary>
    private static Dictionary<string, object?> PnpProperties(string pnpId)
    {
        var dict = new Dictionary<string, object?>();
        if (pnpId.Length == 0) return dict;
        try
        {
            // Instanciar pelo caminho do objeto falha ("Não encontrado"); via consulta funciona.
            using var s = new ManagementObjectSearcher($"SELECT * FROM Win32_PnPEntity WHERE DeviceID='{WqlLiteral(pnpId)}'");
            foreach (ManagementObject mo in WmiQuery.Objects(s))
            {
                using var input = mo.GetMethodParameters("GetDeviceProperties");
                input["devicePropertyKeys"] = new[]
                {
                    "DEVPKEY_PciDevice_CurrentLinkSpeed", "DEVPKEY_PciDevice_CurrentLinkWidth",
                    "DEVPKEY_PciDevice_MaxLinkSpeed", "DEVPKEY_PciDevice_MaxLinkWidth",
                    "DEVPKEY_Device_Driver", "DEVPKEY_Device_LocationInfo"
                };
                using var output = mo.InvokeMethod("GetDeviceProperties", input, null);
                if (output?["deviceProperties"] is ManagementBaseObject[] props)
                    foreach (var p in props)
                    {
                        using (p)
                            if (p["KeyName"] is string k) dict[k] = p["Data"];
                    }
                break; // só o primeiro dispositivo com esse ID
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao ler propriedades da GPU.", ex); }
        return dict;
    }

    /// <summary>Teto de valores examinados na chave de classe do
    /// driver de vídeo (o normal é dezenas).</summary>
    internal const int MaxDriverValueScan = 1_000;

    /// <summary>Valores "HardwareInformation.*" da chave de classe do driver de vídeo.</summary>
    private static Dictionary<string, object> DriverRegistry(string? driverKey)
    {
        var dict = new Dictionary<string, object>();
        if (!IsDriverClassKey(driverKey)) return dict;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Control\Class\{driverKey}");
            if (key == null) return dict;
            var names = AppInstaller.ValueNamesCapped(
                key, MaxDriverValueScan, out bool truncated);
            if (truncated)
                AppLog.WarnOnce("gpu",
                    $"Registro da GPU com valores demais: só os primeiros {MaxDriverValueScan} foram examinados.");
            foreach (var n in names)
                if (n.StartsWith("HardwareInformation.", StringComparison.Ordinal) && key.GetValue(n) is object v) dict[n] = v;
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao ler o registro da GPU.", ex); }
        return dict;
    }

    /// <summary>
    /// Literal WQL entre aspas simples: barra e aspa escapadas, para um
    /// DeviceID inesperado não quebrar nem alterar a consulta.
    /// </summary>
    /// <summary>
    /// Localização PCI do Windows ("PCI bus 1, device 0, function 0")
    /// em português legível; formato diferente devolve null e a linha
    /// some em vez de exibir a string crua em inglês.
    /// </summary>
    internal static string? LocationText(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        var m = System.Text.RegularExpressions.Regex.Match(location.Trim(),
            @"^PCI bus (\d+), device (\d+), function (\d+)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success
            ? $"Barramento PCI {m.Groups[1].Value}, dispositivo {m.Groups[2].Value}, função {m.Groups[3].Value}"
            : null;
    }

    internal static string WqlLiteral(string? value) =>
        (value ?? "")
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "\\'", StringComparison.Ordinal);

    /// <summary>
    /// Chave de classe do driver só no formato esperado {GUID}\\NNNN:
    /// qualquer outra coisa (.., outra chave) é recusada sem abrir registro.
    /// </summary>
    internal static bool IsDriverClassKey(string? driverKey) =>
        driverKey != null && Regex.IsMatch(driverKey,
            @"^\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}\\[0-9]{4}$");

    /// <summary>Alguns drivers gravam strings como REG_BINARY UTF-16.</summary>
    private static string? RegString(Dictionary<string, object> reg, string name) =>
        reg.TryGetValue(name, out var v) ? RegStringValue(v) : null;

    /// <summary>Valor de registro como texto (REG_BINARY UTF-16 ou string), sem NULs finais.</summary>
    internal static string? RegStringValue(object? v)
    {
        if (v == null) return null;
        string s = v is byte[] bytes ? System.Text.Encoding.Unicode.GetString(bytes) : v.ToString() ?? "";
        s = s.TrimEnd('\0').Trim();
        return s.Length > 0 ? s : null;
    }

    /// <summary>IDs do PNPDeviceID (VEN/DEV/SUBSYS/REV); ausentes viram vazio.</summary>
    internal static (string Ven, string Dev, string SubDev, string SubVen, string Rev) ParsePnp(string? pnp)
    {
        var m = Regex.Match(pnp ?? "", @"VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})(?:&SUBSYS_([0-9A-F]{4})([0-9A-F]{4}))?(?:&REV_([0-9A-F]{2}))?",
                            RegexOptions.IgnoreCase);
        string G(int i) => m.Groups[i].Value.ToUpperInvariant();
        return (G(1), G(2), G(3), G(4), G(5));
    }

    /// <summary>Nome da GPU para exibição: vazio/espaços do WMI não
    /// viram título em branco nem "GPU" genérico seco.</summary>
    internal static string DisplayNameOrFallback(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "GPU não identificada" : name.Trim();

    internal static string VendorName(string? ven) => ven switch
    {
        // Fora da tabela o código VEN é hexadecimal PCI, não marca:
        // a tela diz "Não identificado" (o código fica na linha
        // "ID PCI (técnico)"), como o subfabricante e a RAM já fazem.
        "10DE" => "NVIDIA", "1002" => "AMD", "8086" => "Intel", _ => "Não identificado"
    };

    /// <summary>VRAM nominal como o GPU-Z (12227 MiB reportados = placa de 12 GB).</summary>
    /// <summary>VRAM da primeira fonte plausível (NVML, DXGI,
    /// registro): a régua vale para as três — lixo de driver no
    /// registro (ex.: 2^62) não vira tamanho exibido.</summary>
    internal static ulong EscolherVram(ulong nvml, ulong dxgi, ulong registro) =>
        GpuInfo.VramTotalPlausivel(nvml) ? nvml
        : GpuInfo.VramTotalPlausivel(dxgi) ? dxgi
        : GpuInfo.VramTotalPlausivel(registro) ? registro : 0;

    internal static double NominalVramGb(ulong vramBytes) =>
        vramBytes == 0 ? 0 : Math.Ceiling(vramBytes / (double)(1UL << 30) - 0.15);

    /// <summary>Taxa efetiva da memória: a NVML reporta metade (14001 MHz = 28 Gbps).</summary>
    internal static double EffectiveGbps(uint memClockMHz) => memClockMHz * 2.0 / 1000.0;

    internal static double MemoryBandwidthGBs(uint memClockMHz, uint busBits) =>
        EffectiveGbps(memClockMHz) * busBits / 8;

    /// <summary>Nome do DirectX pelo nível de recurso REAL: o
    /// fallback antigo chamava qualquer nível de "DirectX 12",
    /// inclusive 11_1/11_0 — a ficha afirmava um DirectX que a
    /// placa não tem nesse nível. Nível fora das gerações
    /// conhecidas é exibido como nível, sem marca inventada.</summary>
    private static string DirectXByLevel(string featureLevel)
    {
        string dotted = featureLevel.Replace('_', '.');
        string major = featureLevel.Split('_')[0];
        return major is "12" or "11" or "10" or "9"
            ? $"DirectX {major} ({dotted})"
            : $"Nível de recurso {dotted}";
    }

    /// <summary>Revisão do chip: é o byte hexadecimal do
    /// REV_ do PNP ("A1"), código técnico sem significado para
    /// quem lê — exibido com o rótulo, como o ID PCI da mesma
    /// seção. Sem revisão, traço.</summary>
    internal static string RevisionText(string? rev) =>
        string.IsNullOrEmpty(rev) ? "—" : $"{rev} (código PCI, técnico)";

    /// <summary>
    /// DirectX de referência (rótulo "(referência)", como as demais
    /// linhas do banco) para iGPU legada conhecida cujo nível de
    /// recurso a sonda não leu — caso real da HD Graphics do
    /// i5-2500 (Sandy Bridge, DX 10.1) no relatório da v0.17.89,
    /// que saía "—". Nome fora da lista fechada continua "—":
    /// sem prova, não chuta geração.
    /// </summary>
    internal static string? ReferenceDirectXName(string? gpuName) =>
        ReferenceDirectXName(gpuName, null, null);

    /// <summary>Rota por ID PCI (C-1 da onda de 24 agentes): o
    /// driver da HD Graphics Sandy Bridge expoe o nome generico
    /// "Intel(R) HD Graphics", sem o sufixo 2000/3000 que a rota por
    /// nome exige — a ficha seguia "—" na maquina real do amigo de
    /// Gabriel. O Device ID PCI da geracao e prova mais forte que o
    /// nome: IDs Sandy Bridge (GT1/GT2, desktop, movel e servidor)
    /// sao DirectX 10.1. Fora da lista fechada, nada muda.</summary>
    internal static string? ReferenceDirectXName(string? gpuName, string? ven, string? dev)
    {
        if (ven == "8086" && dev is "0102" or "0112" or "0122" or "0106" or "0116" or "0126" or "010A")
            return "DirectX 10.1 (referência)";
        if (string.IsNullOrWhiteSpace(gpuName)) return null;
        string name = gpuName.ToUpperInvariant();
        if (name.Contains("HD GRAPHICS 2000", StringComparison.Ordinal) ||
            name.Contains("HD GRAPHICS 3000", StringComparison.Ordinal))
            return "DirectX 10.1 (referência)";
        if (name.Contains("HD GRAPHICS 2500", StringComparison.Ordinal) ||
            name.Contains("HD GRAPHICS 4000", StringComparison.Ordinal))
            return "DirectX 11 (referência)";
        if (name.Contains("HD GRAPHICS 4200", StringComparison.Ordinal) ||
            name.Contains("HD GRAPHICS 4400", StringComparison.Ordinal) ||
            name.Contains("HD GRAPHICS 4600", StringComparison.Ordinal) ||
            name.Contains("HD GRAPHICS 5000", StringComparison.Ordinal) ||
            name.Contains("HD GRAPHICS P4600", StringComparison.Ordinal))
            return "DirectX 11.1 (referência)";
        return null;
    }

    internal static string DirectXName(string? featureLevel) => featureLevel switch
    {
        "12_2" => "DirectX 12 Ultimate (12_2)",
        null => "—",
        "" => "—",
        _ => DirectXByLevel(featureLevel)
    };

    private static string DriverSigner(string pnpId)
    {
        try
        {
            using var s = new ManagementObjectSearcher(
                $"SELECT IsSigned, Signer FROM Win32_PnPSignedDriver WHERE DeviceID='{WqlLiteral(pnpId)}'");
            foreach (ManagementObject d in WmiQuery.Objects(s))
            {
                bool signed = d["IsSigned"] is bool b && b;
                string signer = d["Signer"]?.ToString() ?? "";
                if (!signed) return "Não assinado";
                return signer.Contains("Windows Hardware Compatibility", StringComparison.OrdinalIgnoreCase)
                    ? "WHQL (Microsoft)" : $"Assinado · {signer}";
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao ler o assinante do driver da GPU.", ex); }
        return "—";
    }

    internal static uint? AsUInt(object? v)
    {
        try { return v == null || v is DBNull ? null : Convert.ToUInt32(v, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    internal static ulong? AsULong(object? v)
    {
        try { return v == null || v is DBNull ? null : Convert.ToUInt64(v, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    internal static string Bytes(ulong b)
    {
        if (b == 0) return "—";
        double v = b;
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return $"{v:0.#} {u[i]}";
    }
}






