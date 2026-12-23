using System.Windows.Media;

namespace ResetExplode;

/// <summary>
/// MF-PAINEL-GPU-MARCA (pedido de Gabriel em 2026-12-23, 02:16, com o
/// estudo de interfaces do mesmo dia): a cor da MARCA do hardware como
/// ACENTO localizado sobre a pele de vidro — filete fino e ponto da
/// pílula do fabricante no painel da placa de vídeo. Nunca fundo do
/// cartão, nunca cromo do app, nunca texto corrido: a cor acompanha o
/// NOME do fabricante em texto (cor + palavra), e marca desconhecida
/// cai no neutro da pele, sem cor inventada.
/// Tokens do estudo: AMD #ED1C24, NVIDIA #76B900, Intel #0068B5 —
/// cores oficiais usadas pelos apps de driver de cada fabricante.
/// </summary>
internal static class BrandAccent
{
    internal const string AmdHex = "#ED1C24";
    internal const string NvidiaHex = "#76B900";
    internal const string IntelHex = "#0068B5";

    private static readonly SolidColorBrush AmdBrush = Frozen(AmdHex);
    private static readonly SolidColorBrush NvidiaBrush = Frozen(NvidiaHex);
    private static readonly SolidColorBrush IntelBrush = Frozen(IntelHex);

    private static SolidColorBrush Frozen(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    /// <summary>Hex do acento da marca, ou null quando a marca não é
    /// uma das conhecidas (fallback neutro da pele).</summary>
    internal static string? HexForVendor(string? vendor)
    {
        if (string.IsNullOrWhiteSpace(vendor)) return null;
        string v = vendor.Trim();
        if (v.Equals("AMD", StringComparison.OrdinalIgnoreCase)) return AmdHex;
        if (v.Equals("NVIDIA", StringComparison.OrdinalIgnoreCase)) return NvidiaHex;
        if (v.Equals("Intel", StringComparison.OrdinalIgnoreCase)) return IntelHex;
        return null;
    }

    /// <summary>Pincel congelado do acento (mesma instância por marca),
    /// ou null para marca desconhecida/ausente.</summary>
    internal static SolidColorBrush? BrushForVendor(string? vendor) =>
        HexForVendor(vendor) switch
        {
            AmdHex => AmdBrush,
            NvidiaHex => NvidiaBrush,
            IntelHex => IntelBrush,
            _ => null,
        };
}
