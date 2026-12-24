using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Matemática pura do gráfico do painel e dos anéis concêntricos: escala,
/// coordenadas, rótulos de tempo, variação no período e fim do arco.
/// Sem UI: a janela só desenha com os números retornados. Valores não
/// finitos de sensor são ignorados na escala e caem na base do gráfico.
/// </summary>
internal static class DashChartMath
{
    /// <summary>Escala vertical do gráfico.</summary>
    internal readonly record struct Scale(double YMin, double YMax);

    /// <summary>Unidade exibida da métrica ("temp" é o padrão).</summary>
    internal static string Unit(string? metric) => metric switch
    {
        "load" => "%",
        "power" => " W",
        _ => " °C",
    };

    /// <summary>Nome exibido da métrica ("temp" é o padrão).</summary>
    internal static string Name(string? metric) => metric switch
    {
        "load" => "CARGA",
        "power" => "CONSUMO",
        _ => "TEMPERATURA",
    };

    /// <summary>
    /// Escala por métrica: temperatura de 20 até pelo menos 90 (ou maior
    /// leitura + 5), carga fixa 0–100, consumo até pelo menos 50 W (ou
    /// maior leitura × 1,2).
    /// </summary>
    internal static Scale ScaleFor(string? metric, IReadOnlyList<double> values)
    {
        double? max = values.Where(double.IsFinite).Select(v => (double?)v).Max();
        return metric switch
        {
            "load" => new Scale(0, 100),
            "power" => new Scale(0, Math.Max(50, max is double p ? p * 1.2 : 50)),
            _ => new Scale(20, Math.Max(90, max is double t ? t + 5 : 90)),
        };
    }

    /// <summary>
    /// X da amostra i. Janela parcial (menos amostras que a faixa):
    /// o passo usa as amostras PRESENTES — a série ocupa a largura
    /// toda em vez de um fiapo à direita com o resto do gráfico
    /// vazio (rodízio defeito 10). Os rótulos de tempo acompanham
    /// o tempo real coberto (quem desenha passa o span real ao
    /// TimeLabels), então o eixo não finge mais passado do que há.
    /// A amostra mais recente fica sempre na borda direita.
    /// </summary>
    internal static double X(int index, int count, int range, double left, double plotWidth)
    {
        int span = Math.Max(1, Math.Min(range, count) - 1);
        double step = plotWidth / span;
        return left + step * index;
    }

    /// <summary>Y de um valor, limitado à escala; não finito cai na base.</summary>
    internal static double Y(double value, Scale scale, double top, double plotHeight)
    {
        // Escala degenerada (YMax <= YMin, ou nao finita): sem faixa
        // nao ha posicao; cai na base como valor nao finito, nunca
        // coordenada NaN/infinita (0/0) para o desenho.
        if (!double.IsFinite(scale.YMin) || !double.IsFinite(scale.YMax)
            || scale.YMax <= scale.YMin)
            return top + plotHeight;
        double v = double.IsFinite(value) ? Math.Clamp(value, scale.YMin, scale.YMax) : scale.YMin;
        return top + plotHeight * (1 - (v - scale.YMin) / (scale.YMax - scale.YMin));
    }

    /// <summary>Valor da linha de grade k (0, 1 ou 2): base, meio e topo.</summary>
    internal static double GridValue(Scale scale, int k) =>
        scale.YMin + (scale.YMax - scale.YMin) * k / 2;

    /// <summary>Valor da linha de grade k (0..3) na grade de 4 linhas: base, terços e topo.</summary>
    internal static double GridValue4(Scale scale, int k) =>
        scale.YMin + (scale.YMax - scale.YMin) * k / 3;

    /// <summary>Ponto do gráfico já projetado (coordenadas de desenho).</summary>
    internal readonly record struct ChartPoint(double X, double Y);

    /// <summary>Segmento cúbico de Bézier: dois pontos de controle e o ponto final.</summary>
    internal readonly record struct CubicSegment(ChartPoint C1, ChartPoint C2, ChartPoint End);

    /// <summary>
    /// Suavização Catmull-Rom → Bézier cúbica dos pontos de uma
    /// série: um segmento por par de pontos vizinhos, passando
    /// por TODOS os pontos originais (extremos preservados).
    /// O Catmull-Rom puro NÃO fica dentro do envelope do
    /// segmento (o controle é combinação com coeficiente
    /// negativo: em degrau ele sai do intervalo dos extremos),
    /// então o Y de cada ponto de controle é GRAMPEADO ao
    /// envelope dos extremos do PRÓPRIO segmento
    /// ([min(p1.Y, p2.Y), max(p1.Y, p2.Y)]): com os controles
    /// dentro, a curva de Bézier — que vive no fecho convexo
    /// dos seus 4 pontos — também fica dentro do envelope do
    /// segmento em Y: a suavização não inventa pico nem vale
    /// além das leituras daquele trecho. Menos de 2 pontos não
    /// gera segmento; as pontas usam o próprio extremo como
    /// vizinho virtual.
    /// </summary>
    internal static IReadOnlyList<CubicSegment> SmoothSegments(IReadOnlyList<ChartPoint> points)
    {
        var segments = new List<CubicSegment>();
        if (points.Count < 2) return segments;
        ChartPoint At(int i) => points[Math.Clamp(i, 0, points.Count - 1)];
        for (int i = 0; i < points.Count - 1; i++)
        {
            ChartPoint p0 = At(i - 1), p1 = At(i), p2 = At(i + 1), p3 = At(i + 2);
            double lo = Math.Min(p1.Y, p2.Y), hi = Math.Max(p1.Y, p2.Y);
            var c1 = new ChartPoint(
                p1.X + (p2.X - p0.X) / 6,
                Math.Clamp(p1.Y + (p2.Y - p0.Y) / 6, lo, hi));
            var c2 = new ChartPoint(
                p2.X - (p3.X - p1.X) / 6,
                Math.Clamp(p2.Y - (p3.Y - p1.Y) / 6, lo, hi));
            segments.Add(new CubicSegment(c1, c2, p2));
        }
        return segments;
    }

    /// <summary>Rótulos do eixo de tempo: início, meio e "agora".</summary>
    internal static string[] TimeLabels(int range) => new[]
    {
        range >= 60 ? $"-{range / 60} min" : $"-{range} s",
        range >= 120 ? $"-{range / 120} min" : $"-{range / 2} s",
        "agora",
    };

    /// <summary>
    /// Variação da CPU no período ("+3,5 °C em 5 min") ou o estado da coleta
    /// quando ainda não há leitura comparável.
    /// </summary>
    internal static string DeltaText(float? current, float? first, string? metric,
                                     int spanSeconds, CultureInfo culture)
    {
        if (current is float a && first is float b
            && float.IsFinite(a) && float.IsFinite(b))
        {
            string delta = FiniteText.SignedDelta(a - b, 1, "0.#", culture);
            int span = Math.Max(0, spanSeconds);
            string period = span >= 60 ? $"{(span + 30) / 60} min" : $"{span} s";
            return $"{delta}{Unit(metric)} em {period}";
        }
        return current == null && metric != "load"
            ? "sem leitura da CPU (veja o aviso no menu)"
            : "coletando…";
    }

    /// <summary>Fração de uso 0..1 a partir de usado/total; total inválido rende 0.</summary>
    internal static double UsageFraction(double used, double total) =>
        double.IsFinite(used) && double.IsFinite(total) && total > 0
            ? Math.Clamp(used / total, 0, 1)
            : 0;

    /// <summary>
    /// Ponto final e arco maior do anel de uso (começa no topo, sentido
    /// horário). Fração até 0,1% não desenha arco; 100% para em 99,99%
    /// para o arco não fechar sobre si mesmo.
    /// </summary>
    internal static (double EndX, double EndY, bool LargeArc)? RingArcEnd(
        double frac, double cx, double cy, double r)
    {
        if (!double.IsFinite(frac)) return null;
        frac = Math.Clamp(frac, 0, 0.9999);
        if (frac <= 0.001) return null;
        double a = frac * 2 * Math.PI;
        return (cx + r * Math.Sin(a), cy - r * Math.Cos(a), frac > 0.5);
    }

    /// <summary>Cabeçalho do gráfico: rótulo, valor atual da CPU/GPU e variação.</summary>
    internal sealed record ChartHeader(string Label, string CpuValue,
        string GpuValue, string Delta, string Note);

    /// <summary>
    /// Período mínimo (em segundos, 1 amostra/s) de leituras válidas
    /// consecutivas para a variação do cabeçalho existir: abaixo
    /// disso o que há é o transitório de entrada da leitura, não
    /// tendência (rodízio defeito 10).
    /// </summary>
    internal const int MinDeltaSpanSeconds = 30;

    /// <summary>
    /// Cabeçalho a partir das séries já projetadas na métrica: valor atual
    /// é a última amostra; a variação compara com a primeira leitura da
    /// sequência final de leituras válidas consecutivas.
    /// </summary>
    internal static ChartHeader Header(IReadOnlyList<float?> cpu,
        IReadOnlyList<float?> gpu, string? metric, int range, CultureInfo culture)
    {
        string unit = Unit(metric);
        float? cNow = cpu.Count > 0 ? cpu[^1] : null;
        float? gNow = gpu.Count > 0 ? gpu[^1] : null;
        // Rodízio defeito 10: a variação só nasce da sequência final
        // de leituras válidas CONSECUTIVAS (a que termina na amostra
        // atual) e só com o período mínimo. A forma antiga comparava
        // com a primeira leitura válida da janela: quando a leitura
        // da CPU entrava (transição sem-leitura→leitura, ex.: logo
        // após a elevação), a leitura de entrada é transitória e a
        // comparação fabricava "-18 °C em 14 s" na captura do
        // Gabriel. Lacuna sem leitura no meio quebra a sequência:
        // leitura de antes da lacuna não serve de base. Sem base
        // válida, DeltaText recebe first nulo e o cabeçalho mostra
        // o estado de coleta, nunca uma variação fabricada.
        int runStart = cpu.Count;
        for (int i = cpu.Count - 1; i >= 0; i--)
        {
            if (cpu[i] is float v && float.IsFinite(v)) runStart = i;
            else break;
        }
        int runSpan = runStart < cpu.Count ? cpu.Count - 1 - runStart : 0;
        bool deltaOk = runSpan >= MinDeltaSpanSeconds;
        float? firstC = deltaOk ? cpu[runStart] : null;
        int span = deltaOk ? runSpan : 0;
        // C-5: sem nenhuma leitura válida, o cabeçalho explica o
        // estado em vez de só "—": nenhuma amostra ainda = coletando;
        // amostras existem mas todas sem leitura nesta métrica =
        // sem leitura (sensor indisponível/sem elevação).
        bool anyValid = cpu.Concat(gpu).Any(v => v is { } x && float.IsFinite(x));
        bool anySample = cpu.Count + gpu.Count > 0;
        string note = anyValid ? ""
            : anySample ? "Sem leitura nesta métrica por enquanto"
            : "Coletando leituras…";
        return new ChartHeader(
            $"CPU · {Name(metric)}",
            cNow is float cv && float.IsFinite(cv) ? $"{cv.ToString("0.#", culture)}{unit}" : "—",
            gNow is float gv && float.IsFinite(gv) ? $"{gv.ToString("0.#", culture)}{unit}" : "—",
            DeltaText(cNow, firstC, metric, span, culture), note);
    }

    /// <summary>Rótulo da grade: valor inteiro com a unidade sem espaço.</summary>
    internal static string GridLabel(double value, string? metric, CultureInfo culture) =>
        double.IsFinite(value)
            ? $"{value.ToString("0", culture)}{Unit(metric).Trim()}"
            : "—";

    /// <summary>
    /// Esquerda do rótulo de tempo k (0, 1 ou 2), centrado no ponto e
    /// limitado à área do gráfico.
    /// </summary>
    internal static double TimeLabelLeft(double left, double plotWidth, int k,
        double labelWidth, double width) =>
        Math.Clamp(left + plotWidth * k / 2 - labelWidth / 2, left, width - labelWidth);

    // BubblePos saiu junto com o balão do gráfico na refação
    // Mac da Visão geral (fatia PageDash): o valor atual mora
    // na legenda sob o gráfico — função removida de propósito,
    // sem código morto órfão.
}
