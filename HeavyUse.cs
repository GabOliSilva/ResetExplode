using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Quem está pesando agora (item 3, parte 2, da fila de
/// Otimização/Upgrade aprovada por Gabriel em 2026-12-19):
/// ranking de CPU e de disco por programa a partir da amostra
/// formatada do Windows (Win32_PerfFormattedData_PerfProc_Process,
/// coleta no SystemInfoCollector). Lógica pura: recebe as linhas
/// já lidas e devolve o ranking e o texto. É taxa DESTE MOMENTO
/// (o contador formatado do Windows), não total acumulado desde
/// que o programa abriu — o texto diz isso, sem prometer média
/// nem histórico. Leitura ausente ou implausível vira ausência
/// naquela métrica, nunca zero inventado nem acusação sem prova.
/// Nada aqui fecha, pausa ou muda programa algum: só aponta.
/// </summary>
internal static class HeavyUse
{
    /// <summary>Linha crua da amostra, como lida do Windows.
    /// Campo nulo = aquela leitura não foi possível.</summary>
    internal readonly record struct Row(
        string? Name, long? CpuRawPercent, long? IoBytesPerSec, long? RamBytes);

    /// <summary>Programa agregado (instâncias "nome#2" somadas
    /// no nome base, como o Gerenciador de Tarefas agrupa).</summary>
    internal readonly record struct Entry(
        string Name, double? CpuPercent, long? IoBytesPerSec, long? RamBytes);

    /// <summary>Nome base do processo: a amostra repete o mesmo
    /// programa como "nome", "nome#1", "nome#2"…; o sufixo é
    /// cortado para agrupar. Sufixo que não é número puro não é
    /// sufixo de instância e o nome fica como está.</summary>
    internal static string BaseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        string n = name.Trim();
        int hash = n.LastIndexOf('#');
        if (hash > 0 && hash < n.Length - 1)
        {
            bool digits = true;
            for (int i = hash + 1; i < n.Length; i++)
                if (n[i] < '0' || n[i] > '9') { digits = false; break; }
            if (digits) return n[..hash];
        }
        return n;
    }

    /// <summary>Nomes amigáveis fechados dos processos conhecidos
    /// (Frente P, ficha D4 #31): a lista de diagnóstico fala a mesma
    /// língua do cartão vizinho (Inicialização), não a do Gerenciador
    /// de Tarefas. Processo fora do mapa mantém o nome como está —
    /// é o nome do programa na máquina da pessoa, não chave interna.
    /// Só apresentação: a agregação segue pelo nome base cru.</summary>
    private static readonly Dictionary<string, string> FriendlyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dwm"] = "Janelas da área de trabalho",
        ["ShellExperienceHost"] = "Interface do Windows",
        ["StartMenuExperienceHost"] = "Menu Iniciar do Windows",
        ["SearchHost"] = "Busca do Windows",
        ["TextInputHost"] = "Entrada de texto do Windows",
        ["RuntimeBroker"] = "Intermediário do Windows",
        ["ApplicationFrameHost"] = "Moldura de aplicativos do Windows",
        ["WmiPrvSE"] = "Instrumentação do Windows",
        ["SystemSettings"] = "Configurações do Windows",
        ["explorer"] = "Explorador de Arquivos",
        ["svchost"] = "Serviços do Windows",
        ["chrome"] = "Google Chrome",
        ["msedge"] = "Microsoft Edge",
        ["firefox"] = "Mozilla Firefox",
        ["brave"] = "Brave",
        ["opera"] = "Opera",
        ["steam"] = "Steam",
        ["EpicGamesLauncher"] = "Epic Games Launcher",
        ["Discord"] = "Discord",
        ["Spotify"] = "Spotify",
        ["Code"] = "Visual Studio Code",
        ["OneDrive"] = "OneDrive",
        ["Teams"] = "Microsoft Teams",
        ["ms-teams"] = "Microsoft Teams",
        ["Skype"] = "Skype",
        ["WhatsApp"] = "WhatsApp",
        ["Telegram"] = "Telegram",
        ["PhoneExperienceHost"] = "Vincular ao Celular",
        ["Widgets"] = "Widgets do Windows",
        ["RadeonSoftware"] = "Software da AMD (placa de vídeo)",
        ["nvcontainer"] = "Painel da NVIDIA",
    };

    /// <summary>Nome de exibição do programa: amigável quando o
    /// processo é conhecido; o próprio nome caso contrário.</summary>
    internal static string FriendlyName(string? name)
    {
        string baseName = BaseName(name);
        return FriendlyNames.TryGetValue(baseName, out var friendly)
            ? friendly
            : baseName;
    }

    private sealed class Acc
    {
        public long CpuRaw; public bool HasCpu;
        public long Io; public bool HasIo;
        public long Ram; public bool HasRam;
    }

    private static long SaturatingAdd(long sum, long value) =>
        value > 0 && sum > long.MaxValue - value ? long.MaxValue : sum + value;

    /// <summary>Agrega as linhas por programa. Idle e _Total são
    /// linhas do próprio contador (não são programas) e ficam de
    /// fora. Valor negativo é leitura implausível: aquela métrica
    /// daquela linha é ignorada, sem contaminar as outras. CPU
    /// bruta soma por núcleo (800% em 8 núcleos = 100% da
    /// máquina): normaliza pelos núcleos; sem núcleos válidos,
    /// CPU vira sem leitura para todos.</summary>
    internal static IReadOnlyList<Entry> Aggregate(IReadOnlyList<Row>? rows, int cores)
    {
        var acc = new Dictionary<string, Acc>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows ?? Array.Empty<Row>())
        {
            string name = BaseName(row.Name);
            if (name.Length == 0 ||
                name.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("_Total", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!acc.TryGetValue(name, out var a)) acc[name] = a = new Acc();
            if (row.CpuRawPercent is { } cpu && cpu >= 0)
            { a.CpuRaw = SaturatingAdd(a.CpuRaw, cpu); a.HasCpu = true; }
            if (row.IoBytesPerSec is { } io && io >= 0)
            { a.Io = SaturatingAdd(a.Io, io); a.HasIo = true; }
            if (row.RamBytes is { } ram && ram >= 0)
            { a.Ram = SaturatingAdd(a.Ram, ram); a.HasRam = true; }
        }
        var list = new List<Entry>();
        foreach (var (name, a) in acc)
        {
            double? cpu = a.HasCpu && cores > 0
                ? Math.Clamp(a.CpuRaw / (double)cores, 0, 100)
                : null;
            list.Add(new Entry(name,
                cpu,
                a.HasIo ? a.Io : null,
                a.HasRam ? a.Ram : null));
        }
        return list;
    }

    /// <summary>Maiores em CPU primeiro; empate resolve pelo
    /// nome, para a ordem ser estável entre amostras.</summary>
    internal static IReadOnlyList<Entry> TopByCpu(IReadOnlyList<Entry>? entries, int top = 5) =>
        (entries ?? Array.Empty<Entry>())
            .Where(e => e.CpuPercent is not null)
            .OrderByDescending(e => e.CpuPercent)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .Take(Math.Max(top, 0))
            .ToList();

    /// <summary>Maiores em disco (bytes de E/S por segundo)
    /// primeiro; empate pelo nome, ordem estável.</summary>
    internal static IReadOnlyList<Entry> TopByDisk(IReadOnlyList<Entry>? entries, int top = 5) =>
        (entries ?? Array.Empty<Entry>())
            .Where(e => e.IoBytesPerSec is not null)
            .OrderByDescending(e => e.IoBytesPerSec)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .Take(Math.Max(top, 0))
            .ToList();

    /// <summary>Linha da lista de diagnóstico: nome à esquerda e a
    /// leitura formatada à direita (CPU · memória, ou a taxa de disco).</summary>
    internal sealed record HeavyRow(string Name, string Value);

    /// <summary>
    /// Linhas do cartão "Quem está pesando agora" (mockup aprovado):
    /// os maiores em CPU (acima do ruído de 1%, com a memória de cada
    /// um quando lida) e, por fim, a maior leitura de disco do momento.
    /// Sem leitura válida, a lista é vazia e quem fala é a nota.
    /// </summary>
    internal static IReadOnlyList<HeavyRow> Rows(
        IReadOnlyList<Row>? rows, int cores, CultureInfo culture)
    {
        var entries = Aggregate(rows, cores);
        var list = new List<HeavyRow>();
        foreach (var e in TopByCpu(entries).Where(e => e.CpuPercent is >= 1))
        {
            string value = $"CPU {e.CpuPercent!.Value.ToString("0", culture)}%";
            if (e.RamBytes is { } ram)
                value += $" · {(ram / 1048576.0).ToString("N0", culture)} MB";
            list.Add(new HeavyRow(FriendlyName(e.Name), value));
        }
        var disk = TopByDisk(entries).Where(e => e.IoBytesPerSec is >= 1024).ToList();
        if (disk.Count > 0)
            list.Add(new HeavyRow("Disco — maior leitura agora",
                RateText(disk[0].IoBytesPerSec!.Value, culture)));
        return list;
    }

    /// <summary>Nota do cartão de diagnóstico: sem nenhuma linha, a
    /// ausência honesta de Text(); com linhas, a amostra é deste
    /// momento e quem pesa é candidato à lista de programas.</summary>
    internal static string Note(IReadOnlyList<Row>? rows, int cores, CultureInfo culture) =>
        Rows(rows, cores, culture).Count == 0
            ? Text(rows, cores, culture)
            : "Amostra deste momento (taxa que o Windows está medindo agora, não média desde que o programa abriu). Quem pesa aqui é candidato a entrar na lista de programas para fechar.";

    internal static string RateText(long bytesPerSec, CultureInfo culture) =>
        bytesPerSec >= 1048576
            ? (bytesPerSec / 1048576.0).ToString("0.0", culture) + " MB/s"
            : (bytesPerSec / 1024.0).ToString("0", culture) + " KB/s";

    /// <summary>Texto do cartão: duas linhas (CPU e disco) com os
    /// maiores da amostra e os números lidos. Abaixo de 1% de CPU
    /// ou de 1 KB/s de disco é ruído da amostra e não entra na
    /// lista — a linha diz que ninguém pesou de forma perceptível,
    /// em vez de listar zeros. Sem nenhuma leitura, ausência
    /// honesta.</summary>
    internal static string Text(IReadOnlyList<Row>? rows, int cores, CultureInfo culture)
    {
        var entries = Aggregate(rows, cores);
        if (entries.Count == 0)
            return "Quem está pesando agora: não deu para medir nesta abertura da página.";
        var cpu = TopByCpu(entries).Where(e => e.CpuPercent is >= 1).ToList();
        var disk = TopByDisk(entries).Where(e => e.IoBytesPerSec is >= 1024).ToList();
        string cpuText = cpu.Count == 0
            ? "CPU: nenhum programa pesando de forma perceptível nesta amostra."
            : "CPU: " + string.Join(" · ", cpu.Select(e =>
                $"{FriendlyName(e.Name)} ({e.CpuPercent!.Value.ToString("0", culture)}%)"));
        string diskText = disk.Count == 0
            ? "Disco: nenhum programa pesando de forma perceptível nesta amostra."
            : "Disco: " + string.Join(" · ", disk.Select(e =>
                $"{FriendlyName(e.Name)} ({RateText(e.IoBytesPerSec!.Value, culture)})"));
        return "Amostra deste momento (taxa que o Windows está medindo agora, " +
               "não média desde que o programa abriu):\n" + cpuText + "\n" + diskText;
    }
}
