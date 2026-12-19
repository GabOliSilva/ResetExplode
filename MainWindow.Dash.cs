using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Visão geral: painel de blocos com gráfico de área (CPU × GPU), desempenho, tabela de componentes, anéis de
/// memória/disco, eventos recentes e lista de verificação da saúde do PC.
/// </summary>
public partial class MainWindow
{
    public sealed record DashRingItem(Brush Swatch, string Label, string Value);

    // Coleção estável: ItemsSource é ligado uma vez e os valores
    // mudam no lugar (DashComponent notifica), sem destruir o foco
    // do botão de detalhes a cada segundo.
    private readonly System.Collections.ObjectModel.ObservableCollection<DashComponent>
        _dashComponents = new();

    private readonly record struct DashSample(float? CpuT, float? GpuT, float? CpuL, float? GpuL, float? CpuW, float? GpuW);

    private const int DashMax = 900; // 15 min a 1 amostra/s
    private readonly List<DashSample> _dash = new();
    private readonly List<DashEvent> _events = new();
    private List<DashCheck> _health = new();
    private DateTime _healthAt = DateTime.MinValue;
    private int _healthGen;

    // ---------------- coleta (a cada segundo, mesmo com a página fechada) ----------------

    private float? MainGpuLoad() =>
        MainGpuSensorRules.CoreLoad(_monitor.Rows, _gpus.Count > 0 ? _gpus[0].Name : null);

    private (float? Active, float? Max) CpuClockStats() => CpuClockMath.Stats(_monitor.Rows);

    private float? CpuClockAvg() => CpuClockStats().Active;

    private void CollectDashSample()
    {
        DashOverlayRules.AddBounded(_dash, new DashSample(
            _monitor.CpuTemperature, MainGpuTemp(), _monitor.CpuLoad,
            MainGpuLoad(), _monitor.CpuPower, MainGpuPower()), DashMax);
        if (PageDash.IsVisible) UpdateDashboard(full: false);
    }

    // ---------------- eventos recentes ----------------

    private void AddEvent(string icon, string title, string detail, string value)
    {
        DashOverlayRules.InsertBounded(_events,
            new DashEvent(icon, title, detail, value, DateTime.Now), 30);
        if (PageDash.IsVisible) ShowEvents();
    }

    private void ShowEvents()
    {
        var saved = BenchEventPresentation.Saved(
            _settings.BenchRuns, _settings.BenchRecords,
            System.Globalization.CultureInfo.CurrentCulture);
        var list = BenchEventPresentation.MergeTop(_events, saved);
        DashEvents.ItemsSource = list;
        DashEventsEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------------- atualização ----------------

    private void DashOption_Checked(object sender, RoutedEventArgs e) { if (DashChart != null) DrawDashChart(); }
    private void DashChart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawDashChart();
    private void DashBench_Click(object sender, RoutedEventArgs e) => NavBench.IsChecked = true;
    private void DashReport_Click(object sender, RoutedEventArgs e) => NavReport.IsChecked = true;
    private void DashOptimize_Click(object sender, RoutedEventArgs e) => NavOptimize.IsChecked = true;

    private void DashShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string page }) return;
        var nav = new RadioButton[] { NavGames, NavHistory, NavDisks }.FirstOrDefault(n => (string)n.Tag == page);
        if (nav != null) nav.IsChecked = true;
    }

    private void DashGo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string page }) return;
        var nav = new RadioButton[] { NavSensors, NavGpu, NavSystem, NavDisks }.FirstOrDefault(n => (string)n.Tag == page);
        if (nav != null) nav.IsChecked = true;
    }

    private void UpdateDashboard(bool full = true)
    {
        DrawDashChart();
        UpdateDashComponents();
        UpdateDashRings();
        if (full)
        {
            UpdateDashScores();
            ShowEvents();
            UpdateDashShortcuts();
        }
        if (DashOverlayRules.HealthDue(full, _healthAt, DateTime.Now))
            _ = UpdateDashHealthContidoAsync();
    }

    private static string F(float? v, string fmt, string unit) =>
        DashOverlayRules.FormatValue(v, fmt, unit,
            System.Globalization.CultureInfo.CurrentCulture);

    private void UpdateDashComponents()
    {
        var rows = new List<DashComponent>
        {
            new("", "Processador", GameCatalog.ShortCpuName(_cpuName),
                F(_monitor.CpuTemperature, "0", " °C"), F(_monitor.CpuLoad, "0", " %"), F(CpuClockAvg(), "0", " MHz"),
                F(_monitor.CpuPower, "0", " W"), "PageSensors"),
        };
        if (_gpus.Count == 0)
            rows.Add(new("", "Placa de vídeo", "Não identificada neste computador",
                         "—", "—", "—", "—", "PageGpu"));
        if (_gpus.Count > 0)
        {
            // C-2: clock pelo seletor compartilhado (NVML com
            // reserva no sensor "GPU Core"), como o overlay ja fazia;
            // NVML direto deixava AMD/Intel — a RX 570 de Gabriel —
            // com "—" para sempre na pagina inicial.
            uint? clk = MainGpuClock(Nvml.ClockGraphics, "GPU Core");
            rows.Add(new("", "Placa de vídeo", GameCatalog.ShortGpuName(_gpus[0].Name),
                         F(MainGpuTemp(), "0", " °C"), F(MainGpuLoad(), "0", " %"), clk is uint c ? $"{c} MHz" : "—",
                         F(MainGpuPower(), "0", " W"), "PageGpu"));
        }
        var (total, avail) = Optimizer.MemoryStatus();
        if (total > 0)
        {
            double used = total - avail;
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            rows.Add(new("\ue7f8", "Memória RAM", DashOverlayRules.RamModel(total, culture), "—",
                         DashOverlayRules.RamLoadText((long)used, total, culture), "—",
                         DashOverlayRules.RamUsedText((long)used, culture), "PageSystem"));
        }
        if (_drives.FirstOrDefault(d => (d.Letter.StartsWith('C') || d.Letter.StartsWith('c'))) is not { } c0)
            rows.Add(new("", "Disco", "Unidade C: não encontrada",
                         "—", "—", "—", "—", "PageDisks"));
        else
            rows.Add(new("", $"Disco {c0.Letter}", DashOverlayRules.DiskModel(c0.Disk, c0.Kind), "—", c0.UsedPercent, "—",
                         $"{DriveCard.Fmt(c0.Free)} livres", "PageDisks"));
        if (!ReferenceEquals(DashComponents.ItemsSource, _dashComponents))
            DashComponents.ItemsSource = _dashComponents;
        if (DashComponent.SameStructure(_dashComponents, rows))
        {
            for (int i = 0; i < rows.Count; i++)
                _dashComponents[i].UpdateFrom(rows[i]);
        }
        else
        {
            _dashComponents.Clear();
            foreach (DashComponent row in rows) _dashComponents.Add(row);
        }
        UpdateDashLiveNumbers();
        UpdateMyHome();
    }

    // Faixa 3 da Visão geral: os três números grandes abaixo do
    // gráfico usam as mesmas leituras da tabela de componentes, na
    // mesma atualização de 1 segundo. Sem leitura, "—" (a formatação
    // compartilhada já trata ausência assim); nada de zero inventado.
    private void UpdateDashLiveNumbers()
    {
        DashLiveGpuTemp.Text = F(MainGpuTemp(), "0", " °C");
        DashLiveCpuLoad.Text = F(_monitor.CpuLoad, "0", " %");
        var (total, avail) = Optimizer.MemoryStatus();
        DashLiveRam.Text = total > 0
            ? DashOverlayRules.RamLoadText((long)(total - avail), total,
                System.Globalization.CultureInfo.CurrentCulture)
            : "—";
    }

    // Faixa 4 da Visão geral: atalhos vivos com o dado real de cada
    // área, montados pela régua pura de HomeShortcutsPresentation
    // (cartão sem conteúdo real não entra; sem nenhum, a faixa some).
    // Nenhuma coleta nova: Jogos usa os testes de jogo já salvos
    // (cena de jogo/simulação, os mesmos dos eventos recentes),
    // Histórico usa o evento mais recente (sessão + salvos) e
    // Cuidados usa o disco C: que a tabela de componentes já lê.
    // A biblioteca de jogos NÃO é carregada aqui: a regra de
    // privacidade do Produto 37 só consulta a API de FPS depois que
    // a página de jogos é aberta.
    private bool _shortcutsVisible;

    private void UpdateDashShortcuts()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var saved = BenchEventPresentation.Saved(
            _settings.BenchRuns, _settings.BenchRecords, culture);
        var merged = BenchEventPresentation.MergeTop(_events, saved, take: 999);
        var lastGame = merged.FirstOrDefault(e =>
            e.Title is "Cena de jogo (GPU)" or "Simulação de jogo");
        var lastEvent = merged.FirstOrDefault();
        var c0 = _drives.FirstOrDefault(
            d => d.Letter.StartsWith('C') || d.Letter.StartsWith('c'));

        string? jogos = lastGame == null ? null
            : $"{lastGame.Title} · {lastGame.Value} · {lastGame.When}";
        string? historico = lastEvent == null ? null
            : $"{lastEvent.Title} · {lastEvent.When}";
        string? cuidados = c0 == null ? null
            : $"Disco {c0.Letter} · {c0.UsedPercent} usado · {DriveCard.Fmt(c0.Free)} livres";

        var shortcuts = HomeShortcutsPresentation.Build(jogos, historico, cuidados);
        ApplyShortcut(DashShortcutGames, DashShortcutGamesText, shortcuts, "jogos");
        ApplyShortcut(DashShortcutHistory, DashShortcutHistoryText, shortcuts, "historico");
        ApplyShortcut(DashShortcutCare, DashShortcutCareText, shortcuts, "cuidados");
        _shortcutsVisible = shortcuts.Count > 0;
        DashShortcutsRow.Visibility = _shortcutsVisible && !_settings.LowModeEnabled
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void ApplyShortcut(
        Button button, TextBlock text, List<HomeShortcut> shortcuts, string key)
    {
        var found = shortcuts.FirstOrDefault(s => s.Key == key);
        button.Visibility = found == null ? Visibility.Collapsed : Visibility.Visible;
        if (found == null) return;
        text.Text = found.Detail;
        System.Windows.Automation.AutomationProperties.SetName(
            button, $"{found.Title}: {found.Detail}. Abrir.");
    }

    private void UpdateDashScores()
    {
        var scores = DashSummaryPresentation.BuildScores(
            _settings.BenchRuns, _settings.BenchRecords,
            System.Globalization.CultureInfo.CurrentCulture);
        DashScore.Text = scores.Score;
        DashScoreSub.Text = scores.Subtitle;
        DashScoreDelta.Text = scores.Delta;
        DashScores.ItemsSource = scores.Rows;
        DashCpuName.Text = GameCatalog.ShortCpuName(_cpuName);
        DashGpuName.Text = _gpus.Count > 0 ? GameCatalog.ShortGpuName(_gpus[0].Name) : "Não identificada";
    }

    // ---------------- gráfico de área ----------------

    private void DrawDashChart()
    {
        DashChart.Children.Clear();
        double w = DashChart.ActualWidth, h = DashChart.ActualHeight;
        if (w < 80 || h < 60) return;

        int range = DashOverlayRules.RangeSeconds(CheckedTag(DashRangePanel));
        string metric = CheckedTag(DashMetricPanel) ?? "temp";
        Func<DashSample, float?> cpu = metric switch { "load" => s => s.CpuL, "power" => s => s.CpuW, _ => s => s.CpuT };
        Func<DashSample, float?> gpu = metric switch { "load" => s => s.GpuL, "power" => s => s.GpuW, _ => s => s.GpuT };
        var data = _dash.Skip(Math.Max(0, _dash.Count - range)).ToList();

        // Cabeçalho: valor atual grande + variação no período (como o par e a cotação da referência).
        var header = DashChartMath.Header(
            data.Select(cpu).ToList(), data.Select(gpu).ToList(), metric, range,
            System.Globalization.CultureInfo.CurrentCulture);
        DashChartLabel.Text = header.Label;
        DashChartValue.Text = header.CpuValue;
        DashChartValue2.Text = header.GpuValue;
        // C-5: sem leitura, a linha da variação mostra o motivo
        // (coletando/sem leitura) em vez de um "—" sem explicação.
        DashChartDelta.Text = header.Note.Length > 0 ? header.Note : header.Delta;

        var all = data.SelectMany(s => new[] { cpu(s), gpu(s) }).Where(v => v != null).Select(v => (double)v!.Value).ToList();
        var scale = DashChartMath.ScaleFor(metric, all);
        const double left = 48, bottom = 22, top = 8;
        double plotW = w - left, plotH = h - top - bottom;
        double X(int i) => DashChartMath.X(i, data.Count, range, left, plotW);
        double Y(double v) => DashChartMath.Y(v, scale, top, plotH);

        var fg = (SolidColorBrush)FindResource("Fg");
        var faint = (Brush)FindResource("Faint");
        var mono = (FontFamily)FindResource("Mono");

        // Grade tracejada horizontal + rótulos (como na referência)
        for (int k = 0; k <= 2; k++)
        {
            double v = DashChartMath.GridValue(scale, k), y = Y(v);
            DashChart.Children.Add(new Line { X1 = left, X2 = w, Y1 = y, Y2 = y, Stroke = (Brush)FindResource("Line"), StrokeDashArray = new DoubleCollection { 5, 5 } });
            var lbl = new TextBlock { Text = DashChartMath.GridLabel(v, metric, System.Globalization.CultureInfo.CurrentCulture), FontSize = 11, Foreground = faint, FontFamily = mono };
            Canvas.SetLeft(lbl, 0); Canvas.SetTop(lbl, y - 8);
            DashChart.Children.Add(lbl);
        }
        // Eixo de tempo
        string[] xs = DashChartMath.TimeLabels(range);
        for (int k = 0; k < 3; k++)
        {
            var t = new TextBlock { Text = xs[k], FontSize = 11, Foreground = faint };
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(t, DashChartMath.TimeLabelLeft(left, plotW, k, t.DesiredSize.Width, w));
            Canvas.SetTop(t, h - 16);
            DashChart.Children.Add(t);
        }

        if (data.Count < 2) return;

        // GPU: linha tracejada discreta
        var gLine = new Polyline { Stroke = (Brush)FindResource("Muted"), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 3, 2 }, StrokeLineJoin = PenLineJoin.Round };
        for (int i = 0; i < data.Count; i++) if (gpu(data[i]) is float g) gLine.Points.Add(new Point(X(i), Y(g)));
        DashChart.Children.Add(gLine);

        // CPU: área com degradê monocromático + linha
        var pts = new List<Point>();
        for (int i = 0; i < data.Count; i++) if (cpu(data[i]) is float c) pts.Add(new Point(X(i), Y(c)));
        if (pts.Count < 2) return;
        var col = fg.Color;
        var area = new Polygon
        {
            Fill = new LinearGradientBrush(Color.FromArgb(0x55, col.R, col.G, col.B), Color.FromArgb(0x00, col.R, col.G, col.B), 90)
        };
        foreach (var p in pts) area.Points.Add(p);
        area.Points.Add(new Point(pts[^1].X, top + plotH));
        area.Points.Add(new Point(pts[0].X, top + plotH));
        DashChart.Children.Add(area);
        var line = new Polyline { Stroke = fg, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
        foreach (var p in pts) line.Points.Add(p);
        DashChart.Children.Add(line);

        // Marcador do valor atual com balão (como o "76,000 B" da referência)
        var last = pts[^1];
        DashChart.Children.Add(new Line { X1 = last.X, X2 = last.X, Y1 = top, Y2 = top + plotH, Stroke = faint, StrokeDashArray = new DoubleCollection { 3, 3 } });
        var dot = new Ellipse { Width = 11, Height = 11, Stroke = fg, StrokeThickness = 2, Fill = (Brush)FindResource("Card") };
        Canvas.SetLeft(dot, last.X - 5.5); Canvas.SetTop(dot, last.Y - 5.5);
        DashChart.Children.Add(dot);
        var bubble = new Border
        {
            Background = (Brush)FindResource("Hover"), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 10, 5),
            Child = new TextBlock { Text = DashChartValue.Text, FontFamily = mono, FontWeight = FontWeights.SemiBold, Foreground = fg }
        };
        bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var bubblePos = DashChartMath.BubblePos(last.X, last.Y,
            bubble.DesiredSize.Width, bubble.DesiredSize.Height, left, h);
        Canvas.SetLeft(bubble, bubblePos.Left);
        Canvas.SetTop(bubble, bubblePos.Top);
        DashChart.Children.Add(bubble);
    }

    // ---------------- anéis concêntricos ----------------

    private void UpdateDashRings()
    {
        var (total, avail) = Optimizer.MemoryStatus();
        double ram = DashChartMath.UsageFraction(total - avail, total);
        // Mesma seleção do overlay/gargalo (NVML→LHM): GPU AMD sem
        // NVML não some do painel enquanto aparece nas outras páginas.
        double? vram = DashOverlayRules.VramFraction(MainGpuVram());
        var c0 = _drives.FirstOrDefault(d => (d.Letter.StartsWith('C') || d.Letter.StartsWith('c')));

        (DashMemHero.Text, DashMemSub.Text) = DashOverlayRules.MemHero(
            total, avail, System.Globalization.CultureInfo.CurrentCulture);

        Brush fg = (Brush)FindResource("Fg"), muted = (Brush)FindResource("Muted"), faint = (Brush)FindResource("Faint");
        var rings = new List<(double Frac, Brush Brush, string Label)> { (ram, fg, "RAM") };
        if (vram is double v) rings.Add((v, muted, "VRAM"));
        if (c0 != null) rings.Add((c0.UsedFraction, faint, $"Disco {c0.Letter}"));

        DashRings.Children.Clear();
        double cx = DashRings.Width / 2, cy = DashRings.Height / 2;
        for (int i = 0; i < rings.Count; i++)
        {
            double r = DashOverlayRules.RingRadius(i);
            DashRings.Children.Add(new Ellipse
            {
                Width = r * 2, Height = r * 2, Stroke = (Brush)FindResource("Line"), StrokeThickness = 12,
                Margin = new Thickness(cx - r, cy - r, 0, 0)
            });
            var arc = new Path { Data = RingArc(rings[i].Frac, cx, cy, r), Stroke = rings[i].Brush, StrokeThickness = 12,
                                 StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            DashRings.Children.Add(arc);
        }
        var center = new TextBlock { Text = DashOverlayRules.PercentText(
            ram, System.Globalization.CultureInfo.CurrentCulture), FontFamily = (FontFamily)FindResource("Mono"), FontSize = 16, FontWeight = FontWeights.SemiBold,
                                     Foreground = fg };
        center.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(center, cx - center.DesiredSize.Width / 2); Canvas.SetTop(center, cy - center.DesiredSize.Height / 2);
        DashRings.Children.Add(center);

        var legend = rings.Select(r => new DashRingItem(r.Brush, r.Label,
            DashOverlayRules.PercentText(r.Frac,
                System.Globalization.CultureInfo.CurrentCulture))).ToList();
        // Sem leitura nas duas fontes, a legenda diz "VRAM —" em vez
        // de a VRAM simplesmente sumir do painel.
        if (vram == null && _gpus.Count > 0)
            legend.Insert(Math.Min(1, legend.Count),
                new DashRingItem(muted, "VRAM", "—"));
        DashRingLegend.ItemsSource = legend;
    }

    private static Geometry RingArc(double frac, double cx, double cy, double r)
    {
        if (DashChartMath.RingArcEnd(frac, cx, cy, r) is not { } end) return Geometry.Empty;
        var fig = new PathFigure { StartPoint = new Point(cx, cy - r) };
        fig.Segments.Add(new ArcSegment(new Point(end.EndX, end.EndY), new Size(r, r), 0, end.LargeArc, SweepDirection.Clockwise, true));
        var g = new PathGeometry(new[] { fig });
        g.Freeze();
        return g;
    }

    // ---------------- My home (passo 2: fiação visual) ----------------

    private NotebookKind? _myHomeKind;
    private DateTimeOffset? _myHomeKindAt;
    private DateTimeOffset? _myHomeKindFailedAt;
    private bool _myHomeKindBusy;
    private readonly string[] _myHomeValues = { "", "", "", "" };

    /// <summary>
    /// Cartão My home: peças com os mesmos valores da tabela de
    /// componentes (montados pelo núcleo puro, com ausência dita em
    /// vez de peça que some) e silhueta pelo tipo detectado. Os
    /// botões são fixos do XAML e só o texto muda quando o valor
    /// muda — nada é reconstruído a cada segundo, para não roubar
    /// o foco de quem está com o teclado em uma peça.
    /// </summary>
    private void UpdateMyHome()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var (total, _) = Optimizer.MemoryStatus();
        var c0 = _drives.FirstOrDefault(
            d => d.Letter.StartsWith('C') || d.Letter.StartsWith('c'));
        var parts = MyHomePresentation.BuildParts(
            GameCatalog.ShortCpuName(_cpuName),
            _gpus.Count > 0 ? GameCatalog.ShortGpuName(_gpus[0].Name) : null,
            total > 0 ? DashOverlayRules.RamModel(total, culture) : null,
            c0 != null ? DashOverlayRules.DiskModel(c0.Disk, c0.Kind) : null);
        var values = new[]
        {
            MyHomeCpuValue, MyHomeGpuValue, MyHomeRamValue, MyHomeDiskValue,
        };
        var buttons = new[]
        {
            BtnMyHomeCpu, BtnMyHomeGpu, BtnMyHomeRam, BtnMyHomeDisk,
        };
        for (int i = 0; i < parts.Count; i++)
        {
            if (_myHomeValues[i] == parts[i].Value) continue;
            _myHomeValues[i] = parts[i].Value;
            values[i].Text = parts[i].Value;
            System.Windows.Automation.AutomationProperties.SetName(
                buttons[i], $"{parts[i].Title}: {parts[i].Value}. Abrir detalhes.");
        }

        // Tipo da máquina: coleta leve fora da UI, uma vez, com o
        // cache de 5 min das páginas quase estáticas; falha espera
        // a mesma validade para tentar de novo, sem martelar o WMI
        // a cada segundo, e a silhueta fica genérica (sem chute).
        bool kindDue = _myHomeKind == null ||
            !StaticPageCache.IsFresh(_myHomeKindAt, false, DateTimeOffset.Now);
        bool retryDue = _myHomeKindFailedAt == null ||
            DateTimeOffset.Now - _myHomeKindFailedAt.Value >= StaticPageCache.MaxAge;
        if (kindDue && retryDue)
            _ = LoadMyHomeKindContidoAsync();
    }

    private async Task LoadMyHomeKindContidoAsync()
    {
        if (_myHomeKindBusy) return;
        _myHomeKindBusy = true;
        try
        {
            NotebookKind kind = await Task.Run(NotebookCollector.CollectKind);
            if (_closed) return;
            _myHomeKind = kind;
            _myHomeKindAt = DateTimeOffset.Now;
            _myHomeKindFailedAt = null;
            ApplyMyHomeShape();
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("interface",
                "Falha ao detectar o tipo do computador para o My home.", ex);
            if (_closed) return;
            _myHomeKindFailedAt = DateTimeOffset.Now;
            MyHomeStatus.Text =
                "Não deu para confirmar o tipo do computador; a figura é genérica.";
        }
        finally
        {
            _myHomeKindBusy = false;
        }
    }

    private void ApplyMyHomeShape()
    {
        MyHomeShape shape = MyHomePresentation.ShapeFor(
            _myHomeKind ?? NotebookKind.Unknown);
        MyHomeTitle.Text = MyHomePresentation.TitleFor(shape);
        MyHomeArtNotebook.Visibility =
            shape == MyHomeShape.Notebook ? Visibility.Visible : Visibility.Collapsed;
        MyHomeArtGabinete.Visibility =
            shape == MyHomeShape.Gabinete ? Visibility.Visible : Visibility.Collapsed;
        MyHomeArtGenerico.Visibility =
            shape == MyHomeShape.Generico ? Visibility.Visible : Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetName(
            MyHomeCard, $"My home: {MyHomeTitle.Text}");
        MyHomeStatus.Text = _myHomeKind switch
        {
            NotebookKind.Notebook => "Notebook detectado neste computador.",
            NotebookKind.Desktop => "Computador de mesa (gabinete) detectado.",
            _ => "Não deu para confirmar o tipo do computador; a figura é genérica.",
        };
        ApplyMachineFormNav();
    }

    /// <summary>
    /// Regra de formato na lateral: mesa comprovada recolhe o item
    /// "Meu notebook" (a busca obedece à mesma regra, via
    /// PageSearch.VisibleEntries). Se a página do notebook estiver
    /// aberta quando a mesa for confirmada, volta para a Visão geral
    /// — o destino deixou de existir nesta máquina, como no Low
    /// quando a página aberta sai do mapa. Notebook ou formato
    /// desconhecido não escondem nada.
    /// </summary>
    private void ApplyMachineFormNav()
    {
        if (NavNotebook == null) return;
        bool visivel = NavigationRules.NotebookEntryVisible(_myHomeKind) &&
            (!_settings.LowModeEnabled || LowMode.IsPageVisible("PageNotebook"));
        NavNotebook.Visibility = visivel
            ? Visibility.Visible : Visibility.Collapsed;
        if (!visivel && NavNotebook.IsChecked == true)
            NavDash.IsChecked = true;
    }

    // ---------------- saúde do PC ----------------

    private async Task UpdateDashHealthContidoAsync()
    {
        try { await UpdateDashHealthAsync(); }
        catch (Exception ex)
        {
            AppLog.Warn("interface", "Falha ao atualizar a saúde do painel.", ex);
            // Falha não pode deixar o cartão mudo: a tela explica.
            if (!_closed)
            {
                DashHealthStatus.Text = "Não foi possível verificar a saúde agora.";
                // O cartão-herói também não fica mudo na falha.
                DashVerdictHeadline.Text = "Não foi possível verificar a saúde agora.";
                DashVerdictReasons.ItemsSource = null;
                DashVerdictMore.Visibility = Visibility.Collapsed;
            }
        }
    }

    private async Task UpdateDashHealthAsync()
    {
        _healthAt = DateTime.Now;
        int gen = ++_healthGen;

        // Enquanto detecta o hardware, ainda não dá para saber dos sensores.
        SensorMonitor.CpuSensorProblem? sensorProblem = null;
        string? sensorExplanation = null;
        if (_monitor.IsOpen)
        {
            sensorProblem = _monitor.DiagnoseCpuSensors();
            sensorExplanation = SensorMonitor.Explain(sensorProblem.Value);
        }

        var errs = OcCheck.ErrorsSince(DateTime.Now.AddDays(-7));
        var gm = _tweaks.FirstOrDefault(t => t.Id == "gamemode");
        var dvr = _tweaks.FirstOrDefault(t => t.Id == "gamedvr");
        try { gm?.Refresh(); dvr?.Refresh(); }
        catch (Exception ex) { AppLog.WarnOnce("interface", "Falha ao atualizar Game Mode/DVR no painel.", ex); }

        int? stuckCom = null;
        try
        {
            // ComStatus varre SetupAPI/registro: fora da UI (a cada
            // minuto no painel, travava a janela em PC com muitos
            // registros fantasmas).
            var (reserved, inUse) = await Task.Run(UsbCleaner.ComStatus);
            stuckCom = UsbPresentation.FreedNumbers(reserved, inUse).Count;
        }
        catch (Exception ex) { AppLog.WarnOnce("usb", "Falha ao contar números COM presos no painel.", ex); }
        if (_closed || gen != _healthGen) return;

        _health = DashSummaryPresentation.BuildHealth(
            sensorProblem, sensorExplanation, errs, gm?.IsOn, dvr?.IsOn, stuckCom);
        // Cartão-herói da Visão geral nova: a frase sai da régua
        // testada (BuildVerdict). O que tentamos ler e não entrou no
        // checklist (sensores sem diagnóstico, varredura COM que
        // falhou) conta como esperado: sem isso, leitura faltando
        // poderia virar "está tudo bem".
        int esperado = _health.Count
            + (sensorProblem == null ? 1 : 0)
            + (stuckCom == null ? 1 : 0);
        var verdict = DashSummaryPresentation.BuildVerdict(_health, esperado);
        DashVerdictHeadline.Text = verdict.Headline;
        DashVerdictReasons.ItemsSource = verdict.Reasons;
        DashVerdictMore.Text = verdict.HiddenReasons > 0
            ? $"E mais {verdict.HiddenReasons} {(verdict.HiddenReasons == 1 ? "motivo" : "motivos")} na lista de saúde abaixo."
            : "";
        DashVerdictMore.Visibility = verdict.HiddenReasons > 0
            ? Visibility.Visible : Visibility.Collapsed;
        LowHomeHealth.Text = LowMode.HealthText(LowMode.HealthFromChecks(_health));
        DashHealth.ItemsSource = _health;
        DashHealthStatus.Text = "";
    }
}


