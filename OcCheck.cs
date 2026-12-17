using System.Diagnostics.Eventing.Reader;
using System.Management;

namespace ResetExplode;

/// <summary>Apoio da aba RESET OC: procura erros de hardware no registro do Windows e identifica a placa-mãe.</summary>
public static class OcCheck
{
    /// <summary>
    /// Teto da contagem de erros: tempestade WHEA (milhares de eventos)
    /// não pode congelar quem chama na thread da janela. Acima do teto,
    /// a contagem é "1000+" — o número exato não muda a decisão.
    /// </summary>
    internal const int MaxCountedErrors = 1000;

    /// <summary>Conta erros WHEA (CPU/RAM/PCIe) e reinícios do driver de vídeo desde o instante informado.</summary>
    public static HardwareErrors ErrorsSince(DateTime since)
    {
        try
        {
            int whea = Count(WheaQuery(since), out string? lastWhea, out bool wheaCapped);
            int gpu = Count(GpuQuery(since), out string? lastGpu, out bool gpuCapped);
            return new HardwareErrors(whea, gpu, lastWhea ?? lastGpu, null,
                wheaCapped, gpuCapped);
        }
        catch (Exception ex)
        {
            return new HardwareErrors(0, 0, null, UserErrorText.From(ex));
        }
    }

    /// <summary>Consulta XPath dos erros WHEA (CPU/RAM/PCIe) desde o instante informado (UTC, formato ISO).</summary>
    internal static string WheaQuery(DateTime since) =>
        $"*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and TimeCreated[@SystemTime>='{since.ToUniversalTime():o}']]]";

    /// <summary>Consulta XPath dos reinícios do driver de vídeo (NVIDIA, Display 4101 e AMD) desde o instante informado.</summary>
    internal static string GpuQuery(DateTime since) =>
        $"*[System[((Provider[@Name='nvlddmkm'] and (EventID=13 or EventID=153)) or (Provider[@Name='Display'] and EventID=4101) or Provider[@Name='amdkmdag']) and TimeCreated[@SystemTime>='{since.ToUniversalTime():o}']]]";

    /// <summary>Resumo do erro mais recente: "13/12 05:30 · provedor id · primeira linha da descrição".</summary>
    internal static string FormatLast(DateTime? when, string? provider, int id, string? description)
    {
        string first = string.IsNullOrEmpty(description) ? "" : description.Split('\n')[0].Trim();
        return $"{when:dd/MM HH:mm} · {provider} {id}" + (first.Length > 0 ? " · " + first : "");
    }

    /// <summary>
    /// Consulta dos eventos críticos do diagnóstico: Kernel-Power 41,
    /// EventLog 6008/6005/6006 e WER 1001. Leitura separada da ruidosa para
    /// uma tempestade WHEA/vídeo não expulsar os cortes do teto.
    /// </summary>
    internal static string CriticalShutdownQuery(DateTime since) =>
        $"*[System[((Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='EventLog'] and (EventID=6008 or EventID=6005 or EventID=6006)) or (Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001)) and TimeCreated[@SystemTime>='{since.ToUniversalTime():o}']]]";

    /// <summary>Consulta dos eventos ruidosos (WHEA e reinícios de vídeo), com teto próprio menor.</summary>
    internal static string NoisyShutdownQuery(DateTime since) =>
        $"*[System[(Provider[@Name='Microsoft-Windows-WHEA-Logger'] or (Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='nvlddmkm'] and (EventID=13 or EventID=153)) or Provider[@Name='amdkmdag']) and TimeCreated[@SystemTime>='{since.ToUniversalTime():o}']]]";

    /// <summary>Teto dos eventos ruidosos por leitura do diagnóstico.</summary>
    internal const int MaxNoisyEvents = 100;

    /// <summary>
    /// Consulta de suspensão/despertar (Kernel-Power 42/107/506/507 e
    /// Power-Troubleshooter 1), classe própria: PC que dorme e acorda o
    /// dia todo não pode expulsar os cortes do teto crítico.
    /// </summary>
    internal static string SleepWakeQuery(DateTime since) =>
        $"*[System[((Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=42 or EventID=107 or EventID=506 or EventID=507)) or (Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1)) and TimeCreated[@SystemTime>='{since.ToUniversalTime():o}']]]";

    /// <summary>Teto dos eventos de suspensão/despertar por leitura.</summary>
    internal const int MaxSleepWakeEvents = 200;

    /// <summary>
    /// Consulta de mudança de relógio (Kernel-General 1), classe própria:
    /// dispara em quase todo despertar e jamais pode expulsar cortes.
    /// </summary>
    internal static string ClockQuery(DateTime since) =>
        $"*[System[Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=1 and TimeCreated[@SystemTime>='{since.ToUniversalTime():o}']]]";

    /// <summary>Teto dos eventos de relógio por leitura.</summary>
    internal const int MaxClockEvents = 100;

    /// <summary>
    /// Funde as duas leituras aplicando o teto de cada classe: os
    /// críticos sobrevivem mesmo com milhares de WHEA/vídeo.
    /// </summary>
    internal static List<WindowsEventSample> MergeCapped(
        IReadOnlyList<WindowsEventSample> critical,
        IReadOnlyList<WindowsEventSample> noisy,
        int criticalMax, int noisyMax) =>
        MergeCapped(critical, noisy, Array.Empty<WindowsEventSample>(),
                    criticalMax, noisyMax, 0);

    /// <summary>Funde as três classes, cada uma com seu teto.</summary>
    internal static List<WindowsEventSample> MergeCapped(
        IReadOnlyList<WindowsEventSample> critical,
        IReadOnlyList<WindowsEventSample> noisy,
        IReadOnlyList<WindowsEventSample> sleepWake,
        int criticalMax, int noisyMax, int sleepWakeMax) =>
        critical.Take(Math.Max(1, criticalMax))
            .Concat(noisy.Take(Math.Max(0, noisyMax)))
            .Concat(sleepWake.Take(Math.Max(0, sleepWakeMax)))
            .OrderByDescending(e => e.When)
            .ToList();

    /// <summary>
    /// Lê os eventos de desligamento/tela azul para o diagnóstico guiado.
    /// Somente leitura. Falha de leitura RELANÇA: lista vazia significaria
    /// "sem evidência" e gravaria zero episódio como fato; quem chama já
    /// trata a exceção com mensagem honesta.
    /// </summary>
    internal static List<WindowsEventSample> ShutdownEvents(DateTime since, int max = 400) =>
        ShutdownEventsCapped(since, max).Events;

    /// <summary>Mesma leitura, dizendo se cada classe bateu no teto
    /// (lê um a mais para saber): contagem no teto é piso, e exibir
    /// "100 erros WHEA" de uma tempestade de 5.000 subestimava o fato.</summary>
    internal static (List<WindowsEventSample> Events, bool CriticalCapped,
        bool NoisyCapped) ShutdownEventsCapped(DateTime since, int max = 400)
    {
        try
        {
            int criticalMax = Math.Max(1, max);
            var critical = Read(CriticalShutdownQuery(since), criticalMax + 1);
            var noisy = Read(NoisyShutdownQuery(since), MaxNoisyEvents + 1);
            bool criticalCapped = critical.Count > criticalMax;
            bool noisyCapped = noisy.Count > MaxNoisyEvents;
            // Suspensão/despertar é contexto: falha só nesta classe não
            // derruba o diagnóstico dos cortes.
            List<WindowsEventSample> sleepWake;
            try { sleepWake = Read(SleepWakeQuery(since), MaxSleepWakeEvents); }
            catch (Exception ex)
            {
                AppLog.WarnOnce("diagnostico",
                    "Falha ao ler eventos de suspensão/despertar.", ex);
                sleepWake = new List<WindowsEventSample>();
            }
            List<WindowsEventSample> clock;
            try { clock = Read(ClockQuery(since), MaxClockEvents); }
            catch (Exception ex)
            {
                AppLog.WarnOnce("diagnostico",
                    "Falha ao ler eventos de relógio.", ex);
                clock = new List<WindowsEventSample>();
            }
            var events = MergeCapped(critical, noisy, sleepWake,
                               criticalMax, MaxNoisyEvents, MaxSleepWakeEvents)
                .Concat(clock.Take(MaxClockEvents))
                .OrderByDescending(e => e.When)
                .ToList();
            return (events, criticalCapped, noisyCapped);
        }
        catch (Exception ex)
        {
            AppLog.Warn("diagnostico", "Falha ao ler eventos de desligamento do Windows.", ex);
            throw;
        }
    }

    private static List<WindowsEventSample> Read(string query, int max)
    {
        var result = new List<WindowsEventSample>();
        using var reader = new EventLogReader(
            new EventLogQuery("System", PathType.LogName, query) { ReverseDirection = true });
        // while, não for: no for, o incremento lia um registro a mais
        // ao bater o teto e esse EventRecord nunca era descartado.
        EventRecord? rec;
        while (result.Count < max && (rec = reader.ReadEvent()) != null)
        {
            using (rec)
            {
                long? bugcheck = null;
                int? sleep = null;
                // Kernel-Power 41: BugcheckCode é a 1ª propriedade e
                // SleepInProgress a 6ª. Leitura defensiva: formato
                // inesperado deixa os campos nulos, sem derrubar.
                try
                {
                    if (rec.ProviderName == "Microsoft-Windows-Kernel-Power" && rec.Id == 41
                        && rec.Properties.Count > 5)
                    {
                        bugcheck = Convert.ToInt64(rec.Properties[0].Value,
                            System.Globalization.CultureInfo.InvariantCulture);
                        sleep = Convert.ToInt32(rec.Properties[5].Value,
                            System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
                {
                    AppLog.WarnOnce("diagnostico", "Kernel-Power 41 sem campos legíveis.", ex);
                }
                // Kernel-General 1: só o delta novo−antigo (NewTime
                // vem antes de OldTime no evento), nunca
                // processo/caminho. Formato inesperado deixa o
                // delta nulo, sem concluir.
                double? clockDelta = null;
                try
                {
                    if (rec.ProviderName == "Microsoft-Windows-Kernel-General"
                        && rec.Id == 1 && rec.Properties.Count >= 2)
                        clockDelta = ClockIntegrity.DeltaFromEventProperties(
                            rec.Properties.Select(p => p.Value));
                }
                catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
                {
                    AppLog.WarnOnce("diagnostico", "Kernel-General 1 sem datas legíveis.", ex);
                }
                // Power-Troubleshooter 1: a fonte do despertar é texto
                // bruto (dispositivo/tarefa/caminho). Classifica na
                // origem para a categoria fechada e descarta o texto.
                WakeSourceCategory wakeSource = WakeSourceCategory.Desconhecida;
                try
                {
                    if (rec.ProviderName == "Microsoft-Windows-Power-Troubleshooter"
                        && rec.Id == 1)
                        foreach (var property in rec.Properties)
                            if (property.Value is string raw &&
                                WakeSource.Classify(raw) != WakeSourceCategory.Desconhecida)
                            {
                                wakeSource = WakeSource.Classify(raw);
                                break;
                            }
                }
                catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
                {
                    AppLog.WarnOnce("diagnostico", "Fonte do despertar ilegível.", ex);
                }
                result.Add(new WindowsEventSample(
                    new DateTimeOffset(rec.TimeCreated ?? DateTime.Now),
                    rec.ProviderName ?? "", rec.Id, bugcheck, sleep, clockDelta,
                    wakeSource));
            }
        }
        return result;
    }

    /// <summary>Teto de exibicao: so e piso ("1000+") com um evento
    /// alem do teto; exatamente no teto e contagem exata.</summary>
    internal static (int Count, bool Capped) CapCount(int seen) =>
        seen > MaxCountedErrors
            ? (MaxCountedErrors, true) : (Math.Max(0, seen), false);

    private static int Count(string xpath, out string? last, out bool capped)
    {
        last = null;
        capped = false;
        int n = 0;
        using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, xpath) { ReverseDirection = true });
        EventRecord? rec;
        while ((rec = reader.ReadEvent()) != null)
        {
            using (rec)
            {
                if (n == 0)
                {
                    string text;
                    try { text = rec.FormatDescription() ?? ""; } catch { text = ""; }
                    last = FormatLast(rec.TimeCreated, rec.ProviderName, rec.Id, text);
                }
                n++;
                if (n > MaxCountedErrors)
                {
                    // Le um a mais que o teto: exatamente 1000 erros
                    // nao e "1000+" (piso nao provado). Para aqui:
                    // ler o resto da tempestade nao muda o diagnostico.
                    (n, capped) = CapCount(n);
                    break;
                }
            }
        }
        return n;
    }

    public static (string Maker, string Model) Motherboard()
    {
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
            foreach (ManagementObject mo in WmiQuery.Objects(s))
                // Mesma régua da página Sistema e da aba Drivers: marca
                // comercial e modelo sem placeholder no guia de OC.
                return DriverManager.BoardName(
                    mo["Manufacturer"]?.ToString(), mo["Product"]?.ToString());
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao identificar a placa-mãe para o guia de OC.", ex); }
        return ("", "");
    }
}

