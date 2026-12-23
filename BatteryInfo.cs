using System.Management;
using System.Globalization;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Presença de bateria pelo sinal rigoroso (S15 #31):
/// Unknown até uma leitura completa concluir; Present com ao menos
/// uma bateria; Desktop só com 0 baterias E sem falha de leitura.</summary>
internal enum BatteryPresence { Unknown = 0, Present = 1, Desktop = 2 }

/// <summary>
/// Bateria (desgaste, ciclos, carga) e energia (fonte, plano, consumo dos sensores). Lê o WMI do Windows; nada é alterado.
/// Em PC de mesa não há bateria: aparece só o cartão de energia.
/// </summary>
public static class BatteryInfo
{
    private static List<Dictionary<string, object?>> Q(string scope, string cls) =>
        Q(scope, cls, out _, out _);

    private static List<Dictionary<string, object?>> Q(
        string scope, string cls, out bool failed, out bool classAbsent)
    {
        failed = false;
        classAbsent = false;
        var list = new List<Dictionary<string, object?>>();
        try
        {
            using var s = new ManagementObjectSearcher(scope, "SELECT * FROM " + cls);
            foreach (ManagementObject o in WmiQuery.Objects(s))
            {
                // Sem Dispose aqui (MF-BATERIA-HIGIENE): o WmiQuery.Objects
                // já descarta cada objeto exatamente uma vez ao avançar a
                // enumeração (WmiEnumeration.WithDisposal); descartar de
                // novo aqui era descarte duplo, contra o contrato do laço.
                // Os valores são copiados para o dicionário durante a
                // iteração, que é o uso permitido pelo contrato.
                var d = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (PropertyData p in o.Properties) d[p.Name] = p.Value;
                list.Add(d);
            }
        }
        catch (Exception ex)
        {
            failed = true;
            classAbsent = IsInvalidClassError(ex);
            AppLog.WarnOnce("bateria", "Falha ao ler dados de bateria/energia (WMI).", ex);
        }
        return list;
    }

    /// <summary>A consulta falhou porque a classe WMI nem existe
    /// neste PC ("Classe inválida")? As classes de bateria de
    /// root\WMI (BatteryStaticData e irmãs) só são registradas
    /// quando há um dispositivo de bateria: num PC de mesa sem
    /// bateria, a classe inexistente é AUSÊNCIA PROVADA, não falha
    /// de leitura (MF-PILULA-BATERIA-WMI, rodízio de 2026-12-22:
    /// no PC de Gabriel a classe inválida contava como falha e a
    /// pílula "Sem bateria" dos Ajustes nunca aparecia, embora a
    /// página Energia concluísse "Nenhuma bateria detectada").</summary>
    internal static bool IsInvalidClassError(Exception ex) =>
        ex is ManagementException mex && IsInvalidClassStatus(mex.ErrorCode);

    /// <summary>O código de erro WMI é "classe inválida"? Decisão
    /// pura separada da exceção porque o ManagementException do
    /// pacote atual não se constrói com o código pela API pública —
    /// os testes cobrem esta função e a de cima só lê a propriedade.</summary>
    internal static bool IsInvalidClassStatus(ManagementStatus status) =>
        status == ManagementStatus.InvalidClass;

    /// <summary>Falha de leitura de bateria (decisão pura): só
    /// quando as duas fontes falharam DE VERDADE. Classe inexistente
    /// na fonte root\WMI é ausência provada e não conta como falha;
    /// já a Win32_Battery (root\cimv2, registrada sempre) com a
    /// classe inválida denuncia repositório WMI quebrado — aí nada
    /// está provado e a leitura conta como falha.</summary>
    internal static bool IsBatteryReadFailed(
        bool winFailed, bool winClassAbsent, bool statFailed, bool statClassAbsent) =>
        (winFailed && winClassAbsent)
        || (winFailed && statFailed && !statClassAbsent);

    private static Dictionary<string, object?>? At(List<Dictionary<string, object?>> l, int i) => i < l.Count ? l[i] : null;

    private static long? L(Dictionary<string, object?>? d, string k)
    {
        if (d != null && d.TryGetValue(k, out var v) && v != null)
            // Conversão por campo WMI: valor ilegível vira ausente, mas
            // não em silêncio (MF-BATERIA-HIGIENE): um campo que o
            // provedor entrega em formato inesperado é sinal de dado
            // estranho na máquina e fica registrado uma vez por campo
            // (WarnOnce), em vez de sumir sem rastro.
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
            catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
            {
                AppLog.WarnOnce("bateria-campo",
                    $"Campo de bateria ilegível virou ausente ({k}).", ex);
            }
        return null;
    }

    private static bool? B(Dictionary<string, object?>? d, string k)
    {
        if (d != null && d.TryGetValue(k, out var v) && v is bool b) return b;
        return null;
    }

    private static string? S(Dictionary<string, object?>? d, string k)
        => d != null && d.TryGetValue(k, out var v) && v is string s && s.Trim().Length > 0 ? s.Trim() : null;

    /// <summary>Texto de identificacao da bateria (fabricante/modelo):
    /// placeholder de firmware ("To be filled by O.E.M.", "Default
    /// string") nao e nome; some e a linha e omitida, como o restante
    /// do programa ja faz com placa-mae e maquina.</summary>
    internal static string? BatteryText(string? v) => NotebookProfile.Clean(v);

    internal static string ChemistryName(long? c) => c switch
    {
        3 => "Chumbo-ácido", 4 => "NiCd", 5 => "NiMH", 6 => "Íon-lítio", 7 => "Zinco-ar", 8 => "Polímero de lítio", _ => "—"
    };

    internal static string StatusName(long? s) => s switch
    {
        1 => "Descarregando", 2 => "Na tomada", 3 => "Totalmente carregada", 4 => "Carga baixa", 5 => "Carga crítica",
        6 or 7 or 8 or 9 => "Carregando", 11 => "Parcialmente carregada", _ => "—"
    };

    /// <summary>Desgaste em %: quanto da capacidade de projeto já se perdeu (nunca negativo).</summary>
    internal static double? WearPercent(long? design, long? fullCap)
    {
        if (design is not > 0 || fullCap is not > 0) return null;
        double wear = 100.0 * (1 - (double)fullCap.Value / design.Value);
        // Capacidade atual acima da de projeto (bateria nova) é 0 de
        // desgaste, não ausência; só valor não finito vira ausência.
        return double.IsFinite(wear) ? Math.Clamp(wear, 0, 100) : null;
    }

    /// <summary>Veredito da bateria pelo desgaste (e ciclos altos derrubam um "saudável" para atenção).</summary>
    internal static (DiskVerdict Verdict, string Label, string Reason) ClassifyWear(double? wear, long? cycles)
    {
        DiskVerdict verdict;
        string label, reason;
        if (wear is not double w || !double.IsFinite(w) || w < 0 || w > 100)
        {
            verdict = DiskVerdict.Unknown; label = "SEM DADOS";
            reason = "O Windows não informou a capacidade de projeto ou a atual, então o desgaste não pôde ser calculado.";
        }
        // Limiar pelo valor exibido (inteiro): 49,6% aparece como
        // 50% e não pode vir com veredito de faixa abaixo de 50.
        else if (Math.Round(w, MidpointRounding.AwayFromZero) >= 90)
        {
            verdict = DiskVerdict.Critical; label = "DESGASTADA";
            reason = $"Perdeu {w:0}% da capacidade original: quase não segura carga. Vale trocar a bateria.";
        }
        else if (Math.Round(w, MidpointRounding.AwayFromZero) >= 50)
        {
            verdict = DiskVerdict.Critical; label = "DESGASTADA";
            reason = $"Perdeu {w:0}% da capacidade original: a autonomia é metade do que era. Vale trocar a bateria.";
        }
        else if (Math.Round(w, MidpointRounding.AwayFromZero) >= 30)
        {
            verdict = DiskVerdict.Warning; label = "ATENÇÃO";
            reason = $"Perdeu {w:0}% da capacidade original. Ainda funciona, mas a autonomia já caiu bastante.";
        }
        else if (Math.Round(w, MidpointRounding.AwayFromZero) >= 15)
        {
            verdict = DiskVerdict.Good; label = "SAUDÁVEL";
            reason = $"Desgaste de {w:0}%, normal para uma bateria com uso.";
        }
        else
        {
            verdict = DiskVerdict.Good; label = "SAUDÁVEL";
            reason = $"Desgaste de apenas {w:0}%: bateria em ótimo estado.";
        }
        if (cycles is >= 1000 && verdict == DiskVerdict.Good) { verdict = DiskVerdict.Warning; label = "ATENÇÃO"; }
        return (verdict, label, reason);
    }

    /// <summary>Autonomia estimada do WMI (minutos); 71582788 é o sentinela de "desconhecido".</summary>
    internal static string? RuntimeText(long? runMinutes, bool onAc) =>
        runMinutes is > 0 and < 71582788 && !onAc
            ? $"{runMinutes / 60}h {runMinutes % 60:00}min"
            : null;

    /// <summary>Carga só entre 0 e 100: sentinela de driver (ex.: 255)
    /// não é "255% de carga" no cartão (o alerta já validava a faixa;
    /// a exibição, não).</summary>
    internal static long? ChargePercent(long? pct) =>
        pct is >= 0 and <= 100 ? pct : null;

    /// <summary>Capacidade/ciclos só positivos: valor negativo de driver
    /// não vira Wh nem ciclo negativo na tela.</summary>
    internal static long? PositiveOrNull(long? value) =>
        value is > 0 ? value : null;

    /// <summary>Positivo com teto generoso: sentinela de driver
    /// (0xFFFFFFFF) não vira milhões de Wh/V/W nem bilhões de ciclos
    /// com aviso de fim de vida. Tetos folgados para bateria real.</summary>
    internal static long? BoundedOrNull(long? value, long max) =>
        value is > 0 && value <= max ? value : null;

    /// <summary>Plano de energia já é de alto desempenho (pt-BR ou inglês)?</summary>
    internal static bool IsHighPerformancePlan(string? plan) =>
        plan != null && (plan.Contains("alto", StringComparison.OrdinalIgnoreCase)
            || plan.Contains("high", StringComparison.OrdinalIgnoreCase)
            || plan.Contains("máximo", StringComparison.OrdinalIgnoreCase)
            || plan.Contains("ultimate", StringComparison.OrdinalIgnoreCase));

    /// <summary>Leitura resumida da primeira bateria para os alertas (null sem bateria).</summary>
    internal static BatterySnapshot? Snapshot()
    {
        var win = Q(@"root\cimv2", "Win32_Battery");
        if (win.Count == 0) return null;
        var stat = Q(@"root\WMI", "BatteryStaticData");
        var full = Q(@"root\WMI", "BatteryFullChargedCapacity");
        var live = Q(@"root\WMI", "BatteryStatus");
        long? bstat = L(win[0], "BatteryStatus");
        bool onAc = B(At(live, 0), "PowerOnline") == true
            || bstat is 2 or 3 or 6 or 7 or 8 or 9;
        return SnapshotFrom(
            L(At(stat, 0), "DesignedCapacity"), L(At(full, 0), "FullChargedCapacity"),
            L(win[0], "EstimatedChargeRemaining"), onAc);
    }

    /// <summary>Núcleo puro do Snapshot com as MESMAS réguas do Read:
    /// capacidades com teto de 1.000.000 (sentinela 0xFFFFFFFF vira
    /// ausência, não desgaste inventado) e carga só entre 0 e 100
    /// (sentinela 255 vira ausência, não 255%). Sem isso, alertas,
    /// histórico e Meu notebook recebiam números que a página de
    /// Energia não mostra.</summary>
    internal static BatterySnapshot SnapshotFrom(
        long? design, long? fullCap, long? charge, bool onAc) =>
        new(WearPercent(BoundedOrNull(design, 1_000_000),
                        BoundedOrNull(fullCap, 1_000_000)),
            ChargePercent(charge), onAc);

    /// <summary>Texto do estado vazio de desktop (spec da Onda
    /// Refação, Bloco E-A): PC de mesa provado — as duas fontes de
    /// bateria responderam e não há bateria. Abre o corpo (Reasons)
    /// do cartão "Energia"; as frases seguintes (plano, consumo da
    /// fonte) permanecem.</summary>
    internal const string DesktopEmptyText =
        "Este computador não tem bateria — é um PC de mesa ligado direto na tomada. Por isso não há nível de bateria para mostrar.";

    // ----- sinal rigoroso de presença, cacheado e compartilhado (S15 #31 / D-S15-1) -----

    private static int _presenceCode; // BatteryPresence como int, via Volatile

    /// <summary>Sinal compartilhado de presença de bateria, alimentado
    /// por TODA leitura completa (Read) e lido sem custo por quem só
    /// precisa saber se há bateria (a pílula dos Ajustes). Nasce
    /// Unknown: ausência de leitura não é desktop.</summary>
    internal static BatteryPresence Presence =>
        (BatteryPresence)Volatile.Read(ref _presenceCode);

    /// <summary>Registra o desfecho de uma leitura completa. Leitura
    /// inconclusiva (0 baterias COM falha nas duas fontes) não grava
    /// nada: não prova desktop nem apaga um sinal já provado.</summary>
    internal static void NotePresence(int batteryCount, bool readFailed)
    {
        int code = batteryCount > 0 ? (int)BatteryPresence.Present
            : readFailed ? (int)BatteryPresence.Unknown
            : (int)BatteryPresence.Desktop;
        if (code != (int)BatteryPresence.Unknown)
            Volatile.Write(ref _presenceCode, code);
    }

    /// <summary>Costura EXCLUSIVA de teste (MF-BATERIA-PRESENCA-FLAKY):
    /// devolve o sinal compartilhado ao Unknown inicial. O sinal e
    /// estatico e monotonico por desenho (em producao, uma leitura
    /// provada nao pode ser apagada por uma inconclusiva); sem esta
    /// costura, um teste que parte da sequencia completa herdava o
    /// estado gravado por OUTRO teste no mesmo processo e falhava de
    /// forma intermitente conforme a ordem paralela do xUnit. Nenhum
    /// codigo de producao chama este metodo.</summary>
    internal static void ResetPresenceForTests() =>
        Volatile.Write(ref _presenceCode, (int)BatteryPresence.Unknown);

    /// <summary>Texto da pílula de bateria dos Ajustes: só o desktop
    /// PROVADO ganha pílula — "Sem bateria", o texto do corpo da spec
    /// §5.2 (a amostra dizia "Desktop"; texto fechado nesta frente sob
    /// a delegação de Gabriel de 2026-12-21, por ser a forma clara em
    /// pt-BR). Com bateria ou sem sinal, não há pílula: a linha não
    /// afirma o que não provou.</summary>
    internal static string? SettingsBatteryPillText(BatteryPresence presence) =>
        presence == BatteryPresence.Desktop ? "Sem bateria" : null;

    /// <summary>Selo do cartão "Energia" (decisão pura, guarda G-E2):
    /// leitura falhou nas duas fontes = "SEM LEITURA"; desktop provado
    /// (sem bateria e sem falha) = "" — string VAZIA, nunca null:
    /// VerdictText cai no padrão de disco ("SAUDÁVEL") com null, e com
    /// "" o DataTrigger do CardTemplate colapsa o selo (Bloco E-A).
    /// Com bateria, o selo atual "EM USO" fica.</summary>
    internal static string EnergyCardLabel(int count, bool batteryUnknown) =>
        batteryUnknown ? "SEM LEITURA" : count == 0 ? "" : "EM USO";

    /// <summary>Corpo (Reasons) do cartão "Energia" (decisão pura,
    /// guarda G-E2): no desktop provado, o texto de estado vazio é a
    /// PRIMEIRA frase; plano (ou "não identificado"), conselho de alto
    /// desempenho e a nota do consumo da fonte seguem como hoje. Com
    /// leitura falhada (batteryUnknown), nenhum texto de desktop
    /// aparece — WMI falhando não transforma notebook em PC de mesa.
    /// </summary>
    internal static string EnergyCardReasons(int count, bool batteryUnknown, string? plan)
    {
        string advice = plan != null && !IsHighPerformancePlan(plan)
            ? " Para jogos e benchmarks, o plano Alto desempenho (aba RESET OTIMIZA) evita que o PC diminua o clock." : "";
        bool desktop = count == 0 && !batteryUnknown;
        return (desktop ? DesktopEmptyText + " " : "")
            + (batteryUnknown
                ? "A leitura de bateria do Windows falhou, então não dá para dizer se este PC tem bateria. "
                : "")
            + (plan != null ? $"Plano de energia ativo: {plan}." : "Plano de energia não identificado.") + advice
            + (desktop ? " O consumo da fonte (PSU) não é medido pelo Windows; os valores abaixo são dos sensores de CPU e GPU." : "");
    }

    /// <summary>Montagem pura do cartão "Energia" (guarda G-E4): um
    /// cartão só, com título, Meta, veredito, selo e corpo pelas
    /// decisões acima e as métricas na ordem em que foram montadas.
    /// P-E1 (pendente de Gabriel): o destino de "Fonte de energia" e
    /// dos sensores no estado vazio NÃO é decidido aqui — presença e
    /// ordem das métricas ficam exatamente como a leitura as monta.
    /// </summary>
    internal static DiskHealthCard BuildEnergyCard(
        int count, bool batteryUnknown, string? plan,
        List<KeyValuePair<string, string>> metrics) => new()
    {
        Title = "Energia",
        Meta = batteryUnknown ? "Bateria não foi possível verificar"
            : count == 0 ? "Nenhuma bateria detectada" : "Fonte, plano e consumo",
        Verdict = batteryUnknown ? DiskVerdict.Unknown : DiskVerdict.Good,
        Label = EnergyCardLabel(count, batteryUnknown),
        Reasons = EnergyCardReasons(count, batteryUnknown, plan),
        Metrics = metrics,
    };

    /// <summary>Nome do plano ativo via powercfg (Bloco E-C): só roda
    /// quando o WMI (Win32_PowerPlan) não achou plano. Lê
    /// /getactivescheme (GUID + nome entre parênteses, via
    /// PowerCfgRules.ParseActiveScheme); se o formato local não trouxer
    /// o nome, tenta /list e o item marcado como ativo. Exit diferente
    /// de zero ou timeout (OutputOrThrow) e qualquer exceção viram
    /// null — "não identificado" continua sendo a verdade da tela.
    /// Leitura apenas: nenhum /setactive novo.
    /// Orçamento do resgate (P0 Energia, veto 1001 D2): o teto REAL de
    /// uma chamada do ExternalProcess não é o prazo pedido — no caminho
    /// de timeout somam espera pós-kill de 5 s e dois drenos de 5 s,
    /// ou seja, prazo + 15 s por chamada. Por isso o prazo por chamada
    /// é 3 s (teto real 18 s) e a 2ª chamada só parte se a 1ª voltou
    /// rápida (≤5 s, sem caminho de timeout): resgate ≤ 5 + 18 = 23 s
    /// no pior caso, conta que o prazo total da página cobre.
    /// MF-BATERIA-ASYNC: o resgate usa RunAsync com o token da leitura
    /// — cancelar mata o powercfg de verdade (kill da árvore pelo
    /// runner) e o cancelamento propaga, nunca vira "não identificado".</summary>
    private static async Task<string?> PlanFromPowerCfgAsync(CancellationToken ct)
    {
        try
        {
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            string scheme = PowerCfgRules.OutputOrThrow(
                await ExternalProcess.RunAsync("powercfg.exe", "/getactivescheme", TimeSpan.FromSeconds(3), ct: ct),
                "ler o plano de energia");
            if (PowerCfgRules.ParseActiveScheme(scheme) is { } ativo) return ativo.Name;
            if (relogio.Elapsed.TotalSeconds > 5) return null;
            ct.ThrowIfCancellationRequested();
            string list = PowerCfgRules.OutputOrThrow(
                await ExternalProcess.RunAsync("powercfg.exe", "/list", TimeSpan.FromSeconds(3), ct: ct),
                "listar os planos de energia");
            return PowerCfgRules.ParseActiveSchemeFromList(list)?.Name;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
            AppLog.WarnOnce("energia-plano", "Falha ao ler o plano de energia pelo powercfg.", ex);
            return null;
        }
    }

    /// <summary>Consulta com os selos de falha e de classe
    /// inexistente juntos: forma que permite disparar as consultas
    /// independentes em paralelo (P0 Energia).</summary>
    private static BatteryQueryResult Query(
        string scope, string cls)
    {
        var rows = Q(scope, cls, out bool failed, out bool classAbsent);
        return new BatteryQueryResult(rows, failed, classAbsent);
    }

    /// <summary>Leitura completa de bateria/energia (MF-BATERIA-ASYNC):
    /// assíncrona e cancelável de ponta a ponta — nenhum padrão
    /// bloqueante (a guarda BatteryAsyncGuardTests proíbe os três no
    /// arquivo). Quem desiste (prazo da página ou fechamento) cancela
    /// o token: consulta que ainda não partiu nem parte, o resgate do
    /// plano não roda e o resultado é descartado. Consulta WMI já em
    /// voo não é interrompível pelo Windows: ela termina sozinha em
    /// fundo, sem tocar em tela, cartão ou sinal de presença.</summary>
    public static async Task<(List<DiskHealthCard> Cards, bool BatteryReadFailed)> ReadAsync(
        IEnumerable<SensorSnapshot>? sensors = null, CancellationToken ct = default) =>
        await ReadAsync(sensors,
            (scope, cls) => Query(scope, cls),
            PlanFromPowerCfgAsync,
            ct);

    /// <summary>Costura da leitura para os testes comportamentais:
    /// provedor e resgate falsos entram pelos dois delegados; a
    /// orquestração (partida em paralelo, espera cancelável,
    /// reverificação do token e montagem dos cartões) é a de produção.</summary>
    internal static async Task<(List<DiskHealthCard> Cards, bool BatteryReadFailed)> ReadAsync(
        IEnumerable<SensorSnapshot>? sensors,
        Func<string, string, BatteryQueryResult> query,
        Func<CancellationToken, Task<string?>> planFromPowerCfg,
        CancellationToken ct)
    {
        var cards = new List<DiskHealthCard>();
        // P0 Energia (2026-12-21): as 6 consultas WMI são independentes
        // e partem JUNTAS. Em sequência, um provedor WMI travado somava
        // o teto de 10 s de cada uma (~60 s) e a página de Energia
        // ficava parada em "Lendo bateria e energia…"; em paralelo, o
        // pior caso é o teto de UMA consulta. AppLog é protegido por
        // trava, então o WarnOnce das consultas é seguro entre threads.
        // O token vai em cada Task.Run: cancelado antes da partida, a
        // consulta nem roda; o WaitAsync abandona a espera na hora do
        // cancelamento, sem bloquear a thread chamadora.
        var winT = Task.Run(() => query(@"root\cimv2", "Win32_Battery"), ct);
        var statT = Task.Run(() => query(@"root\WMI", "BatteryStaticData"), ct);
        var fullT = Task.Run(() => query(@"root\WMI", "BatteryFullChargedCapacity"), ct);
        var cycT = Task.Run(() => query(@"root\WMI", "BatteryCycleCount"), ct);
        var liveT = Task.Run(() => query(@"root\WMI", "BatteryStatus"), ct);
        var planT = Task.Run(() => query(@"root\cimv2\power", "Win32_PowerPlan"), ct);
        BatteryQueryResult[] lidas = await Task.WhenAll(winT, statT, fullT, cycT, liveT, planT).WaitAsync(ct);
        ct.ThrowIfCancellationRequested();
        var win = lidas[0].Rows;
        bool winFailed = lidas[0].Failed;
        bool winClassAbsent = lidas[0].ClassAbsent;
        var stat = lidas[1].Rows;
        bool statFailed = lidas[1].Failed;
        bool statClassAbsent = lidas[1].ClassAbsent;
        // Sem bateria só se as duas fontes responderam vazias: WMI
        // falhando não transforma notebook em PC de mesa. Classe
        // inexistente na fonte root\WMI é ausência provada, não
        // falha (MF-PILULA-BATERIA-WMI): sem isso, o PC de mesa do
        // rodízio — cuja BatteryStaticData nem é registrada —
        // contava como leitura falhada para sempre.
        bool batteryReadFailed = IsBatteryReadFailed(
            winFailed, winClassAbsent, statFailed, statClassAbsent);
        var full = lidas[2].Rows;
        var cyc = lidas[3].Rows;
        var live = lidas[4].Rows;
        int count = Math.Max(win.Count, stat.Count);
        NotePresence(count, batteryReadFailed);
        bool onAc = false;

        for (int i = 0; i < count; i++)
        {
            var w = At(win, i); var st = At(stat, i); var fu = At(full, i); var cy = At(cyc, i); var lv = At(live, i);
            long? design = BoundedOrNull(L(st, "DesignedCapacity"), 1_000_000);
            long? fullCap = BoundedOrNull(L(fu, "FullChargedCapacity"), 1_000_000);
            // 0 = muitos fabricantes não informam; negativo é sentinela.
            long? cycles = BoundedOrNull(L(cy, "CycleCount"), 100_000);
            long? pct = ChargePercent(L(w, "EstimatedChargeRemaining"));
            long? bstat = L(w, "BatteryStatus");
            bool? ac = B(lv, "PowerOnline");
            bool charging = B(lv, "Charging") == true;
            bool discharging = B(lv, "Discharging") == true;
            if (ac == true) onAc = true;
            else if (ac == null && bstat is 2 or 3 or 6 or 7 or 8 or 9) onAc = true;

            double? wear = WearPercent(design, fullCap);
            var reasons = new List<string>();
            var (verdict, label, wearReason) = ClassifyWear(wear, cycles);
            reasons.Add(wearReason);
            if (cycles is >= 800) reasons.Add($"{cycles} ciclos de carga: perto do fim da vida útil típica das baterias de íon-lítio (500 a 1000).");
            if (pct is < 20 && !onAc) reasons.Add("Carga baixa e fora da tomada.");

            var m = new List<KeyValuePair<string, string>>();
            void Add(string k, string? v) { if (!string.IsNullOrEmpty(v)) m.Add(new(k, v)); }
            Add("Carga atual", pct != null ? $"{pct}%" : null);
            Add("Estado", StatusName(bstat) is var s1 && s1 != "—" ? s1 : (charging ? "Carregando" : discharging ? "Descarregando" : null));
            Add("Autonomia estimada", RuntimeText(L(w, "EstimatedRunTime"), onAc));
            Add("Capacidade de projeto", design != null ? $"{design / 1000.0:0.0} Wh" : null);
            Add("Capacidade máxima atual", fullCap != null ? $"{fullCap / 1000.0:0.0} Wh" : null);
            Add("Desgaste", wear != null ? $"{wear:0.0}%" : null);
            Add("Ciclos de carga", cycles?.ToString(CultureInfo.CurrentCulture));
            long? volt = BoundedOrNull(L(lv, "Voltage"), 100_000);
            if (volt != null) Add("Tensão", $"{volt / 1000.0:0.00} V");
            long? cr = BoundedOrNull(L(lv, "ChargeRate"), 1_000_000);
            long? dr = BoundedOrNull(L(lv, "DischargeRate"), 1_000_000);
            if (charging && cr != null) Add("Potência de carga", $"{cr / 1000.0:0.0} W");
            if (discharging && dr != null) Add("Consumo atual", $"{dr / 1000.0:0.0} W");
            Add("Fabricante", BatteryText(S(st, "ManufactureName")));
            Add("Modelo", BatteryText(S(st, "DeviceName")) ?? BatteryText(S(w, "Name")));
            Add("Química", ChemistryName(L(w, "Chemistry")) is var ch && ch != "—" ? ch : null);

            cards.Add(new DiskHealthCard
            {
                Title = count > 1 ? $"Bateria {i + 1}" : "Bateria",
                Meta = (BatteryText(S(st, "ManufactureName")) ?? "") + (pct != null ? $" · {pct}% de carga" : ""),
                Verdict = verdict, Label = label,
                Reasons = string.Join(" ", reasons),
                Metrics = m,
            });
        }

        // Cartão de energia (existe em qualquer PC)
        string? plan = null;
        foreach (var p in lidas[5].Rows)
            if (B(p, "IsActive") == true) { plan = S(p, "ElementName"); break; }
        // WMI sem plano: o nome vem do powercfg (Bloco E-C) antes de
        // o cartão declarar "não identificado".
        plan ??= await planFromPowerCfg(ct);
        ct.ThrowIfCancellationRequested();
        bool batteryUnknown = count == 0 && batteryReadFailed;
        var em = new List<KeyValuePair<string, string>>
        {
            new("Fonte de energia", batteryUnknown ? "Não foi possível verificar"
                : count == 0 ? "Tomada (PC de mesa)" : onAc ? "Tomada" : "Bateria"),
        };
        if (plan != null) em.Add(new("Plano de energia", plan));
        if (sensors != null)
            foreach (var s in sensors.Where(x => x.Type == SensorType.Power && x.RawValue.GetValueOrDefault() > 0).Take(6))
                em.Add(new($"{s.Hardware} · {s.Name}", s.Value));
        cards.Add(BuildEnergyCard(count, batteryUnknown, plan, em));
        return (cards, batteryReadFailed);
    }
}

/// <summary>Resultado de uma consulta WMI da leitura de bateria:
/// linhas, se a consulta falhou e se a classe nem existe neste PC
/// (ausência provada, não falha — MF-PILULA-BATERIA-WMI).</summary>
internal readonly record struct BatteryQueryResult(
    List<Dictionary<string, object?>> Rows, bool Failed, bool ClassAbsent);

