namespace ResetExplode;

/// <summary>Presença de um ponto de sensor da página My Home (preparação
/// My Home B, §5): a leitura existe e está fresca, sumiu por ora
/// (ausência temporária, regra composta D3), a peça não tem suporte de
/// leitura nesta máquina (ausência estrutural), a leitura falhou, ou a
/// área ainda está carregando. Ausência nunca vira zero nem número
/// congelado exibido como atual.</summary>
internal enum MyHomePointPresence
{
    Leitura,
    SemLeitura,
    SemSuporte,
    Erro,
    Carregando,
}

/// <summary>Saúde de um ponto, SOMENTE pelas réguas que já existem no
/// código (§3.3 da preparação): temperatura sustentada de
/// <see cref="ThermalAlertTracker"/> (CPU 95 °C/30 s, GPU 88 °C/30 s),
/// RAM sustentada de <see cref="ResourceAlertTracker"/> (92%/60 s,
/// rearme 85%), veredito de <see cref="DiskHealth"/>, bateria de
/// BatteryInfo/BatteryAlerts e ventoinha parada-devendo-girar de
/// FanAlerts/BoardFanAlertTracker. Uso % sozinho e gargalo de jogo
/// NUNCA colorem ponto. Quem alimenta este núcleo entrega o veredito
/// já decidido por essas réguas; o núcleo não inventa limiar novo.</summary>
internal enum MyHomePointHealth
{
    Normal,
    Atencao,
    Problema,
}

/// <summary>
/// Entrada de um ponto: o que a casca coletou de verdade pelos
/// seletores existentes. <paramref name="Exists"/> diz que a peça e o
/// sensor existem nesta máquina; <paramref name="StructuralAbsence"/>
/// marca a ausência estrutural (a peça é desenhada, sem ponto, com a
/// ausência dita em palavra na legenda); <paramref name="Fresh"/> é o
/// frescor de <see cref="SensorFreshness"/> (3 s grupos rápidos, 7 s
/// grupos lentos); <paramref name="MainText"/> é a leitura principal já
/// formatada pelo seletor real — nula quando não há leitura, nunca
/// estimada. Temperatura de RAM não existe neste contrato: a memória
/// só entra com o uso (%) de Optimizer.MemoryStatus().
/// </summary>
internal sealed record MyHomePointInput(
    bool Exists,
    bool StructuralAbsence,
    bool Loading,
    bool Error,
    bool Fresh,
    string? MainText,
    MyHomePointHealth Health,
    string? ErrorText);

/// <summary>Ventoinha lida de verdade: origem real (placa-mãe ou placa
/// de vídeo) e a entrada do ponto. O rótulo é numerado por origem —
/// a biblioteca NÃO garante a posição física de ventoinha da
/// placa-mãe, então nenhum rótulo diz "frontal", "traseira" ou
/// "do processador".</summary>
internal sealed record MyHomeFanInput(bool FromGpu, MyHomePointInput Input);

/// <summary>Retrato de leituras que a casca entrega ao núcleo, uma vez
/// por tick, só com a página visível. Campo nulo = a peça não tem
/// ponto neste formato/máquina (ex.: bateria em gabinete, rede sem
/// seletor curado, placa-mãe sem linha de temperatura em Rows).</summary>
internal sealed record MyHomeReadings(
    MyHomePointInput? Cpu,
    MyHomePointInput? Gpu,
    MyHomePointInput? Board,
    MyHomePointInput? Ram,
    MyHomePointInput? Disk,
    MyHomePointInput? Battery,
    MyHomePointInput? Network,
    IReadOnlyList<MyHomeFanInput> Fans);

/// <summary>Ponto resolvido da página: peça, seletor real que o
/// alimenta, caixa da peça na grade lógica 880×560 da arte
/// (MyHomeArt.xaml, transcrita dos SVGs oficiais) e fração da âncora
/// dentro da caixa (§4.2 de myhome-03: centro da peça, (0,50; 0,50) —
/// a âncora é nome + fração, nunca coordenada absoluta de tela).</summary>
internal sealed record MyHomePoint(
    string Key,
    string Name,
    string Selector,
    string? Target,
    double BoxX,
    double BoxY,
    double BoxWidth,
    double BoxHeight,
    double AnchorFractionX,
    double AnchorFractionY,
    MyHomePointPresence Presence,
    MyHomePointHealth Health,
    string? MainText,
    string StateText,
    string AccessibleName,
    int TabOrder)
{
    internal double AnchorX => BoxX + BoxWidth * AnchorFractionX;
    internal double AnchorY => BoxY + BoxHeight * AnchorFractionY;
}

/// <summary>Retrato completo que a página (MH-3) aplica: silhueta e
/// título do núcleo existente, pontos espaciais (vazios no formato
/// genérico — posição de ponto é afirmação espacial e sem formato ela
/// não existe), lista de leituras B8 (formato genérico, ou peça com
/// leitura sem lugar no formato escolhido) e as linhas de legenda que
/// declaram as ausências estruturais em palavra.</summary>
internal sealed record MyHomeViewState(
    MyHomeShape Shape,
    string Title,
    IReadOnlyList<MyHomePoint> Points,
    IReadOnlyList<MyHomePoint> ReadingList,
    IReadOnlyList<string> LegendLines,
    bool HasProblem);

/// <summary>
/// Núcleo puro da página My Home (versão B aprovada em 2026-12-19):
/// COMPÕE <see cref="MyHomePresentation"/> sem reescrevê-lo — silhueta,
/// título e as quatro peças-base (chaves, títulos e destinos) vêm dele.
/// Este núcleo acrescenta: o mapa ponto → seletor real (§3.1/§3.2 da
/// preparação), as caixas/âncoras das peças na grade da arte, a
/// composição presença × saúde dos pontos (§5, com a regra D3 da
/// ausência temporária) e os textos de estado em palavra.
///
/// Travas de honestidade, sem exceção:
/// - Fonte (PSU) NUNCA é ponto: o app não lê nem identifica a fonte;
///   ela é desenhada, sem ponto, e a legenda declara a ausência.
/// - RAM é uso (%) — temperatura de RAM não existe e não é inventada.
/// - Placa-mãe só ganha ponto se houver linha real de temperatura do
///   hardware Motherboard em Rows (não existe seletor dedicado).
/// - GPU integrada não herda o ponto da dedicada; notebook sem GPU
///   dedicada identificada não tem ponto de GPU.
/// - Rede só ganha ponto com seletor curado presente na entrada; o
///   veredito do teste sob demanda de rede nunca colore ponto.
/// - Tela é só identificação (§10.7 da preparação): não é ponto.
/// </summary>
internal static class MyHomePagePresentation
{
    // Seletores reais (§3.0/§3.1/§3.2) — reuso, nunca seletor paralelo.
    internal const string CpuSelector = "SensorMonitor.CpuTemperature";
    internal const string GpuSelector = "MainGpuSensorRules.Temp";
    internal const string BoardSelector = "SensorMonitor.Rows (Temperature, Motherboard)";
    internal const string RamSelector = "Optimizer.MemoryStatus()";
    internal const string DiskSelector = "DriveCard (uso) + DiskHealth.Read (sob demanda)";
    internal const string BatterySelector = "BatteryInfo.Read (WMI, sob demanda)";
    internal const string NetworkSelector = "NetAdapterInfo / SensorMonitor.Rows (Network, grupo lento)";
    internal const string BoardFanSelector = "SessionSensorSelection.BoardFans";
    internal const string GpuFanSelector = "SensorMonitor.Rows (Fan/Control, GPU)";

    internal const string NoReadingText = "sem leitura no momento";
    internal const string StructuralText = "Este computador não informa esta leitura.";
    internal const string PsuLegendText = "A fonte aparece no desenho, sem leitura de sensor.";

    // Caixas das peças na grade lógica 880×560, medidas da arte
    // reconstruída em 2026-12-23 (defeito 9 do rodízio): cada caixa
    // é o retângulo exato da peça na arte nova — a ventoinha da GPU
    // mora dentro da caixa da placa, o disco saiu da região da
    // fonte para a gaiola da frente-inferior e a placa-mãe é a
    // caixa-recipiente das peças montadas nela (CPU, RAM e GPU).
    private sealed record Box(double X, double Y, double W, double H);

    private static readonly Box GabineteCpu = new(188, 126, 118, 118);
    private static readonly Box GabineteGpu = new(132, 290, 412, 54);
    private static readonly Box GabineteBoard = new(120, 110, 436, 308);
    private static readonly Box GabineteRam = new(380, 118, 108, 134);
    private static readonly Box GabineteDisk = new(566, 420, 190, 66);
    private static readonly Box[] GabineteBoardFanBoxes =
        { new(666, 66, 104, 104), new(666, 186, 104, 104) };
    private static readonly Box GabineteGpuFanBox = new(164, 291, 52, 52);

    private static readonly Box NotebookCpu = new(268, 388, 54, 38);
    private static readonly Box NotebookGpu = new(344, 388, 64, 38);
    private static readonly Box NotebookRam = new(430, 392, 92, 30);
    private static readonly Box NotebookDisk = new(540, 390, 66, 34);
    private static readonly Box NotebookBattery = new(186, 458, 508, 26);
    private static readonly Box NotebookFanBox = new(206, 368, 70, 54);
    private static readonly Box NotebookNetwork = new(688, 458, 42, 26);

    internal static MyHomeViewState Build(NotebookKind kind, MyHomeReadings readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        MyHomeShape shape = MyHomePresentation.ShapeFor(kind);
        string title = MyHomePresentation.TitleFor(shape);

        // Composição com o núcleo existente: chaves, títulos e destinos
        // das quatro peças-base são os dele, sem duplicar regra.
        var baseParts = MyHomePresentation.BuildParts(null, null, null, null)
            .ToDictionary(p => p.Key, StringComparer.Ordinal);

        var points = new List<MyHomePoint>();
        var list = new List<MyHomePoint>();
        var legend = new List<string>();
        int tab = 0;

        void Add(string key, string name, string selector, string? target, Box? box,
            MyHomePointInput? input)
        {
            if (input is null || !input.Exists) return;
            if (input.StructuralAbsence)
            {
                legend.Add($"{name}: {StructuralText}");
                return;
            }
            var point = Resolve(key, name, selector, target,
                box ?? new Box(0, 0, 0, 0), input, tab);
            tab++;
            if (shape == MyHomeShape.Generico || box is null)
                list.Add(point);
            else
                points.Add(point);
        }

        if (shape == MyHomeShape.Gabinete)
        {
            Add("cpu", baseParts["cpu"].Title, CpuSelector, baseParts["cpu"].Target,
                GabineteCpu, readings.Cpu);
            Add("gpu", baseParts["gpu"].Title, GpuSelector, baseParts["gpu"].Target,
                GabineteGpu, readings.Gpu);
            // G3 condicional: sem linha real de temperatura da placa
            // em Rows, a entrada é nula e a ausência é dita na legenda.
            if (readings.Board is { Exists: true } board)
                Add("placa-mae", "Placa-mãe", BoardSelector, "PageSensors",
                    GabineteBoard, board);
            else
                legend.Add($"Placa-mãe: {StructuralText}");
            Add("ram", baseParts["ram"].Title, RamSelector, baseParts["ram"].Target,
                GabineteRam, readings.Ram);
            Add("disco", baseParts["disco"].Title, DiskSelector, baseParts["disco"].Target,
                GabineteDisk, readings.Disk);
            // G6: a fonte é desenhada SEM ponto, sempre (ver trava no
            // cabeçalho) — a legenda declara a ausência estrutural.
            legend.Add(PsuLegendText);
        }
        else if (shape == MyHomeShape.Notebook)
        {
            // N1 (tela) é só identificação: não é ponto (§10.7).
            Add("cpu", baseParts["cpu"].Title, CpuSelector, baseParts["cpu"].Target,
                NotebookCpu, readings.Cpu);
            Add("gpu", baseParts["gpu"].Title, GpuSelector, baseParts["gpu"].Target,
                NotebookGpu, readings.Gpu);
            Add("ram", baseParts["ram"].Title, RamSelector, baseParts["ram"].Target,
                NotebookRam, readings.Ram);
            Add("disco", baseParts["disco"].Title, DiskSelector, baseParts["disco"].Target,
                NotebookDisk, readings.Disk);
            Add("bateria", "Bateria", BatterySelector, "PageEnergy",
                NotebookBattery, readings.Battery);
            // N8 condicional: sem seletor curado na entrada (nulo),
            // o ponto de rede não entra.
            Add("rede", "Rede", NetworkSelector, "PageEnergy",
                NotebookNetwork, readings.Network);
        }
        else
        {
            // Genérico (§4.3): desenho declarado em texto, ZERO ponto
            // espacial; as leituras reais vão para a lista B8.
            Add("cpu", baseParts["cpu"].Title, CpuSelector, baseParts["cpu"].Target,
                null, readings.Cpu);
            Add("gpu", baseParts["gpu"].Title, GpuSelector, baseParts["gpu"].Target,
                null, readings.Gpu);
            Add("ram", baseParts["ram"].Title, RamSelector, baseParts["ram"].Target,
                null, readings.Ram);
            Add("disco", baseParts["disco"].Title, DiskSelector, baseParts["disco"].Target,
                null, readings.Disk);
            Add("bateria", "Bateria", BatterySelector, "PageEnergy",
                null, readings.Battery);
            Add("rede", "Rede", NetworkSelector, "PageEnergy",
                null, readings.Network);
        }

        // Ventoinhas: um ponto por ventoinha LIDA, rótulo numerado por
        // origem. Sem linha Fan, sem ponto naquela ventoinha.
        int boardFan = 0, gpuFan = 0;
        foreach (MyHomeFanInput fan in readings.Fans)
        {
            string key, name, selector;
            Box? box;
            if (fan.FromGpu)
            {
                gpuFan++;
                key = gpuFan == 1 ? "ventoinha-gpu" : $"ventoinha-gpu-{gpuFan}";
                name = "Ventoinha da placa de vídeo";
                selector = GpuFanSelector;
                box = gpuFan == 1
                    ? shape == MyHomeShape.Gabinete ? GabineteGpuFanBox
                        : shape == MyHomeShape.Notebook ? NotebookFanBox : null
                    : null;
            }
            else
            {
                boardFan++;
                key = $"ventoinha-placa-{boardFan}";
                name = $"Ventoinha {boardFan} da placa-mãe";
                selector = BoardFanSelector;
                box = shape == MyHomeShape.Gabinete && boardFan <= GabineteBoardFanBoxes.Length
                    ? GabineteBoardFanBoxes[boardFan - 1]
                    : shape == MyHomeShape.Notebook && boardFan == 1 ? NotebookFanBox : null;
            }
            if (box is null)
            {
                // Leitura real sem lugar neste formato: continua
                // acessível pela lista de leituras (§4.2), sem ponto
                // inventado.
                Add(key, name, selector, "PageSensors", null, fan.Input);
            }
            else
            {
                Add(key, name, selector, "PageSensors", box, fan.Input);
            }
        }

        bool hasProblem = points.Concat(list)
            .Any(p => p.Presence == MyHomePointPresence.Leitura
                && p.Health == MyHomePointHealth.Problema);
        return new MyHomeViewState(shape, title, points, list, legend, hasProblem);
    }

    /// <summary>Estado vazio de LEITURA da página (MF-ESTADOS-VAZIO-
    /// PADRAO, fatia My Home): a página está vazia quando NENHUM ponto
    /// — espacial ou da lista de leituras — tem leitura presente. O
    /// formato genérico já declara o formato em texto dentro do
    /// desenho; o que faltava era a frase para "nenhuma peça leu".
    /// Peça estruturalmente ausente vai para a legenda e não conta
    /// como leitura nem como vazio sozinha.</summary>
    internal static bool ShowMyHomeEmpty(MyHomeViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Points.Concat(state.ReadingList)
            .All(p => p.Presence != MyHomePointPresence.Leitura);
    }

    /// <summary>Texto do estado vazio de leitura: com algum ponto
    /// ainda carregando, a frase é a da espera; sem nada carregando
    /// (tudo sem leitura ou com erro), é a da abertura sem leitura —
    /// sem prometer número e sem esconder que os pontos vazios são
    /// clicáveis para ver o estado de cada peça.</summary>
    internal static string MyHomeEmptyText(MyHomeViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        bool loading = state.Points.Concat(state.ReadingList)
            .Any(p => p.Presence == MyHomePointPresence.Carregando);
        return loading
            ? "Lendo as peças deste computador. As leituras aparecem aqui assim que chegarem."
            : "Nenhuma leitura das peças nesta abertura. Os pontos vazios mostram onde a leitura falta; toque em um ponto para ver o estado de cada peça.";
    }

    /// <summary>Composição presença × saúde (§5.1/D3): carregando e
    /// erro têm precedência própria; expirado o frescor, a ausência
    /// temporária vira SemLeitura em palavra (nunca zero); a saúde só
    /// vale com leitura presente — sem leitura, o ponto não afirma
    /// problema nem "está tudo bem".</summary>
    private static MyHomePoint Resolve(string key, string name, string selector,
        string? target, Box box, MyHomePointInput input, int tabOrder)
    {
        MyHomePointPresence presence;
        MyHomePointHealth health = MyHomePointHealth.Normal;
        string stateText;
        if (input.Loading)
        {
            presence = MyHomePointPresence.Carregando;
            stateText = "carregando";
        }
        else if (input.Error)
        {
            presence = MyHomePointPresence.Erro;
            stateText = "não consegui ler agora";
        }
        else if (!input.Fresh || string.IsNullOrWhiteSpace(input.MainText))
        {
            presence = MyHomePointPresence.SemLeitura;
            stateText = NoReadingText;
        }
        else
        {
            presence = MyHomePointPresence.Leitura;
            health = input.Health;
            stateText = health switch
            {
                MyHomePointHealth.Problema => "com problema",
                MyHomePointHealth.Atencao => "em atenção",
                _ => "dentro do normal",
            };
        }

        string? mainText = presence == MyHomePointPresence.Leitura
            ? input.MainText!.Trim() : null;
        string accessible = mainText is null
            ? $"{name}, {stateText}"
            : $"{name}, {mainText}, {stateText}";
        return new MyHomePoint(key, name, selector, target,
            box.X, box.Y, box.W, box.H, 0.5, 0.5,
            presence, health, mainText, stateText, accessible, tabOrder);
    }
}
