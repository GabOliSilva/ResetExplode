using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace ResetExplode;

/// <summary>Busca de páginas (Ctrl+K). Desde a D3c (ficha 1 §3) a
/// digitação mora no campo de 52 DENTRO da paleta (PaletteSearchBox);
/// a caixa da barra superior (PageSearchBox) é o gatilho visual que
/// abre a paleta e entrega o texto já digitado. O comportamento —
/// PageSearch.Filter, status ao vivo, setas/Enter/Esc/clique e o
/// fechamento por perda de foco (C-31) — é o de sempre, dirigido
/// pelo campo da paleta.</summary>
public partial class MainWindow
{
    private System.Windows.IInputElement? _focusBeforeSearch;
    // Limpeza programática ao abrir/fechar não é digitação: sem esta
    // trava, limpar o texto reescrevia o status ao vivo e o leitor
    // anunciava a contagem de resultados da busca já fechada.
    private bool _searchClearing;
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        ModifierKeys modifiers = Keyboard.Modifiers;
        if (PageSearch.IsSearchShortcut(
                e.Key == Key.K,
                modifiers.HasFlag(ModifierKeys.Control),
                modifiers.HasFlag(ModifierKeys.Shift),
                modifiers.HasFlag(ModifierKeys.Alt),
                modifiers.HasFlag(ModifierKeys.Windows)))
        {
            e.Handled = true;
            if (!PaletteSearchBox.IsKeyboardFocusWithin)
                _focusBeforeSearch = Keyboard.FocusedElement;
            OpenSearchPalette();
        }
    }

    // Abertura da paleta (D3c): o foco vai para o campo de busca
    // DENTRO dela e o texto que já estiver na caixa do topo é
    // aproveitado nesse campo — digitar no gatilho e seguir na
    // paleta é um gesto só. A atualização de resultados roda com
    // o painel já aberto (SetSearchPanelOpen dentro dela lê o foco
    // do campo da paleta).
    // A cópia do gatilho só vale na abertura A PARTIR DO FECHADO
    // (correção da devolução da PR #1255, bloqueante B1): com a
    // paleta já aberta, quem digita é a paleta e a caixa do topo
    // guarda texto vazio/antigo — copiar de novo apagaria a
    // digitação da sessão. Os gestos de reabertura passam por
    // esta função única (o Ctrl+K repetido e o clique na caixa
    // do topo, que move o foco e dispara o GotFocus dela), então
    // a guarda mora aqui: paleta aberta, a reabertura só devolve
    // o foco ao campo da paleta, sem tocar no texto.
    private void OpenSearchPalette()
    {
        if (PageSearchPanelOpen())
        {
            PaletteSearchBox.Focus();
            return;
        }
        _searchClearing = true;
        try { PaletteSearchBox.Text = PageSearchBox.Text; }
        finally { _searchClearing = false; }
        PaletteSearchBox.Focus();
        PaletteSearchBox.SelectAll();
        UpdatePageSearchResults();
    }

    private void PageSearchBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (PaletteSearchBox.IsKeyboardFocusWithin) return;
        if (!PageSearchPanelOpen())
            _focusBeforeSearch = Keyboard.FocusedElement is UIElement anterior
                && anterior != PageSearchBox ? anterior : _focusBeforeSearch;
        OpenSearchPalette();
    }

    // Clique na caixa do topo com a paleta já aberta (o foco já está
    // no campo da paleta, então o GotFocus não dispara de novo):
    // garante a abertura sem roubar o texto nem a seleção.
    private void PageSearchBox_PreviewMouseLeftButtonDown(object sender,
        MouseButtonEventArgs e)
    {
        if (PageSearchPanelOpen()) return;
        if (!PaletteSearchBox.IsKeyboardFocusWithin)
            _focusBeforeSearch = Keyboard.FocusedElement;
        OpenSearchPalette();
        e.Handled = true;
    }

    private bool PageSearchPanelOpen() => PageSearchPanel.IsVisible;

    private void PaletteSearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdatePageSearchResults();

    private void UpdatePageSearchResults()
    {
        if (_searchClearing || PageSearchResults == null) return;
        var catalogo = _settings.LowModeEnabled
            ? LowMode.SearchCatalog : PageSearch.Catalog;
        var results = PageSearch.Filter(PaletteSearchBox.Text,
            PageSearch.VisibleEntries(_myHomeKind, catalogo));
        PageSearchResults.ItemsSource = results;
        PageSearchResults.SelectedIndex = results.Count > 0 ? 0 : -1;
        SetSearchPanelOpen(PaletteSearchBox.IsKeyboardFocusWithin);
        PageSearchStatus.Text = PageSearch.StatusText(results.Count,
            (PageSearchResults.SelectedItem as PageSearchEntry)?.Title);
        UpdateSearchOpenHint();
    }

    // Botão limpar do campo da paleta (30×30 da referência): apaga
    // o texto e mantém foco e paleta aberta para digitar de novo.
    private void PaletteSearchClear_Click(object sender, RoutedEventArgs e)
    {
        _searchClearing = true;
        try { PaletteSearchBox.Text = ""; }
        finally { _searchClearing = false; }
        PaletteSearchBox.Focus();
        UpdatePageSearchResults();
    }

    // Painel e véu andam juntos: o véu escurece o conteúdo atrás da
    // paleta (pele Mac) e some com ela em todo caminho de fechamento
    // (abrir página, Esc, perda de foco). Fechar também apaga a linha
    // do destino no rodapé — ela é da seleção da sessão que acabou.
    private void SetSearchPanelOpen(bool open)
    {
        // O snapshot do embaçado é capturado ANTES de véu e painel
        // aparecerem (a captura enxerga a janela como ela está) e
        // descartado em todo fechamento.
        if (open) CaptureSearchBackdrop();
        else ClearSearchBackdrop();
        PageSearchPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        PageSearchVeil.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open) PageSearchOpenHint.Visibility = Visibility.Collapsed;
    }

    // Embaçado real da paleta (D2, decisão da Pesquisa A §7.1):
    // snapshot + blur 100% WPF nativo. Captura o conteúdo da janela
    // em RenderTargetBitmap a 0,30× de escala, aplica BlurEffect
    // gaussiano (Radius 18, RenderingBias Quality) UMA vez sobre a
    // imagem estática, congela o resultado e exibe na camada entre
    // o véu e o painel — o painel segue nítido, sem efeito. Nunca
    // blur vivo por frame. Divergência nomeada da rota nativa: sem
    // o saturate 1.5 da referência (BlurEffect não satura).
    // Quedas obrigatórias para o véu sólido atual, sem exceção
    // visível: alto contraste do Windows, Modo Low ativo, render
    // tier 0 e qualquer falha/exceção na captura.
    private void CaptureSearchBackdrop()
    {
        if (PageSearchBlurLayer.Visibility == Visibility.Visible) return;
        ClearSearchBackdrop();
        try
        {
            if (SystemParameters.HighContrast) return;
            if (_settings.LowModeEnabled) return;
            if ((RenderCapability.Tier >> 16) == 0) return;
            double width = Root.ActualWidth;
            double height = Root.ActualHeight;
            if (width <= 0 || height <= 0) return;
            var dpi = VisualTreeHelper.GetDpi(Root);
            const double scale = 0.30;
            int pixelWidth = Math.Max(1,
                (int)Math.Round(width * scale * dpi.DpiScaleX));
            int pixelHeight = Math.Max(1,
                (int)Math.Round(height * scale * dpi.DpiScaleY));
            var raw = new RenderTargetBitmap(pixelWidth, pixelHeight,
                96 * scale * dpi.DpiScaleX, 96 * scale * dpi.DpiScaleY,
                PixelFormats.Pbgra32);
            raw.Render(Root);
            // A camada cobre só a linha 1 (abaixo da barra de título
            // de 48 DIP): recorta a faixa da barra do snapshot para a
            // imagem exibida casar com o conteúdo atrás do véu.
            int cropY = Math.Min(pixelHeight - 1,
                (int)Math.Round(48 * scale * dpi.DpiScaleY));
            var cropped = new CroppedBitmap(raw,
                new Int32Rect(0, cropY, pixelWidth, pixelHeight - cropY));
            // O holder vive em DIP, NÃO em pixels (correção B1 da
            // devolução da PR #1251): ele tem o tamanho de exibição
            // da fonte recortada — largura Root.ActualWidth, altura
            // Root.ActualHeight − 48 (a faixa recortada acima). O
            // RenderTargetBitmap final converte esse tamanho DIP
            // para os pixels do raw pelo DpiX/DpiY dele, e o borrado
            // cobre a camada inteira na escala certa. Dimensionar o
            // holder com pixelWidth/pixelHeight comprimia o borrado
            // em ~30% × 30% do canto superior esquerdo.
            var holder = new Image
            {
                Source = cropped,
                Width = width,
                Height = height - 48,
                Effect = new BlurEffect
                {
                    Radius = 18,
                    KernelType = KernelType.Gaussian,
                    RenderingBias = RenderingBias.Quality,
                },
            };
            holder.Measure(new Size(width, height - 48));
            holder.Arrange(new Rect(0, 0, width, height - 48));
            var blurred = new RenderTargetBitmap(pixelWidth, pixelHeight - cropY,
                raw.DpiX, raw.DpiY, PixelFormats.Pbgra32);
            blurred.Render(holder);
            blurred.Freeze();
            PageSearchBlurLayer.Source = blurred;
            PageSearchBlurLayer.Visibility = Visibility.Visible;
        }
        catch
        {
            // Falha na captura nunca quebra o Ctrl+K: véu sólido.
            ClearSearchBackdrop();
        }
    }

    private void ClearSearchBackdrop()
    {
        PageSearchBlurLayer.Source = null;
        PageSearchBlurLayer.Visibility = Visibility.Collapsed;
    }

    // Rodapé da paleta: "Abrir <destino> — Enter" acompanha a seleção,
    // como o status ao vivo — as setas mudam a seleção sem mover o
    // foco, então os dois textos são atualizados nos mesmos pontos.
    private void UpdateSearchOpenHint()
    {
        if (PageSearchResults.SelectedItem is PageSearchEntry entry)
        {
            PageSearchOpenName.Text = entry.Title;
            PageSearchOpenHint.Visibility = Visibility.Visible;
        }
        else
        {
            PageSearchOpenHint.Visibility = Visibility.Collapsed;
        }
    }

    private void PaletteSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                MovePageSearchSelection(1);
                e.Handled = true;
                break;
            case Key.Up:
                MovePageSearchSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                if (PageSearchResults.SelectedItem is PageSearchEntry entry)
                    OpenPageSearchEntry(entry);
                e.Handled = true;
                break;
            case Key.Escape:
                ClosePageSearch();
                e.Handled = true;
                break;
        }
    }

    private void MovePageSearchSelection(int delta)
    {
        int count = PageSearchResults.Items.Count;
        if (count == 0) return;
        int next = PageSearchResults.SelectedIndex + delta;
        PageSearchResults.SelectedIndex = Math.Clamp(next, 0, count - 1);
        PageSearchResults.ScrollIntoView(PageSearchResults.SelectedItem);
        PageSearchStatus.Text = PageSearch.StatusText(count,
            (PageSearchResults.SelectedItem as PageSearchEntry)?.Title);
        UpdateSearchOpenHint();
    }

    private void PageSearchResults_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (PageSearchResults.SelectedItem is PageSearchEntry entry)
            OpenPageSearchEntry(entry);
    }

    private void PageSearchResults_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && PageSearchResults.SelectedItem is PageSearchEntry entry)
        {
            OpenPageSearchEntry(entry);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ClosePageSearch();
            e.Handled = true;
        }
    }

    private void ClearPageSearch()
    {
        _searchClearing = true;
        try { PaletteSearchBox.Text = ""; PageSearchBox.Text = ""; }
        finally { _searchClearing = false; }
        PageSearchStatus.Text = "";
    }

    private void OpenPageSearchEntry(PageSearchEntry entry)
    {
        SetSearchPanelOpen(false);
        ClearPageSearch();
        if (FindName(entry.NavName) is RadioButton nav)
        {
            nav.IsChecked = true; // dispara Nav_Checked, título e carregamento
            // Um canal só: o foco no item de navegação já anuncia nome e
            // estado; AnnounceTerminal + título ao vivo repetiam o fato.
            nav.Focus();
        }
    }

    private void PaletteSearchBox_LostKeyboardFocus(object sender,
        KeyboardFocusChangedEventArgs e) =>
        HideSearchPanelOnFocusLeave(e.NewFocus as DependencyObject);

    private void PageSearchResults_LostKeyboardFocus(object sender,
        KeyboardFocusChangedEventArgs e) =>
        HideSearchPanelOnFocusLeave(e.NewFocus as DependencyObject);

    // Tab ou clique fora fecha o painel (antes ficava aberto sobre o
    // conteúdo); foco indo para dentro da busca mantém. A lista de
    // resultados precisa da mesma regra do campo (C-31): tabular dela
    // para fora da paleta não disparava o tratador do campo, que já
    // tinha perdido o foco para a lista, e o painel ficava órfão.
    // Desde a D3c o campo da regra é o da paleta (PaletteSearchBox).
    // A caixa do topo também mantém aberto: ela é o gatilho da
    // busca — o clique nela move o foco para ela (este Lost dispara
    // antes do GotFocus dela) e o GotFocus devolve o foco à paleta
    // na hora; fechar aqui faria a reabertura parecer abertura a
    // partir do fechado e a cópia do gatilho apagaria a digitação
    // da sessão (devolução da PR #1255, B1, caminho do clique).
    private void HideSearchPanelOnFocusLeave(DependencyObject? next)
    {
        if (next != null &&
            (next == PaletteSearchBox || next == PageSearchResults ||
             next == PageSearchBox ||
             IsDescendantOf(next, PageSearchPanel)))
            return;
        SetSearchPanelOpen(false);
        // Saiu da busca sem Esc: o destino antigo não vale para a
        // próxima abertura por clique.
        _focusBeforeSearch = null;
    }

    private static bool IsDescendantOf(DependencyObject child, DependencyObject parent)
    {
        for (DependencyObject? current = child; current != null;
             current = System.Windows.Media.VisualTreeHelper.GetParent(current))
            if (current == parent) return true;
        return false;
    }

    private void ClosePageSearch()
    {
        SetSearchPanelOpen(false);
        ClearPageSearch();
        // Esc devolve o foco a onde a pessoa estava antes do Ctrl+K.
        // Consome e limpa: sem limpar, um Esc futuro (busca aberta por
        // clique) devolvia o foco a elemento de outra sessão de busca.
        System.Windows.IInputElement? before = _focusBeforeSearch;
        _focusBeforeSearch = null;
        if (before is UIElement previous && previous.Focus())
            return;
        // Sem elemento anterior focável, o foco vai para a página atual
        // na navegação (não só o painel): cair na janela faz o leitor
        // de tela/teclado recomeçar do topo.
        foreach (PageSearchEntry entry in PageSearch.Catalog)
            if (FindName(entry.NavName) is RadioButton current &&
                current.IsChecked == true && current.Focus())
                return;
        if (FindName("NavDash") is RadioButton nav && nav.Focus())
            return;
        Focus();
    }
}

