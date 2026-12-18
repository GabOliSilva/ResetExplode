using System.Runtime.InteropServices;
using System.Text;

namespace ResetExplode;

/// <summary>P/Invoke mínimo da NVML (nvml.dll, instalada junto com o driver NVIDIA).</summary>
internal static class Nvml
{
    private const string Dll = "nvml.dll";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct PciInfo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)] public string BusIdLegacy;
        public uint Domain, Bus, Device;
        public uint PciDeviceId;    // (device << 16) | vendor
        public uint PciSubSystemId; // (subsys << 16) | subvendor
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string BusId;
    }

    public struct Memory { public ulong Total, Free, Used; } // mesmo layout de nvmlBAR1Memory_t
    public struct Utilization { public uint Gpu, Memory; }

    public const int ClockGraphics = 0, ClockSm = 1, ClockMem = 2, ClockVideo = 3;

    [DllImport(Dll, EntryPoint = "nvmlInit_v2")] private static extern int nvmlInit();
    [DllImport(Dll, EntryPoint = "nvmlDeviceGetCount_v2")] private static extern int nvmlDeviceGetCount(out uint count);
    [DllImport(Dll, EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] private static extern int nvmlDeviceGetHandleByIndex(uint index, out IntPtr device);
    [DllImport(Dll, EntryPoint = "nvmlDeviceGetPciInfo_v3")] private static extern int nvmlDeviceGetPciInfo(IntPtr device, out PciInfo pci);
    [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int nvmlDeviceGetVbiosVersion(IntPtr device, byte[] version, uint length);
    [DllImport(Dll, CharSet = CharSet.Ansi)] private static extern int nvmlSystemGetDriverVersion(byte[] version, uint length);
    [DllImport(Dll, EntryPoint = "nvmlSystemGetCudaDriverVersion_v2")] private static extern int nvmlSystemGetCudaDriverVersion(out int version);
    [DllImport(Dll)] private static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out Memory memory);
    [DllImport(Dll)] private static extern int nvmlDeviceGetBAR1MemoryInfo(IntPtr device, out Memory bar1);
    [DllImport(Dll)] private static extern int nvmlDeviceGetMemoryBusWidth(IntPtr device, out uint width);
    [DllImport(Dll)] private static extern int nvmlDeviceGetNumGpuCores(IntPtr device, out uint cores);
    [DllImport(Dll)] private static extern int nvmlDeviceGetCudaComputeCapability(IntPtr device, out int major, out int minor);
    [DllImport(Dll)] private static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr device, out uint gen);
    [DllImport(Dll)] private static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr device, out uint width);
    [DllImport(Dll)] private static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr device, out uint gen);
    [DllImport(Dll)] private static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr device, out uint width);
    [DllImport(Dll)] private static extern int nvmlDeviceGetMaxClockInfo(IntPtr device, int type, out uint mhz);
    [DllImport(Dll)] private static extern int nvmlDeviceGetClockInfo(IntPtr device, int type, out uint mhz);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr device, out uint mw);
    [DllImport(Dll)] private static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr device, out uint mw);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr device, out uint minMw, out uint maxMw);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint mw);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPerformanceState(IntPtr device, out int pstate);
    [DllImport(Dll)] private static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr device, out ulong reasons);
    [DllImport(Dll)] private static extern int nvmlDeviceGetEncoderUtilization(IntPtr device, out uint util, out uint periodUs);
    [DllImport(Dll)] private static extern int nvmlDeviceGetDecoderUtilization(IntPtr device, out uint util, out uint periodUs);
    [DllImport(Dll)] private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization util);

    private static bool? _ok;

    /// <summary>Inicializa uma única vez; false se não houver driver NVIDIA.</summary>
    public static bool Available
    {
        get
        {
            _ok ??= Call(() => nvmlInit());
            return _ok.Value;
        }
    }

    /// <summary>Executa uma chamada NVML tolerando DLL/função ausentes (drivers antigos).</summary>
    internal static bool Call(Func<int> f)
    {
        try { return f() == 0; }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
        catch (BadImageFormatException) { return false; } // DLL de outra arquitetura = indisponível
    }

    /// <summary>Versão CUDA do driver: 12040 vira "12.4" (o dígito de patch é descartado).</summary>
    internal static string FormatCudaVersion(int v) => v <= 0 ? "0.0" : $"{v / 1000}.{v % 1000 / 10}";

    internal static string FormatComputeCapability(int major, int minor) =>
        $"{Math.Max(0, major)}.{Math.Max(0, minor)}";

    // NVML somente leitura nesta fase: nenhuma declaração de escrita de
    // potência/clock existe no binário. Reintroduzir exige decisão própria,
    // supervisão térmica, rollback e guarda automatizada.

    public static List<(IntPtr Handle, PciInfo Pci)> Devices()
    {
        var list = new List<(IntPtr, PciInfo)>();
        uint n = 0;
        if (!Available || !Call(() => nvmlDeviceGetCount(out n))) return list;
        for (uint i = 0; i < n; i++)
        {
            IntPtr h = IntPtr.Zero;
            PciInfo pci = default;
            if (Call(() => nvmlDeviceGetHandleByIndex(i, out h)) && Call(() => nvmlDeviceGetPciInfo(h, out pci)))
                list.Add((h, pci));
        }
        return list;
    }

    public static string? DriverVersion()
    {
        var buffer = new byte[96];
        return Call(() => nvmlSystemGetDriverVersion(buffer, (uint)buffer.Length))
            ? AnsiText(buffer) : null;
    }

    private static string AnsiText(byte[] buffer)
    {
        int end = Array.IndexOf(buffer, (byte)0);
        return Encoding.ASCII.GetString(buffer, 0, end < 0 ? buffer.Length : end);
    }

    public static string? CudaVersion()
    {
        int v = 0;
        return Call(() => nvmlSystemGetCudaDriverVersion(out v)) ? FormatCudaVersion(v) : null;
    }

    public static string? Vbios(IntPtr h)
    {
        var buffer = new byte[64];
        return Call(() => nvmlDeviceGetVbiosVersion(h, buffer, (uint)buffer.Length))
            ? AnsiText(buffer) : null;
    }

    public static Memory? MemoryInfo(IntPtr h) { Memory m = default; return Call(() => nvmlDeviceGetMemoryInfo(h, out m)) ? m : null; }
    public static Memory? Bar1(IntPtr h) { Memory m = default; return Call(() => nvmlDeviceGetBAR1MemoryInfo(h, out m)) ? m : null; }
    public static uint? BusWidth(IntPtr h) => U(h, nvmlDeviceGetMemoryBusWidth);
    public static uint? Cores(IntPtr h) => U(h, nvmlDeviceGetNumGpuCores);
    public static uint? MaxPcieGen(IntPtr h) => U(h, nvmlDeviceGetMaxPcieLinkGeneration);
    public static uint? MaxPcieWidth(IntPtr h) => U(h, nvmlDeviceGetMaxPcieLinkWidth);
    public static uint? CurPcieGen(IntPtr h) => U(h, nvmlDeviceGetCurrPcieLinkGeneration);
    public static uint? CurPcieWidth(IntPtr h) => U(h, nvmlDeviceGetCurrPcieLinkWidth);
    public static uint? PowerDefaultMw(IntPtr h) => U(h, nvmlDeviceGetPowerManagementDefaultLimit);
    public static uint? PowerLimitMw(IntPtr h) => U(h, nvmlDeviceGetEnforcedPowerLimit);
    // O-2: consumo NVML era consultado 3x no mesmo tick (amostra da
    // visão geral, componentes e painel do stress), cada consulta
    // cruzando para o driver. A leitura vale por meio segundo — os
    // consumidores do mesmo tick compartilham a mesma medição e
    // nenhum uso é controle de segurança (a parada do stress é por
    // temperatura). Cache por handle; leitura nova fora da janela.
    private static readonly Dictionary<IntPtr, (long At, uint? Value)> _powerCache = new();
    private static readonly object _powerCacheGate = new();

    /// <summary>Regra pura da janela do cache de consumo: sem leitura
    /// anterior (carimbo negativo), relógio voltando atrás ou idade de
    /// meio segundo ou mais, consulta de novo.</summary>
    internal static bool PowerCacheFresh(long cachedAt, long now, long frequency) =>
        cachedAt >= 0 && now >= cachedAt && now - cachedAt < frequency / 2;

    public static uint? PowerUsageMw(IntPtr h)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        lock (_powerCacheGate)
        {
            if (_powerCache.TryGetValue(h, out var c) &&
                PowerCacheFresh(c.At, now, System.Diagnostics.Stopwatch.Frequency))
                return c.Value;
        }
        uint? value = U(h, nvmlDeviceGetPowerUsage);
        lock (_powerCacheGate) _powerCache[h] = (now, value);
        return value;
    }

    public static uint? MaxClock(IntPtr h, int type) { uint v = 0; return Call(() => nvmlDeviceGetMaxClockInfo(h, type, out v)) ? v : null; }
    public static uint? Clock(IntPtr h, int type) { uint v = 0; return Call(() => nvmlDeviceGetClockInfo(h, type, out v)) ? v : null; }

    public static (uint Min, uint Max)? PowerConstraintsMw(IntPtr h)
    {
        uint a = 0, b = 0;
        return Call(() => nvmlDeviceGetPowerManagementLimitConstraints(h, out a, out b)) ? (a, b) : null;
    }

    public static string? ComputeCapability(IntPtr h)
    {
        int a = 0, b = 0;
        return Call(() => nvmlDeviceGetCudaComputeCapability(h, out a, out b)) ? FormatComputeCapability(a, b) : null;
    }

    public static int? PState(IntPtr h) { int v = 0; return Call(() => nvmlDeviceGetPerformanceState(h, out v)) ? v : null; }
    public static ulong? ThrottleReasons(IntPtr h) { ulong v = 0; return Call(() => nvmlDeviceGetCurrentClocksThrottleReasons(h, out v)) ? v : null; }
    public static uint? EncoderUtil(IntPtr h) { uint v = 0; return Call(() => nvmlDeviceGetEncoderUtilization(h, out v, out _)) ? v : null; }
    public static uint? DecoderUtil(IntPtr h) { uint v = 0; return Call(() => nvmlDeviceGetDecoderUtilization(h, out v, out _)) ? v : null; }
    public static Utilization? Util(IntPtr h) { Utilization u = default; return Call(() => nvmlDeviceGetUtilizationRates(h, out u)) ? u : null; }

    internal delegate int UFunc(IntPtr h, out uint v);
    internal static uint? U(IntPtr h, UFunc f) { uint v = 0; return Call(() => f(h, out v)) ? v : null; }
}

