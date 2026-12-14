namespace ResetExplode;

/// <summary>Erros de hardware lidos do registro de eventos do Windows (WHEA e reinício do driver de vídeo).</summary>
public sealed record HardwareErrors(int Whea, int GpuResets, string? LastDetail, string? Error,
    bool WheaCapped = false, bool GpuCapped = false)
{
    public int Total => Whea + GpuResets;

    /// <summary>Contagem com "+" quando bateu no teto de leitura.</summary>
    internal static string CountText(int count, bool capped) =>
        capped ? count + "+" : count.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
}
