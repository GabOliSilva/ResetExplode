using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Leitura bruta de USB vinda do Windows (só nomes e contagens
/// declaradas). Identificador de instância de dispositivo nunca entra
/// aqui: ele pode conter serial e não é exibido nem exportado.
/// </summary>
public sealed record UsbRawReading(
    IReadOnlyList<string?> Controllers,
    IReadOnlyList<UsbHubReading> Hubs,
    IReadOnlyList<UsbDeviceReading> Devices,
    IReadOnlyList<string?> PlatformNames,
    bool DevicesTruncated = false,
    bool PlatformTruncated = false);

/// <summary>Hub declarado pelo Windows; Ports só quando o hub declara.</summary>
public sealed record UsbHubReading(string? Name, int? Ports);

/// <summary>
/// Dispositivo USB conectado. BusLabel é a geração da controladora à
/// qual ele está ligado (teto do barramento), nunca a velocidade
/// negociada do aparelho, que o Windows não declara por WMI.
/// </summary>
public sealed record UsbDeviceReading(string? Name, string? BusLabel);

/// <summary>Seção "USB e USB-C" pronta para a tela e para o resumo.</summary>
public sealed record UsbSection(IReadOnlyList<string> Lines,
    bool DevicesTruncated = false, bool PlatformTruncated = false)
{
    internal bool HasReading => Lines.Count > 0;
}

/// <summary>
/// Identificação honesta de conectores USB/USB-C a partir do que o
/// Windows realmente expõe: nomes de controladoras (geração pelo nome
/// declarado), hubs, dispositivos conectados e o gerenciador de
/// conectores USB-C (UCSI) quando o firmware o expõe.
///
/// O que o Windows NÃO expõe — e por isso nunca é afirmado aqui: o
/// número de conectores físicos, o formato (USB-A ou USB-C) das portas
/// comuns, quantas portas USB-C existem, se uma USB-C carrega ou passa
/// vídeo, e a velocidade negociada de cada aparelho. Hub interno e
/// porta lógica de hub raiz não são conector físico.
/// </summary>
internal static class UsbConnectors
{
    /// <summary>
    /// Geração declarada no nome da controladora/hub/dispositivo.
    /// Rótulo null = o nome não declara geração; velocidade null =
    /// a geração admite mais de uma velocidade e o nome não diz qual.
    /// </summary>
    internal static (string? Label, double? Gbps) Classify(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return (null, null);
        string n = Regex.Replace(name.ToUpperInvariant(), @"\((TM|R)\)", " ");
        n = Regex.Replace(n, @"\s+", " ");

        if (Has(n, "THUNDERBOLT 5") || Has(n, "THUNDERBOLT(TM) 5"))
            return ("Thunderbolt 5", 80);
        if (Has(n, "THUNDERBOLT 4")) return ("Thunderbolt 4", 40);
        if (Has(n, "THUNDERBOLT 3")) return ("Thunderbolt 3", 40);
        if (Has(n, "THUNDERBOLT")) return ("Thunderbolt", null);
        if (Regex.IsMatch(n, @"\bUSB\s?4\b")) return ("USB4", null);
        if (Has(n, "GEN 2X2") || Has(n, "GEN2X2") || Has(n, "2X2"))
            return ("USB 3.2 Gen 2x2", 20);
        if (Has(n, "SUPERSPEED+") || Has(n, "SUPERSPEED PLUS") ||
            Has(n, "SUPERSPEEDPLUS"))
            return ("USB 3.1 Gen 2", 10);
        if (Regex.IsMatch(n, @"3\.2\s*GEN\s?2\b")) return ("USB 3.2 Gen 2", 10);
        if (Regex.IsMatch(n, @"3\.2\s*GEN\s?1\b")) return ("USB 3.2 Gen 1", 5);
        if (Regex.IsMatch(n, @"3\.1\s*GEN\s?2\b")) return ("USB 3.1 Gen 2", 10);
        if (Regex.IsMatch(n, @"3\.1\s*GEN\s?1\b")) return ("USB 3.1 Gen 1", 5);
        // "AMD USB 3.10 eXtensible": grafia da AMD para a família 3.1,
        // sem declarar Gen 1 ou Gen 2 no nome.
        if (Regex.IsMatch(n, @"\b3\.10\b")) return ("USB 3.1", null);
        if (Regex.IsMatch(n, @"\b3\.2\b")) return ("USB 3.2", null);
        if (Regex.IsMatch(n, @"\b3\.1\b")) return ("USB 3.1", null);
        if (Regex.IsMatch(n, @"\b3\.0\b") || Has(n, "SUPERSPEED"))
            return ("USB 3.0", 5);
        if (Has(n, "XHCI") || Has(n, "EXTENSIBLE"))
            return ("USB 3.x", null);
        if (Regex.IsMatch(n, @"\b2\.0\b") || Has(n, "EHCI") ||
            (Has(n, "ENHANCED") && Has(n, "HOST")))
            return ("USB 2.0", 0.48);
        if (Regex.IsMatch(n, @"\b1\.1\b") || Has(n, "OHCI") || Has(n, "UHCI"))
            return ("USB 1.1", 0.012);
        return (null, null);
    }

    private static bool Has(string text, string token) =>
        text.Contains(token, StringComparison.Ordinal);

    /// <summary>
    /// Evidência de plataforma: UCSI (gerenciador de conectores USB-C
    /// do firmware), controladora Type-C (ex.: placa de vídeo com
    /// porta USB-C) e Thunderbolt, só por nome declarado de
    /// dispositivo do sistema. Aparelho plugado com "USB-C" no nome
    /// não prova porta da máquina.
    /// </summary>
    internal static (bool Ucsi, bool TypeCController, bool Thunderbolt)
        PlatformEvidence(IEnumerable<string?>? names)
    {
        bool ucsi = false, typeC = false, thunderbolt = false;
        foreach (string? raw in names ?? Enumerable.Empty<string?>())
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string n = raw.ToUpperInvariant();
            if (Has(n, "UCSI") || Has(n, "USB CONNECTOR MANAGER"))
                ucsi = true;
            if ((Has(n, "TYPE-C") || Has(n, "USB-C")) &&
                (Has(n, "CONTROLLER") || Has(n, "POLICY") ||
                 Has(n, "CONNECTOR")))
                typeC = true;
            if (Has(n, "THUNDERBOLT")) thunderbolt = true;
        }
        return (ucsi, typeC, thunderbolt);
    }

    /// <summary>Hub raiz é interno da controladora, não conector físico.</summary>
    internal static bool IsRootHub(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Contains("root hub", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Monta as linhas da seção. Leitura vazia (nenhuma controladora,
    /// hub, dispositivo ou evidência) devolve seção vazia: a tela
    /// mostra o estado sem leitura em vez de inventar conector.
    /// </summary>
    /// <summary>Adiciona ate o teto; item elegivel alem do teto nao
    /// entra e o retorno false marca o truncamento — quem chama
    /// decide o que mostrar. Item filtrado antes daqui nao conta:
    /// so o que passaria no filtro pode marcar truncamento.</summary>
    internal static bool AddCapped<T>(List<T> list, T item, int cap)
    {
        if (list.Count >= cap) return false;
        list.Add(item);
        return true;
    }

    internal static UsbSection Build(UsbRawReading? raw)
    {
        if (raw == null) return new UsbSection(Array.Empty<string>());
        // Geracao se classifica pelo nome CRU: o Classify procura
        // "ENHANCED"+"HOST" (USB 2.0) e "EXTENSIBLE" (USB 3.x),
        // que a traducao de exibicao remove. Exibicao usa o nome
        // limpo; classificacao, o nome como o Windows declarou.
        var controllersRaw = CleanNames(raw.Controllers);
        var controllers = CleanNames(raw.Controllers.Select(ControllerDisplayName));
        var hubs = (raw.Hubs ?? Array.Empty<UsbHubReading>()).ToList();
        var devices = (raw.Devices ?? Array.Empty<UsbDeviceReading>()).ToList();
        (bool ucsi, bool typeC, bool thunderbolt) =
            PlatformEvidence(raw.PlatformNames);
        if (controllers.Count == 0 && hubs.Count == 0 &&
            devices.Count == 0 && !ucsi && !typeC && !thunderbolt)
            return new UsbSection(Array.Empty<string>());

        var lines = new List<string>();

        // Gerações presentes, da mais nova para a mais antiga, só com
        // evidência no nome declarado.
        var generations = controllersRaw
            .Select(c => Classify(c.Name))
            .Where(g => g.Label != null)
            .GroupBy(g => g.Label!, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Label: g.Key, Gbps: g.Max(x => x.Gbps)))
            .OrderByDescending(g => g.Gbps ?? GenerationRank(g.Label))
            .Select(g => g.Gbps is double gbps
                ? $"{g.Label} (até {SpeedText(gbps)})"
                : g.Label)
            .ToList();
        if (generations.Count > 0)
            lines.Add("Barramentos detectados: " +
                      string.Join(", ", generations) + ".");
        else if (controllers.Count > 0)
            lines.Add("Controladoras USB detectadas, mas o Windows não " +
                      "declarou a geração delas pelo nome.");

        foreach ((string name, int count) in controllers)
            lines.Add(count > 1
                ? $"{count}× {name}"
                : name);

        if (ucsi)
            lines.Add("USB-C: o firmware expõe o gerenciador de conectores " +
                      "USB-C (UCSI), então há pelo menos uma porta USB-C " +
                      "gerenciada pelo Windows. O Windows não informa " +
                      "quantas são, nem se carregam o aparelho ou passam " +
                      "vídeo — isso só a ficha do modelo confirma.");
        else if (typeC)
            lines.Add("USB-C: uma controladora Type-C foi detectada, então " +
                      "há pelo menos uma porta USB-C. O Windows não " +
                      "informa quantas são, nem se carregam ou passam vídeo.");
        else if (raw.PlatformTruncated)
            lines.Add("USB-C: nenhum gerenciador de conectores USB-C (UCSI) " +
                      "foi detectado entre os primeiros 64 registros " +
                      "examinados (a leitura parou no limite). Isso não " +
                      "prova que não exista porta USB-C: ela pode ser só " +
                      "de dados, sem gerenciamento pelo firmware. " +
                      "Confira nas laterais da máquina.");
        else
            lines.Add("USB-C: nenhum gerenciador de conectores USB-C (UCSI) " +
                      "foi detectado. Isso não prova que não exista porta " +
                      "USB-C: ela pode ser só de dados, sem gerenciamento " +
                      "pelo firmware. Confira nas laterais da máquina.");

        if (thunderbolt && !generations.Any(g =>
                g.Contains("Thunderbolt", StringComparison.OrdinalIgnoreCase)))
            lines.Add("Thunderbolt: detectado pelo nome de um dispositivo " +
                      "do sistema; a geração não foi declarada.");

        var rootHubs = hubs.Where(h => IsRootHub(h.Name)).ToList();
        var otherHubs = hubs.Where(h => !IsRootHub(h.Name)).ToList();
        if (rootHubs.Count > 0)
        {
            int declaredPorts = rootHubs
                .Where(h => h.Ports is > 0 and <= 32)
                .Sum(h => h.Ports!.Value);
            string hubWord = rootHubs.Count == 1 ? "hub raiz interno" : "hubs raiz internos";
            lines.Add(declaredPorts > 0
                ? $"{rootHubs.Count} {hubWord} com {declaredPorts} " +
                  (declaredPorts == 1 ? "porta lógica declarada" : "portas lógicas declaradas") +
                  " no total. Porta lógica não é conector físico: " +
                  "várias podem sair no mesmo conector ou ficar internas."
                : $"{rootHubs.Count} {hubWord} (parte das controladoras, " +
                  "não são conectores físicos).");
        }
        foreach ((string name, int count) in CleanNames(
                     otherHubs.Select(h => h.Name)))
            lines.Add(HubLine(name, count));

        if (devices.Count > 0)
        {
            var named = devices
                .Select(d => (Name: CleanDeviceName(d.Name), d.BusLabel))
                .ToList();
            var grouped = named
                .GroupBy(d => d.Name + "|" + (d.BusLabel ?? ""),
                    StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.First().Name, g.First().BusLabel,
                              Count: g.Count()))
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            const int cap = 12;
            string deviceWord = raw.DevicesTruncated
                ? $"{devices.Count}+ dispositivos USB conectados agora " +
                  "(a leitura parou no limite de 64; pode haver mais)"
                : devices.Count == 1
                    ? "1 dispositivo USB conectado agora"
                    : $"{devices.Count} dispositivos USB conectados agora";
            lines.Add(deviceWord +
                      " (a geração ao lado é a do barramento, o teto " +
                      "da ligação; o Windows não declara a velocidade " +
                      "negociada de cada aparelho):");
            foreach ((string name, string? bus, int count) in grouped.Take(cap))
                lines.Add("• " + (count > 1 ? $"{count}× " : "") + name +
                          (bus != null ? $" — barramento {bus}" : ""));
            if (grouped.Count > cap)
                lines.Add($"• e mais {grouped.Count - cap} " +
                          (grouped.Count - cap == 1 ? "item" : "itens") + ".");
        }
        else
            lines.Add("Nenhum dispositivo USB conectado foi listado pelo Windows agora.");

        lines.Add("Limite da leitura: o Windows não expõe quantos conectores " +
                  "físicos a máquina tem nem o formato (USB-A ou USB-C) das " +
                  "portas comuns, então o Reset não chuta esse número. " +
                  "A contagem certa está na ficha do modelo e nas laterais.");
        return new UsbSection(lines, raw.DevicesTruncated, raw.PlatformTruncated);
    }

    /// <summary>
    /// Rótulo do nó vindo de Win32_USBHub: nome com "hub" é hub de
    /// verdade (hub USB real conectado continua hub, com contagem).
    /// Nome de aparelho final (mouse, armazenamento) nessa classe é
    /// o nó hub/composite do próprio aparelho — chamar de "hub
    /// conectado" rotulava o aparelho como se fosse o hub. Nada é
    /// escondido nem a contagem muda; só o rótulo fica honesto.
    /// </summary>
    internal static string HubLine(string name, int count)
    {
        string prefix = count > 1 ? $"{count}× " : "";
        return name.Contains("hub", StringComparison.OrdinalIgnoreCase)
            ? $"Hub conectado: {prefix}{name}"
            : $"Nó hub/composite do aparelho: {prefix}{name} " +
              "(o Windows lista esse aparelho também na classe de hubs; " +
              "é o nó interno dele, não necessariamente um hub físico)";
    }

    private static double GenerationRank(string label) => label switch
    {
        "Thunderbolt" => 40,
        "USB4" => 20,
        "USB 3.2" => 5,
        "USB 3.1" => 5,
        "USB 3.x" => 5,
        _ => 0,
    };

    internal static string SpeedText(double gbps) => gbps switch
    {
        >= 1 => $"{gbps.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} Gbps",
        >= 0.1 => "480 Mbps",
        _ => "12 Mbps",
    };

    /// <summary>
    /// Nome de dispositivo exibível: sem nome vira ausência explicada,
    /// nunca o identificador de instância (que pode conter serial).
    /// </summary>
    internal static string CleanDeviceName(string? name)
    {
        string? clean = NotebookProfile.Clean(name);
        return clean ?? "Dispositivo USB sem nome informado pelo Windows";
    }

    /// <summary>Nomes limpos deduplicados com contagem, ordem estável.</summary>
    /// <summary>Nome de exibição da controladora: o
    /// Win32_USBController devolve o nome do driver em inglês,
    /// com "(R)", jargão e sufixo de versão/fabricante
    /// ("Intel(R) USB 3.20 eXtensible Host Controller - 1.20
    /// (Microsoft)"). A linha traduzida de gerações já existe
    /// acima; aqui a controladora sai limpa: sem marcas
    /// registradas, sem o sufixo após " - " e com "controladora
    /// USB" no lugar do jargão. Placeholder segue ausência.</summary>
    internal static string? ControllerDisplayName(string? raw)
    {
        if (NotebookProfile.Clean(raw) is not { } clean) return null;
        string t = Regex.Replace(clean, @"\((TM|R|C)\)", " ",
            RegexOptions.IgnoreCase);
        int dash = t.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0) t = t[..dash];
        t = Regex.Replace(t, @"eXtensible\s+Host\s+Controller",
            "controladora USB", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"Host\s+Controller", "controladora",
            RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"\s+", " ").Trim();
        return NotebookProfile.Clean(t);
    }

    internal static List<(string Name, int Count)> CleanNames(
        IEnumerable<string?>? names)
    {
        var result = new List<(string, int)>();
        foreach (string? raw in names ?? Enumerable.Empty<string?>())
        {
            if (NotebookProfile.Clean(raw) is not { } clean) continue;
            int index = result.FindIndex(r =>
                r.Item1.Equals(clean, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) result[index] = (result[index].Item1,
                                             result[index].Item2 + 1);
            else result.Add((clean, 1));
        }
        return result;
    }
}
