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
    /// chave interna dos seletores e não muda; a exibição traduz os nomes
    /// mais comuns (DisplayNameFor). Fora do mapa, mostra como veio.</summary>
    public string DisplayName => DisplayNameFor(Name);

    internal static string DisplayNameFor(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        string n = name.Trim();
        var core = System.Text.RegularExpressions.Regex.Match(n, @"^Core #(\d+)$");
        if (core.Success) return $"Núcleo {core.Groups[1].Value}";
        // Carga por núcleo vem como "CPU Core #3": mesmo núcleo do clock
        // ("Core #3" -> "Núcleo 3"), não pode aparecer em inglês ao lado.
        var cpuCore = System.Text.RegularExpressions.Regex.Match(n, @"^CPU Core #(\d+)$");
        if (cpuCore.Success) return $"Núcleo {cpuCore.Groups[1].Value}";
        var pCore = System.Text.RegularExpressions.Regex.Match(n, @"^P-Core #(\d+)$");
        if (pCore.Success) return $"Núcleo de desempenho {pCore.Groups[1].Value}";
        var eCore = System.Text.RegularExpressions.Regex.Match(n, @"^E-Core #(\d+)$");
        if (eCore.Success) return $"Núcleo de eficiência {eCore.Groups[1].Value}";
        var fan = System.Text.RegularExpressions.Regex.Match(n, @"^Fan #(\d+)$");
        if (fan.Success) return $"Ventoinha {fan.Groups[1].Value}";
        return n switch
        {
            "CPU Package" => "Pacote da CPU",
            "CPU Total" => "CPU (total)",
            "GPU Hot Spot" => "Ponto mais quente da GPU",
            "GPU Fan" => "Ventoinha da GPU",
            "GPU Core" => "Núcleo da GPU",
            "GPU Memory" => "Memória da GPU",
            "GPU Memory Used" => "Memória da GPU usada",
            "GPU Memory Total" => "Memória total da GPU",
            "Memory Used" => "Memória usada",
            "Memory Available" => "Memória disponível",
            "Bus Speed" => "Clock do barramento",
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
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Min)));
        if (Max != oldMax)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Max)));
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
            SensorType.Load or SensorType.Control or SensorType.Level or SensorType.Humidity => $"{v:0.#} %",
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
        SensorType.Clock => "Clock",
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


