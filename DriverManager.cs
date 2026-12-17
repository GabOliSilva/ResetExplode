using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Management;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ResetExplode;

/// <summary>Uma linha do inventário de drivers instalados.</summary>
public sealed class DriverRow
{
    public string Device { get; init; } = "";
    public string Class { get; init; } = "";
    public string Vendor { get; init; } = "";
    public string Version { get; init; } = "";
    public string Date { get; init; } = "";
    public bool Signed { get; init; }
    public string SignedText => Signed ? "assinado" : "sem assinatura";
}

/// <summary>Resultado da consulta de um driver de vídeo.</summary>
public sealed class GpuDriverStatus
{
    public string Vendor { get; set; } = "";       // NVIDIA / AMD / Intel / ""
    public string GpuName { get; set; } = "";
    public string Installed { get; set; } = "";    // versão amigável (ex.: 546.01)
    public string Latest { get; set; } = "";       // vazio se não foi possível consultar
    public string DownloadUrl { get; set; } = "";
    public string SizeText { get; set; } = "";
    public string OfficialPage { get; set; } = "";
    public string Message { get; set; } = "";
    public bool CanAutoInstall => Vendor is "NVIDIA" or "AMD" && !string.IsNullOrEmpty(DownloadUrl);
    public bool UpdateAvailable =>
        Vendor == "NVIDIA" && !string.IsNullOrEmpty(Latest) && !string.IsNullOrEmpty(Installed)
        && CompareVersions(Latest, Installed) > 0;

    /// <summary>Compara versões por partes numéricas (546.10 &gt; 546.9; 24.10.1 &gt; 24.9.2). Nulo/ilegível vale 0.</summary>
    public static int CompareVersions(string? a, string? b)
    {
        // Só dígitos ASCII iniciais de cada parte, comparados por
        // comprimento e depois lexicograficamente: long.TryParse
        // estourava em parte gigante (versão maior perdia) e sufixo
        // ("10-beta") virava 0, escondendo atualização mais nova.
        static string[] Parts(string? s) => (s ?? "").Split('.')
            .Select(part =>
            {
                string digits = new(part.Trim()
                    .TakeWhile(c => c is >= '0' and <= '9').ToArray());
                return digits.TrimStart('0');
            })
            .ToArray();
        var pa = Parts(a); var pb = Parts(b);
        for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
        {
            string x = i < pa.Length ? pa[i] : "", y = i < pb.Length ? pb[i] : "";
            int byLength = x.Length.CompareTo(y.Length);
            if (byLength != 0) return byLength;
            int byDigits = string.CompareOrdinal(x, y);
            if (byDigits != 0) return byDigits;
        }
        return 0;
    }
}

/// <summary>Placa-mãe / fabricante e as páginas oficiais de suporte.</summary>
public sealed class BoardInfo
{
    public string Maker { get; set; } = "";
    public string Model { get; set; } = "";
    public string Bios { get; set; } = "";
    public string Brand { get; set; } = "";   // ASUS / MSI / Gigabyte / outro
    public string SupportUrl { get; set; } = "";
}

/// <summary>Um driver disponível no Windows Update.</summary>
public sealed class WuDriver
{
    public string Title { get; init; } = "";
    public long SizeBytes { get; init; }
    public object? Update { get; init; }
}

/// <summary>
/// Inventário, verificação de versão e instalação de drivers. Só NVIDIA tem API pública de versão e download direto;
/// AMD baixa o instalador do host oficial com assinatura conferida; fabricantes de placa-mãe abrem a página oficial já com o modelo detectado. O Windows Update cobre o resto.
/// </summary>
public static class DriverManager
{
    // Consulta de versão/página não herda o timeout de download do
    // instalador: página lenta falha em 30 s, download grande tem 30 min.
    private static readonly HttpClient QueryHttp = HttpClients.Create(
        TimeSpan.FromSeconds(30),
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ResetExplode");
    private static readonly HttpClient DownloadHttp = HttpClients.Create(
        TimeSpan.FromMinutes(30),
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ResetExplode");

    /// <summary>Teto do instalador baixado (drivers atuais ficam bem abaixo).</summary>
    internal const long MaxDownloadBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// URL de download aceita para baixar e executar instalador: só HTTPS,
    /// sem credencial embutida, arquivo .exe e host oficial do fabricante.
    /// Qualquer outra origem é recusada (fail-closed): a página oficial
    /// continua disponível para baixar manualmente.
    /// </summary>
    internal static bool IsAllowedDownloadUrl(string? vendor, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)) return false;
        if (!uri.IsDefaultPort && uri.Port != 443) return false;
        if (!uri.AbsolutePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
        string host = uri.Host.ToLowerInvariant();
        return vendor switch
        {
            "AMD" => host == "drivers.amd.com",
            "NVIDIA" => host == "download.nvidia.com"
                        || host.EndsWith(".download.nvidia.com", StringComparison.Ordinal),
            _ => false,
        };
    }

    // ------------------------------------------------------------------ WMI

    private static string? Str(ManagementBaseObject o, string p) => o[p]?.ToString()?.Trim();

    // Data WMI: helper único em SystemInfoCollector (antes duplicado aqui).
    private static string WmiDate(string? s) => SystemInfoCollector.WmiDate(s);

    /// <summary>Drivers instalados (sem os genéricos da Microsoft, exceto vídeo, rede e áudio).</summary>
    public static List<DriverRow> Inventory()
    {
        var list = new List<DriverRow>();
        try
        {
            using var s = new ManagementObjectSearcher("SELECT DeviceName, DeviceClass, Manufacturer, DriverVersion, DriverDate, IsSigned FROM Win32_PnPSignedDriver");
            foreach (ManagementObject o in WmiQuery.Objects(s))
            {
                string name = Str(o, "DeviceName") ?? "";
                string cls = Str(o, "DeviceClass") ?? "";
                string maker = Str(o, "Manufacturer") ?? "";
                if (!ShouldInclude(name, cls, maker)) continue;
                list.Add(new DriverRow
                {
                    Device = name, Class = ClassName(cls), Vendor = VendorName(maker),
                    Version = Str(o, "DriverVersion") ?? "—",
                    Date = WmiDate(Str(o, "DriverDate")),
                    Signed = o["IsSigned"] is bool b && b
                });
                o.Dispose();
            }
        }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao inventariar drivers instalados.", ex); }
        return list.OrderBy(r => r.Class).ThenBy(r => r.Device).ToList();
    }

    /// <summary>"31.0.15.4601" (NVIDIA) vira "546.01".</summary>
    public static string NvidiaFriendly(string? wmiVersion)
    {
        if (string.IsNullOrEmpty(wmiVersion)) return "";
        var p = wmiVersion.Split('.');
        if (p.Length != 4 || p.Any(part => part.Length == 0 || !part.All(char.IsDigit))) return wmiVersion;
        string digits = p[2] + p[3];
        if (digits.Length < 5) return wmiVersion;
        digits = digits[^5..];
        return digits[..3] + "." + digits[3..];
    }

    /// <summary>Mensagem de atualização NVIDIA sem afirmar atualidade
    /// sem leitura: versão instalada vazia/ilegível (WMI sem
    /// DriverVersion) dizia "Você já está com o mais recente ().".</summary>
    internal static string NvidiaUpdateMessage(
        string? installed, string? latest, bool updateAvailable)
    {
        if (updateAvailable)
            return $"Há um driver mais novo: {latest} (instalado: {installed}).";
        bool readable = !string.IsNullOrWhiteSpace(installed) &&
            installed.Any(char.IsDigit) &&
            GpuDriverStatus.CompareVersions(installed, "0") > 0;
        return readable
            ? $"Você já está com o mais recente ({installed})."
            : $"Não consegui ler a versão instalada; a mais recente é {latest}.";
    }

    /// <summary>Classe do dispositivo em português para a tela: o WMI
    /// entrega DISPLAY/NET/MEDIA em inglês; desconhecida vira "Outros",
    /// nunca o nome cru do sistema.</summary>
    internal static string ClassName(string? cls) =>
        (cls ?? "").Trim().ToUpperInvariant() switch
        {
            "DISPLAY" => "Vídeo",
            "NET" => "Rede",
            "MEDIA" => "Áudio e mídia",
            "BLUETOOTH" => "Bluetooth",
            "HDC" or "SCSIADAPTER" => "Armazenamento",
            "USB" => "USB",
            "SYSTEM" => "Sistema",
            _ => "Outros",
        };

    /// <summary>Regra pura do inventário: classes principais; genéricos Microsoft só vídeo/rede/áudio.</summary>
    /// <summary>
    /// Fornecedor do driver como marca (DisplayMaker); fabricante fora
    /// da tabela passa aparado como veio, nunca a razão social que a
    /// tabela já sabe encurtar.
    /// </summary>
    internal static string VendorName(string? maker) =>
        NotebookProfile.DisplayMaker(maker) ?? (maker ?? "").Trim();

    internal static bool ShouldInclude(string? name, string? cls, string? maker)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string c = (cls ?? "").Trim().ToUpperInvariant();
        bool main = c is "DISPLAY" or "NET" or "MEDIA" or "BLUETOOTH" or "HDC" or "SCSIADAPTER" or "USB" or "SYSTEM";
        if (!main) return false;
        bool microsoft = (maker ?? "").StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase);
        return !microsoft || c is "DISPLAY" or "NET" or "MEDIA";
    }

    /// <summary>Regra pura: fabricante da GPU pelo nome/compatibilidade do WMI.</summary>
    internal static string DetectVendor(string? makerAndName)
    {
        string m = makerAndName ?? "";
        if (m.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return "NVIDIA";
        if (m.Contains("AMD", StringComparison.OrdinalIgnoreCase)
            || m.Contains("Radeon", StringComparison.OrdinalIgnoreCase)
            || m.Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase)) return "AMD";
        if (m.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "Intel";
        return "";
    }

    internal static string OfficialPageFor(string? vendor) => vendor switch
    {
        "NVIDIA" => "https://www.nvidia.com/Download/index.aspx",
        "AMD" => "https://www.amd.com/en/support/download/drivers.html",
        "Intel" => "https://www.intel.com/content/www/us/en/download-center/home.html",
        _ => "",
    };

    // ------------------------------------------------------------------ GPU

    public static List<GpuDriverStatus> ReadGpus()
    {
        var list = new List<GpuDriverStatus>();
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterCompatibility FROM Win32_VideoController");
            foreach (ManagementObject o in WmiQuery.Objects(s))
            {
                string name = Str(o, "Name") ?? "";
                string maker = (Str(o, "AdapterCompatibility") ?? "") + " " + name;
                string ver = Str(o, "DriverVersion") ?? "";
                if (!IsListedGpu(name)) continue;
                var g = new GpuDriverStatus { GpuName = name, Vendor = DetectVendor(maker) };
                g.Installed = g.Vendor == "NVIDIA" ? NvidiaFriendly(ver) : ver;
                g.OfficialPage = OfficialPageFor(g.Vendor);
                list.Add(g);
                o.Dispose();
            }
        }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao ler as GPUs instaladas.", ex); }
        return list;
    }

    /// <summary>GPU que entra na lista de drivers: nome presente,
    /// fora o adaptador básico da Microsoft e fora adaptador
    /// virtual/remoto (Parsec, spacedesk etc.) — mesma régua
    /// IsVirtualAdapter das páginas Sistema/GPU/Meu notebook; antes
    /// o adaptador virtual aparecia aqui como placa fantasma com
    /// fabricante vazio.</summary>
    internal static bool IsListedGpu(string? name) =>
        !string.IsNullOrEmpty(name)
        && !name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase)
        && !NotebookProfile.IsVirtualAdapter(name);

    /// <summary>Versão da NVIDIA em formato real (ex.: 546.01):
    /// resposta adulterada com texto gigante/quebra de linha não
    /// entra na tela nem anuncia atualização inexistente.</summary>
    internal static bool IsPlausibleNvidiaVersion(string? version) =>
        version != null && Regex.IsMatch(version.Trim(),
            @"^\d{1,4}(\.\d{1,4}){1,3}$");

    /// <summary>Tamanho do download exibido: curto e sem controle.</summary>
    internal static string PlausibleSizeText(string? size)
    {
        string s = (size ?? "").Trim();
        return s.Length <= 32 && !s.Any(char.IsControl) ? s : "";
    }

    /// <summary>Consulta a versão mais recente na NVIDIA (mesmo serviço da página oficial de drivers).</summary>
    public static async Task CheckNvidiaAsync(GpuDriverStatus g, bool studio, CancellationToken ct)
    {
        g.Latest = ""; g.DownloadUrl = ""; g.SizeText = "";
        try
        {
            var (psid, pfid) = await ResolveNvidiaIdsAsync(g.GpuName, ct);
            string url = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php" +
                         $"?func=DriverManualLookup&psid={psid}&pfid={pfid}&osID=57&languageCode=1033&beta=0&isWHQL=1&dch=1" +
                         $"&upCRD={(studio ? 1 : 0)}&qnf=0&sort1=1&numberOfResults=1";
            string json = await HttpClients.GetStringCappedAsync(QueryHttp, url, HttpClients.ApiMaxBytes, ct);
            using var doc = JsonDocument.Parse(json);
            string? ver = null, dl = null, size = null;
            Find(doc.RootElement, ref ver, ref dl, ref size);
            if (!IsPlausibleNvidiaVersion(ver) || string.IsNullOrEmpty(dl))
            {
                g.Message = "A NVIDIA não devolveu um driver para esta placa. Use a página oficial.";
                return;
            }
            string candidate = dl!.Replace("http://", "https://", StringComparison.Ordinal);
            if (!IsAllowedDownloadUrl("NVIDIA", candidate))
            {
                g.Message = "A NVIDIA devolveu um link de download fora do host oficial. Use a página oficial.";
                return;
            }
            g.Latest = ver!.Trim();
            g.DownloadUrl = candidate;
            g.SizeText = PlausibleSizeText(size);
            g.Message = NvidiaUpdateMessage(g.Installed, g.Latest, g.UpdateAvailable);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao consultar o driver mais recente na NVIDIA.", ex); g.Message = "Não foi possível consultar a NVIDIA: " + UserErrorText.From(ex); }
    }


    /// <summary>
    /// Página oficial AMD do modelo RX detectado; nulo se não reconhecer.
    /// Séries novas (RX 5000–9000) e legadas (RX 400/500 Polaris e RX Vega)
    /// têm padrões de URL próprios no site da AMD, conferidos nas páginas
    /// oficiais da RX 570 e da RX Vega 64.
    /// </summary>
    internal static string? AmdSupportPage(string? gpuName)
    {
        string name = gpuName ?? "";
        var vega = Regex.Match(name, @"RX\s*Vega\s*(56|64)(?!\d)", RegexOptions.IgnoreCase);
        if (vega.Success)
            return $"https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-vega-series/radeon-rx-vega-{vega.Groups[1].Value}.html";
        var legacy = Regex.Match(name, @"RX\s*([45]\d{2})(?!\d)", RegexOptions.IgnoreCase);
        if (legacy.Success)
        {
            int model = int.Parse(legacy.Groups[1].Value, CultureInfo.InvariantCulture);
            return "https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-600-500-400/" +
                   $"radeon-rx-{model / 100 * 100}-series/radeon-rx-{model}.html";
        }
        var m = Regex.Match(name, @"RX\s*(\d{4})(?!\d)\s*(XTX|XT|GRE|M)?", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        string fam = $"radeon-rx-{n / 1000}000-series";
        string suffix = m.Groups[2].Success ? "-" + m.Groups[2].Value.ToLowerInvariant() : "";
        return $"https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/{fam}/amd-radeon-rx-{n}{suffix}.html";
    }

    /// <summary>Link do instalador AMD no HTML, preferindo o de Windows 11.</summary>
    internal static string? ExtractAmdInstaller(string? html)
    {
        if (string.IsNullOrEmpty(html)) return null;
        var hit = Regex.Match(html, @"https://drivers\.amd\.com/drivers/[^""'\s<>\\]*win11[^""'\s<>\\]*\.exe", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));
        if (!hit.Success) hit = Regex.Match(html, @"https://drivers\.amd\.com/drivers/[^""'\s<>\\]*\.exe", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));
        return hit.Success ? hit.Value : null;
    }

    /// <summary>Versão Adrenalin a partir do nome do instalador (edition-x.y.z).</summary>
    internal static string AmdVersionFromUrl(string? url)
    {
        if (string.IsNullOrEmpty(url)) return "";
        var v = Regex.Match(url, @"edition-(\d+(?:\.\d+)*)", RegexOptions.IgnoreCase);
        return v.Success ? v.Groups[1].Value : Path.GetFileNameWithoutExtension(url);
    }

    internal static bool IsMobileGpu(string? gpuName) =>
        Regex.IsMatch(gpuName ?? "", @"Laptop|Max-Q|Mobile|Notebook", RegexOptions.IgnoreCase);

    /// <summary>Série NVIDIA do modelo (para a base de drivers); nulo se não reconhecer.</summary>
    internal static string? NvidiaSeries(string? gpuName)
    {
        var m = Regex.Match(gpuName ?? "", @"(RTX|GTX|GT)\s*(\d{3,4})", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        string prefix = m.Groups[1].Value.ToUpperInvariant();
        int n = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        if (prefix == "RTX") return $"RTX {n / 100} Series";
        if (n >= 1600 && n < 1700) return "16 Series";
        if (n >= 1000 && n < 1100) return "10 Series";
        if (n >= 900 && n < 1000) return "900 Series";
        if (n >= 700 && n < 800) return "700 Series";
        return $"{n / 100 * 100} Series";
    }

    /// <summary>Marca e página de suporte da placa-mãe a partir dos nomes do WMI.</summary>
    internal static (string Brand, string SupportUrl) ClassifyBoard(string? maker, string? systemMaker, string? model, string? systemModel)
    {
        string all = (maker ?? "") + " " + (systemMaker ?? "");
        string chosen = !string.IsNullOrEmpty(model) && !(model ?? "").Contains("Default", StringComparison.OrdinalIgnoreCase)
            ? model! : systemModel ?? "";
        string q = Uri.EscapeDataString(chosen);
        bool Has(string t) => all.Contains(t, StringComparison.OrdinalIgnoreCase);
        if (Has("ASUS")) return ("ASUS", "https://www.asus.com/support/download-center/");
        if (Has("Micro-Star") || Has("MSI")) return ("MSI", "https://www.msi.com/search/" + q);
        if (Has("GIGABYTE")) return ("Gigabyte", "https://www.gigabyte.com/Support");
        if (Has("ASRock")) return ("ASRock", "https://www.asrock.com/support/index.asp");
        if (Has("Dell")) return ("Dell", "https://www.dell.com/support/home/");
        if (Has("LENOVO")) return ("Lenovo", "https://support.lenovo.com/");
        if (Has("Hewlett") || Regex.IsMatch(all, @"\bHP\b", RegexOptions.IgnoreCase)) return ("HP", "https://support.hp.com/");
        if (Has("Acer")) return ("Acer", "https://www.acer.com/support");
        return ("", "");
    }

    /// <summary>Resultado da instalação pelo Windows Update: só o
    /// código 2 é sucesso total e autoriza descartar a lista.</summary>
    public sealed record WuInstallResult(string Text, bool FullySucceeded);

    /// <summary>
    /// Texto do resultado do Windows Update (OperationResultCode):
    /// 2 sucesso, 3 sucesso COM ERROS (não é "concluída"), 4 falha,
    /// 5 abortado. Tratar 3 como sucesso total escondia driver que
    /// não instalou.
    /// </summary>
    internal static string FormatWuResult(int code, bool reboot) =>
        (code switch
        {
            2 => "Instalação concluída.",
            3 => "Instalação concluída com erros: parte dos drivers pode não ter sido instalada.",
            4 => "A instalação falhou (código 4 do Windows Update).",
            5 => "A instalação foi abortada pelo Windows Update (código 5).",
            _ => $"Instalação terminou com código {code} do Windows Update.",
        }) + (reboot && code is 2 or 3 ? " Reinicie o PC para finalizar." : "");

    /// <summary>Download do Windows Update só segue para instalar com
    /// código 2; parcial/falho/abortado para aqui, sem instalar
    /// subconjunto em silêncio.</summary>
    internal static string? WuDownloadFailure(int code) => code switch
    {
        2 => null,
        3 => "O download dos drivers terminou com erros (código 3 do Windows Update); nada foi instalado.",
        4 => "O download dos drivers falhou (código 4 do Windows Update); nada foi instalado.",
        5 => "O download dos drivers foi abortado pelo Windows Update (código 5); nada foi instalado.",
        _ => $"O download dos drivers terminou com código {code} do Windows Update; nada foi instalado.",
    };

    /// <summary>
    /// AMD não tem API de versão: abre a página oficial do modelo (a URL segue um padrão) e procura o link direto do instalador.
    /// Se o site mudar ou bloquear, cai para abrir a página manualmente.
    /// </summary>
    public static async Task CheckAmdAsync(GpuDriverStatus g, CancellationToken ct)
    {
        g.Latest = ""; g.DownloadUrl = ""; g.SizeText = "";
        try
        {
            string? page = AmdSupportPage(g.GpuName);
            if (page == null) { g.Message = "AMD: modelo não reconhecido para consulta automática. Use a página oficial."; return; }
            g.OfficialPage = page;
            using var req = new HttpRequestMessage(HttpMethod.Get, page);
            req.Headers.Referrer = new Uri("https://www.amd.com/");
            using var resp = await QueryHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            string html = await HttpClients.ReadStringCappedAsync(
                resp.Content, HttpClients.HtmlMaxBytes, QueryHttp.Timeout, ct);
            string? hit = ExtractAmdInstaller(html);
            if (hit != null && !IsAllowedDownloadUrl("AMD", hit)) hit = null;
            if (hit == null) { g.Message = "AMD: o site não devolveu o link do instalador (pode estar protegido). Abra a página oficial do seu modelo."; return; }
            g.DownloadUrl = hit;
            g.Latest = AmdVersionFromUrl(hit);
            g.Message = $"AMD Software Adrenalin {g.Latest} disponível para o seu modelo. Compare com a versão mostrada no AMD Software (o Windows mostra {g.Installed}).";
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao consultar o driver mais recente na AMD.", ex); g.Message = "Não foi possível consultar a AMD: " + UserErrorText.From(ex); }
    }

    private static void Find(JsonElement e, ref string? ver, ref string? dl, ref string? size)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in e.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.String)
                {
                    if (p.NameEquals("Version") && ver == null) ver = p.Value.GetString();
                    else if (p.NameEquals("DownloadURL") && dl == null) dl = p.Value.GetString();
                    else if (p.NameEquals("DownloadURLFileSize") && size == null) size = p.Value.GetString();
                }
                else Find(p.Value, ref ver, ref dl, ref size);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var i in e.EnumerateArray()) Find(i, ref ver, ref dl, ref size);
    }

    internal static bool TryParseNvidiaId(string? value, out int id) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out id) && id is > 0 and <= 1_000_000;

    private static XDocument ParseLookupXml(string xml) =>
        SafeXml.Parse(xml, HttpClients.ApiMaxBytes);

    /// <summary>Descobre os códigos de série (psid) e produto (pfid) da placa na base de drivers da NVIDIA.</summary>
    private static async Task<(int psid, int pfid)> ResolveNvidiaIdsAsync(string gpuName, CancellationToken ct)
    {
        bool mobile = IsMobileGpu(gpuName);
        var m = Regex.Match(gpuName, @"(RTX|GTX|GT)\s*(\d{3,4})", RegexOptions.IgnoreCase);
        string? series = NvidiaSeries(gpuName);
        if (!m.Success || series == null) throw new InvalidOperationException("Modelo de placa não reconhecido: " + gpuName);

        string xml = await HttpClients.GetStringCappedAsync(QueryHttp, "https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=2&ParentID=1", HttpClients.ApiMaxBytes, ct);
        var seriesList = ParseLookupXml(xml).Descendants("LookupValue")
            .Select(x => (Name: (string?)x.Element("Name") ?? "", Value: (string?)x.Element("Value") ?? "")).ToList();
        var cand = seriesList.Where(s => s.Name.Contains(series, StringComparison.OrdinalIgnoreCase)
                                         && s.Name.Contains("Notebook", StringComparison.OrdinalIgnoreCase) == mobile).OrderBy(s => s.Name.Length).ToList();
        if (cand.Count == 0) throw new InvalidOperationException("Série da placa não encontrada na NVIDIA (" + series + ").");
        if (!TryParseNvidiaId(cand[0].Value, out int psid))
            throw new InvalidOperationException("A NVIDIA devolveu um código de série inválido.");

        xml = await HttpClients.GetStringCappedAsync(QueryHttp, $"https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3&ParentID={psid}", HttpClients.ApiMaxBytes, ct);
        var prods = ParseLookupXml(xml).Descendants("LookupValue")
            .Select(x => (Name: (string?)x.Element("Name") ?? "", Value: (string?)x.Element("Value") ?? "")).ToList();
        if (prods.Count == 0) throw new InvalidOperationException("Nenhum produto listado para a série.");
        string key = Regex.Replace(gpuName, @"^NVIDIA\s+", "", RegexOptions.IgnoreCase).Replace("Laptop GPU", "", StringComparison.Ordinal).Trim();
        var exact = prods.FirstOrDefault(p => string.Equals(p.Name.Trim(), key, StringComparison.OrdinalIgnoreCase));
        var pick = exact.Value != null ? exact : prods.FirstOrDefault(p => p.Name.Contains(m.Value, StringComparison.OrdinalIgnoreCase));
        if (pick.Value == null) pick = prods[0]; // o driver é unificado por série: qualquer produto da série devolve o mesmo
        if (!TryParseNvidiaId(pick.Value, out int pfid))
            throw new InvalidOperationException("A NVIDIA devolveu um código de produto inválido.");
        return (psid, pfid);
    }

    /// <summary>Baixa o instalador, confere a assinatura da NVIDIA e abre o instalador oficial.</summary>
    public static async Task<string> DownloadAndLaunchAsync(GpuDriverStatus g, Action<string, double> progress, CancellationToken ct)
    {
        if (!IsAllowedDownloadUrl(g.Vendor, g.DownloadUrl))
            throw new InvalidOperationException(
                "Link de download fora do host oficial do fabricante. Baixe pela página oficial.");
        // Sucesso mantém a pasta (instalador lançado lendo dela), mas
        // ela não pode morar no Temp para sempre: antes de baixar de
        // novo, varre as próprias pastas velhas (centenas de MB cada).
        try
        {
            await Task.Run(() => CleanupStaleDownloadFolders(
                Path.GetTempPath(), DateTime.UtcNow), ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            AppLog.Warn("drivers",
                "Varredura de pastas temporárias antigas do driver falhou.", ex);
        }
        // Pasta temporária imprevisível por download, como no SDK Corsair.
        string folder = Path.Combine(Path.GetTempPath(),
            "ResetExplode-driver-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            return await DownloadAndLaunchCoreAsync(g, progress, folder, ct);
        }
        catch (OperationCanceledException ex)
        {
            CleanupDownloadFolder(folder);
            throw HttpClients.TranslateCancellation(ex, ct);
        }
        catch
        {
            // Falha ou cancelamento antes do lançamento não deixa
            // instalador parcial/completo (centenas de MB) acumulando
            // no Temp a cada tentativa. Sucesso mantém a pasta: o
            // instalador lançado ainda pode estar lendo dela.
            CleanupDownloadFolder(folder);
            throw;
        }
    }

    private static async Task<string> DownloadAndLaunchCoreAsync(
        GpuDriverStatus g, Action<string, double> progress,
        string folder, CancellationToken ct)
    {
        string name = Path.GetFileName(new Uri(g.DownloadUrl).AbsolutePath);
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = "driver.exe";
        string file = Path.Combine(folder, name);
        progress("Baixando o driver…", 0);
        // SHA-256 dos bytes baixados, calculado durante o download: é o
        // vínculo entre o arquivo conferido e o arquivo lançado depois
        // do ponto de restauração (assinatura sozinha aceitaria até
        // outro instalador válido do mesmo fabricante trocado no meio).
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var dreq = new HttpRequestMessage(HttpMethod.Get, g.DownloadUrl);
        if (g.Vendor == "AMD") dreq.Headers.Referrer = new Uri("https://www.amd.com/");
        // Prazo total do download: ResponseHeadersRead deixa o corpo
        // fora do Timeout do cliente (gotejamento prenderia sem prazo).
        using var downloadDeadline =
            CancellationTokenSource.CreateLinkedTokenSource(ct);
        downloadDeadline.CancelAfter(DownloadHttp.Timeout);
        CancellationToken downloadToken = downloadDeadline.Token;
        using (var resp = await DownloadHttp.SendAsync(dreq, HttpCompletionOption.ResponseHeadersRead, downloadToken))
        {
            resp.EnsureSuccessStatusCode();
            // Redirect não pode tirar o instalador do host oficial do fabricante.
            if (!IsAllowedDownloadUrl(g.Vendor, resp.RequestMessage?.RequestUri?.AbsoluteUri))
                throw new InvalidOperationException(
                    "O download foi redirecionado para fora do host oficial do fabricante. Baixe pela página oficial.");
            long total = resp.Content.Headers.ContentLength ?? 0;
            if (total > MaxDownloadBytes)
                throw new InvalidOperationException("Instalador maior que o esperado; download cancelado.");
            await using var src = await resp.Content.ReadAsStreamAsync(downloadToken);
            await using var dst = File.Create(file);
            var buf = new byte[1 << 20]; long done = 0; int r;
            var sw = Stopwatch.StartNew();
            while ((r = await src.ReadAsync(buf, downloadToken)) > 0)
            {
                done += r;
                if (done > MaxDownloadBytes)
                    throw new InvalidOperationException("Instalador maior que o esperado; download cancelado.");
                sha.AppendData(buf, 0, r);
                await dst.WriteAsync(buf.AsMemory(0, r), downloadToken);
                double mb = done / 1048576.0, speed = mb / Math.Max(0.1, sw.Elapsed.TotalSeconds);
                progress($"Baixando… {mb:F0} de {(total > 0 ? (total / 1048576.0).ToString("F0", CultureInfo.CurrentCulture) : "?")} MB · {speed:F1} MB/s",
                         total > 0 ? (double)done / total : 0);
            }
        }

        string downloadedHash = Convert.ToHexString(sha.GetHashAndReset());
        string publisher = g.Vendor == "AMD" ? "Advanced Micro Devices" : "NVIDIA";
        ct.ThrowIfCancellationRequested();
        progress("Conferindo a assinatura digital…", 1);
        VerifyPublisher(file, publisher);

        progress("Criando ponto de restauração (se o Windows permitir)…", 1);
        string restore = await TryRestorePointAsync(ct);

        // Cancelar/fechar durante verificação ou restauração não abre o instalador.
        ct.ThrowIfCancellationRequested();
        // Reverificação colada no lançamento, sem espera no meio: o
        // ponto de restauração pode levar até 60 s, e arquivo trocado
        // nesse intervalo (mesmo assinado pelo fabricante) não passa —
        // o hash tem de ser o dos bytes baixados e conferidos.
        // Trava de leitura entre conferir e lançar: sem ela, processo do
        // mesmo usuário trocava o arquivo na janela entre o hash e o
        // Process.Start (TOCTOU). Com FileShare.Read ninguém escreve nem
        // apaga até o instalador já estar lançado e mapeado pelo Windows.
        bool changed;
        using (HoldForLaunch(file))
        {
            VerifyPublisher(file, publisher);
            changed = !HashMatches(downloadedHash, AppUpdateService.Sha256OfFile(file));
            if (!changed)
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = folder })?.Dispose();
        }
        if (changed)
            throw new InvalidOperationException(
                "O instalador mudou depois do download e não será aberto. " +
                DiscardRejected(file));
        return $"Instalador {g.Latest} aberto (assinatura {g.Vendor} válida). {restore} Siga o instalador; a tela pode piscar durante a instalação.";
    }

    /// <summary>Prefixos de pasta temporária que o próprio programa gera
    /// (prefixo + Guid "N"): download de driver, drivers do Maker, SDK
    /// Corsair e benchmark. Fechar/crash no meio deixava as três últimas
    /// acumulando para sempre — só a primeira tinha varredura.</summary>
    internal static readonly string[] OwnTempPrefixes =
    {
        "ResetExplode-driver-", "ResetExplode-drivers-",
        "ResetExplode-cue-", BenchTemp.Prefix,
    };

    private static bool IsOwnTempFolderName(string? name)
    {
        if (name == null) return false;
        foreach (string prefix in OwnTempPrefixes)
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string suffix = name[prefix.Length..];
            return suffix.Length == 32 && Guid.TryParseExact(suffix, "N", out _);
        }
        return false;
    }

    /// <summary>Nome de pasta temporária gerado aqui: prefixo + Guid "N".</summary>
    internal static bool IsOwnDriverFolderName(string? name) =>
        name != null && name.StartsWith("ResetExplode-driver-",
            StringComparison.Ordinal) && IsOwnTempFolderName(name);

    /// <summary>Apaga a pasta do download recusado/falho sem seguir
    /// link interno; pasta fora do padrão gerado aqui nunca é tocada.</summary>
    internal static bool CleanupDownloadFolder(string folder)
    {
        if (!IsOwnTempFolderName(Path.GetFileName(folder))) return false;
        try { return BenchTemp.DeleteTreeNoLinks(folder); }
        catch (Exception ex)
        {
            AppLog.Warn("drivers",
                "Não foi possível apagar a pasta temporária do instalador de driver.", ex);
            return false;
        }
    }

    /// <summary>Idade mínima para a pasta de um download bem-sucedido
    /// sair do Temp: 2 dias cobrem instalador ainda aberto/reinício
    /// pendente sem acumular instaladores por meses.</summary>
    internal static readonly TimeSpan StaleDownloadAge = TimeSpan.FromDays(2);

    /// <summary>Teto de pastas examinadas na varredura. Era 200 contando
    /// pasta alheia: num Temp com mais de 200 pastas, a própria velha
    /// podia nunca ser alcançada e a varredura não recolhia nada.</summary>
    internal const int MaxStaleScan = 10_000;

    /// <summary>Apaga só pastas próprias (prefixo + Guid) mais velhas
    /// que <see cref="StaleDownloadAge"/> pela última escrita. Pasta
    /// alheia, arquivo com nome próprio, pasta recente e link nunca
    /// são tocados. Devolve quantas saíram.</summary>
    /// <summary>Unidade elegível para varredura de temporários
    /// próprios: fixa ou removível pronta (bench aceita removível;
    /// crash nele deixava a pasta para sempre se a varredura pulasse).
    /// Rede/CD/sem prontidão ficam fora.</summary>
    internal static bool SweepEligible(DriveType type, bool ready) =>
        ready && type is DriveType.Fixed or DriveType.Removable;

    internal static int CleanupStaleDownloadFolders(
        string tempRoot, DateTime utcNow, TimeSpan? maxAge = null)
    {
        if (!Directory.Exists(tempRoot)) return 0;
        TimeSpan age = maxAge ?? StaleDownloadAge;
        int removed = 0, seen = 0;
        IEnumerable<string> dirs;
        try { dirs = Directory.EnumerateDirectories(tempRoot).ToList(); }
        catch (Exception ex)
        {
            // Raiz ilegível (permissão/disco removido): nada a recolher
            // aqui, sem derrubar quem chamou (abertura do programa).
            AppLog.WarnOnce("drivers",
                "Varredura de temporários não conseguiu listar a raiz.", ex);
            return 0;
        }
        foreach (string dir in dirs)
        {
            if (++seen > MaxStaleScan) break;
            if (!IsOwnTempFolderName(Path.GetFileName(dir))) continue;
            try
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    continue;
                if (utcNow - Directory.GetLastWriteTimeUtc(dir) < age) continue;
                if (CleanupDownloadFolder(dir)) removed++;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("drivers",
                    "Falha ao examinar pasta temporária antiga do driver.", ex);
            }
        }
        return removed;
    }

    /// <summary>Segura o executável em leitura compartilhada (sem escrita
    /// nem exclusão por terceiros) entre a conferência e o lançamento.</summary>
    internal static FileStream HoldForLaunch(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    /// <summary>Hash esperado confere com o atual; vazio nunca confere.</summary>
    internal static bool HashMatches(string? expected, string? actual) =>
        !string.IsNullOrEmpty(expected) && !string.IsNullOrEmpty(actual) &&
        string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);

    private static void VerifyPublisher(string path, string publisher)
    {
        AuthenticodeSigner.Result result = AuthenticodeSigner.Verify(path, publisher,
            ex => AppLog.Warn("drivers", "Falha ao ler o certificado do instalador de driver.", ex));
        if (!result.IsValid)
            throw new InvalidOperationException(
                $"{result.Error} {DiscardRejected(path)}");
    }

    /// <summary>Apaga o instalador rejeitado e diz a verdade sobre o resultado.</summary>
    private static string DiscardRejected(string path)
    {
        try { File.Delete(path); return "O arquivo foi descartado e não será aberto."; }
        catch (Exception ex)
        {
            AppLog.Warn("drivers", "Não foi possível apagar o instalador rejeitado.", ex);
            return "Não foi possível apagar o arquivo, mas ele não será aberto.";
        }
    }

    private static async Task<string> TryRestorePointAsync(CancellationToken ct)
    {
        try
        {
            ExternalProcessResult result = await ExternalProcess.RunAsync(
                "powershell.exe",
                "-NoProfile -NonInteractive -Command \"Checkpoint-Computer -Description 'RESET EXPLODE - antes do driver' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop\"",
                TimeSpan.FromSeconds(60), ct: ct);
            return result.ExitCode == 0 && !result.TimedOut
                ? "Ponto de restauração criado."
                : "Ponto de restauração não criado (proteção do sistema desligada ou já criado hoje).";
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            AppLog.Warn("drivers", "Falha ao criar ponto de restauração.", ex);
            return "Ponto de restauração não criado.";
        }
    }

    // ------------------------------------------------------------------ Placa-mãe

    /// <summary>
    /// Nome de exibição da placa: fabricante como marca comercial
    /// (DisplayMaker) e modelo sem placeholder (Clean). Sem nome útil,
    /// devolve vazio para o chamador cair para outra fonte.
    /// </summary>
    internal static (string Maker, string Model) BoardName(string? maker, string? model) =>
        (NotebookProfile.DisplayMaker(maker) ?? "", NotebookProfile.Clean(model) ?? "");

    public static BoardInfo ReadBoard()
    {
        var b = new BoardInfo();
        try
        {
            using (var s = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                foreach (ManagementObject o in WmiQuery.Objects(s)) { b.Maker = Str(o, "Manufacturer") ?? ""; b.Model = Str(o, "Product") ?? ""; break; }
            using (var s = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
                foreach (ManagementObject o in WmiQuery.Objects(s))
                {
                    string? biosVersion = Str(o, "SMBIOSBIOSVersion");
                    // Sem versão, o texto montado virava " (—)": não vazio,
                    // derrotava o fallback do BoardText e exibia lixo.
                    b.Bios = string.IsNullOrWhiteSpace(biosVersion)
                        ? "" : $"{biosVersion} ({WmiDate(Str(o, "ReleaseDate"))})";
                    break;
                }
            string sys = "", sysModel = "";
            using (var s = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                foreach (ManagementObject o in WmiQuery.Objects(s)) { sys = Str(o, "Manufacturer") ?? ""; sysModel = Str(o, "Model") ?? ""; break; }

            (b.Brand, b.SupportUrl) = ClassifyBoard(b.Maker, sys, b.Model, sysModel);
            // Exibição pela mesma régua da página Sistema: razão social
            // vira marca e placeholder não vira modelo; sem nome útil na
            // placa, cai para o nome (limpo) do sistema.
            (string maker, string model) = BoardName(b.Maker, b.Model);
            if (maker.Length == 0 || model.Length == 0)
            {
                (string sysMaker, string sysModelClean) = BoardName(sys, sysModel);
                if (maker.Length == 0) maker = sysMaker;
                if (model.Length == 0) model = sysModelClean;
            }
            b.Maker = maker;
            b.Model = model;
        }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao identificar a placa-mãe.", ex); }
        return b;
    }

    // ------------------------------------------------------------------ Windows Update

    private static dynamic NewCom(string progId)
        => Activator.CreateInstance(Type.GetTypeFromProgID(progId) ?? throw new InvalidOperationException("Serviço do Windows Update indisponível."))!;

    /// <summary>Libera o RCW COM na hora (sessão/buscador/coleções do
    /// Windows Update não ficam para o GC/finalizador). Objeto que
    /// não é COM ou já liberado não lança.</summary>
    internal static void ReleaseCom(object? com)
    {
        if (com == null || !Marshal.IsComObject(com)) return;
        try { Marshal.FinalReleaseComObject(com); }
        catch (Exception ex)
        {
            AppLog.WarnOnce("drivers", "Falha ao liberar objeto COM do Windows Update.", ex);
        }
    }

    /// <summary>Libera os objetos COM dos drivers listados quando a
    /// lista é descartada (nova busca ou instalação concluída).
    /// Cancelar/falhar mantém a lista para tentar de novo.</summary>
    public static void ReleaseWuDrivers(IEnumerable<WuDriver>? drivers)
    {
        if (drivers == null) return;
        foreach (WuDriver d in drivers) ReleaseCom(d.Update);
    }

    // As chamadas COM do Windows Update são síncronas e não param no
    // meio: o cancelamento vale entre as etapas (antes de buscar,
    // entre baixar e instalar), que é onde fechar a janela não pode
    // disparar a fase seguinte.
    public static Task<List<WuDriver>> SearchWindowsUpdateAsync(CancellationToken ct) => Task.Run(() =>
    {
        ct.ThrowIfCancellationRequested();
        var list = new List<WuDriver>();
        dynamic? session = null, searcher = null, result = null, updates = null;
        try
        {
            session = NewCom("Microsoft.Update.Session");
            searcher = session.CreateUpdateSearcher();
            result = searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
            ct.ThrowIfCancellationRequested();
            updates = result.Updates;
            foreach (dynamic u in updates)
                list.Add(new WuDriver { Title = (string)u.Title, SizeBytes = (long)Convert.ToInt64(u.MaxDownloadSize, CultureInfo.InvariantCulture), Update = u });
            return list;
        }
        catch
        {
            // Busca cancelada/falha: os Update já coletados não têm
            // dono (a lista não chega à tela) e são liberados aqui.
            ReleaseWuDrivers(list);
            throw;
        }
        finally
        {
            // Os Update da lista seguem vivos para instalar; sessão,
            // buscador, resultado e coleção são liberados já.
            ReleaseCom(updates);
            ReleaseCom(result);
            ReleaseCom(searcher);
            ReleaseCom(session);
        }
    }, ct);

    public static Task<WuInstallResult> InstallWindowsUpdateAsync(
        List<WuDriver> items, Action<string, double> progress, CancellationToken ct) => Task.Run(() =>
    {
        ct.ThrowIfCancellationRequested();
        dynamic? session = null, coll = null, dl = null, dlRes = null, inst = null, res = null;
        try
        {
            session = NewCom("Microsoft.Update.Session");
            coll = NewCom("Microsoft.Update.UpdateColl");
            foreach (var d in items)
            {
                ct.ThrowIfCancellationRequested();
                dynamic u = d.Update!;
                try { u.AcceptEula(); }
                catch (Exception ex) { AppLog.Warn("drivers", "Falha ao aceitar a licença de um driver do Windows Update.", ex); }
                coll.Add(u);
            }
            ct.ThrowIfCancellationRequested();
            progress("Baixando drivers do Windows Update…", 0.4);
            dl = session.CreateUpdateDownloader();
            dl.Updates = coll;
            dlRes = dl.Download();
            if (WuDownloadFailure((int)dlRes.ResultCode) is { } downloadFailure)
                return new WuInstallResult(downloadFailure, FullySucceeded: false);
            // Ponto principal: cancelar/fechar durante o download não
            // instala nada depois.
            ct.ThrowIfCancellationRequested();
            progress("Instalando drivers do Windows Update…", 0.8);
            inst = session.CreateUpdateInstaller();
            inst.Updates = coll;
            res = inst.Install();
            int code = (int)res.ResultCode; // 2 = sucesso, 3 = sucesso com erros
            bool reboot = (bool)res.RebootRequired;
            return new WuInstallResult(
                FormatWuResult(code, reboot), FullySucceeded: code == 2);
        }
        finally
        {
            // Os Update continuam da lista (cancelar permite tentar
            // de novo); o resto da conversa COM é liberado já.
            ReleaseCom(res);
            ReleaseCom(inst);
            ReleaseCom(dlRes);
            ReleaseCom(dl);
            ReleaseCom(coll);
            ReleaseCom(session);
        }
    }, ct);

    /// <summary>Veredito do backup geral: código de saída manda.
    /// Pastas criadas com falha no meio são backup parcial, nunca
    /// sucesso total; sem pastas, o erro é o código, sem presumir
    /// falta de administrador.</summary>
    internal static string FormatBackupResult(int exitCode, bool timedOut, int folders, string dir) =>
        FormatBackupResult(exitCode, timedOut, folders, truncated: false, dir);

    /// <summary>Mesmo veredito com contagem truncada pelo teto de
    /// varredura: o número exibido é piso ("mais de N"), nunca total
    /// parcial apresentado como exato.</summary>
    internal static string FormatBackupResult(
        int exitCode, bool timedOut, int folders, bool truncated, string dir)
    {
        // "1 driver salvo", nunca "1 drivers salvos"; truncado é piso
        // ("mais de N") e pede plural sempre.
        string saved = truncated
            ? $"mais de {folders} drivers salvos"
            : PluralText.Count(folders, "driver salvo", "drivers salvos");
        string counted = truncated
            ? $"mais de {folders} drivers"
            : PluralText.Count(folders, "driver", "drivers");
        if (timedOut)
            return folders > 0
                ? $"A exportação demorou demais e foi encerrada: backup parcial com {counted} em {dir}"
                : "A exportação de drivers demorou demais e foi encerrada.";
        if (exitCode is 0 or 3010)
            return folders > 0
                ? $"{saved} em {dir}" + (exitCode == 3010 ? " Reinicie o PC para finalizar." : "")
                : "Nada foi exportado (execute o programa como administrador).";
        return folders > 0
            ? $"Backup parcial: {saved} em {dir}, mas o pnputil falhou (código {exitCode})."
            : $"Nada foi exportado: o pnputil falhou (código {exitCode}).";
    }

    /// <summary>Teto de pastas exportadas contadas (o normal é
    /// dezenas/centenas; a pasta fica em Documentos, gravável).</summary>
    internal const int MaxExportedScan = 5_000;

    /// <summary>Conta as pastas exportadas sem materializar todas:
    /// GetDirectories prendia a contagem numa pasta plantada com
    /// milhões de subpastas. Truncando, a contagem é piso.</summary>
    internal static int CountExportedFolders(string dir, int max, out bool truncated)
    {
        truncated = false;
        if (max <= 0 || !Directory.Exists(dir)) return 0;
        var capped = AppInstaller.TakeCapped(
            Directory.EnumerateDirectories(dir), max, out truncated);
        return capped.Count;
    }

    // ------------------------------------------------------------------ Backup

    /// <summary>Nome da pasta do backup geral: segundo + sufixo livre.
    /// O nome antigo tinha precisão de minuto e era reutilizado: dois
    /// backups no mesmo minuto misturavam as exportações, a contagem
    /// incluía pastas do anterior e um parcial ficava indistinguível
    /// de um completo na mesma pasta.</summary>
    internal static string UniqueBackupFolderName(
        DateTime now, Func<string, bool> exists)
    {
        string baseName = now.ToString(
            "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        if (!exists(baseName)) return baseName;
        for (int i = 2; i <= 99; i++)
        {
            string candidate = $"{baseName}-{i}";
            if (!exists(candidate)) return candidate;
        }
        return baseName + "-" + Guid.NewGuid().ToString("N")[..8];
    }

    /// <summary>Marcador gravado antes da exportação e removido só no
    /// sucesso: backup parcial/interrompido continua identificado como
    /// incompleto quando a pasta é aberta dias depois.</summary>
    internal const string IncompleteMarkerName = "BACKUP-INCOMPLETO.txt";

    internal static bool MarkBackupIncomplete(string dir)
    {
        try
        {
            File.WriteAllText(Path.Combine(dir, IncompleteMarkerName),
                "Este backup de drivers NÃO foi concluído (exportação " +
                "interrompida ou com falha). Não confie nele como " +
                "cópia completa; faça um novo backup pelo RESET EXPLODE.");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn("drivers",
                "Não foi possível marcar o backup de drivers como incompleto.", ex);
            return false;
        }
    }

    internal static bool ClearBackupIncomplete(string dir)
    {
        try
        {
            string marker = Path.Combine(dir, IncompleteMarkerName);
            if (File.Exists(marker)) File.Delete(marker);
            return !File.Exists(marker);
        }
        catch (Exception ex)
        {
            AppLog.Warn("drivers",
                "Backup concluído, mas o marcador de incompleto não saiu.", ex);
            return false;
        }
    }

    /// <summary>Exporta todos os drivers de terceiros para uma pasta (pnputil). Serve para reinstalar depois de formatar.</summary>
    public static async Task<string> BackupAsync(Action<string> progress, CancellationToken ct)
    {
        // Única escrita fora do AppData: junção plantada em
        // ResetExplode-Drivers (ou na pasta do minuto) faria o pnputil
        // — elevado, se o app estiver como administrador — gravar a
        // árvore inteira no alvo do link. Mesma guarda do resto.
        string documents = Environment.GetFolderPath(
            Environment.SpecialFolder.MyDocuments);
        string folderName = UniqueBackupFolderName(DateTime.Now,
            name => Directory.Exists(Path.Combine(
                documents, "ResetExplode-Drivers", name))
                || File.Exists(Path.Combine(
                    documents, "ResetExplode-Drivers", name)));
        string dir = AppSettings.EnsureSubfolderIn(
            documents, "ResetExplode-Drivers", folderName);
        MarkBackupIncomplete(dir);
        int n = 0;
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            "pnputil.exe", $"/export-driver * \"{dir}\"",
            TimeSpan.FromMinutes(30), maxOutputChars: 500_000, ct: ct,
            onOutputLine: line =>
            {
                if (line.Contains(".inf", StringComparison.OrdinalIgnoreCase))
                    progress($"Exportando drivers… {++n}");
            });
        int folders = CountExportedFolders(dir, MaxExportedScan, out bool truncated);
        if (truncated)
            AppLog.WarnOnce("drivers",
                $"Backup geral de drivers com pastas demais: contagem parou no teto de {MaxExportedScan}.");
        if (result.ExitCode is not (0 or 3010) && !result.TimedOut)
            AppLog.Warn("drivers", $"Backup geral de drivers: pnputil falhou (código {result.ExitCode}) com {PluralText.Count(folders, "pasta exportada", "pastas exportadas")}.");
        // Marcador só sai com sucesso de verdade e algo exportado;
        // parcial, timeout e vazio continuam marcados na pasta.
        if (!result.TimedOut && result.ExitCode is 0 or 3010 && folders > 0)
            ClearBackupIncomplete(dir);
        return FormatBackupResult(result.ExitCode, result.TimedOut, folders, truncated, dir);
    }
}

