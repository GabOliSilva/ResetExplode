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

    // nvmlTemperatureThresholds_t / nvmlTemperatureSensors_t (NVML oficial).
    public const int ThresholdShutdown = 0, ThresholdSlowdown = 1;
    public const int TemperatureSensorGpu = 0;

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
    [DllImport(Dll)] private static extern int nvmlDeviceGetTemperatureThreshold(IntPtr device, int type, out uint value);
    [DllImport(Dll)] private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint value);

    private static bool? _ok;
    private static readonly object _initGate = new();

    /// <summary>Inicializa uma única vez; false se não houver driver NVIDIA.
    /// A trava (MF-NVML-INICIALIZACAO) impede duas threads na primeira
    /// leitura de executarem nvmlInit em corrida: a inicialização
    /// acontece uma vez e as demais só leem o resultado pronto.</summary>
    public static bool Available
    {
        get
        {
            lock (_initGate)
            {
                _ok ??= Call(() => nvmlInit());
                return _ok.Value;
            }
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

    internal delegate int TFunc(IntPtr h, int type, out uint v);
    internal static uint? T(IntPtr h, int type, TFunc f) { uint v = 0; return Call(() => f(h, type, out v)) ? v : null; }

    /// <summary>Limiar termico lido da propria placa (desaceleracao ou
    /// desligamento, conforme a constante Threshold*). null quando a
    /// NVML nao responde: a ausencia e honesta, nunca numero inventado.</summary>
    public static uint? TemperatureThresholdC(IntPtr h, int type) => T(h, type, nvmlDeviceGetTemperatureThreshold);

    /// <summary>Temperatura atual da GPU pela NVML (sensor 0).</summary>
    public static uint? GpuTemperatureC(IntPtr h) => T(h, TemperatureSensorGpu, nvmlDeviceGetTemperature);

    /// <summary>Regua de plausibilidade de limiar termico de GPU:
    /// placas reais ficam entre 30 e 130 °C; fora disso e lixo de
    /// driver e vira ausencia.</summary>
    internal static bool ThresholdPlausivel(uint c) => c is >= 30 and <= 130;

    /// <summary>Texto puro dos limites termicos lidos da placa
    /// (MF-ANCORA-NVML-LIMIARES, E1-03): so entra limiar plausivel;
    /// par incoerente (desligamento abaixo da desaceleracao) vira
    /// ausencia; sem nenhum limiar, null — a linha some da tela em
    /// vez de mostrar a regua generica como se fosse da placa.</summary>
    internal static string? ThermalLimitText(uint? slowdown, uint? shutdown)
    {
        uint? s = slowdown is uint sv && ThresholdPlausivel(sv) ? sv : null;
        uint? d = shutdown is uint dv && ThresholdPlausivel(dv) ? dv : null;
        if (s is uint a && d is uint b && b < a) return null;
        if (s is uint x && d is uint y)
            return $"Reduz o clock a partir de {x} °C e desliga por segurança a {y} °C (limites lidos da própria placa)";
        if (s is uint only)
            return $"Reduz o clock a partir de {only} °C (limite lido da própria placa)";
        if (d is uint onlyD)
            return $"Desliga por segurança a {onlyD} °C (limite lido da própria placa)";
        return null;
    }

    /// <summary>Texto puro da margem ate a desaceleracao termica:
    /// temperatura ou limiar ausentes/implausiveis devolvem null
    /// (sem margem inventada). Margem positiva arredonda para cima:
    /// faltar 12,6 °C nunca vira "faltam 0 °C".</summary>
    internal static string? MarginText(double? temperatureC, uint? slowdownC)
    {
        if (temperatureC is not double t || !double.IsFinite(t) || t <= 0 || t > 130) return null;
        if (slowdownC is not uint s || !ThresholdPlausivel(s)) return null;
        double margin = s - t;
        if (margin > 0)
            return $"Faltam {(int)Math.Ceiling(margin)} °C para a placa começar a reduzir o clock (limite de {s} °C lido da própria placa)";
        return $"A placa já atingiu o limite de redução de clock ({s} °C, lido da própria placa): agora {t:0} °C";
    }

    internal delegate int UFunc(IntPtr h, out uint v);
    internal static uint? U(IntPtr h, UFunc f) { uint v = 0; return Call(() => f(h, out v)) ? v : null; }
}


