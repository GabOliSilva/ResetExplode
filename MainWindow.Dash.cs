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

    private void DashGo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string page }) return;
        var nav = new RadioButton[] { NavSensors, NavComponents, NavSystem }.FirstOrDefault(n => (string)n.Tag == page);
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
                F(_monitor.CpuTemperature, "0", " °C"), F(_monitor.CpuLoad, "0", "%"), F(CpuClockAvg(), "0", " MHz"),
                F(_monitor.CpuPower, "0", " W"), "PageSensors"),
        };
        if (_gpus.Count == 0)
            rows.Add(new("", "Placa de vídeo", "Não identificada neste computador",
                         "—", "—", "—", "—", "PageComponents"));
        if (_gpus.Count > 0)
        {
            // C-2: clock pelo seletor compartilhado (NVML com
            // reserva no sensor "GPU Core"), como o overlay ja fazia;
            // NVML direto deixava AMD/Intel — a RX 570 de Gabriel —
            // com "—" para sempre na pagina inicial.
            uint? clk = MainGpuClock(Nvml.ClockGraphics, "GPU Core");
            rows.Add(new("", "Placa de vídeo", GameCatalog.ShortGpuName(_gpus[0].Name),
                         F(MainGpuTemp(), "0", " °C"), F(MainGpuLoad(), "0", "%"), clk is uint c ? $"{c} MHz" : "—",
                         F(MainGpuPower(), "0", " W"), "PageComponents"));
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
                         "—", "—", "—", "—", "PageComponents"));
        else
            rows.Add(new("", $"Disco {c0.Letter}", DashOverlayRules.DiskModel(c0.Disk, c0.Kind), "—", c0.UsedPercent, "—",
                         $"{DriveCard.Fmt(c0.Free)} livres", "PageComponents"));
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
        EnsureMyHomeKind();
    }

    // Cartões de leitura da Visão geral (composição Mac): os
    // quatro números usam as mesmas leituras da tabela de
    // componentes, na mesma atualização de 1 segundo. Sem leitura,
    // "—" (a formatação compartilhada já trata ausência assim);
    // nada de zero inventado. As pílulas de estado saem dos
    // limiares da casa (DashOverlayRules); onde a casa não tem
    // regra de estado (carga da CPU), o cartão não ganha pílula —
    // estado nenhum é inventado para a tela.
    private void UpdateDashLiveNumbers()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;

        float? gpuTemp = MainGpuTemp();
        DashLiveGpuTempValue.Text = F(gpuTemp, "0", "");
        DashLiveGpuTempUnit.Text = gpuTemp is float gt && float.IsFinite(gt) ? " °C" : "";
        DashLiveGpuSub.Text = _gpus.Count > 0
            ? GameCatalog.ShortGpuName(_gpus[0].Name)
            : "Não identificada neste computador";
        // MF-PAINEL-GPU-MARCA (dosagem A aprovada por Gabriel): o
        // número-herói da GPU na cor da marca; sem marca conhecida,
        // volta ao Fg padrão do tema (a unidade segue em Muted).
        DashLiveGpuTemp.Foreground = _gpus.Count > 0
            ? BrandAccent.BrushForVendor(_gpus[0].Vendor) ?? (Brush)FindResource("Fg")
            : (Brush)FindResource("Fg");
        SetStatPill(DashLiveGpuPill, DashLiveGpuPillDot, DashLiveGpuPillText,
            DashOverlayRules.GpuTempPill(gpuTemp));

        DashLiveCpuLoadValue.Text = F(_monitor.CpuLoad, "0", "");
        DashLiveCpuLoadUnit.Text = _monitor.CpuLoad is float cl && float.IsFinite(cl) ? "%" : "";
        DashLiveCpuSub.Text = GameCatalog.ShortCpuName(_cpuName);

        var (total, avail) = Optimizer.MemoryStatus();
        bool ramOk = total > 0 && avail <= total;
        DashLiveRamValue.Text = ramOk
            ? (DashChartMath.UsageFraction(total - avail, total) * 100).ToString("0", culture)
            : "—";
        DashLiveRamUnit.Text = ramOk ? "%" : "";
        DashLiveRamSub.Text = total > 0
            ? $"{DashOverlayRules.RamUsedText((long)(total - avail), culture)} de {(total / 1073741824.0).ToString("0", culture)} GB em uso"
            : "";
        DashLiveRamBar.Value =
            DashChartMath.UsageFraction(total - avail, total) * 100;

        var c0 = _drives.FirstOrDefault(
            d => d.Letter.StartsWith('C') || d.Letter.StartsWith('c'));
        if (c0 == null)
        {
            DashLiveDiskLabel.Text = "DISCO C:";
            DashLiveDiskValue.Text = "—";
            DashLiveDiskUnit.Text = "";
            DashLiveDiskSub.Text = "Unidade C: não encontrada";
            DashLiveDiskBar.Value = 0;
            DashLiveDiskBar.Foreground = (Brush)FindResource("Accent");
            SetStatPill(DashLiveDiskPill, DashLiveDiskPillDot,
                DashLiveDiskPillText, DashPillState.None);
        }
        else
        {
            DashLiveDiskLabel.Text = $"DISCO {c0.Letter}";
            DashLiveDiskValue.Text = (c0.UsedFraction * 100).ToString("0", culture);
            DashLiveDiskUnit.Text = "% usado";
            DashLiveDiskSub.Text =
                $"{DriveCard.Fmt(c0.Free)} livres de {DriveCard.Fmt(c0.Total)}";
            DashLiveDiskBar.Value = c0.UsedFraction * 100;
            // A barra do disco acompanha o estado da pílula: âmbar
            // em atenção (o mesmo limiar da casa de DiskSpacePill),
            // acento no resto — nenhuma régua nova.
            var diskPill = DashOverlayRules.DiskSpacePill(1 - c0.UsedFraction, c0.Free);
            DashLiveDiskBar.Foreground = (Brush)FindResource(
                diskPill == DashPillState.Attention ? "Warning" : "Accent");
            SetStatPill(DashLiveDiskPill, DashLiveDiskPillDot,
                DashLiveDiskPillText, diskPill);
        }
    }

    // Pílula de estado de um cartão de leitura: sem estado (None),
    // a pílula some em vez de afirmar qualquer coisa; OK em Success
    // e Atenção em Warning — a palavra carrega o estado, a cor ajuda.
    // Desenho da refação Mac: sem borda e com o fundo TINGIDO do
    // estado (PillOkSoft/PillWarnSoft); o texto do OK usa o verde
    // de texto da pele (SuccessText).
    private void SetStatPill(Border pill, Ellipse dot, TextBlock text,
        DashPillState state)
    {
        pill.Visibility = state == DashPillState.None
            ? Visibility.Collapsed : Visibility.Visible;
        if (state == DashPillState.None) return;
        var brush = (Brush)FindResource(
            state == DashPillState.Ok ? "Success" : "Warning");
        dot.Fill = brush;
        pill.Background = state == DashPillState.Ok
            ? (Brush)FindResource("PillOkSoft")
            : (Brush)FindResource("PillWarnSoft");
        text.Foreground = state == DashPillState.Ok
            ? (Brush)FindResource("SuccessText") : brush;
        text.Text = state == DashPillState.Ok ? "OK" : "Atenção";
    }

    // Pílula de estado do cartão-herói: a palavra sai do mesmo
    // veredito da frase (DashSummaryPresentation.VerdictPillText)
    // e a cor acompanha — verde no "tudo certo", âmbar em atenção
    // e problema (a palavra distingue um do outro), neutra quando
    // falta leitura.
    private void SetVerdictPill(HomeVerdictKind kind)
    {
        DashVerdictPillText.Text =
            DashSummaryPresentation.VerdictPillText(kind);
        var brush = (Brush)FindResource(kind switch
        {
            HomeVerdictKind.AllOk => "Success",
            HomeVerdictKind.Attention or HomeVerdictKind.Problem => "Warning",
            _ => "Muted",
        });
        DashVerdictPillDot.Fill = brush;
        // Fundo tingido sem borda, como nas pílulas de leitura:
        // OK e atenção/problemas nos fundos suaves do estado e o
        // neutro no PillNeutralSoft (branco a 10% da referência).
        DashVerdictPill.Background = kind switch
        {
            HomeVerdictKind.AllOk => (Brush)FindResource("PillOkSoft"),
            HomeVerdictKind.Attention or HomeVerdictKind.Problem => (Brush)FindResource("PillWarnSoft"),
            _ => (Brush)FindResource("PillNeutralSoft"),
        };
        DashVerdictPillText.Foreground = kind == HomeVerdictKind.AllOk
            ? (Brush)FindResource("SuccessText") : brush;
    }

    private void UpdateDashScores()
    {
        var scores = DashSummaryPresentation.BuildScores(
            _settings.BenchRuns, _settings.BenchRecords,
            System.Globalization.CultureInfo.CurrentCulture);
        DashScore.Text = scores.Score;
        DashScoreSub.Text = scores.Subtitle;
        DashScores.ItemsSource = scores.Rows;
        // Linha da máquina no cartão-herói (composição Mac): os
        // nomes curtos das peças e a memória instalada, sem
        // carimbo de tempo inventado. A caixa interna de nomes do
        // cartão de Desempenho saiu na refação Mac — os nomes
        // vivem em variáveis locais, não em TextBlocks escondidos.
        string cpuName = GameCatalog.ShortCpuName(_cpuName);
        string gpuName = _gpus.Count > 0 ? GameCatalog.ShortGpuName(_gpus[0].Name) : "Não identificada";
        var (memTotal, _) = Optimizer.MemoryStatus();
        DashVerdictMeta.Text = memTotal > 0
            ? $"{cpuName} · {gpuName} · {DashOverlayRules.RamModel(memTotal, System.Globalization.CultureInfo.CurrentCulture)}"
            : $"{cpuName} · {gpuName}";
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

        var faint = (Brush)FindResource("Faint");
        var mono = (FontFamily)FindResource("Mono");
        var cpuBrush = (SolidColorBrush)FindResource("ChartCpu");
        // MF-PAINEL-GPU-MARCA (dosagem A): a linha da GPU no gráfico
        // e a amostra da legenda na cor da marca; sem marca, a cor
        // de dado ChartGpu da pele.
        var gpuBrush = (_gpus.Count > 0 ? BrandAccent.BrushForVendor(_gpus[0].Vendor) : null)
            ?? (SolidColorBrush)FindResource("ChartGpu");
        DashChartGpuSwatch.Fill = gpuBrush;

        // Grade do desenho Mac: 4 linhas SÓLIDAS discretas + rótulos.
        for (int k = 0; k <= 3; k++)
        {
            double v = DashChartMath.GridValue4(scale, k), y = Y(v);
            DashChart.Children.Add(new Line { X1 = left, X2 = w, Y1 = y, Y2 = y, Stroke = (Brush)FindResource("Line") });
            var lbl = new TextBlock { Text = DashChartMath.GridLabel(v, metric, System.Globalization.CultureInfo.CurrentCulture), FontSize = 12, Foreground = faint, FontFamily = mono };
            Canvas.SetLeft(lbl, 0); Canvas.SetTop(lbl, y - 8);
            DashChart.Children.Add(lbl);
        }
        // Eixo de tempo: rótulos do tempo REAL coberto pelas
        // amostras presentes, não da faixa selecionada (rodízio
        // defeito 10: com 15 amostras e faixa de 5 min, os rótulos
        // diziam "-5 min" sem haver 5 min de dados; o piso de 2
        // evita o "-0 s" do meio com uma amostra só).
        string[] xs = DashChartMath.TimeLabels(
            Math.Min(range, Math.Max(2, data.Count)));
        for (int k = 0; k < 3; k++)
        {
            var t = new TextBlock { Text = xs[k], FontSize = 12, Foreground = faint };
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(t, DashChartMath.TimeLabelLeft(left, plotW, k, t.DesiredSize.Width, w));
            Canvas.SetTop(t, h - 16);
            DashChart.Children.Add(t);
        }

        if (data.Count < 2) return;

        var cpuPts = new List<DashChartMath.ChartPoint>();
        var gpuPts = new List<DashChartMath.ChartPoint>();
        for (int i = 0; i < data.Count; i++)
        {
            if (cpu(data[i]) is float c) cpuPts.Add(new DashChartMath.ChartPoint(X(i), Y(c)));
            if (gpu(data[i]) is float g) gpuPts.Add(new DashChartMath.ChartPoint(X(i), Y(g)));
        }
        // Sem retorno antecipado por série: cada série se
        // desenha com os PRÓPRIOS pontos (o AddSeries ignora
        // série com menos de 2) — a GPU não some quando a CPU
        // tem menos de 2 pontos (regressão de borda corrigida
        // na rodada de correção da PR #1233).

        // Séries suavizadas (DashChartMath.SmoothSegments) nas cores
        // de dado da pele, com área de alfa baixo sob a curva e
        // ponto final vazado. Sem balão sobreposto nem linha
        // vertical: o valor atual mora na legenda sob o gráfico.
        AddSeries(gpuPts, gpuBrush, 0x0D);
        AddSeries(cpuPts, cpuBrush, 0x12);

        void AddSeries(List<DashChartMath.ChartPoint> pts, SolidColorBrush brush, byte areaAlpha)
        {
            if (pts.Count < 2) return;
            var segments = DashChartMath.SmoothSegments(pts);

            var areaFig = new PathFigure { StartPoint = new Point(pts[0].X, pts[0].Y) };
            foreach (var s in segments)
                areaFig.Segments.Add(new BezierSegment(
                    new Point(s.C1.X, s.C1.Y), new Point(s.C2.X, s.C2.Y),
                    new Point(s.End.X, s.End.Y), true));
            areaFig.Segments.Add(new LineSegment(new Point(pts[^1].X, top + plotH), true));
            areaFig.Segments.Add(new LineSegment(new Point(pts[0].X, top + plotH), true));
            areaFig.IsClosed = true;
            var areaGeo = new PathGeometry(new[] { areaFig });
            areaGeo.Freeze();
            DashChart.Children.Add(new Path
            {
                Data = areaGeo,
                Fill = new SolidColorBrush(Color.FromArgb(
                    areaAlpha, brush.Color.R, brush.Color.G, brush.Color.B)),
            });

            var lineFig = new PathFigure { StartPoint = new Point(pts[0].X, pts[0].Y) };
            foreach (var s in segments)
                lineFig.Segments.Add(new BezierSegment(
                    new Point(s.C1.X, s.C1.Y), new Point(s.C2.X, s.C2.Y),
                    new Point(s.End.X, s.End.Y), true));
            var lineGeo = new PathGeometry(new[] { lineFig });
            lineGeo.Freeze();
            DashChart.Children.Add(new Path
            {
                Data = lineGeo, Stroke = brush, StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            });

            var lastPt = pts[^1];
            var dot = new Ellipse
            {
                Width = 7, Height = 7, Stroke = brush, StrokeThickness = 2,
                Fill = (Brush)FindResource("CardWarm"),
            };
            Canvas.SetLeft(dot, lastPt.X - 3.5); Canvas.SetTop(dot, lastPt.Y - 3.5);
            DashChart.Children.Add(dot);
        }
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

        // Arcos pintam com cor de dado (Ring*), não com pincel de
        // texto: fg segue só no percentual central, que é texto.
        Brush fg = (Brush)FindResource("Fg");
        Brush ringRam = (Brush)FindResource("RingRam"), ringVram = (Brush)FindResource("RingVram"), ringDisk = (Brush)FindResource("RingDisk");
        var rings = new List<(double Frac, Brush Brush, string Label)> { (ram, ringRam, "RAM") };
        if (vram is double v) rings.Add((v, ringVram, "VRAM"));
        if (c0 != null) rings.Add((c0.UsedFraction, ringDisk, $"Disco {c0.Letter}"));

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
                new DashRingItem(ringVram, "VRAM", "—"));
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

    // ---------------- tipo da máquina (dado compartilhado) ----------------
    //
    // PONTO DE PARADA registrado na onda Interface do Zero
    // (2026-12-19): o cartão My home ("Meu gabinete") saiu da Visão
    // geral por ordem expressa do Gabriel, e junto saiu toda a parte
    // visual que só existia para ele (UpdateMyHome, ApplyMyHomeShape,
    // _myHomeValues). A detecção do tipo da máquina, porém, NÃO é
    // exclusiva do cartão: a busca Ctrl+K lê _myHomeKind em
    // MainWindow.Search.cs (PageSearch.VisibleEntries). Por isso os
    // campos e a coleta ficam, disparados na mesma atualização do
    // painel, com o mesmo cache de 5 min das páginas quase estáticas
    // e a mesma espera após falha, sem martelar o WMI a cada segundo.
    private NotebookKind? _myHomeKind;
    private DateTimeOffset? _myHomeKindAt;
    private DateTimeOffset? _myHomeKindFailedAt;
    private bool _myHomeKindBusy;

    private void EnsureMyHomeKind()
    {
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
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("interface",
                "Falha ao detectar o tipo do computador.", ex);
            if (_closed) return;
            _myHomeKindFailedAt = DateTimeOffset.Now;
        }
        finally
        {
            _myHomeKindBusy = false;
        }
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
                SetVerdictPill(HomeVerdictKind.Unknown);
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

        // ErrorsSince varre o registro de eventos do Windows: fora
        // da UI (o prefixo deste método async roda na thread da
        // janela até o primeiro await, e a varredura síncrona
        // travava o painel — mesmo perfil do P0 Energia).
        var errs = await Task.Run(() => OcCheck.ErrorsSince(DateTime.Now.AddDays(-7)));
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
        SetVerdictPill(verdict.Kind);
        // O primário do herói só aparece quando a falta de
        // leitura é por ELEVAÇÃO (o caso que o botão resolve,
        // pelo mesmo handler do CORRIGIR da lateral): com os
        // sensores lendo, botão de elevar não faz sentido.
        BtnDashElevate.Visibility =
            sensorProblem is SensorMonitor.CpuSensorProblem.NotElevated
                ? Visibility.Visible : Visibility.Collapsed;
        LowHomeHealth.Text = LowMode.HealthText(LowMode.HealthFromChecks(_health, esperado));
        DashHealth.ItemsSource = _health;
        DashHealthStatus.Text = "";
    }
}




