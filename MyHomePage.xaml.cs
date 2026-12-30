using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ResetExplode;

/// <summary>
/// Página My Home — ROTA B "PAINEL" (Onda 2 da Direção A; decisão de
/// Gabriel em 2026-12-29, após o rodízio julgar a vista explodida
/// "mais ou menos"): a cena desenhada saiu; a página é um painel de
/// instrumentos que consome o MESMO núcleo puro
/// <see cref="MyHomePagePresentation"/>. Os pontos do núcleo viram
/// 4 leituras-herói + cartões de peça; clicar num cartão abre o
/// painel de detalhe de sempre e <see cref="PartActivated"/> segue
/// sendo o contrato com a casca (MainWindow.MyHome.cs).
///
/// Honestidade, sem exceção: peça sem leitura mostra "—" e o estado
/// em palavra (nunca zero inventado); placa-mãe sem linha real e a
/// fonte (que o app não lê) são cartões honestos, sem clique; a
/// saúde aparece em palavra e no ponto colorido do cartão — nunca
/// só na cor.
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
    private Border? _selectedCard;
    private FrameworkElement? _selectedFocusBack;
    private readonly Dictionary<string, MyHomePoint> _byKey = new();

    private static readonly string[] BaseKeys = { "cpu", "gpu", "ram", "disco" };

    public MyHomePage()
    {
        InitializeComponent();
        MyHomeDetailClose.Click += (_, _) => CloseDetail(returnFocus: true);
        MyHomeDetailGo.Click += (_, _) =>
        {
            if (_selected?.Target is { } target)
                PartActivated?.Invoke(this, target);
        };
        MyHomeCardCpuButton.Click += (_, _) => SelectFromCard("cpu", MyHomeCardCpu, MyHomeCardCpuButton);
        MyHomeCardGpuButton.Click += (_, _) => SelectFromCard("gpu", MyHomeCardGpu, MyHomeCardGpuButton);
        MyHomeCardRamButton.Click += (_, _) => SelectFromCard("ram", MyHomeCardRam, MyHomeCardRamButton);
        MyHomeCardDiskButton.Click += (_, _) => SelectFromCard("disco", MyHomeCardDisk, MyHomeCardDiskButton);
        PreviewKeyDown += OnPreviewKeyDown;
        MyHomeHeroCard.SizeChanged += (_, _) => LayoutDetailPanel();
    }

    /// <summary>Aplica um retrato já montado pelo núcleo puro.
    /// Idempotente: aplicar o mesmo retrato de novo não reconstrói
    /// cartões, não repinta e não mexe no foco (assinatura comparada
    /// antes de qualquer toque na árvore).</summary>
    public void Apply(MyHomeViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        string signature = SignatureOf(state);
        if (signature == _signature) return;
        _signature = signature;

        MyHomeIdentityLine.Text = state.Title;
        // Formato genérico: sem desenho na rota B, a declaração do
        // formato mora aqui — o núcleo não identificou a silhueta e
        // a página diz isso em palavra, como a cena dizia.
        MyHomeShapeLine.Text = state.Shape == MyHomeShape.Generico
            ? "Formato não identificado. Não consegui identificar se este computador é notebook ou gabinete. As leituras das peças continuam abaixo."
            : "As leituras da sua máquina, peça por peça.";
        _byKey.Clear();
        foreach (MyHomePoint p in state.Points.Concat(state.ReadingList))
            _byKey[p.Key] = p;

        BuildPanel(state);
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

    // ---------------- painel (B3) ----------------

    private MyHomePoint? Point(string key) =>
        _byKey.TryGetValue(key, out MyHomePoint? p) ? p : null;

    private void BuildPanel(MyHomeViewState state)
    {
        FillHero(Point("gpu"), MyHomeHeroGpuTempValue, MyHomeHeroGpuTempState);
        FillHero(Point("cpu"), MyHomeHeroCpuTempValue, MyHomeHeroCpuTempState);
        FillHero(Point("ram"), MyHomeHeroRamValue, MyHomeHeroRamState);
        FillHero(Point("disco"), MyHomeHeroDiskValue, MyHomeHeroDiskState);

        FillCard(Point("cpu"), MyHomeCardCpuValue, MyHomeCardCpuState, MyHomeCardCpuDot, MyHomeCardCpuButton);
        FillCard(Point("gpu"), MyHomeCardGpuValue, MyHomeCardGpuState, MyHomeCardGpuDot, MyHomeCardGpuButton);
        FillCard(Point("ram"), MyHomeCardRamValue, MyHomeCardRamState, MyHomeCardRamDot, MyHomeCardRamButton);
        FillCard(Point("disco"), MyHomeCardDiskValue, MyHomeCardDiskState, MyHomeCardDiskDot, MyHomeCardDiskButton);

        // Placa-mãe: com linha real de temperatura, o cartão mostra a
        // leitura (só exibição — o detalhe dela mora em Sensores);
        // sem linha, o cartão honesto do XAML fica como está.
        if (Point("placa-mae") is { } board)
        {
            MyHomeCardBoardValue.Text = board.MainText ?? "—";
            MyHomeCardBoardState.Text = board.StateText;
        }
        else
        {
            MyHomeCardBoardValue.Text = "—";
            MyHomeCardBoardState.Text = MyHomePagePresentation.StructuralText;
        }

        BuildExtraCards(state);
    }

    private static void FillHero(MyHomePoint? point, TextBlock value, TextBlock state)
    {
        value.Text = point?.MainText ?? "—";
        state.Text = point is null
            ? MyHomePagePresentation.NoReadingText
            : point.StateText;
    }

    private void FillCard(MyHomePoint? point, TextBlock value, TextBlock state,
        Ellipse dot, Button button)
    {
        value.Text = point?.MainText ?? "—";
        state.Text = point is null
            ? MyHomePagePresentation.NoReadingText
            : point.StateText;
        dot.Fill = (Brush)FindResource(
            point is null || point.Presence != MyHomePointPresence.Leitura
                ? "Muted"
                : point.Health == MyHomePointHealth.Normal ? "Success" : "Warning");
        button.IsEnabled = point is not null;
        if (point is not null)
            AutomationProperties.SetName(button, point.AccessibleName);
    }

    /// <summary>Cartões das peças além das 6 base (ventoinhas,
    /// bateria, rede): montados a cada retrato, depois dos cartões
    /// fixos do painel, com a mesma anatomia. Some junto no próximo
    /// retrato — a lista é reconstruída do zero.</summary>
    private void BuildExtraCards(MyHomeViewState state)
    {
        while (MyHomeCardsPanel.Children.Count > 6)
            MyHomeCardsPanel.Children.RemoveAt(6);
        var extras = state.Points
            .Where(p => !BaseKeys.Contains(p.Key) && p.Key != "placa-mae")
            .ToList();
        foreach (MyHomePoint point in extras)
        {
            var dot = new Ellipse
            {
                Width = 10,
                Height = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = (Brush)FindResource(
                    point.Presence != MyHomePointPresence.Leitura
                        ? "Muted"
                        : point.Health == MyHomePointHealth.Normal ? "Success" : "Warning"),
            };
            var head = new Grid();
            head.Children.Add(new TextBlock
            {
                Text = point.Name.ToUpperInvariant(),
                Style = (Style)FindResource("Label"),
                Margin = new Thickness(0),
                TextWrapping = TextWrapping.Wrap,
            });
            head.Children.Add(dot);
            var stack = new StackPanel();
            stack.Children.Add(head);
            stack.Children.Add(new TextBlock
            {
                Text = point.MainText ?? "—",
                FontSize = 24,
                FontWeight = FontWeights.SemiBold,
                FontFamily = (FontFamily)FindResource("Text"),
                Foreground = (Brush)FindResource("Fg"),
                Margin = new Thickness(0, 6, 0, 0),
            });
            stack.Children.Add(new TextBlock
            {
                Text = point.StateText,
                Style = (Style)FindResource("Caption"),
                Margin = new Thickness(0, 2, 0, 0),
            });
            var border = new Border
            {
                Background = (Brush)FindResource("Card"),
                BorderBrush = (Brush)FindResource("CardBorder"),
                BorderThickness = new Thickness(1),
                CornerRadius = (CornerRadius)FindResource("RadiusCard"),
                Padding = new Thickness(16),
                Child = stack,
            };
            var button = new Button
            {
                Style = (Style)FindResource("MyHomeCardButton"),
                Margin = new Thickness(6, 0, 0, 12),
                Content = border,
                Tag = point,
                TabIndex = point.TabOrder,
            };
            AutomationProperties.SetName(button, point.AccessibleName);
            button.Click += (_, _) => SelectPart(point, border, button);
            MyHomeCardsPanel.Children.Add(button);
        }
    }

    // ---------------- painel de detalhe (B7) ----------------

    private void SelectFromCard(string key, Border card, Button button)
    {
        if (Point(key) is { } point)
            SelectPart(point, card, button);
    }

    private void SelectPart(MyHomePoint point, Border card, FrameworkElement focusBack)
    {
        if (_selectedCard is not null)
            _selectedCard.BorderBrush = (Brush)FindResource("CardBorder");
        _selected = point;
        _selectedCard = card;
        _selectedFocusBack = focusBack;
        card.BorderBrush = (Brush)FindResource("Accent");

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
        if (_selectedCard is not null)
            _selectedCard.BorderBrush = (Brush)FindResource("CardBorder");
        _selectedCard = null;
        FrameworkElement? back = _selectedFocusBack;
        _selected = null;
        _selectedFocusBack = null;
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

    /// <summary>Painel de detalhe: à direita do painel em janela
    /// larga; no fluxo, abaixo do painel, em janela estreita
    /// (1120x660 e escala de 125 por cento incluídos).</summary>
    private void LayoutDetailPanel()
    {
        bool wide = MyHomeHeroCard.ActualWidth >= 860;
        Grid.SetColumn(MyHomeDetailPanel, wide ? 1 : 0);
        Grid.SetRow(MyHomeDetailPanel, wide ? 0 : 1);
        Grid.SetColumnSpan(MyHomeDetailPanel, wide ? 1 : 2);
        Grid.SetColumnSpan(MyHomePanelStack, wide ? 1 : 2);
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
