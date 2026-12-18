using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Ficha detalhada do monitor (item I-10 da auditoria de
/// hardware): resolução nativa, tamanho físico e conexão de
/// cada monitor ativo, a partir das classes do root\wmi que o
/// Windows expõe junto do EDID (WmiMonitorListedSupportedSourceModes,
/// WmiMonitorBasicDisplayParams e WmiMonitorConnectionParams).
/// Funções puras: a coleta WMI fica no SystemInfoCollector.
/// Cada campo degrada sozinho: modo, tamanho ou conexão sem
/// prova viram ausência daquela linha, nunca valor inventado
/// nem "Erro ao ler" — monitor antigo sem EDID completo segue
/// listado com nome/fabricante/ano, só sem a ficha extra.
/// </summary>
public static class MonitorDetail
{
    /// <summary>Um modo de vídeo que o monitor declara aceitar
    /// (largura × altura em pixels e taxa em Hz; taxa 0 = a
    /// fonte não expôs taxa legível para aquele modo).</summary>
    internal readonly record struct SourceMode(int Width, int Height, int RefreshHz);

    /// <summary>Modo nativo do monitor: o de maior área entre
    /// os modos declarados (a resolução nativa do EDID é o maior
    /// modo); empate de área decide pela maior taxa. Texto pela
    /// régua única de tela do projeto (NotebookProfile.ScreenText:
    /// faixa plausível de resolução e de taxa; taxa fora da faixa
    /// sai sem o "@ Hz", não inventa outra). Sem modo plausível,
    /// null — a linha simplesmente não existe.</summary>
    internal static string? NativeModeText(IEnumerable<SourceMode>? modes)
    {
        SourceMode best = default;
        long bestPixels = 0;
        foreach (SourceMode m in modes ?? Enumerable.Empty<SourceMode>())
        {
            if (NotebookProfile.ScreenText(m.Width, m.Height, 0) is null) continue;
            long pixels = (long)m.Width * m.Height;
            if (pixels > bestPixels ||
                (pixels == bestPixels && m.RefreshHz > best.RefreshHz))
            {
                best = m;
                bestPixels = pixels;
            }
        }
        if (bestPixels <= 0) return null;
        return NotebookProfile.ScreenText(best.Width, best.Height, best.RefreshHz);
    }

    /// <summary>Tamanho físico da área de imagem que o EDID
    /// declara (WmiMonitorBasicDisplayParams: centímetros
    /// inteiros, horizontal × vertical). A tela é apresentada
    /// pela diagonal em polegadas, como o mercado nomeia o
    /// monitor ("23,8 pol"), com 1 casa. Dimensão fora da faixa
    /// plausível (1–200 cm por lado, diagonal de 5–100 pol) é
    /// EDID malformado: null, sem tamanho chutado. Só um lado
    /// legível também é null — diagonal não se calcula com um
    /// lado só.</summary>
    internal static string? SizeText(object? horizontalCm, object? verticalCm)
    {
        int h = SystemInfoCollector.SafeInt(horizontalCm);
        int v = SystemInfoCollector.SafeInt(verticalCm);
        if (h is < 1 or > 200 || v is < 1 or > 200) return null;
        double diagonalIn = Math.Sqrt((double)h * h + (double)v * v) / 2.54;
        if (diagonalIn is < 5 or > 100) return null;
        return diagonalIn.ToString("0.0", new CultureInfo("pt-BR")) + " pol";
    }

    /// <summary>Conexão do monitor pelo VideoOutputTechnology
    /// do WmiMonitorConnectionParams (enumeração
    /// DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY da Microsoft).
    /// Só valores documentados viram nome; a bandeira de painel
    /// interno (0x80000000, que chega como inteiro negativo)
    /// combinada com subtipo embutido — ou sozinha — vira
    /// "Painel interno". Valor fora do mapa é ausência: a
    /// conexão não é afirmada sem prova.</summary>
    internal static string? ConnectionText(object? technology)
    {
        // Ausência de leitura não é o valor 0: 0 é VGA documentado,
        // então null precisa sair antes da conversão numérica.
        if (technology is null) return null;
        long raw = SystemInfoCollector.SafeInt(technology);
        uint bits = unchecked((uint)raw);
        uint subtype = bits & 0x7FFF_FFFFu;
        bool internalFlag = (bits & 0x8000_0000u) != 0;
        if (internalFlag && subtype is 0 or 11 or 13)
            return "Painel interno";
        return subtype switch
        {
            0 => "VGA",
            1 => "S-Video",
            2 => "Vídeo composto",
            3 => "Vídeo componente",
            4 => "DVI",
            5 => "HDMI",
            6 => "LVDS",
            8 => "D-JPN",
            9 => "SDI",
            10 => "DisplayPort",
            11 => "DisplayPort embutido",
            12 => "UDI",
            13 => "UDI embutido",
            14 => "Dongle SDTV",
            15 => "Miracast",
            16 => "Indireta com fio",
            17 => "Indireta virtual",
            _ => null,
        };
    }
}
