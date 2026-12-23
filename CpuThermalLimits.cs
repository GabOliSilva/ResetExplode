namespace ResetExplode;

/// <summary>
/// Limite térmico oficial (TjMax/TJUNCTION) de um modelo de CPU, com a
/// fonte oficial consultada. <see cref="SourceUrl"/> é a página do
/// fabricante onde o valor foi conferido linha a linha.
/// </summary>
public sealed record CpuThermalLimit(string Model, int TjMaxC, string Maker, string SourceUrl);

/// <summary>
/// MF-ANCORA-TABELA-TJMAX (estudo E1-03): tabela curada de TjMax por
/// modelo de CPU. Cada linha só entra com o valor conferido na página
/// oficial do fabricante (AMD: campo "Max. Operating Temperature
/// (Tjmax)"; Intel: campo "TJUNCTION" do ARK) — a URL fica na linha.
/// Modelo fora da tabela devolve null e o texto térmico cai no rótulo
/// da faixa de referência geral (MF-ANCORA-ROTULO-GENERICO), nunca num
/// limite inventado. O casamento é por sequência de tokens inteiros do
/// nome: "5600" não casa "5600X" nem "5800X" casa "5800X3D".
/// Sem leitura de hardware aqui: recebe o nome já lido da CPU.
/// </summary>
public static class CpuThermalLimits
{
    private sealed record Entry(string[] KeyTokens, CpuThermalLimit Limit);

    private static Entry E(string key, string model, int tjMax, string maker, string url) =>
        new(Tokenize(key), new CpuThermalLimit(model, tjMax, maker, url));

    // Valores conferidos em 2026-12-23 nas páginas oficiais ligadas.
    private static readonly Entry[] Entries =
    {
        E("RYZEN 5 3600", "Ryzen 5 3600", 95, "AMD",
            "https://www.amd.com/en/support/downloads/drivers.html/processors/ryzen/ryzen-3000-series/amd-ryzen-5-3600.html"),
        E("RYZEN 5 3600X", "Ryzen 5 3600X", 95, "AMD",
            "https://www.amd.com/en/support/downloads/drivers.html/processors/ryzen/ryzen-3000-series/amd-ryzen-5-3600x.html"),
        E("RYZEN 5 5600", "Ryzen 5 5600", 90, "AMD",
            "https://www.amd.com/en/support/downloads/drivers.html/processors/ryzen/ryzen-5000-series/amd-ryzen-5-5600.html"),
        E("RYZEN 5 5600X", "Ryzen 5 5600X", 95, "AMD",
            "https://www.amd.com/en/products/processors/desktops/ryzen/5000-series/amd-ryzen-5-5600x.html"),
        E("RYZEN 5 5600G", "Ryzen 5 5600G", 95, "AMD",
            "https://www.amd.com/en/support/downloads/drivers.html/processors/ryzen/ryzen-5000-series/amd-ryzen-5-5600g.html"),
        E("RYZEN 7 5800X3D", "Ryzen 7 5800X3D", 90, "AMD",
            "https://www.amd.com/en/support/downloads/drivers.html/processors/ryzen/ryzen-5000-series/amd-ryzen-7-5800x3d.html"),
        E("RYZEN 7 5800X", "Ryzen 7 5800X", 90, "AMD",
            "https://www.amd.com/en/products/processors/desktops/ryzen/5000-series/amd-ryzen-7-5800x.html"),
        E("RYZEN 7 7700X", "Ryzen 7 7700X", 95, "AMD",
            "https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/amd-ryzen-7-7700x.html"),
        E("RYZEN 7 7800X3D", "Ryzen 7 7800X3D", 89, "AMD",
            "https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/amd-ryzen-7-7800x3d.html"),
        E("I5 11300H", "Core i5-11300H", 100, "Intel",
            "https://www.intel.com/content/www/us/en/products/compare.html?productIds=196656"),
        E("I5 12400F", "Core i5-12400F", 100, "Intel",
            "https://www.intel.com/content/www/us/en/products/compare.html?productIds=134589%2C134587%2C134599%2C134594"),
        E("I5 12600K", "Core i5-12600K", 100, "Intel",
            "https://www.intel.com/content/www/us/en/products/compare.html?productIds=134589%2C134587%2C134599%2C134594"),
        E("I7 12700K", "Core i7-12700K", 100, "Intel",
            "https://www.intel.com/content/www/us/en/products/compare.html?productIds=134589%2C134587%2C134599%2C134594"),
        E("I9 12900K", "Core i9-12900K", 100, "Intel",
            "https://www.intel.com/content/www/us/en/products/compare.html?productIds=134589%2C134587%2C134599%2C134594"),
    };

    /// <summary>Todas as linhas da tabela (curadoria e testes).</summary>
    public static IReadOnlyList<CpuThermalLimit> All { get; } =
        Entries.Select(e => e.Limit).ToList();

    /// <summary>
    /// Limite oficial do modelo nomeado, ou null quando o modelo não
    /// está na tabela (nome ausente, vazio ou desconhecido).
    /// </summary>
    public static CpuThermalLimit? Find(string? cpuName)
    {
        if (string.IsNullOrWhiteSpace(cpuName)) return null;
        string[] tokens = Tokenize(cpuName);
        // A chave mais longa vence: "5800X3D" antes de qualquer chave
        // mais curta que também apareça no nome.
        foreach (Entry entry in Entries.OrderByDescending(e => e.KeyTokens.Length))
            if (ContainsSequence(tokens, entry.KeyTokens)) return entry.Limit;
        return null;
    }

    /// <summary>Frase do limite oficial, nomeando o fabricante.</summary>
    public static string LimitText(CpuThermalLimit limit) =>
        $"limite oficial do fabricante para este modelo: {limit.TjMaxC} °C ({limit.Maker})";

    /// <summary>
    /// Frase da margem até o limite oficial, ou null sem leitura
    /// plausível ou sem limite. Margem fracionária nunca vira zero:
    /// arredonda para cima, como na margem NVML da GPU.
    /// </summary>
    public static string? MarginText(double? temperature, int? tjMaxC)
    {
        if (temperature is not double temp || !double.IsFinite(temp) || temp <= 0 || temp > 130)
            return null;
        if (tjMaxC is not int limit) return null;
        double margin = limit - temp;
        if (margin > 0)
            return $"faltam {(int)Math.Ceiling(margin)} °C para o limite oficial do fabricante ({limit} °C)";
        if (margin < 0)
            return $"a leitura está {(int)Math.Ceiling(-margin)} °C acima do limite oficial do fabricante ({limit} °C)";
        return $"a leitura está no limite oficial do fabricante ({limit} °C)";
    }

    private static string[] Tokenize(string text) =>
        text.ToUpperInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(part => part.Split('-', StringSplitOptions.RemoveEmptyEntries))
            .Select(part => new string(part.Where(char.IsLetterOrDigit).ToArray()))
            .Where(part => part.Length > 0)
            .ToArray();

    private static bool ContainsSequence(string[] tokens, string[] key)
    {
        if (key.Length == 0 || tokens.Length < key.Length) return false;
        for (int start = 0; start + key.Length <= tokens.Length; start++)
        {
            bool all = true;
            for (int i = 0; i < key.Length; i++)
                if (tokens[start + i] != key[i]) { all = false; break; }
            if (all) return true;
        }
        return false;
    }
}
