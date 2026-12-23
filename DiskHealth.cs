using System.Management;
using System.Globalization;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

public enum DiskVerdict { Good, Warning, Critical, Unknown }

/// <summary>Cartão de saúde de um disco físico (já com os textos prontos para a tela e para o relatório).</summary>
public sealed class DiskHealthCard
{
    public int Index { get; init; }
    public string Title { get; init; } = "";
    public string Meta { get; init; } = "";
    public string Serial { get; init; } = "";
    public DiskVerdict Verdict { get; init; } = DiskVerdict.Unknown;
    /// <summary>Texto do selo; quando vazio, usa o padrão de saúde de disco. (Também usado por Energia e Rede.)</summary>
    public string? Label { get; init; }
    public string VerdictText => Label ?? Verdict switch
    {
        DiskVerdict.Good => "SAUDÁVEL",
        DiskVerdict.Warning => "ATENÇÃO",
        DiskVerdict.Critical => "CRÍTICO",
        _ => "SEM DADOS"
    };
    /// <summary>Atenção, crítico e "sem dados" ganham destaque (selo preenchido); saudável fica só com contorno.</summary>
    public bool IsAlert => Verdict != DiskVerdict.Good;
    public string Reasons { get; init; } = "";
    public List<KeyValuePair<string, string>> Metrics { get; init; } = new();
}

/// <summary>
/// Lê a saúde dos discos pelo próprio Windows (API de armazenamento + S.M.A.R.T. do WMI) e, quando faltar dado,
/// completa com os sensores do LibreHardwareMonitor. Nada é escrito no disco.
/// </summary>
public static class DiskHealth
{
    private const string StorageScope = @"\\.\root\Microsoft\Windows\Storage";

    private sealed class Raw
    {
        public int Index;
        public string Model = "", Serial = "", Firmware = "", Bus = "", Media = "";
        public long Size;
        public int Health = 5;           // 0 saudável, 1 atenção, 2 não saudável, 5 desconhecido
        public string Pnp = "";
        public bool? PredictFail;
        public double? Temp, TempMax, Wear;
        public long? PowerOnHours, ReadErr, WriteErr, ReadErrUncorrected, WriteErrUncorrected, StartStop;
        public double? WrittenGb, ReadGb;
        public string Letters = "";
    }

    public static List<DiskHealthCard> Read(IEnumerable<SensorSnapshot>? sensors = null)
    {
        var raws = new Dictionary<int, Raw>();

        // 1) Base: Win32_DiskDrive (existe em qualquer Windows)
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Index, Model, SerialNumber, FirmwareRevision, InterfaceType, Size, PNPDeviceID, MediaType FROM Win32_DiskDrive");
            foreach (ManagementObject d in WmiQuery.Objects(s))
            {
                int idx = IntOr(d["Index"], -1);
                if (idx < 0) continue; // item divergente não derruba os demais discos
                string pnp = d["PNPDeviceID"]?.ToString() ?? "";
                raws[idx] = new Raw
                {
                    Index = idx,
                    Model = ModelOrFallback(d["Model"]?.ToString(), idx),
                    Serial = SystemInfoCollector.ModuleIdText(d["SerialNumber"]?.ToString()),
                    Firmware = SystemInfoCollector.FirmwareText(d["FirmwareRevision"]?.ToString()) ?? "",
                    Bus = BusFallback(pnp, d["InterfaceType"]?.ToString(), d["Model"]?.ToString()),
                    Size = LongOr(d["Size"], 0),
                    Pnp = pnp,
                };
            }
        }
        catch (Exception ex) { AppLog.Warn("discos", "Falha geral ao ler a saúde dos discos.", ex); return new List<DiskHealthCard> { ErrorCard(UserErrorText.From(ex)) }; }

        // 2) API de armazenamento: tipo de mídia, saúde geral e contadores de confiabilidade (temperatura, desgaste, horas...)
        try
        {
            var scope = new ManagementScope(StorageScope);
            scope.Connect();
            var idByDeviceId = new Dictionary<string, int>();
            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk")))
                foreach (ManagementObject d in WmiQuery.Objects(s))
                {
                    string devId = d["DeviceId"]?.ToString() ?? "";
                    if (!int.TryParse(devId, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) || !raws.TryGetValue(idx, out var r)) continue;
                    idByDeviceId[devId] = idx;
                    r.Health = IntOr(d["HealthStatus"], 5);
                    r.Media = IntOr(d["MediaType"], 0) switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "" };
                    string busName = BusFromCode(IntOr(d["BusType"], 0));
                    if (busName.Length > 0) r.Bus = busName;
                }

            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_StorageReliabilityCounter")))
                foreach (ManagementObject c in WmiQuery.Objects(s))
                {
                    string devId = c["DeviceId"]?.ToString() ?? "";
                    if (!idByDeviceId.TryGetValue(devId, out int idx)) continue;
                    var r = raws[idx];
                    r.Temp = Num(c["Temperature"], 1, 130);
                    r.TempMax = Num(c["TemperatureMax"], 1, 130);
                    r.Wear = Num(c["Wear"], 0, 100);
                    r.PowerOnHours = (long?)Num(c["PowerOnHours"], 0, 1_000_000);
                    r.ReadErr = (long?)Num(c["ReadErrorsTotal"], 0, 1_000_000_000);
                    r.WriteErr = (long?)Num(c["WriteErrorsTotal"], 0, 1_000_000_000);
                    r.ReadErrUncorrected = (long?)Num(c["ReadErrorsUncorrected"], 0, 1_000_000_000);
                    r.WriteErrUncorrected = (long?)Num(c["WriteErrorsUncorrected"], 0, 1_000_000_000);
                    r.StartStop = (long?)Num(c["StartStopCycleCount"], 0, 10_000_000);
                }
        }
        catch (Exception ex) { /* Sem a API de armazenamento: segue só com o resto. Namespace/classe inexistente (Windows sem a API) é ausência provada, não falha — só falha real do provedor é registrada (MF-PROVEDOR-TRES-ESTADOS). */ if (WmiClassification.Classify(ex) == WmiOutcome.Falha) AppLog.Warn("discos", "Falha ao ler dados de armazenamento dos discos.", ex); }

        // 3) S.M.A.R.T. "falha prevista" (o disco avisa que vai falhar)
        try
        {
            using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus");
            foreach (ManagementObject p in WmiQuery.Objects(s))
            {
                string inst = p["InstanceName"]?.ToString() ?? "";
                bool fail = p["PredictFailure"] is bool b && b;
                foreach (var r in raws.Values)
                    if (r.Pnp.Length > 0 && inst.StartsWith(r.Pnp, StringComparison.OrdinalIgnoreCase))
                        r.PredictFail = (r.PredictFail ?? false) || fail;
            }
        }
        catch (Exception ex) { /* Classe MSStorageDriver_FailurePredictStatus ausente em muitos PCs é ausência provada, não falha (MF-PROVEDOR-TRES-ESTADOS). */ if (WmiClassification.Classify(ex) == WmiOutcome.Falha) AppLog.Warn("discos", "Falha ao ler a previsão de falha S.M.A.R.T. dos discos.", ex); }

        // 4) Letras das unidades de cada disco
        try { FillLetters(raws); } catch (Exception ex) { AppLog.Warn("discos", "Falha ao associar letras de unidade aos discos.", ex); }

        // 5) Completa com os sensores do LibreHardwareMonitor
        if (sensors != null)
        {
            var list = sensors.Where(x => x.HardwareType == HardwareType.Storage).ToList();
            foreach (var r in raws.Values)
            {
                // Dois discos do mesmo modelo casam os mesmos sensores
                // pelo nome: aplicar o primeiro grupo aos dois mostrava
                // desgaste/temperatura/TBW de um no cartão do outro
                // (disco gasto saudável, novo em alerta). Sem identidade
                // única, fica só o dado do WMI, que é por disco.
                if (!LhmMatchUnambiguous(r.Model,
                        raws.Values.Select(x => x.Model),
                        list.Select(x => x.Hardware))) continue;
                var mine = list.Where(x => ModelMatches(r.Model, x.Hardware)).ToList();
                if (mine.Count == 0) continue;
                if (r.Temp == null)
                    r.Temp = mine.FirstOrDefault(x => x.Type == SensorType.Temperature &&
                        x.RawValue is > 0 and <= 130)?.RawValue;
                if (r.Wear == null)
                {
                    var used = mine.FirstOrDefault(x => x.Name.Contains("Percentage Used", StringComparison.OrdinalIgnoreCase))?.RawValue;
                    var left = mine.FirstOrDefault(x => x.Name.Contains("Remaining Life", StringComparison.OrdinalIgnoreCase))?.RawValue;
                    if (used is >= 0 and <= 100) r.Wear = used;
                    else if (left is >= 0 and <= 100) r.Wear = 100 - left;
                }
                r.WrittenGb = mine.FirstOrDefault(x => x.Name.Contains("Data Written", StringComparison.OrdinalIgnoreCase) ||
                                                       x.Name.Contains("Host Writes", StringComparison.OrdinalIgnoreCase))?.RawValue;
                r.ReadGb = mine.FirstOrDefault(x => x.Name.Contains("Data Read", StringComparison.OrdinalIgnoreCase) ||
                                                    x.Name.Contains("Host Reads", StringComparison.OrdinalIgnoreCase))?.RawValue;
            }
        }

        return raws.Values.OrderBy(r => r.Index).Select(ToCard).ToList();
    }

    internal static double? Num(object? v) => Num(v, 0, 1e12);

    /// <summary>Inteiro do WMI sem lançar: campo divergente (texto, gigante,
    /// nulo) vira o reserva do campo, nunca derruba a leitura inteira.</summary>
    internal static int IntOr(object? v, int fallback) => v switch
    {
        int i => i,
        long l when l is >= int.MinValue and <= int.MaxValue => (int)l,
        uint u when u <= int.MaxValue => (int)u,
        ulong ul when ul <= int.MaxValue => (int)ul,
        short sh => sh,
        byte b => b,
        double d when double.IsFinite(d) && d is >= int.MinValue and <= int.MaxValue => (int)d,
        string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) => parsed,
        _ => fallback,
    };

    /// <summary>Longo do WMI sem lançar e sem negativo: tamanho divergente
    /// vira o reserva, nunca exceção nem tamanho impossível.</summary>
    internal static long LongOr(object? v, long fallback)
    {
        long? n = v switch
        {
            long l => l,
            int i => i,
            uint u => u,
            ulong ul when ul <= long.MaxValue => (long)ul,
            short sh => sh,
            byte b => b,
            double d when double.IsFinite(d) && d is >= 0 and <= long.MaxValue => (long)d,
            string text when long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) => parsed,
            _ => null,
        };
        return n is >= 0 ? n.Value : fallback;
    }

    /// <summary>
    /// Número do driver dentro da faixa do campo: sentinela de contador
    /// não suportado (255 °C, 255% de desgaste) e NaN viram ausência,
    /// nunca falso alarme crítico.
    /// </summary>
    internal static double? Num(object? v, double min, double max)
    {
        if (v == null) return null;
        try
        {
            double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            // 0xFFFF.. / valores gigantes = "não suportado" em vários drivers
            return double.IsFinite(d) && d >= min && d <= max ? d : null;
        }
        catch { return null; }
    }

    internal static string ModelOrFallback(string? model, int index)
    {
        string clean = DiskDisplayName(model);
        return clean.Length > 0 ? clean : $"Disco {index}";
    }

    /// <summary>Nome do disco como a pessoa conhece: o WMI cola o
    /// sufixo da classe do Windows no modelo ("... ATA Device",
    /// "... SCSI Disk Device", "... USB Device"), que nao faz parte
    /// do nome do disco. So o sufixo final conhecido sai; o resto
    /// do modelo fica intacto.</summary>
    internal static string DiskDisplayName(string? model)
    {
        string clean = (model ?? "").Trim();
        foreach (string suffix in new[] { " SCSI Disk Device", " ATA Device", " USB Device" })
            if (clean.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
                clean.Length > suffix.Length)
            {
                clean = clean[..^suffix.Length].TrimEnd();
                break;
            }
        return clean;
    }

    /// <summary>Barramento do cartão de saúde sem a API de
    /// armazenamento: vale o que o PNP/modelo prova (USB, NVMe).
    /// A saída do DiskInterfaceName que é só o InterfaceType cru
    /// ("IDE"/"SCSI") não é prova — SATA aparece como "IDE" e NVMe
    /// como "SCSI" — e vira ausência no cartão; o BusType do
    /// MSFT_PhysicalDisk, quando responde, sobrescreve depois.</summary>
    internal static string BusFallback(string? pnp, string? interfaceType, string? model)
    {
        // Sem passar o InterfaceType: a resposta vem só da prova
        // de PNP/modelo (USB/NVMe). A deteccao anterior comparava
        // o nome com o InterfaceType e apagava ate o USB provado
        // pelo PNP, porque os dois coincidem ("USB").
        string name = DiskInterfaceName(0, pnp, null, model);
        return name == "—" ? "" : name;
    }

    /// <summary>Nome do barramento pelo código BusType do
    /// MSFT_PhysicalDisk (enumeração oficial do Windows). Código
    /// fora da tabela devolve vazio: quem chama mantém o que tinha,
    /// nunca inventa barramento.</summary>
    internal static string BusFromCode(int bus) => bus switch
    {
        17 => "NVMe", 11 => "SATA", 7 => "USB", 10 => "SAS",
        8 => "RAID", 9 => "iSCSI", 18 => "SCM", 19 => "UFS",
        _ => ""
    };

    /// <summary>Interface do disco para a página Sistema. O
    /// InterfaceType do Win32_DiskDrive chama disco NVMe de "SCSI"
    /// (ele passa pelo barramento de armazenamento do Windows),
    /// o que induz a pessoa a erro. Ordem de prova: BusType da API
    /// de armazenamento; PNP (USBSTOR/NVMe); "NVMe" no modelo;
    /// por fim o InterfaceType como veio. Sem nada, traço.</summary>
    internal static string DiskInterfaceName(int busCode, string? pnp,
        string? interfaceType, string? model)
    {
        string fromCode = BusFromCode(busCode);
        if (fromCode.Length > 0) return fromCode;
        string p = pnp ?? "";
        if (p.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase)) return "USB";
        if (p.Contains("NVME", StringComparison.OrdinalIgnoreCase) ||
            (model ?? "").Contains("NVMe", StringComparison.OrdinalIgnoreCase))
            return "NVMe";
        string it = (interfaceType ?? "").Trim();
        return it.Length > 0 ? it : "—";
    }

    /// <summary>
    /// Casamento disco × sensor pelo modelo: texto vazio/curto não casa
    /// (Contains("") é sempre verdadeiro e o disco herdaria o sensor de
    /// qualquer outro armazenamento).
    /// </summary>
    /// <summary>
    /// O complemento do LHM só vale com casamento um-para-um: exatamente
    /// um grupo de sensores casa o modelo e exatamente um disco casa
    /// esse grupo. Gêmeos de modelo (ou grupos repetidos) tornam o
    /// casamento ambíguo e o complemento é recusado.
    /// </summary>
    internal static bool LhmMatchUnambiguous(string? model,
        IEnumerable<string?> diskModels, IEnumerable<string?> sensorHardware)
    {
        string[] groups = sensorHardware
            .Where(h => ModelMatches(model, h))
            .Select(h => h!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (groups.Length != 1) return false;
        return diskModels.Count(m => ModelMatches(m, groups[0])) == 1;
    }

    internal static bool ModelMatches(string? model, string? hardware)
    {
        string m = (model ?? "").Trim();
        string h = (hardware ?? "").Trim();
        if (m.Length < 3 || h.Length < 3) return false;
        return h.Contains(m, StringComparison.OrdinalIgnoreCase) ||
               m.Contains(h, StringComparison.OrdinalIgnoreCase);
    }

    private static DiskHealthCard ErrorCard(string msg) => new()
    {
        Title = "Não foi possível ler os discos",
        Verdict = DiskVerdict.Unknown,
        Reasons = msg,
    };

    /// <summary>
    /// Índice do PHYSICALDRIVE da referência WMI, com teto de dígitos:
    /// referência corrompida com número gigante é ignorada item a
    /// item — antes o int.Parse estourava e a exceção externa fazia
    /// todos os discos perderem as letras.
    /// </summary>
    internal static bool TryPhysicalDriveIndex(string? disk, out int idx)
    {
        idx = 0;
        var m = Regex.Match(disk ?? "", @"PHYSICALDRIVE(\d{1,6})(?!\d)",
            RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups[1].Value,
            CultureInfo.InvariantCulture, out idx);
    }

    private static void FillLetters(Dictionary<int, Raw> raws)
    {
        var diskOfPart = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var s = new ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_DiskDriveToDiskPartition"))
            foreach (ManagementObject a in WmiQuery.Objects(s))
                if (DriveMap.RefId(a["Antecedent"]) is string disk && DriveMap.RefId(a["Dependent"]) is string part) diskOfPart[part] = disk;

        var letters = new Dictionary<int, List<string>>();
        using (var s = new ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"))
            foreach (ManagementObject a in WmiQuery.Objects(s))
                if (DriveMap.RefId(a["Antecedent"]) is string part && DriveMap.RefId(a["Dependent"]) is string letter &&
                    diskOfPart.TryGetValue(part, out var disk))
                {
                    if (!TryPhysicalDriveIndex(disk, out int idx)) continue;
                    if (!letters.TryGetValue(idx, out var l)) letters[idx] = l = new List<string>();
                    l.Add(letter);
                }
        foreach (var kv in letters)
            if (raws.TryGetValue(kv.Key, out var r)) r.Letters = string.Join(" ", kv.Value.Distinct().OrderBy(x => x));
    }


    /// <summary>
    /// Veredito de saúde a partir das leituras já coletadas (sem WMI):
    /// falha prevista do S.M.A.R.T. e saúde do Windows, desgaste do SSD,
    /// temperatura (limiares diferentes para SSD e HDD) e erros não
    /// corrigidos. Sem nenhum dado, o veredito é "sem dados".
    /// </summary>
    internal static (DiskVerdict Verdict, string Reasons) Classify(
        int health, bool? predictFail, double? wear, double? temp, bool isSsd, bool isUsb,
        long? readErrUncorrected, long? writeErrUncorrected, bool anyData)
    {
        var crit = new List<string>();
        var warn = new List<string>();

        if (predictFail == true) crit.Add("O próprio disco avisa (S.M.A.R.T.) que deve falhar em breve. Faça backup agora.");
        if (health == 2) crit.Add("O Windows classifica a saúde do disco como crítica.");
        else if (health == 1) warn.Add("O Windows classifica a saúde do disco como \"atenção\".");

        // Limiar pelo valor exibido (inteiro): 94,6% aparece como
        // 95% e 69,6 °C como 70 °C; o veredito acompanha a tela.
        if (wear is double w)
        {
            double shownWear = Math.Round(w, MidpointRounding.AwayFromZero);
            if (shownWear >= 95) crit.Add($"Desgaste de {w:0}%: o SSD está no fim da vida útil. Troque e faça backup.");
            else if (shownWear >= 80) warn.Add($"Desgaste de {w:0}%: o SSD já gastou boa parte da vida útil. Planeje a troca.");
        }
        if (temp is double t)
        {
            double okMax = isSsd ? 70 : 55, critMax = isSsd ? 85 : 65;
            double shownTemp = Math.Round(t, MidpointRounding.AwayFromZero);
            if (shownTemp >= critMax) crit.Add($"Temperatura de {t:0} °C é muito alta para este disco.");
            else if (shownTemp >= okMax) warn.Add($"Temperatura de {t:0} °C está alta. Melhore a ventilação.");
        }
        if (readErrUncorrected > 0 || writeErrUncorrected > 0)
            warn.Add($"Erros não corrigidos: {readErrUncorrected ?? 0} de leitura e {writeErrUncorrected ?? 0} de escrita.");

        DiskVerdict v = crit.Count > 0 ? DiskVerdict.Critical
                      : warn.Count > 0 ? DiskVerdict.Warning
                      : anyData ? DiskVerdict.Good : DiskVerdict.Unknown;

        var reasons = crit.Concat(warn).ToList();
        if (reasons.Count == 0)
            reasons.Add(v == DiskVerdict.Good
                ? "Nenhum problema encontrado nas leituras disponíveis."
                : "Este disco não informa dados de saúde (comum em pendrives e alguns HDs externos).");

        return (isUsb && !anyData ? DiskVerdict.Unknown : v, string.Join(" ", reasons));
    }

    /// <summary>Horas ligado com dias pelo valor exibido: 24–35 h
    /// exibem "1" e pedem singular ("1 dias" era o defeito).</summary>
    internal static string PowerOnText(long hours)
    {
        long h = Math.Max(0, hours);
        long days = (long)Math.Round(h / 24.0, MidpointRounding.AwayFromZero);
        return $"{h:N0} h ({days:N0} {PluralText.Word(days == 1 ? 1 : 2, "dia", "dias")})";
    }

    /// <summary>Leitura que sustenta veredito de saúde: estado do
    /// Windows válido (0/1/2), PredictFailure ou desgaste. Temperatura
    /// e horas ligado sozinhas não provam saúde.</summary>
    internal static bool HasHealthEvidence(
        int health, bool? predictFail, double? wear) =>
        health is 0 or 1 or 2 || predictFail != null || wear != null;

    private static DiskHealthCard ToCard(Raw r)
    {
        bool isSsd = r.Media == "SSD" || r.Bus == "NVMe";
        bool isUsb = r.Bus == "USB";
        // Só leitura que sustenta saúde conta: disco que só informou
        // horas ligado ou temperatura virava "SAUDÁVEL" sem prova, e
        // Health fora da enumeração (ex.: 3) também contava como dado.
        bool anyData = HasHealthEvidence(r.Health, r.PredictFail, r.Wear);
        var (verdict, reasons) = Classify(r.Health, r.PredictFail, r.Wear, r.Temp, isSsd, isUsb,
            r.ReadErrUncorrected, r.WriteErrUncorrected, anyData);

        string kind = r.Media.Length > 0 ? r.Media : (isSsd ? "SSD" : "");
        var meta = new[] { kind, r.Bus, FmtSize(r.Size), r.Letters.Length > 0 ? "Unidades: " + r.Letters : "" }
                   .Where(x => !string.IsNullOrEmpty(x));

        var metrics = new List<KeyValuePair<string, string>>();
        void M(string k, string? val) { if (val != null) metrics.Add(new(k, val)); }
        M("Temperatura", r.Temp is double tt ? $"{tt:0} °C" + (r.TempMax is double tm && tm > 0 ? $" (máx. registrado {tm:0})" : "") : null);
        if (r.Wear is double wr) { M("Desgaste", $"{wr:0}%"); M("Vida útil restante", $"{Math.Max(0, 100 - wr):0}%"); }
        M("Horas ligado", r.PowerOnHours is long h ? PowerOnText(h) : null);
        M("Ciclos liga/desliga", r.StartStop is long ss ? $"{ss:N0}" : null);
        M("Erros de leitura", r.ReadErr is long re ? $"{re:N0}" + (r.ReadErrUncorrected is long ru && ru > 0 ? $" ({ru:N0} não corrigidos)" : "") : null);
        M("Erros de escrita", r.WriteErr is long we ? $"{we:N0}" + (r.WriteErrUncorrected is long wu && wu > 0 ? $" ({wu:N0} não corrigidos)" : "") : null);
        M("Total gravado", r.WrittenGb is double wg && wg > 0 ? $"{wg:N0} GB" : null);
        M("Total lido", r.ReadGb is double rg && rg > 0 ? $"{rg:N0} GB" : null);
        M("Falha prevista (S.M.A.R.T.)", r.PredictFail is bool pf ? (pf ? "SIM" : "Não") : null);
        M("Saúde segundo o Windows", r.Health switch { 0 => "Boa", 1 => "Atenção", 2 => "Crítica", _ => null });
        M("Firmware", r.Firmware.Length > 0 ? r.Firmware : null);

        return new DiskHealthCard
        {
            Index = r.Index,
            Title = r.Model,
            Meta = string.Join(" · ", meta),
            Serial = r.Serial,
            Verdict = verdict,
            Reasons = reasons,
            Metrics = metrics,
        };
    }

    internal static string FmtSize(long b) => ByteSize.Decimal(b);
}


