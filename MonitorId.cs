using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Identidade do monitor a partir do WmiMonitorID (namespace
/// root\wmi do Windows): nome amigável, código do produto e
/// fabricante vêm como vetores de ushort terminados em zero, não
/// como texto — sem decodificar, o ToString() do vetor viraria
/// "System.UInt16[]" na tela. Funções puras: a coleta WMI fica no
/// SystemInfoCollector. O número de série do monitor NÃO é lido
/// nem exibido (mesma régua dos demais seriais do app).
/// </summary>
public static class MonitorId
{
    /// <summary>Texto da seção quando nenhum monitor legível foi
    /// coletado (consulta EDID falhou ou nada ativo/nomeado):
    /// ausência honesta, nunca "Erro ao ler" na tela/relatório.</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    /// <summary>Decodifica um vetor de códigos do WMI em texto:
    /// para no primeiro zero, descarta controles não imprimíveis,
    /// colapsa espaços e passa pela régua de placeholder do projeto
    /// (NotebookProfile.Clean). Sem texto útil, devolve null —
    /// ausência honesta, nunca nome inventado.</summary>
    internal static string? DecodeName(object? value)
    {
        if (value is not Array arr) return null;
        var sb = new StringBuilder();
        foreach (object? item in arr)
        {
            int code;
            try { code = Convert.ToInt32(item, CultureInfo.InvariantCulture); }
            catch (Exception) { continue; }
            if (code == 0) break;
            // Imprimíveis: ASCII visível (32–126) e acima de 160
            // (letras acentuadas do nome comercial). Controle e DEL
            // são lixo do EDID e não vão para a tela.
            if ((code >= 32 && code <= 126) || code >= 160)
                sb.Append((char)code);
        }
        return NotebookProfile.Clean(sb.ToString());
    }

    /// <summary>Fabricante pelo código PNP de 3 letras do EDID
    /// (GSM = LG, SAM = Samsung...). Código fora da tabela passa
    /// como o próprio código: é identificador PNP legítimo, não
    /// placeholder — mesma lógica do RamMakerName para nome em
    /// texto. Sem código de 3 letras, null.</summary>
    internal static string? MakerName(object? manufacturerId)
    {
        string? code = DecodeName(manufacturerId)?.ToUpperInvariant();
        if (code is null || code.Length != 3 || !code.All(char.IsLetter))
            return null;
        return code switch
        {
            "GSM" => "LG",
            "SAM" => "Samsung",
            "DEL" => "Dell",
            "ACR" => "Acer",
            "BNQ" => "BenQ",
            "AOC" => "AOC",
            "PHL" => "Philips",
            "HWP" => "HP",
            "LEN" => "Lenovo",
            "AUS" => "ASUS",
            "MSI" => "MSI",
            "VSC" => "ViewSonic",
            "SNY" => "Sony",
            _ => code,
        };
    }

    /// <summary>Nome de exibição do monitor: prefere o nome
    /// amigável do EDID; sem ele, fabricante + código do produto;
    /// sem nenhum dos dois, null (a seção simplesmente não mostra
    /// esse monitor, em vez de chamá-lo de "genérico").</summary>
    internal static string? DisplayName(object? manufacturerId,
        object? productCodeId, object? userFriendlyName)
    {
        if (DecodeName(userFriendlyName) is { } friendly) return friendly;
        string? maker = MakerName(manufacturerId);
        string? product = DecodeName(productCodeId);
        if (maker is not null && product is not null) return $"{maker} {product}";
        return maker ?? product;
    }

    /// <summary>Ano de fabricação plausível do EDID (1990–2100);
    /// fora disso é ausência, não ano inventado.</summary>
    internal static string? YearText(object? year)
    {
        int y = SystemInfoCollector.SafeInt(year);
        return y >= 1990 && y <= 2100
            ? y.ToString(CultureInfo.InvariantCulture)
            : null;
    }
}

