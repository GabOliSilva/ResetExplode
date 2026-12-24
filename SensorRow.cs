using System.ComponentModel;
using System.Diagnostics;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Linha do painel de sensores, com notificação de mudança para a UI.</summary>
public sealed class SensorRow : INotifyPropertyChanged
{
    public string Id { get; init; } = "";
    public string Hardware { get; init; } = "";
    public string Category { get; init; } = "";
    public string Name { get; init; } = "";

    /// <summary>Nome para a tela: o Name cru do LibreHardwareMonitor é a
    /// chave interna dos seletores e não muda; a exibição traduz pelo
    /// trio (nome, hardware, tipo) — DisplayNameFor — porque o mesmo
    /// nome cru significa coisas diferentes conforme a peça e a
    /// grandeza ("GPU Core" é temperatura, frequência ou uso; "Memory"
    /// é a RAM ou a memória virtual). Fora do mapa, mostra como veio:
    /// nome de produto e sensor desconhecido não ganham tradução
    /// inventada.</summary>
    public string DisplayName => InstanceOrdinal > 0
        ? DisplayNameFor(Name, Hardware, Type) + " " + InstanceOrdinal
        : DisplayNameFor(Name, Hardware, Type);

    /// <summary>Ordinal de instância entre sensores gêmeos (mesmo
    /// hardware, tipo e nome cru): 0 = sem gêmeo, nome puro. O
    /// LibreHardwareMonitor enumera sensores de carga D3D distintos
    /// com o nome idêntico ("D3D Video Encode" ×5 na RX 570 do
    /// rodízio de 2026-12-23, defeito 3) — sem o ordinal, a grade
    /// mostrava cartões idênticos lado a lado e não havia como
    /// saber qual motor era qual. Quem atribui é
    /// ApplyInstanceOrdinals, chamado pelo SensorMonitor a cada
    /// lote aplicado; a leitura não é escondida nem fundida.</summary>
    public int InstanceOrdinal { get; private set; }

    internal void SetInstanceOrdinal(int ordinal)
    {
        if (InstanceOrdinal == ordinal) return;
        InstanceOrdinal = ordinal;
        PropertyChanged?.Invoke(this,
            new PropertyChangedEventArgs(nameof(DisplayName)));
    }

    /// <summary>Atribui os ordinais de instância do conjunto de
    /// linhas: agrupa por (hardware, tipo, nome cru); grupo com
    /// mais de uma linha ordena pelo índice final do Identifier
    /// (o índice real do sensor no hardware, ex.: "/load/9") e
    /// numera 1, 2, 3...; grupo de uma linha só fica em 0.
    /// Determinístico para o mesmo conjunto — reaplicar a cada
    /// lote não embaralha os nomes.</summary>
    internal static void ApplyInstanceOrdinals(
        IEnumerable<SensorRow> rows)
    {
        foreach (var group in rows.GroupBy(
            r => (r.Hardware, r.Type, r.Name)))
        {
            var ordered = group
                .OrderBy(r => TrailingIndex(r.Id) ?? int.MaxValue)
                .ThenBy(r => r.Id, StringComparer.Ordinal)
                .ToList();
            for (int i = 0; i < ordered.Count; i++)
                ordered[i].SetInstanceOrdinal(
                    ordered.Count > 1 ? i + 1 : 0);
        }
    }

    /// <summary>Índice final do identificador do sensor
    /// ("/amdgpu/0/load/9" → 9); null quando o trecho final não
    /// é número — aí a ordem cai para o identificador inteiro.</summary>
    private static int? TrailingIndex(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        int slash = id.LastIndexOf('/');
        string tail = slash >= 0 ? id[(slash + 1)..] : id;
        return int.TryParse(tail, out int n) ? n : null;
    }

    /// <summary>Nome de exibição do hardware (título do grupo): só os
    /// grupos de memória do LibreHardwareMonitor ganham nome próprio
    /// ("Memory"/"Total Memory" são a RAM física; "Virtual Memory", a
    /// soma RAM + arquivo de paginação); nome de produto passa como
    /// veio, porque é a identificação da peça.</summary>
    public string HardwareDisplayName => HardwareDisplayNameFor(Hardware);

    /// <summary>Subtítulo curto do cartão (linha de detalhe): só a
    /// família de memória tem — é a explicação que desambigua RAM de
    /// memória virtual sem depender do título do grupo. Fora da
    /// família, null e a linha fica reservada e vazia.</summary>
    public string? Detail => DetailFor(Name, Hardware, Type);

    internal static string HardwareDisplayNameFor(string? hardware)
    {
        if (string.IsNullOrWhiteSpace(hardware)) return "Hardware";
        string trimmed = hardware.Trim();
        // Módulos de memória chegam do LibreHardwareMonitor como
        // "Fabricante - (#N)" — e "- (#N)" quando o fabricante não
        // foi lido (segundo pente nas capturas da revalidação de
        // 2026-12-24: o grupo aparecia como "- (#1)", um traço solto
        // por título). O título do grupo sai com o ordinal como
        // sufixo limpo ("Kingston (#0)"); módulo sem fabricante
        // ganha o nome honesto da categoria, nunca o traço.
        var module = System.Text.RegularExpressions.Regex.Match(
            trimmed, @"^(?<fab>.*?) ?- ?\(#(?<idx>\d+)\)$");
        if (module.Success)
        {
            string fab = module.Groups["fab"].Value.Trim();
            string idx = module.Groups["idx"].Value;
            return fab.Length > 0
                ? $"{fab} (#{idx})"
                : $"Módulo de memória (#{idx})";
        }
        return trimmed switch
        {
            // No LibreHardwareMonitor 0.9.6 o hardware da memória
            // física se chama "Total Memory" (nas versões antigas,
            // "Memory"): os dois são a RAM instalada — é o grupo que
            // o mockup aprovado chama de "Memória RAM".
            "Memory" or "Total Memory" => "Memória RAM",
            "Virtual Memory" => "Memória virtual",
            string h => h
        };
    }

    private static bool IsRamFamily(string hardware) =>
        hardware is "Memory" or "Total Memory";

    private static bool IsVirtualFamily(string hardware) =>
        hardware is "Virtual Memory";

    internal static string? DetailFor(string? name, string? hardware, SensorType type)
    {
        string n = name?.Trim() ?? "";
        string hw = hardware?.Trim() ?? "";
        if (IsRamFamily(hw))
            return n switch
            {
                "Memory" when type == SensorType.Load => "da memória física instalada",
                "Memory Used" => "memória física ocupada agora",
                "Memory Available" => "memória física livre para uso imediato",
                _ => null
            };
        if (IsVirtualFamily(hw))
            return n switch
            {
                "Memory" when type == SensorType.Load => "arquivo de paginação + RAM, somados",
                "Memory Used" => "soma do que está na RAM e no arquivo de paginação",
                "Memory Available" => "quanto ainda cabe na soma RAM + paginação",
                _ => null
            };
        return null;
    }

    internal static string DisplayNameFor(string? name, string? hardware, SensorType type)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Sensor";
        string n = name.Trim();
        string hw = hardware?.Trim() ?? "";

        // Família de memória: o nome cru é o mesmo nas duas peças
        // ("Memory", "Memory Used", "Memory Available") — quem
        // desambigua é o hardware, senão a página mostra dois cartões
        // "Memória usada" com valores diferentes lado a lado.
        if (IsRamFamily(hw))
        {
            string? ram = n switch
            {
                "Memory" when type == SensorType.Load => "Uso da RAM",
                "Memory Used" => "Memória RAM usada",
                "Memory Available" => "Memória RAM disponível",
                _ => null
            };
            if (ram != null) return ram;
        }
        if (IsVirtualFamily(hw))
        {
            string? virt = n switch
            {
                "Memory" when type == SensorType.Load => "Uso da memória virtual",
                "Memory Used" => "Memória virtual usada",
                "Memory Available" => "Memória virtual disponível",
                _ => null
            };
            if (virt != null) return virt;
        }

        var core = System.Text.RegularExpressions.Regex.Match(n, @"^Core #(\d+)$");
        if (core.Success)
            return type == SensorType.Clock
                ? $"Frequência do núcleo {core.Groups[1].Value}"
                : $"Núcleo {core.Groups[1].Value}";
        // Carga por núcleo vem como "CPU Core #3": é o uso do mesmo
        // núcleo do clock ("Core #3"), não pode aparecer em inglês.
        var cpuCore = System.Text.RegularExpressions.Regex.Match(n, @"^CPU Core #(\d+)$");
        if (cpuCore.Success)
            return type == SensorType.Load
                ? $"Uso do núcleo {cpuCore.Groups[1].Value}"
                : $"Núcleo {cpuCore.Groups[1].Value}";
        var pCore = System.Text.RegularExpressions.Regex.Match(n, @"^P-Core #(\d+)$");
        if (pCore.Success) return $"Núcleo de desempenho {pCore.Groups[1].Value}";
        var eCore = System.Text.RegularExpressions.Regex.Match(n, @"^E-Core #(\d+)$");
        if (eCore.Success) return $"Núcleo de eficiência {eCore.Groups[1].Value}";
        var fan = System.Text.RegularExpressions.Regex.Match(n, @"^Fan #(\d+)$");
        if (fan.Success) return $"Ventoinha {fan.Groups[1].Value}";
        var fanPlain = System.Text.RegularExpressions.Regex.Match(n, @"^Fan (\d+)$");
        if (fanPlain.Success) return $"Ventoinha {fanPlain.Groups[1].Value}";
        var tempNum = System.Text.RegularExpressions.Regex.Match(n, @"^Temperature #(\d+)$");
        if (tempNum.Success) return $"Temperatura {tempNum.Groups[1].Value}";
        var voltNum = System.Text.RegularExpressions.Regex.Match(n, @"^Voltage #(\d+)$");
        if (voltNum.Success) return $"Tensão {voltNum.Groups[1].Value}";
        // Prefixo de barramento do SMU (AMD) e sufixo de trilho de
        // tensão são detalhe de engenharia, não nome para a tela.
        if (n.StartsWith("SMU ", StringComparison.Ordinal)) n = n[4..];
        const string svi2 = " (SVI2 TFN)";
        if (n.EndsWith(svi2, StringComparison.Ordinal)) n = n[..^svi2.Length];
        return (n, type) switch
        {
            ("CPU Total", _) => "Uso total da CPU",
            ("CPU Package", SensorType.Temperature) => "Temperatura do pacote da CPU",
            ("CPU Package", SensorType.Power) => "Consumo do pacote da CPU",
            ("CPU Package", _) => "Pacote da CPU",
            ("Core (Tctl/Tdie)", _) => "Temperatura da CPU (Tctl/Tdie)",
            ("Bus Speed", _) => "Frequência do barramento",
            ("GPU Core", SensorType.Temperature) => "Temperatura da GPU",
            ("GPU Core", SensorType.Clock) => "Frequência da GPU",
            ("GPU Core", SensorType.Load) => "Uso da GPU",
            ("GPU Core", _) => "Núcleo da GPU",
            ("GPU Package", SensorType.Power) => "Consumo total da placa",
            ("GPU Package", _) => "Pacote da placa de vídeo",
            ("GPU Power", _) => "Consumo da GPU",
            ("GPU Hot Spot", _) => "Ponto mais quente da GPU",
            ("GPU Memory", SensorType.Temperature) => "Temperatura da memória da GPU",
            ("GPU Memory", SensorType.Clock) => "Frequência da memória da GPU",
            ("GPU Memory", SensorType.Load) => "Uso da memória de vídeo",
            ("GPU Memory", SensorType.Data) => "Uso da memória de vídeo",
            ("GPU Memory", _) => "Memória da GPU",
            ("GPU Memory Used", _) => "Memória de vídeo usada",
            ("GPU Memory Total", _) => "Memória de vídeo total",
            ("GPU Fan", SensorType.Control) => "Ventoinha da GPU (controle)",
            ("GPU Fan", _) => "Ventoinha da GPU",
            ("D3D Dedicated Memory Used", _) => "Memória de vídeo dedicada em uso",
            ("D3D Dedicated Memory Free", _) => "Memória de vídeo dedicada livre",
            ("D3D Shared Memory Used", _) => "Memória compartilhada em uso",
            ("D3D Shared Memory Total", _) => "Memória compartilhada total",
            ("Fullscreen FPS", _) => "FPS em tela cheia",
            ("CPU VCore", _) => "Tensão do núcleo da CPU",
            ("Memory", SensorType.Load) => "Uso da memória",
            ("Memory Used", _) => "Memória usada",
            ("Memory Available", _) => "Memória disponível",
            ("Network Utilization", _) => "Uso da rede",
            ("Data Uploaded", _) => "Dados enviados",
            ("Data Downloaded", _) => "Dados recebidos",
            ("Upload Speed", _) => "Velocidade de envio",
            ("Download Speed", _) => "Velocidade de recebimento",
            ("Temperature", _) => "Temperatura",
            ("Used Space", _) => "Espaço usado",
            ("Total Activity", _) => "Atividade total",
            ("Read Activity", _) => "Atividade de leitura",
            ("Write Activity", _) => "Atividade de escrita",
            ("Read Rate", _) => "Taxa de leitura",
            ("Write Rate", _) => "Taxa de escrita",
            _ => n
        };
    }
    public SensorType Type { get; init; }
    public HardwareType HardwareType { get; init; }

    private float? _value, _min, _max;
    public float? RawValue => _value;

    /// <summary>Carimbo monotônico da última visita no Refresh
    /// (0 = nunca visitada). Linha que some da enumeração ou cujo
    /// hardware para de atualizar fica velha em vez de viva para sempre.</summary>
    public long LastSeenTimestamp { get; private set; }

    /// <summary>Leitura ainda fresca neste instante monotônico?</summary>
    internal bool IsFresh(long nowTimestamp) =>
        SensorFreshness.IsFresh(LastSeenTimestamp, nowTimestamp, HardwareType);

    /// <summary>Ordem de exibição por tipo (clocks e temperaturas primeiro, como no GPU-Z).</summary>
    public int Order => Type switch
    {
        SensorType.Clock => 0, SensorType.Temperature => 1, SensorType.Load => 2, SensorType.Fan => 3,
        SensorType.Control => 4, SensorType.Power => 5, SensorType.Voltage => 6, SensorType.Current => 7,
        SensorType.SmallData => 8, SensorType.Data => 9, SensorType.Throughput => 10, _ => 11
    };
    public string Value => Format(_value);
    public string Min => Format(_min);
    public string Max => Format(_max);

    /// <summary>Faixa mín./máx. no formato compacto do rodapé do
    /// cartão (FormatRange): é a forma que a página exibe; Min/Max
    /// seguem no formato cheio para os demais consumidores.</summary>
    public string MinText => _min is { } v ? FormatRange(v, Type) : "—";
    public string MaxText => _max is { } v ? FormatRange(v, Type) : "—";

    /// <summary>Formato compacto da faixa mín./máx.: os dados sobem de
    /// unidade pela régua binária da casa (ByteSize) — "7238,1 MB"
    /// vira "7,1 GB" — e os demais tipos ficam em no máximo 1 casa
    /// decimal (clock e ventoinha inteiros; tensão e corrente mantêm o
    /// formato do valor principal). O valor principal (Format) não
    /// muda.</summary>
    internal static string FormatRange(float v, SensorType type) => type switch
    {
        SensorType.Data => ByteSize.Binary((long)(v * 1073741824.0)),
        SensorType.SmallData => ByteSize.Binary((long)(v * 1048576.0)),
        SensorType.Throughput => ByteSize.Binary((long)v) + "/s",
        SensorType.Clock or SensorType.Fan => $"{v:0}",
        SensorType.Voltage or SensorType.Current => $"{v:0.###}",
        _ => $"{v:0.#}"
    };

    public void Update(float? value, float? min, float? max) =>
        Update(value, min, max, Stopwatch.GetTimestamp());

    public void Update(float? value, float? min, float? max, long nowTimestamp)
    {
        LastSeenTimestamp = nowTimestamp;
        // Leitura não finita ou implausível vira "sem leitura", nunca
        // "NaN °C" nem sentinela de placa-mãe (255 °C) exibida/decidida
        // como medição: temperatura acima de 130 (mesmo teto dos
        // alertas térmicos e do disco), percentual fora de 0-100 e
        // ventoinha negativa são sensor divergente. Limpar aqui, e não
        // só no Format, protege também RawValue (gargalo, histórico).
        float? Clean(float? v) => CleanValue(Type, v);
        // Só notifica o que mudou no texto exibido (O-3): o Refresh
        // roda a cada segundo e a maioria das linhas repete o mesmo
        // valor formatado (ex.: clock 2790,4 -> 2790 MHz); notificar
        // sem mudança fazia a grade reavaliar centenas de bindings
        // por segundo à toa. O frescor não depende da notificação:
        // LastSeenTimestamp já foi atualizado acima, em campo próprio.
        string oldValue = Value, oldMin = Min, oldMax = Max;
        _value = Clean(value); _min = Clean(min); _max = Clean(max);
        if (Value != oldValue)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        if (Min != oldMin)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Min)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MinText)));
        }
        if (Max != oldMax)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Max)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MaxText)));
        }
    }

    /// <summary>Limpeza pura compartilhada (extraída de Update):
    /// a coleta em segundo plano usa a mesma régua para a impressão
    /// digital do grupo, sem duplicar a tabela de faixas.</summary>
    internal static float? CleanValue(SensorType type, float? v) => CleanImpl(type, v);

    private static float? CleanImpl(SensorType type, float? v)
        {
            if (v is not { } f || !float.IsFinite(f)) return null;
            // Faixas generosas alinhadas às réguas já usadas no app
            // (clock NVML/LHM até 100 GHz, consumo até 2 kW): fora delas
            // é sentinela/divergência, não medição — inclusive negativo
            // de temperatura/dados/taxa e gigante de clock/ventoinha,
            // que antes passavam e contaminavam gargalo e médias.
            // Tensão/corrente aceitam trilho negativo legítimo, mas com
            // teto generoso: sentinela gigante não é medição.
            return type switch
            {
                SensorType.Temperature => f is > 0 and <= 130 ? f : null,
                SensorType.Load or SensorType.Control
                    or SensorType.Level or SensorType.Humidity =>
                    f is >= 0 and <= 100 ? f : null,
                SensorType.Clock => f is > 0 and <= 100_000 ? f : null,
                SensorType.Power => f is > 0 and <= 2_000 ? f : null,
                SensorType.Fan => f is >= 0 and <= 30_000 ? f : null,
                // Dados em GB / MB: tetos muito acima de qualquer PC
                // doméstico (1 PB / ~10 TB em MB) só cortam sentinela.
                SensorType.Data => f is >= 0 and <= 1_000_000 ? f : null,
                SensorType.SmallData => f is >= 0 and <= 10_000_000 ? f : null,
                // Taxa em B/s: 1 TB/s está ordens acima de disco/rede reais.
                SensorType.Throughput => f is >= 0 and <= 1_000_000_000_000f ? f : null,
                SensorType.Frequency => f is >= 0 and <= 1_000_000_000 ? f : null,
                SensorType.Flow => f is >= 0 and <= 10_000 ? f : null,
                SensorType.Energy => f is >= 0 and <= 1_000_000_000 ? f : null,
                SensorType.Voltage => f is >= -100 and <= 100 ? f : null,
                SensorType.Current => f is >= -1_000 and <= 1_000 ? f : null,
                // Tipos restantes do LibreHardwareMonitor, com a
                // faixa fisica generosa de cada grandeza: fator e
                // adimensional pequeno, tempo e duracao em segundos,
                // ruido em dB de ambiente/equipamento e
                // condutividade de sensor de agua.
                SensorType.Factor => f is >= 0 and <= 10_000 ? f : null,
                SensorType.TimeSpan => f is >= 0 and <= 1_000_000_000 ? f : null,
                SensorType.Noise => f is >= 0 and <= 300 ? f : null,
                SensorType.Conductivity => f is >= 0 and <= 1_000_000 ? f : null,
                // Tipo futuro: teto absoluto generoso so corta a
                // sentinela gigante (perto do limite do float);
                // leitura comum de tipo novo nao e descartada.
                _ => f is >= -1_000_000_000_000f
                    and <= 1_000_000_000_000f ? f : null,
            };
        }

    private string Format(float? v)
    {
        if (v == null || !float.IsFinite(v.Value)) return "—";
        // Temperatura/clock/consumo em 0 é sensor sem leitura (ex.: CPU sem
        // administrador), não medição. Carga/ventoinha/controle em 0 é real.
        if (v.Value <= 0 && Type is SensorType.Temperature or SensorType.Clock or SensorType.Power)
            return "—";
        return Type switch
        {
            SensorType.Temperature => $"{v:0.#} °C",
            SensorType.Load or SensorType.Control or SensorType.Level or SensorType.Humidity => $"{v:0.#}%",
            SensorType.Clock => $"{v:0} MHz",
            SensorType.Power => $"{v:0.#} W",
            SensorType.Voltage => $"{v:0.###} V",
            SensorType.Current => $"{v:0.###} A",
            SensorType.Fan => $"{v:0} RPM",
            SensorType.Flow => $"{v:0.#} L/h",
            SensorType.Frequency => $"{v:0.#} Hz",
            SensorType.Data => $"{v:0.##} GB",
            SensorType.SmallData => $"{v:0.#} MB",
            SensorType.Throughput => $"{v / 1048576f:0.##} MB/s",
            SensorType.Energy => $"{v:0.#} mWh",
            _ => $"{v:0.##}"
        };
    }

    public static string CategoryName(SensorType t) => t switch
    {
        SensorType.Temperature => "Temperatura",
        SensorType.Load => "Carga",
        SensorType.Clock => "Frequência",
        SensorType.Power => "Consumo",
        SensorType.Voltage => "Tensão",
        SensorType.Current => "Corrente",
        SensorType.Fan => "Ventoinhas",
        SensorType.Control => "Controle",
        SensorType.Level => "Nível",
        SensorType.Data or SensorType.SmallData => "Dados",
        SensorType.Throughput => "Taxa",
        SensorType.Frequency => "Frequência",
        SensorType.Energy => "Energia",
        SensorType.Flow => "Fluxo",
        SensorType.Humidity => "Umidade",
        SensorType.Factor => "Fator",
        SensorType.TimeSpan => "Tempo",
        SensorType.Noise => "Ruído",
        SensorType.Conductivity => "Condutividade",
        // Tipo futuro/desconhecido nunca vaza o nome em inglês do enum.
        _ => "Outros"
    };

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>Contagem do cabeçalho do grupo de sensores: "1 sensor" /
/// "N sensores", a partir do ItemCount do grupo da vista.</summary>
public sealed class SensorGroupCountConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter,
        System.Globalization.CultureInfo culture) =>
        value is int n ? (n == 1 ? "1 sensor" : $"{n} sensores") : "";

    public object ConvertBack(object value, Type targetType, object parameter,
        System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}


