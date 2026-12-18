using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>Tipo de máquina detectado para a visualização "Meu notebook".</summary>
public enum NotebookKind
{
    Unknown,
    Notebook,
    Desktop,
}

/// <summary>
/// Identidade do notebook: fabricante e modelo limpos dos placeholders
/// genéricos de OEM. Modelo ausente é ausência honesta, nunca invenção.
/// Número de série não entra aqui em nenhuma hipótese.
/// </summary>
public sealed record NotebookIdentity(
    NotebookKind Kind, string? Maker, string? Model)
{
    /// <summary>
    /// Nome de exibição "Fabricante Modelo" sem repetir o fabricante:
    /// a BIOS grava razões sociais ("Dell Inc.", "ASUSTeK COMPUTER
    /// INC.", "Hewlett-Packard") e o modelo já traz a marca comercial
    /// ("Dell G15", "ASUS TUF", "HP Pavilion") — juntar os dois crus
    /// duplicaria a marca na tela, na busca e no resumo.
    /// </summary>
    internal string? DisplayName
    {
        get
        {
            if (Model == null) return null;
            string? maker = NotebookProfile.DisplayMaker(Maker);
            if (maker == null) return Model;
            if (Model.Equals(maker, StringComparison.OrdinalIgnoreCase) ||
                Model.Equals(Maker, StringComparison.OrdinalIgnoreCase))
                return null; // modelo igual ao fabricante não identifica nada
            string firstWord = maker.Split(' ')[0];
            bool modelHasMaker =
                Model.StartsWith(maker + " ", StringComparison.OrdinalIgnoreCase) ||
                Model.StartsWith(maker + "-", StringComparison.OrdinalIgnoreCase) ||
                Model.StartsWith(firstWord + " ", StringComparison.OrdinalIgnoreCase) ||
                Model.StartsWith(firstWord + "-", StringComparison.OrdinalIgnoreCase) ||
                (Maker != null &&
                 Model.StartsWith(Maker, StringComparison.OrdinalIgnoreCase));
            return modelHasMaker ? Model : maker + " " + Model;
        }
    }
}

/// <summary>Configuração detectada do notebook (leitura ausente = null/NaN).</summary>
public sealed record NotebookSpecs(
    string? Cpu,
    IReadOnlyList<string> Gpus,
    double RamGb,
    string? StorageText,
    double StorageFreePercent,
    string? ScreenText,
    double? BatteryWearPercent);

/// <summary>
/// Evidência dos testes já feitos no Reset (histórico/benchmarks).
/// Campo null = teste não feito ou leitura zerada: nunca vira número.
/// </summary>
public sealed record NotebookEvidence(
    double? CpuMulti,
    double? CpuSingle,
    double? GpuFps,
    double? GpuHeight,
    double? SimFps,
    double? DiskScore,
    double? MemScore,
    double? MaxCpuTemp,
    double? MaxGpuTemp)
{
    internal bool HasAnyTest =>
        CpuMulti != null || CpuSingle != null || GpuFps != null ||
        SimFps != null || DiskScore != null || MemScore != null ||
        MaxCpuTemp != null || MaxGpuTemp != null;

    /// <summary>CPU medida de verdade (render ou simulação).</summary>
    internal bool HasCpuTest =>
        CpuMulti != null || CpuSingle != null || SimFps != null;
}

/// <summary>Leitura de um monitor ativo: se a conexao e o painel
/// interno da maquina e o maior modo de video que ele aceita
/// (a resolucao nativa do EDID).</summary>
public sealed record MonitorReading(
    bool IsInternal, int Width, int Height, int RefreshHz);

/// <summary>Veredito em linguagem simples: capacidades, limites e medições.</summary>
public sealed record NotebookVerdict(
    string Headline,
    IReadOnlyList<string> Capacities,
    IReadOnlyList<string> Limits,
    IReadOnlyList<string> Measurements);

/// <summary>Loja brasileira com busca pelo modelo (sem afiliado).</summary>
public sealed record StoreSearch(string Store, string Url);

/// <summary>
/// Lógica pura da visualização "Meu notebook": limpeza de modelo,
/// detecção de chassis, veredito a partir dos testes, URLs de busca
/// nas lojas e texto para recomendar a um amigo. Sem UI e sem WMI.
/// </summary>
internal static class NotebookProfile
{
    // Placeholders genéricos que os OEMs gravam na BIOS no lugar do
    // modelo real: exibi-los como modelo seria inventar identidade.
    // Trechos que, em qualquer posição, denunciam placeholder.
    private static readonly string[] PlaceholderParts =
    {
        "to be filled", "default string", "system product name",
        "system serial number",
        "type1productconfigid", "base board product",
    };

    // Valores genéricos que só são placeholder quando são o texto todo
    // (um modelo real pode conter "notebook" ou "computer" no nome).
    private static readonly string[] PlaceholderExact =
    {
        "system version", "system manufacturer", "system name",
        "product name", "not applicable", "not available",
        "not specified", "unspecified", "unknown", "invalid",
        "none", "o.e.m.", "oem", "n/a", "na", "notebook", "laptop",
        "oem notebook", "unknown model", "unknown notebook",
        "generic notebook", "not defined", "undefined", "tbd",
        "to be determined",
        "computer", "desktop", "0123456789", "123456789",
        "00000000", "xxxxxxxx", "—", "-",
    };

    /// <summary>
    /// Fabricante como a pessoa conhece: razão social da BIOS vira
    /// marca comercial ("ASUSTeK COMPUTER INC." → "ASUS",
    /// "Hewlett-Packard" → "HP", "Dell Inc." → "Dell").
    /// </summary>
    internal static string? DisplayMaker(string? maker)
    {
        string? clean = Clean(maker);
        if (clean == null) return null;
        string upper = clean.ToUpperInvariant();
        if (upper.StartsWith("ASUSTEK", StringComparison.Ordinal)) return "ASUS";
        if (upper.StartsWith("HEWLETT", StringComparison.Ordinal)) return "HP";
        if (upper.StartsWith("MICRO-STAR", StringComparison.Ordinal) ||
            upper.StartsWith("MICRO STAR", StringComparison.Ordinal)) return "MSI";
        string[] suffixes =
        {
            " COMPUTER INC.", " COMPUTER INC", " ELECTRONICS CO., LTD.",
            " ELECTRONICS", " TECHNOLOGY", " TECNOLOGIA", " TECHNOLOGIES",
            " CORPORATION", " CORP.", " CORP", " INC.", " INC",
            " CO., LTD.", " CO., LTD", " LTD.", " LTD", " LLC", " GMBH",
            " S.A.", " S.A", " INCORPORATED", " INDUSTRIAL", " SEMICONDUCTOR",
        };
        // Razão social empilha sufixos ("Positivo Tecnologia S.A.",
        // "LG Electronics Inc.", "Gigabyte Technology Co., Ltd."):
        // remover um só deixava a marca duplicada no nome de exibição.
        bool removed = true;
        while (removed)
        {
            removed = false;
            upper = clean.ToUpperInvariant();
            foreach (string suffix in suffixes)
                if (upper.EndsWith(suffix, StringComparison.Ordinal) &&
                    clean.Length > suffix.Length + 1)
                {
                    clean = clean[..^suffix.Length].Trim().TrimEnd(',');
                    removed = true;
                    break;
                }
        }
        if (clean.Length < 2) return null;
        // Caixa canônica de fabricante conhecido: a BIOS às vezes
        // entrega tudo em maiúsculas ("INTEL" no relatório de uma
        // máquina real), destoando do restante do programa.
        return KnownMakerCasing.TryGetValue(clean, out string? canonical)
            ? canonical : clean;
    }

    internal static readonly Dictionary<string, string> KnownMakerCasing =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["INTEL"] = "Intel",
            ["LENOVO"] = "Lenovo",
            ["DELL"] = "Dell",
            ["SAMSUNG"] = "Samsung",
            ["KINGSTON"] = "Kingston",
            ["GIGABYTE"] = "Gigabyte",
            ["ASROCK"] = "ASRock",
            ["BIOSTAR"] = "Biostar",
            ["ACER"] = "Acer",
            ["TOSHIBA"] = "Toshiba",
            ["MICROSOFT"] = "Microsoft",
            ["APPLE"] = "Apple",
            ["RAZER"] = "Razer",
            ["LOGITECH"] = "Logitech",
            ["SEAGATE"] = "Seagate",
            ["WESTERN DIGITAL"] = "Western Digital",
            ["POSITIVO"] = "Positivo",
            ["SK HYNIX"] = "SK hynix",
            ["CORSAIR"] = "Corsair",
        };

    /// <summary>Texto útil do WMI: aparado, espaços colapsados e sem placeholder.</summary>
    internal static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string clean = Regex.Replace(value.Trim(), @"\s+", " ");
        foreach (string part in PlaceholderParts)
            if (clean.Contains(part, StringComparison.OrdinalIgnoreCase))
                return null;
        foreach (string exact in PlaceholderExact)
            if (clean.Equals(exact, StringComparison.OrdinalIgnoreCase))
                return null;
        // Versão pura ("1.0", "2.3.1") é versão de BIOS, não modelo:
        // sem isso, Version virava "Acer 1.0" com busca em loja.
        if (Regex.IsMatch(clean, @"^\d+(\.\d+)+$")) return null;
        // Repetição de um caractere só ("XXXX", "0000") é placeholder.
        if (clean.Length >= 3 && clean.All(c => c == clean[0]))
            return null;
        return clean.Length >= 2 ? clean : null;
    }

    /// <summary>
    /// Modelo mais informativo entre os candidatos (modelo, nome do
    /// produto, família, versão do produto). Validação real Lenovo:
    /// Model era o código MT curto ("82MG") e família/versão traziam
    /// "IdeaPad Gaming 3 15IHU6" — o cartão mostrava o código. Código
    /// curto sem espaço (letra+dígito, até 8 chars) perde para nome
    /// amigável com espaço; modelo real com espaço nunca é trocado.
    /// </summary>
    internal static string? PickModel(params string?[] candidates)
    {
        var useful = candidates.Select(Clean).OfType<string>().ToList();
        if (useful.Count == 0) return null;
        static bool IsShortCode(string s) =>
            !s.Contains(' ', StringComparison.Ordinal) && s.Length <= 8 &&
            s.Any(char.IsDigit) && s.Any(char.IsLetter);
        string first = useful[0];
        if (IsShortCode(first))
        {
            string? friendly = useful.Skip(1).FirstOrDefault(
                s => s.Contains(' ', StringComparison.Ordinal) && s.Length > first.Length &&
                     s.Any(char.IsLetter));
            if (friendly != null) return friendly;
        }
        return first;
    }

    // ChassisTypes do SMBIOS (Win32_SystemEnclosure): portáteis.
    private static readonly HashSet<int> NotebookChassis = new()
        { 8, 9, 10, 11, 14, 30, 31, 32 };

    // Chassis de mesa/servidor conhecidos: 3 Desktop, 4 Low Profile,
    // 5 Pizza Box, 6 Mini Tower, 7 Tower, 13 All in One, 15 Space
    // Saving, 16 Lunch Box, 17 Main Server, 23 Rack Mount, 24
    // Sealed-case PC, 28 Blade, 29 Blade Enclosure.
    private static readonly HashSet<int> DesktopChassis = new()
        { 3, 4, 5, 6, 7, 13, 15, 16, 17, 23, 24, 28, 29 };

    /// <summary>
    /// Notebook, mesa ou desconhecido: chassis manda; sem chassis,
    /// PCSystemType (2 = móvel, 1/3 = mesa/estação); sem os dois,
    /// bateria presente indica notebook. Nada disso: desconhecido,
    /// nunca um chute.
    /// </summary>
    internal static NotebookKind DetectKind(
        IEnumerable<int>? chassisTypes, int pcSystemType, bool hasBattery)
    {
        var types = (chassisTypes ?? Enumerable.Empty<int>()).ToList();
        if (types.Any(NotebookChassis.Contains)) return NotebookKind.Notebook;
        if (types.Any(DesktopChassis.Contains)) return NotebookKind.Desktop;
        if (pcSystemType is 2 or 8) return NotebookKind.Notebook; // móvel, slate
        if (pcSystemType is 1 or 3 or 4 or 5 or 6 or 7)
            return NotebookKind.Desktop; // mesa, estação e servidores
        return hasBattery ? NotebookKind.Notebook : NotebookKind.Unknown;
    }

    /// <summary>GPU integrada pelo nome (sem placa dedicada na lista).</summary>
    internal static bool OnlyIntegratedGpu(IReadOnlyList<string>? gpus)
    {
        var names = (gpus ?? Array.Empty<string>())
            .Where(g => !string.IsNullOrWhiteSpace(g)).ToList();
        if (names.Count == 0) return false;
        return names.All(IsIntegratedName);
    }

    private static bool Has(string text, string token) =>
        text.Contains(token, StringComparison.Ordinal);

    private static bool IsIntegratedName(string name)
    {
        // "AMD Radeon(TM) Graphics" e "Intel(R) Arc(TM) Graphics" só
        // casam depois de tirar as marcas registradas do nome WMI.
        string n = Regex.Replace(name.ToUpperInvariant(),
            @"\((TM|R)\)", " ");
        n = Regex.Replace(n, @"\s+", " ").Trim();
        if (Has(n, "RTX") || Has(n, "GTX") || Has(n, "QUADRO") ||
            Regex.IsMatch(n, @"\bRX\s?\d") || Regex.IsMatch(n, @"\bARC\s?A\d") ||
            Has(n, "RADEON PRO") || Has(n, "RX VEGA") || Has(n, "GEFORCE") ||
            Has(n, "RADEON VII"))
            return false;
        return Has(n, "UHD") || Has(n, "IRIS") ||
               Has(n, "INTEL HD") || Has(n, "INTEL GRAPHICS") ||
               Has(n, "ARC GRAPHICS") || Has(n, "RADEON GRAPHICS") ||
               Has(n, "RADEON VEGA") || Has(n, "VEGA") ||
               Has(n, "ADRENO") || Has(n, "APU") ||
               // Integradas modernas sem "Graphics" genérico no nome:
               // Radeon 610M/660M/680M/780M/880M/890M (RX 6600M é
               // dedicada e já saiu no filtro acima) e Arc 130V/140V/
               // 130T/140T (Arc A370M dedicada idem).
               Regex.IsMatch(n, @"\bRADEON\s+\d{3}M\b") ||
               Regex.IsMatch(n, @"\bARC\s+\d{3}[VT]\b");
    }

    /// <summary>
    /// Adapter de vídeo virtual (acesso remoto, captura, máquina
    /// virtual): não é a placa do notebook e poluiria a configuração
    /// e o resumo compartilhável.
    /// </summary>
    internal static bool IsVirtualAdapter(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        string n = name.ToUpperInvariant();
        return Has(n, "VIRTUAL") || Has(n, "REMOTE DISPLAY") ||
               Has(n, "BASIC DISPLAY") || Has(n, "BASIC RENDER") ||
               Has(n, "INDIRECT DISPLAY") || Has(n, "IDD DEVICE") ||
               n == "MS IDD DEVICE" || Has(n, "PARSEC") ||
               Has(n, "CITRIX") || Has(n, "VMWARE") ||
               Has(n, "VIRTUALBOX") || Has(n, "HYPER-V") ||
               Has(n, "SPACEDESK") || Has(n, "DUET DISPLAY") ||
               Has(n, "USB MOBILE MONITOR") || Has(n, "MIRRORING");
    }

    /// <summary>
    /// Armazenamento interno do notebook: pendrive/HD externo (USB),
    /// disco virtual (VHD/Storage Spaces), leitor de cartão sem mídia
    /// (tamanho zero) não são o disco da máquina e poluiriam o cartão
    /// e o resumo compartilhável.
    /// </summary>
    internal static bool IsInternalStorage(
        string? model, string? interfaceType, ulong sizeBytes)
    {
        if (sizeBytes == 0) return false;
        if (interfaceType != null &&
            interfaceType.Contains("USB", StringComparison.OrdinalIgnoreCase))
            return false;
        string n = (model ?? "").ToUpperInvariant();
        return !Has(n, "VIRTUAL") && !Has(n, "MSFT") &&
               !Has(n, "STORAGE SPACES") && !Has(n, "CARD READER") &&
               !Has(n, "SD CARD");
    }

    /// <summary>
    /// Tela plausível do WMI: resolução e taxa dentro do que existe;
    /// valor absurdo (overflow, sentinela) vira ausência, não "0x0".
    /// </summary>
    internal static string? ScreenText(int width, int height, int hz)
    {
        if (width is < 320 or > 15360 || height is < 200 or > 8640)
            return null;
        return hz is >= 24 and <= 1000
            ? $"{width}x{height} @ {hz} Hz"
            : $"{width}x{height}";
    }

    /// <summary>
    /// Tecnologia de saida de video (DISPLAYCONFIG_VIDEO_OUTPUT_
    /// TECHNOLOGY, tambem exposta pelo WmiMonitorConnectionParams)
    /// que identifica o PAINEL INTERNO: DisplayPort embutido (11),
    /// UDI embutido (13) e a bandeira generica de tela interna
    /// (0x80000000, que em inteiro com sinal chega como -2147483648),
    /// sozinha ou combinada com um subtipo embutido. Regra
    /// conservadora: HDMI/DP externo/Miracast com a bandeira NAO
    /// contam, e LVDS (6) sozinho tambem nao — a documentacao da
    /// Microsoft o descreve como tipo de conector, nao como prova
    /// de painel interno. Sem prova, nao e interno.
    /// </summary>
    internal static bool IsInternalOutputTechnology(long technology)
    {
        uint raw = unchecked((uint)technology);
        uint subtype = raw & 0x7FFF_FFFFu;
        bool embedded = subtype is 11 or 13;
        if ((raw & 0x8000_0000u) == 0) return embedded;
        return subtype == 0 || embedded;
    }

    /// <summary>
    /// Chave de casamento entre as classes de monitor do root\\wmi
    /// (WmiMonitorConnectionParams e WmiMonitorListedSupportedSourceModes
    /// podem divergir no sufixo "_N" final do InstanceName): sem o
    /// sufixo numerico final, em maiusculas. Nome ausente nao casa
    /// com nada.
    /// </summary>
    internal static string? MonitorInstanceKey(string? instanceName)
    {
        if (string.IsNullOrWhiteSpace(instanceName)) return null;
        string key = instanceName.Trim();
        int cut = key.LastIndexOf('_');
        if (cut > 0 && cut < key.Length - 1 &&
            key[(cut + 1)..].All(char.IsDigit))
            key = key[..cut];
        return key.ToUpperInvariant();
    }

    /// <summary>
    /// Texto da tela a partir das leituras de monitor: so o painel
    /// interno conta, e entre paineis internos vale o de maior area
    /// (o maior modo aceito e a resolucao nativa). Monitor externo
    /// maior NAO vence: antes, a "Tela" do Meu notebook podia sair
    /// com a resolucao do monitor externo ligado no HDMI. Sem painel
    /// interno identificado, ausencia honesta (null) — quem chama
    /// decide a reserva.
    /// </summary>
    internal static string? PickInternalScreen(
        IEnumerable<MonitorReading>? readings)
    {
        string? best = null;
        long bestPixels = 0;
        foreach (MonitorReading r in
                 readings ?? Enumerable.Empty<MonitorReading>())
        {
            if (!r.IsInternal) continue;
            if (ScreenText(r.Width, r.Height, r.RefreshHz) is not { } text)
                continue;
            long pixels = (long)r.Width * r.Height;
            if (pixels > bestPixels)
            {
                bestPixels = pixels;
                best = text;
            }
        }
        return best;
    }

    /// <summary>
    /// Reserva da "Tela" quando o painel interno nao foi provado:
    /// so vale com UMA unica leitura de video aproveitavel. Com
    /// duas ou mais placas saidas, a maior resolucao atual pode ser
    /// a do monitor externo ligado na GPU dedicada — publicar isso
    /// como tela do notebook seria afirmar o que nao se sabe
    /// (F06-1). Sem leitura ou com ambiguidade, ausencia honesta.
    /// </summary>
    internal static string? PickFallbackScreen(
        IEnumerable<string?>? candidates)
    {
        string? only = null;
        int count = 0;
        foreach (string? c in candidates ?? Enumerable.Empty<string?>())
        {
            if (string.IsNullOrWhiteSpace(c)) continue;
            count++;
            if (count > 1) return null;
            only = c;
        }
        return count == 1 ? only : null;
    }

    /// <summary>
    /// Tela final do cartão: o painel interno provado sempre
    /// vence. Sem painel interno provado, a reserva da saída de
    /// vídeo só vale fora de notebook: num notebook de tampa
    /// fechada ligado a monitor externo, a única leitura atual
    /// é a do monitor externo, e publicá-la como "Tela" seria
    /// afirmar que ela é a tela do notebook (C-9). Notebook sem
    /// painel provado fica sem "Tela" — ausência honesta.
    /// </summary>
    internal static string? ResolveScreen(
        NotebookKind kind, string? panelScreen, string? fallbackScreen)
    {
        if (!string.IsNullOrWhiteSpace(panelScreen)) return panelScreen;
        return kind == NotebookKind.Notebook ? null : fallbackScreen;
    }

    /// <summary>Só medição positiva e finita conta como evidência.</summary>
    private static double? Positive(double? value) =>
        value is double v && double.IsFinite(v) && v > 0 ? v : null;

    /// <summary>
    /// Evidência a partir dos benchmarks salvos e dos eventos do
    /// histórico: melhor nota de cada teste, FPS da cena de jogo
    /// (resumo "X pts · Y FPS · 1080p"), multi/single do render de
    /// CPU e temperaturas máximas do stress. Zero vira ausência.
    /// </summary>
    internal static NotebookEvidence EvidenceFrom(
        IEnumerable<BenchRecord>? records, IEnumerable<HistoryEvent>? events)
    {
        var list = (records ?? Enumerable.Empty<BenchRecord>()).ToList();
        double? Best(string test) => Positive(list
            .Where(r => r.Test.Equals(test, StringComparison.OrdinalIgnoreCase))
            .Select(r => (double?)r.Score).DefaultIfEmpty(null).Max());

        double? gpuFps = null, gpuHeight = null;
        foreach (BenchRecord r in list.Where(r =>
                     r.Test.Equals("gpu", StringComparison.OrdinalIgnoreCase)))
        {
            Match m = Regex.Match(r.Summary ?? "",
                @"([\d.,]+)\s*FPS\s*·\s*(\d+)p", RegexOptions.IgnoreCase);
            if (!m.Success) continue;
            if (TryNumber(m.Groups[1].Value, out double fps) &&
                Positive(fps) != null && (gpuFps == null || fps > gpuFps))
            {
                gpuFps = fps;
                gpuHeight = TryNumber(m.Groups[2].Value, out double h)
                    ? Positive(h) : null;
            }
        }

        double? cpuMulti = null, cpuSingle = null, maxCpu = null, maxGpu = null;
        foreach (HistoryEvent e in events ?? Enumerable.Empty<HistoryEvent>())
        {
            cpuMulti = Max(cpuMulti, Metric(e, "multi"));
            cpuSingle = Max(cpuSingle, Metric(e, "single"));
            maxCpu = Max(maxCpu, Metric(e, "tempMaxCpu"));
            maxGpu = Max(maxGpu, Metric(e, "tempMaxGpu"));
        }

        return new NotebookEvidence(
            cpuMulti, cpuSingle, gpuFps, gpuHeight,
            Best("sim"), Best("disk"), Best("mem"), maxCpu, maxGpu);
    }

    private static double? Metric(HistoryEvent e, string key) =>
        e.Metrics != null && e.Metrics.TryGetValue(key, out double v)
            ? Positive(v) : null;

    private static double? Max(double? a, double? b) =>
        a == null ? b : b == null ? a : Math.Max(a.Value, b.Value);

    private static bool TryNumber(string text, out double value)
    {
        // Resumo gravado na cultura do usuário: "1.234" ou "1,234".
        string normalized = text.Contains(',', StringComparison.Ordinal)
            ? text.Replace(".", "", StringComparison.Ordinal).Replace(',', '.')
            : text;
        return double.TryParse(normalized, NumberStyles.Float,
            CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Veredito honesto: capacidade só com teste feito; limite pode
    /// vir do hardware detectado (RAM, GPU integrada, disco cheio,
    /// bateria, temperatura medida). Sem teste, nenhuma capacidade
    /// é afirmada.
    /// </summary>
    internal static NotebookVerdict Verdict(
        NotebookSpecs specs, NotebookEvidence evidence, CultureInfo culture,
        NotebookKind kind = NotebookKind.Notebook)
    {
        var capacities = new List<string>();
        var limits = new List<string>();
        var measurements = new List<string>();

        double ram = double.IsFinite(specs.RamGb) && specs.RamGb > 0
            ? specs.RamGb : 0;
        bool integrated = OnlyIntegratedGpu(specs.Gpus);

        if (evidence.CpuMulti is double multi)
            measurements.Add($"Render de CPU: {multi.ToString("N0", culture)} pts (multi)" +
                (evidence.CpuSingle is double single
                    ? $" · {single.ToString("N0", culture)} pts (single)" : ""));
        else if (evidence.CpuSingle is double singleOnly)
            measurements.Add($"Render de CPU: {singleOnly.ToString("N0", culture)} pts (single)");
        if (evidence.GpuFps is double fps)
            measurements.Add($"Cena de jogo: {fps.ToString("0", culture)} FPS" +
                (evidence.GpuHeight is double h
                    ? $" em {h.ToString("0", culture)}p" : ""));
        if (evidence.SimFps is double sim)
            measurements.Add($"Simulação de jogo (CPU): {sim.ToString("0", culture)} FPS");
        if (evidence.DiskScore is double disk)
            measurements.Add($"Benchmark de disco: {disk.ToString("N0", culture)} pts");
        if (evidence.MemScore is double mem)
            measurements.Add($"Benchmark de memória: {mem.ToString("N0", culture)} pts");
        if (evidence.MaxCpuTemp is double tc)
            measurements.Add($"Temperatura máxima da CPU no stress: {tc.ToString("0", culture)} °C");
        if (evidence.MaxGpuTemp is double tg)
            measurements.Add($"Temperatura máxima da GPU no stress: {tg.ToString("0", culture)} °C");

        string machine = kind == NotebookKind.Notebook ? "notebook" : "PC";
        if (!evidence.HasAnyTest)
        {
            AddSpecLimits(specs, ram, integrated, limits, kind);
            return new NotebookVerdict(
                $"Ainda sem testes neste {machine}: rode os benchmarks do Reset " +
                "(página Benchmark) para ver aqui o que ele aguenta, com medição de verdade.",
                capacities, limits, measurements);
        }

        // Capacidade só com a evidência pertinente: benchmark de disco
        // sozinho não mede CPU nem GPU, e nome de placa dedicada não é
        // medição. Sem evidência pertinente, nenhuma capacidade entra.
        if (ram >= 8 && evidence.HasCpuTest)
            capacities.Add("Estudo, escritório, navegação e chamadas de vídeo.");
        if (ram >= 16 && evidence.HasCpuTest)
            capacities.Add("Programação e multitarefa pesada (várias janelas e ferramentas abertas).");
        else if (ram >= 8 && evidence.HasCpuTest)
            capacities.Add("Programação leve e multitarefa do dia a dia.");
        if (ram >= 16 && evidence.GpuFps is >= 45)
            capacities.Add("Edição leve de foto e vídeo curto.");
        if (evidence.GpuFps is double gameFps)
        {
            if (gameFps >= 60)
                capacities.Add("Jogos leves e competitivos na resolução testada, " +
                               "pelo FPS medido na cena de jogo do Reset.");
            else if (gameFps >= 30)
                capacities.Add("Jogos leves com ajustes gráficos reduzidos, " +
                               "pelo FPS medido na cena de jogo do Reset.");
        }

        if (evidence.GpuFps is double lowFps && lowFps < 30)
            limits.Add($"A cena de jogo mediu {lowFps.ToString("0", culture)} FPS: " +
                       "jogos exigentes vão travar; prefira jogos leves e resolução menor.");
        AddSpecLimits(specs, ram, integrated, limits, kind);
        if (evidence.MaxCpuTemp is { } cpuTemp &&
            Math.Round(cpuTemp, MidpointRounding.AwayFromZero) >= 95)
            limits.Add("A CPU chegou a 95 °C ou mais no stress: confira poeira, " +
                       "pasta térmica" +
                       (kind == NotebookKind.Notebook
                           ? " e use o notebook em superfície firme e ventilada."
                           : " e a ventilação do gabinete."));
        if (evidence.MaxGpuTemp is { } gpuTemp &&
            Math.Round(gpuTemp, MidpointRounding.AwayFromZero) >= 88)
            limits.Add("A GPU chegou a 88 °C ou mais no stress: sessões longas de jogo " +
                       "podem perder desempenho pelo calor.");

        string headline = evidence.GpuFps is >= 60
            ? $"{Cap(machine)} equilibrado para o dia a dia e jogos leves, pelo que os testes mediram."
            : ram >= 16 && evidence.HasCpuTest
                ? $"{Cap(machine)} bem equipado para trabalho e estudo, pelo que os testes mediram."
                : capacities.Count > 0
                    ? $"{Cap(machine)} para o dia a dia, dentro dos limites abaixo."
                    : "Os testes feitos ainda não medem o que ele aguenta: rode os " +
                      "benchmarks de CPU e GPU (página Benchmark) para ver as capacidades.";
        return new NotebookVerdict(headline, capacities, limits, measurements);
    }

    private static string Cap(string word) =>
        word == "PC" ? "PC" : "Notebook";

    private static void AddSpecLimits(
        NotebookSpecs specs, double ram, bool integrated, List<string> limits,
        NotebookKind kind = NotebookKind.Notebook)
    {
        if (integrated)
            limits.Add("GPU integrada: jogos pesados e edição de vídeo exigente ficam limitados; " +
                       "a memória de vídeo é compartilhada com a RAM.");
        if (ram > 0 && ram < 8)
            limits.Add($"Pouca memória RAM ({ram.ToString("0", CultureInfo.CurrentCulture)} GB): " +
                       "multitarefa e abas do navegador vão pesar.");
        else if (ram >= 8 && ram < 12)
            limits.Add($"{ram.ToString("0", CultureInfo.CurrentCulture)} GB de RAM seguram " +
                       "o dia a dia, mas multitarefa pesada e jogos novos pedem fechar " +
                       "o que não estiver em uso.");
        if (double.IsFinite(specs.StorageFreePercent) &&
            specs.StorageFreePercent is >= 0 and < 10)
            limits.Add("Armazenamento quase cheio (menos de 10% livre): o Windows e os " +
                       "jogos perdem desempenho e atualizações podem falhar.");
        if (kind != NotebookKind.Desktop &&
            specs.BatteryWearPercent is double rawWear && double.IsFinite(rawWear))
        {
            double wear = Math.Clamp(rawWear, 0, 100);
            // Mesma régua exibida da página de bateria: 49,6% mostra
            // "50%" e entra na faixa dos 50, sem divergir entre páginas.
            double shownWear = Math.Round(wear, MidpointRounding.AwayFromZero);
            if (shownWear >= 50)
                limits.Add($"Bateria bem desgastada ({wear.ToString("0", CultureInfo.CurrentCulture)}% " +
                           "da capacidade original perdida): autonomia curta fora da tomada.");
            else if (shownWear >= 30)
                limits.Add($"Bateria desgastada ({wear.ToString("0", CultureInfo.CurrentCulture)}% " +
                           "da capacidade original perdida): autonomia já caiu bastante.");
        }
    }

    /// <summary>Termo de busca nas lojas: fabricante + modelo, sem serial.
    /// Só notebook confirmado tem termo: tipo desconhecido pode ser um
    /// PC de mesa que o Windows não classificou, e prefixar "notebook"
    /// mandaria a pessoa para anúncios errados.</summary>
    internal static string? SearchTerm(NotebookIdentity identity) =>
        identity.Kind == NotebookKind.Notebook &&
        identity.DisplayName is { Length: > 0 } name ? "notebook " + name : null;

    /// <summary>
    /// Buscas do modelo nas lojas brasileiras, sem afiliado e sem
    /// afirmar preço ou estoque. Modelo desconhecido: nenhuma busca.
    /// </summary>
    internal static IReadOnlyList<StoreSearch> StoreSearches(NotebookIdentity identity)
    {
        // Só notebook confirmado tem "mesmo modelo" para procurar:
        // PC de mesa e tipo desconhecido não ganham busca de notebook.
        if (identity.Kind != NotebookKind.Notebook)
            return Array.Empty<StoreSearch>();
        if (SearchTerm(identity) is not { } term)
            return Array.Empty<StoreSearch>();
        string encoded = Uri.EscapeDataString(term);
        string slug = Slug(term);
        return new[]
        {
            new StoreSearch("Mercado Livre",
                "https://lista.mercadolivre.com.br/" + slug),
            new StoreSearch("Amazon Brasil",
                "https://www.amazon.com.br/s?k=" + encoded),
            new StoreSearch("KaBuM!",
                "https://www.kabum.com.br/busca/" + slug),
            new StoreSearch("Pichau",
                "https://www.pichau.com.br/search?q=" + encoded),
        };
    }

    /// <summary>Slug de busca: minúsculas, sem acento, hífen no lugar do resto.</summary>
    internal static string Slug(string term)
    {
        string decomposed = term.ToLowerInvariant()
            .Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) ==
                UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.IsLetterOrDigit(c) ? c : '-');
        }
        return Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
    }

    /// <summary>
    /// Resumo pronto para colar e recomendar a um amigo: modelo,
    /// configuração, capacidades, limites e busca do modelo. Sem
    /// dado pessoal, sem serial e sem caminho do PC.
    /// </summary>
    internal static string ShareText(
        NotebookIdentity identity, NotebookSpecs specs,
        NotebookVerdict verdict, CultureInfo culture,
        UsbSection? usb = null)
    {
        var sb = new StringBuilder();
        string what = identity.Kind == NotebookKind.Notebook
            ? "Meu notebook" : "Meu PC";
        sb.AppendLine(identity.DisplayName is { } name
            ? $"{what}: {name}"
            : $"{what} (modelo não identificado pelo Windows)");
        var config = new List<string>();
        if (!string.IsNullOrWhiteSpace(specs.Cpu)) config.Add(specs.Cpu.Trim());
        config.AddRange(specs.Gpus.Where(g => !string.IsNullOrWhiteSpace(g))
            .Select(g => g.Trim()));
        if (double.IsFinite(specs.RamGb) && specs.RamGb > 0)
            config.Add($"{specs.RamGb.ToString("0", culture)} GB de RAM");
        if (!string.IsNullOrWhiteSpace(specs.StorageText))
            config.Add(specs.StorageText.Trim());
        if (!string.IsNullOrWhiteSpace(specs.ScreenText))
            config.Add("tela " + specs.ScreenText.Trim());
        if (config.Count > 0)
            sb.AppendLine("Configuração: " + string.Join(" · ", config));
        if (verdict.Measurements.Count > 0)
            sb.AppendLine("Testes no RESET EXPLODE: " +
                          string.Join("; ", verdict.Measurements));
        if (verdict.Capacities.Count > 0)
            sb.AppendLine("Aguenta bem: " + string.Join(" ", verdict.Capacities));
        if (verdict.Limits.Count > 0)
            sb.AppendLine("Limites: " + string.Join(" ", verdict.Limits));
        if (usb is { HasReading: true })
        {
            sb.AppendLine("USB e USB-C:");
            foreach (string line in usb.Lines)
                sb.AppendLine(line);
        }
        IReadOnlyList<StoreSearch> stores = StoreSearches(identity);
        if (stores.Count > 0)
        {
            sb.AppendLine("Onde procurar o mesmo modelo (" + stores[0].Store + "): " + stores[0].Url);
            sb.AppendLine("Atenção: o mesmo modelo é vendido com configurações " +
                          "diferentes. Confira CPU, RAM e armazenamento do anúncio " +
                          "antes de comprar.");
        }
        // Rede de privacidade na saída (C-33): nome de exibição e
        // textos livres da configuração passam pela régua linha a
        // linha antes de ir para a área de transferência.
        return ReportBuilder.RedactSensitiveLines(sb.ToString().TrimEnd());
    }
}



