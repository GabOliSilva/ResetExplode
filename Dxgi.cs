using System.Runtime.InteropServices;

namespace ResetExplode;

/// <summary>Enumera adaptadores via DXGI (VRAM real, sem o limite de 4 GB do WMI) e testa o feature level do Direct3D: primeiro o 12; sem ele, o 11 (placa legada sem Direct3D 12).</summary>
internal static class Dxgi
{
    public sealed record Adapter(string Description, uint VendorId, uint DeviceId,
                          ulong DedicatedVideo, ulong DedicatedSystem, ulong SharedSystem, string? FeatureLevel);

    public static List<Adapter> Enumerate()
    {
        var list = new List<Adapter>();
        try
        {
            var iid = typeof(IDXGIFactory1).GUID;
            if (CreateDXGIFactory1(ref iid, out var factory) < 0) return list;
            for (uint i = 0; factory.EnumAdapters1(i, out var a) == 0; i++)
            {
                if (a.GetDesc1(out var d) == 0 && !IsSoftwareAdapter(d.Flags)) // ignora o adaptador de software (WARP)
                    list.Add(new Adapter(d.Description, d.VendorId, d.DeviceId,
                                         d.DedicatedVideoMemory, d.DedicatedSystemMemory, d.SharedSystemMemory,
                                         FeatureLevel(a)));
                Marshal.ReleaseComObject(a);
            }
            Marshal.ReleaseComObject(factory);
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao listar adaptadores DXGI.", ex); }
        return list;
    }

    /// <summary>Adaptador de software (WARP): flag 2 do DXGI_ADAPTER_DESC1.</summary>
    internal static bool IsSoftwareAdapter(uint flags) => (flags & 2) != 0;

    /// <summary>Maior feature level aceito, do mais novo para o mais antigo; o primeiro que aceitar vence.</summary>
    internal static string? SelectFeatureLevel(Func<int, bool> succeeds)
    {
        (int Level, string Name)[] levels =
        {
            (0xc200, "12_2"), (0xc100, "12_1"), (0xc000, "12_0"), (0xb100, "11_1"), (0xb000, "11_0")
        };
        try
        {
            foreach (var (level, name) in levels)
                if (succeeds(level)) return name;
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao detectar o feature level DirectX.", ex); }
        return null;
    }

    /// <summary>
    /// Maior feature level Direct3D 11 aceito, do mais novo para o
    /// mais antigo; o primeiro que aceitar vence. Sonda nível a
    /// nível de propósito: incluir 11_1 numa lista única faz a
    /// chamada inteira falhar com E_INVALIDARG em máquina com só o
    /// runtime 11.0 (documentação da Microsoft), e o nível seguinte
    /// nunca seria testado.
    /// </summary>
    internal static string? SelectD3D11FeatureLevel(Func<int, bool> succeeds)
    {
        (int Level, string Name)[] levels =
        {
            (0xb100, "11_1"), (0xb000, "11_0"), (0xa100, "10_1"), (0xa000, "10_0"),
            (0x9300, "9_3"), (0x9200, "9_2"), (0x9100, "9_1")
        };
        try
        {
            foreach (var (level, name) in levels)
                if (succeeds(level)) return name;
        }
        catch (Exception ex) { AppLog.WarnOnce("gpu", "Falha ao detectar o feature level DirectX 11.", ex); }
        return null;
    }

    /// <summary>
    /// Com ppDevice nulo o D3D12 só testa, sem criar o dispositivo.
    /// Placa sem Direct3D 12 (legada, ex.: iGPU Sandy Bridge) caía
    /// direto na tabela de referência por nome/ID PCI; agora a sonda
    /// Direct3D 11 mede o nível real antes desse recurso.
    /// </summary>
    private static string? FeatureLevel(IDXGIAdapter1 adapter)
    {
        var iid = new Guid("189819f1-1db6-4b57-be54-1821339b85f7"); // ID3D12Device
        return SelectFeatureLevel(level => D3D12CreateDevice(adapter, level, ref iid, IntPtr.Zero) >= 0)
            ?? SelectD3D11FeatureLevel(level => D3D11Probe(adapter, level));
    }

    /// <summary>
    /// Com ppDevice e ppImmediateContext nulos e pFeatureLevel
    /// preenchido, o D3D11CreateDevice só informa o nível suportado,
    /// sem criar dispositivo (documentação da Microsoft). Com
    /// adaptador não nulo, DriverType é UNKNOWN (0) por contrato.
    /// D3D11_SDK_VERSION é 7.
    /// </summary>
    private static bool D3D11Probe(IDXGIAdapter1 adapter, int level) =>
        D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0, new[] { level }, 1, 7,
                          IntPtr.Zero, out int got, IntPtr.Zero) >= 0 && got == level;

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 factory);

    [DllImport("d3d12.dll")]
    private static extern int D3D12CreateDevice([MarshalAs(UnmanagedType.IUnknown)] object adapter,
                                                int minimumFeatureLevel, ref Guid riid, IntPtr device);

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice([MarshalAs(UnmanagedType.IUnknown)] object adapter,
                                                int driverType, IntPtr software, uint flags,
                                                int[] featureLevels, uint featureLevelsCount, uint sdkVersion,
                                                IntPtr device, out int featureLevel, IntPtr immediateContext);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct AdapterDesc1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    // Só os slots da vtable importam; métodos não usados ficam como marcadores na ordem correta.
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory1
    {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();          // IDXGIObject
        void EnumAdapters(); void MakeWindowAssociation(); void GetWindowAssociation(); void CreateSwapChain();
        void CreateSoftwareAdapter();                                                                            // IDXGIFactory
        [PreserveSig] int EnumAdapters1(uint index, out IDXGIAdapter1 adapter);                                  // IDXGIFactory1
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIAdapter1
    {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();          // IDXGIObject
        void EnumOutputs(); void GetDesc(); void CheckInterfaceSupport();                                        // IDXGIAdapter
        [PreserveSig] int GetDesc1(out AdapterDesc1 desc);                                                       // IDXGIAdapter1
    }
}

