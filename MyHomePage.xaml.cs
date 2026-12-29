using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ResetExplode;

/// <summary>
/// Página My Home (versão B, fatia MH-3 da preparação prep-my-home-b):
/// consome o núcleo puro <see cref="MyHomePagePresentation"/> (MH-1) e
/// a arte vetorial <c>MyHomeArt.xaml</c> (MH-2). O code-behind é fino:
/// recebe o retrato pronto por <see cref="Apply"/>, desenha os pontos
/// nas âncoras do núcleo, mostra etiqueta, legenda e painel de detalhe
/// e levanta <see cref="PartActivated"/> quando uma peça é acionada.
/// Não conhece SensorMonitor, WMI, MainWindow nem navegação — quem
/// coleta e quem navega é a casca (MainWindow.MyHome.cs, encaixe I-1
/// entregue na MF-MYHOME-LIGACAO de 2026-12-23; o glifo de lateral
/// é o Lucide House, decisão de Gabriel de 2026-12-21).
///
/// Presença x saúde em palavra, nunca só cor (§5 da preparação):
/// leitura normal = Success; atenção e problema = Warning (é o
/// mapeamento que a própria Visão geral já usa para problema — não
/// existe pincel de erro no tema e nenhum token novo nasce aqui);
/// problema se distingue por anel fixo ao redor do ponto e pela
/// palavra de estado no nome acessível, na legenda e no detalhe.
/// Sem leitura = ponto oco (regra D3); erro = ponto oco com sinal de
/// exclamação em texto.
///
/// Reconstrução de 2026-12-23 (defeito 9 do rodízio): o ponto cresceu
/// (alvo de 44, miolo de 14 — antes 32/10, quase invisível na escala
/// do palco) e a leitura presente aparece ESCRITA junto ao ponto, em
/// etiqueta própria sobre o desenho (AddValueLabel): a página mostra
/// a vida no próprio esquema, sem depender de hover ou do detalhe.
/// </summary>
internal sealed partial class MyHomePage : UserControl
{
    /// <summary>Peça acionada ("Ver em..."): o alvo é o mesmo destino
    /// que o núcleo entrega em <see cref="MyHomePoint.Target"/>
    /// (PageSensors, PageComponents, PageSystem, PageEnergy). A página
    /// não navega; quem traduz o alvo em troca de página é a casca.</summary>
    public event EventHandler<string>? PartActivated;

    private string? _signature;
    private MyHomePoint? _selected;
    private Button? _selectedButton;
    private Ellipse? _selectedRing;

    public MyHomePage()
    {
        InitializeComponent();
        MyHomeDetailClose.Click += (_, _) => CloseDetail(returnFocus: true);
        MyHomeDetailGo.Click += (_, _) =>
        {
            if (_selected?.Target is { } target)
                PartActivated?.Invoke(this, target);
        };
        PreviewKeyDown += OnPreviewKeyDown;
        MyHomeHeroCard.SizeChanged += (_, _) => LayoutDetailPanel();
    }

    /// <summary>Aplica um retrato já montado pelo núcleo puro.
    /// Idempotente: aplicar o mesmo retrato de novo não reconstrói
    /// pontos, não repinta e não mexe no foco (assinatura comparada
    /// antes de qualquer toque na árvore).</summary>
    public void Apply(MyHomeViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        string signature = SignatureOf(state);
        if (signature == _signature) return;
        _signature = signature;

        MyHomeIdentityLine.Text = state.Title;
        MyHomeArtGabinete.Visibility = state.Shape == MyHomeShape.Gabinete
            ? Visibility.Visible : Visibility.Collapsed;
        MyHomeArtNotebook.Visibility = state.Shape == MyHomeShape.Notebook
            ? Visibility.Visible : Visibility.Collapsed;
        MyHomeArtGenerico.Visibility = state.Shape == MyHomeShape.Generico
            ? Visibility.Visible : Visibility.Collapsed;

        BuildPoints(state);
        BuildReadingList(state);
        BuildLegend(state);
        MyHomeEmpty.Visibility = MyHomePagePresentation.ShowMyHomeEmpty(state)
            ? Visibility.Visible : Visibility.Collapsed;
        MyHomeEmptyText.Text = MyHomePagePresentation.MyHomeEmptyText(state);
        RestoreSelection(state);
    }

    private static string SignatureOf(MyHomeViewState state)
    {
        static string Of(MyHomePoint p) =>
            $"{p.Key}|{p.Presence}|{p.Health}|{p.MainText}";
        return state.Shape + "#" +
            string.Join(";", state.Points.Select(Of)) + "#" +
            string.Join(";", state.ReadingList.Select(Of)) + "#" +
            string.Join(";", state.LegendLines);
    }

    // ---------------- pontos (B4) ----------------

    private void BuildPoints(MyHomeViewState state)
    {
        MyHomePointsLayer.Children.Clear();
        HideHoverTag();

        // BAIXO-2 da revisão da PR #1248, tratado NA RENDERIZAÇÃO:
        // no notebook, a ventoinha 1 da placa-mãe e a ventoinha da
        // placa de vídeo dividem a mesma caixa no núcleo (MH-1) e
        // nasceriam no mesmo centro. Aqui nenhum ponto é fundido
        // (cada leitura mantém o seu ponto, o seu nome e o seu Tab) e
        // nenhum some: o segundo ponto sobreposto é deslocado de
        // forma determinística (DeslocarSeSobreposto) até um centro
        // livre a 48 px ou mais dos demais, sem sair do palco.
        var used = new List<(double X, double Y)>();
        foreach (MyHomePoint point in state.Points)
        {
            var (x, y) = DeslocarSeSobreposto(point.AnchorX, point.AnchorY, used);
            Button button = CreatePointButton(point);
            Canvas.SetLeft(button, x - 22);
            Canvas.SetTop(button, y - 22);
            MyHomePointsLayer.Children.Add(button);
            AddValueLabel(point, x, y);
        }
    }

    /// <summary>Deslocamento determinístico de ponto sobreposto:
    /// tenta a âncora original e, em ordem fixa, os centros vizinhos
    /// a 48 px (direita, esquerda, baixo, cima, diagonais, direita em
    /// dobro); o primeiro centro sem vizinho a menos de 48 px nos
    /// dois eixos vence, sempre dentro do palco 880x560. Sem relógio,
    /// sem aleatoriedade: o mesmo retrato desloca sempre igual.</summary>
    private static (double X, double Y) DeslocarSeSobreposto(
        double x, double y, List<(double X, double Y)> used)
    {
        (double Dx, double Dy)[] candidatos =
        {
            (0, 0), (48, 0), (-48, 0), (0, 48), (0, -48),
            (48, 48), (-48, 48), (48, -48), (-48, -48), (96, 0), (-96, 0),
        };
        foreach (var (dx, dy) in candidatos)
        {
            double cx = Math.Clamp(x + dx, 22, 858);
            double cy = Math.Clamp(y + dy, 22, 538);
            if (used.All(u => Math.Abs(u.X - cx) >= 48 || Math.Abs(u.Y - cy) >= 48))
            {
                used.Add((cx, cy));
                return (cx, cy);
            }
        }
        used.Add((x, y));
        return (x, y);
    }

    /// <summary>Etiqueta de valor junto ao ponto: com leitura
    /// presente, o valor (só ele — o nome e o estado moram no nome
    /// acessível, na etiqueta de hover e no detalhe) aparece escrito
    /// sobre o desenho, ao lado do ponto, para a página mostrar a
    /// leitura sem clique nenhum. Ao lado direito do ponto; se
    /// estourar a borda direita do palco, vai para o lado esquerdo.
    /// Nunca interativa (não rouba clique do ponto) e some junto no
    /// próximo retrato, porque mora na mesma camada dos pontos.
    /// Sem leitura, sem etiqueta: ponto oco não ganha número.</summary>
    private void AddValueLabel(MyHomePoint point, double x, double y)
    {
        if (point.Presence != MyHomePointPresence.Leitura
            || point.MainText is not { } value) return;
        var label = new Border
        {
            Background = (Brush)FindResource("GlassFloating"),
            BorderBrush = (Brush)FindResource("GlassLine"),
            BorderThickness = new Thickness(1),
            CornerRadius = (CornerRadius)FindResource("RadiusPeca8"),
            Padding = new Thickness(7, 3, 7, 3),
            Child = new TextBlock
            {
                Text = value,
                FontSize = 14,
                FontFamily = (FontFamily)FindResource("Mono"),
                Foreground = (Brush)FindResource("Fg"),
                IsHitTestVisible = false,
            },
            IsHitTestVisible = false,
        };
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = label.DesiredSize.Width;
        double h = label.DesiredSize.Height;
        double left = x + 28;
        if (left + w > 872) left = x - 28 - w;
        Canvas.SetLeft(label, left);
        Canvas.SetTop(label, Math.Clamp(y - h / 2, 4, 556 - h));
        MyHomePointsLayer.Children.Add(label);
    }

    private Button CreatePointButton(MyHomePoint point)
    {
        var dot = new Ellipse
        {
            Width = 14,
            Height = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Stroke = (Brush)FindResource("Card"),
            StrokeThickness = 2,
            IsHitTestVisible = false,
        };
        var selectionRing = new Ellipse
        {
            Width = 22,
            Height = 22,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Stroke = (Brush)FindResource("Accent"),
            StrokeThickness = 2,
            Opacity = 0.4,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        // Anel de problema: fixo, sem animação — a guarda da casa
        // (MotionRulesTests) proíbe animação de interface fora do
        // toast, e o estado nunca depende dele sozinho (está em
        // palavra no nome acessível, na legenda e no detalhe).
        var problemRing = new Ellipse
        {
            Width = 28,
            Height = 28,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Stroke = (Brush)FindResource("Warning"),
            StrokeThickness = 2,
            Opacity = 0.85,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        var grid = new Grid { Width = 44, Height = 44 };
        grid.Children.Add(problemRing);
        grid.Children.Add(selectionRing);
        grid.Children.Add(dot);
        switch (point.Presence)
        {
            case MyHomePointPresence.Leitura:
                dot.Fill = (Brush)FindResource(
                    point.Health == MyHomePointHealth.Normal ? "Success" : "Warning");
                if (point.Health == MyHomePointHealth.Problema)
                    problemRing.Visibility = Visibility.Visible;
                break;
            case MyHomePointPresence.SemLeitura:
                // D3: ponto oco, focável, com o estado em palavra.
                dot.Fill = Brushes.Transparent;
                dot.Stroke = (Brush)FindResource("Muted");
                break;
            case MyHomePointPresence.Erro:
                dot.Fill = Brushes.Transparent;
                dot.Stroke = (Brush)FindResource("Warning");
                grid.Children.Add(new TextBlock
                {
                    Text = "!",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (Brush)FindResource("Warning"),
                    IsHitTestVisible = false,
                });
                break;
            default: // Carregando: ponto surge por último, sem número.
                dot.Fill = (Brush)FindResource("Muted");
                dot.Opacity = 0.45;
                break;
        }

        var button = new Button
        {
            Width = 44,
            Height = 44,
            Style = (Style)FindResource("MyHomePointButton"),
            Content = grid,
            TabIndex = point.TabOrder,
            Tag = point,
        };
        AutomationProperties.SetName(button, point.AccessibleName);
        button.Click += (_, _) => SelectPoint(point, button, selectionRing);
        button.MouseEnter += (_, _) =>
        {
            dot.Width = 16;
            dot.Height = 16;
            ShowHoverTag(point, button);
        };
        button.MouseLeave += (_, _) =>
        {
            dot.Width = 14;
            dot.Height = 14;
            HideHoverTag();
        };
        return button;
    }

    // ---------------- etiqueta de passar o mouse (B6) ----------------

    private void ShowHoverTag(MyHomePoint point, Button button)
    {
        MyHomeHoverTagName.Text = point.Name;
        MyHomeHoverTagValue.Text = point.MainText is { } value
            ? $"{value} — {point.StateText}" : point.StateText;
        double left = Math.Clamp(Canvas.GetLeft(button) + 50, 0, 620);
        double top = Math.Clamp(Canvas.GetTop(button) - 8, 0, 480);
        Canvas.SetLeft(MyHomeHoverTag, left);
        Canvas.SetTop(MyHomeHoverTag, top);
        MyHomeHoverTag.Visibility = Visibility.Visible;
        // Linha-guia da Direção A: liga o ponto à etiqueta, na
        // horizontal do centro do ponto até a borda da etiqueta.
        double centerX = Canvas.GetLeft(button) + 22;
        double centerY = Canvas.GetTop(button) + 22;
        MyHomeHoverLeader.X1 = centerX + 16;
        MyHomeHoverLeader.Y1 = centerY;
        MyHomeHoverLeader.X2 = left - 4;
        MyHomeHoverLeader.Y2 = centerY;
        MyHomeHoverLeader.Visibility = Visibility.Visible;
    }

    private void HideHoverTag()
    {
        MyHomeHoverTag.Visibility = Visibility.Collapsed;
        MyHomeHoverLeader.Visibility = Visibility.Collapsed;
    }

    // ---------------- painel de detalhe (B7) ----------------

    private void SelectPoint(MyHomePoint point, Button button, Ellipse ring)
    {
        if (_selectedRing is not null)
            _selectedRing.Visibility = Visibility.Collapsed;
        _selected = point;
        _selectedButton = button;
        _selectedRing = ring;
        ring.Visibility = Visibility.Visible;

        MyHomeDetailName.Text = point.Name;
        MyHomeDetailValue.Text = point.MainText ?? point.Presence switch
        {
            MyHomePointPresence.Erro => "Não consegui ler agora.",
            MyHomePointPresence.Carregando => "Carregando",
            _ => "Sem leitura",
        };
        MyHomeDetailState.Text = $"Estado: {point.StateText}.";
        if (point.Target is { } target && GoLabel(target) is { } label)
        {
            MyHomeDetailGo.Content = label.ToUpperInvariant();
            AutomationProperties.SetName(MyHomeDetailGo, label);
            MyHomeDetailGo.Visibility = Visibility.Visible;
        }
        else
        {
            MyHomeDetailGo.Visibility = Visibility.Collapsed;
        }
        MyHomeDetailPanel.Visibility = Visibility.Visible;
        LayoutDetailPanel();
    }

    private static string? GoLabel(string target) => target switch
    {
        "PageSensors" => "Ver em Sensores",
        "PageComponents" => "Ver em Componentes",
        "PageSystem" => "Ver em Minha máquina",
        "PageEnergy" => "Ver em Energia",
        _ => null,
    };

    private void RestoreSelection(MyHomeViewState state)
    {
        if (_selected is null) return;
        MyHomePoint? still = state.Points.Concat(state.ReadingList)
            .FirstOrDefault(p => p.Key == _selected.Key);
        if (still is null)
        {
            CloseDetail(returnFocus: false);
            return;
        }
        // Conteúdo do detalhe acompanha o retrato novo sem fechar e
        // reabrir: reescreve os textos a partir do ponto atual.
        _selected = still;
        MyHomeDetailName.Text = still.Name;
        MyHomeDetailValue.Text = still.MainText ?? still.Presence switch
        {
            MyHomePointPresence.Erro => "Não consegui ler agora.",
            MyHomePointPresence.Carregando => "Carregando",
            _ => "Sem leitura",
        };
        MyHomeDetailState.Text = $"Estado: {still.StateText}.";
    }

    private void CloseDetail(bool returnFocus)
    {
        if (_selectedRing is not null)
            _selectedRing.Visibility = Visibility.Collapsed;
        _selectedRing = null;
        Button? back = _selectedButton;
        _selected = null;
        _selectedButton = null;
        MyHomeDetailPanel.Visibility = Visibility.Collapsed;
        if (returnFocus && back is not null && back.IsVisible)
            back.Focus();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && MyHomeDetailPanel.Visibility == Visibility.Visible)
        {
            CloseDetail(returnFocus: true);
            e.Handled = true;
        }
    }

    /// <summary>Painel de detalhe: à direita do desenho em janela
    /// larga; no fluxo, abaixo do desenho, em janela estreita
    /// (1120x660 e escala de 125 por cento incluídos).</summary>
    private void LayoutDetailPanel()
    {
        bool wide = MyHomeHeroCard.ActualWidth >= 860;
        Grid.SetColumn(MyHomeDetailPanel, wide ? 1 : 0);
        Grid.SetRow(MyHomeDetailPanel, wide ? 0 : 1);
        Grid.SetColumnSpan(MyHomeDetailPanel, wide ? 1 : 2);
        Grid.SetColumnSpan(MyHomeStageView, wide ? 1 : 2);
        MyHomeDetailPanel.Width = wide ? 280 : double.NaN;
        MyHomeDetailPanel.Margin = wide
            ? new Thickness(20, 0, 0, 0) : new Thickness(0, 16, 0, 0);
    }

    // ---------------- lista de leituras (B8) ----------------

    private void BuildReadingList(MyHomeViewState state)
    {
        MyHomeReadingList.Children.Clear();
        MyHomeReadingPanel.Visibility = state.ReadingList.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;
        foreach (MyHomePoint point in state.ReadingList)
        {
            var dot = new Ellipse
            {
                Width = 10,
                Height = 10,
                VerticalAlignment = VerticalAlignment.Center,
                Stroke = (Brush)FindResource("Card"),
                StrokeThickness = 2,
                IsHitTestVisible = false,
                Fill = point.Presence == MyHomePointPresence.Leitura
                    ? (Brush)FindResource(point.Health == MyHomePointHealth.Normal
                        ? "Success" : "Warning")
                    : Brushes.Transparent,
            };
            if (point.Presence != MyHomePointPresence.Leitura)
                dot.Stroke = (Brush)FindResource("Muted");
            var name = new TextBlock
            {
                Text = point.Name,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("Fg"),
                Margin = new Thickness(12, 0, 0, 0),
            };
            var value = new TextBlock
            {
                Text = point.MainText ?? point.StateText,
                FontSize = 14,
                FontFamily = (FontFamily)FindResource("Mono"),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("Muted"),
            };
            var row = new Grid { Height = 44 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(dot, 0);
            Grid.SetColumn(name, 1);
            Grid.SetColumn(value, 2);
            row.Children.Add(dot);
            row.Children.Add(name);
            row.Children.Add(value);

            var button = new Button
            {
                Style = (Style)FindResource("MyHomeReadingRow"),
                Content = row,
                TabIndex = point.TabOrder,
                Tag = point,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(button, point.AccessibleName);
            button.Click += (_, _) =>
            {
                _selected = point;
                MyHomeDetailName.Text = point.Name;
                MyHomeDetailValue.Text = point.MainText ?? point.StateText;
                MyHomeDetailState.Text = $"Estado: {point.StateText}.";
                if (point.Target is { } target && GoLabel(target) is { } label)
                {
                    MyHomeDetailGo.Content = label.ToUpperInvariant();
                    AutomationProperties.SetName(MyHomeDetailGo, label);
                    MyHomeDetailGo.Visibility = Visibility.Visible;
                }
                else
                {
                    MyHomeDetailGo.Visibility = Visibility.Collapsed;
                }
                MyHomeDetailPanel.Visibility = Visibility.Visible;
                LayoutDetailPanel();
            };
            MyHomeReadingList.Children.Add(button);
        }
    }

    // ---------------- legenda (B5) ----------------

    private void BuildLegend(MyHomeViewState state)
    {
        var problems = state.Points.Concat(state.ReadingList)
            .Where(p => p.Presence == MyHomePointPresence.Leitura
                && p.Health == MyHomePointHealth.Problema)
            .Select(p => p.Name).ToList();
        var attention = state.Points.Concat(state.ReadingList)
            .Where(p => p.Presence == MyHomePointPresence.Leitura
                && p.Health == MyHomePointHealth.Atencao)
            .Select(p => p.Name).ToList();
        var parts = new List<string>();
        if (problems.Count > 0)
            parts.Add($"Em problema: {string.Join(", ", problems)}.");
        if (attention.Count > 0)
            parts.Add($"Em atenção: {string.Join(", ", attention)}.");
        MyHomeLegendState.Text = string.Join(" ", parts);

        MyHomeLegendLines.Children.Clear();
        foreach (string line in state.LegendLines)
        {
            MyHomeLegendLines.Children.Add(new TextBlock
            {
                Text = line,
                Style = (Style)FindResource("Caption"),
            });
        }
    }
}
