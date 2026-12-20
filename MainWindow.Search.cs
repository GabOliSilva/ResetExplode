using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ResetExplode;

/// <summary>Busca de páginas da barra superior (Ctrl+K).</summary>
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
            if (!PageSearchBox.IsKeyboardFocusWithin)
                _focusBeforeSearch = Keyboard.FocusedElement;
            PageSearchBox.Focus();
            PageSearchBox.SelectAll();
            UpdatePageSearchResults();
        }
    }

    private void PageSearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdatePageSearchResults();

    private void PageSearchBox_GotFocus(object sender, RoutedEventArgs e) =>
        UpdatePageSearchResults();

    private void UpdatePageSearchResults()
    {
        if (_searchClearing || PageSearchResults == null) return;
        var catalogo = _settings.LowModeEnabled
            ? LowMode.SearchCatalog : PageSearch.Catalog;
        var results = PageSearch.Filter(PageSearchBox.Text,
            PageSearch.VisibleEntries(_myHomeKind, catalogo));
        PageSearchResults.ItemsSource = results;
        PageSearchResults.SelectedIndex = results.Count > 0 ? 0 : -1;
        SetSearchPanelOpen(PageSearchBox.IsKeyboardFocusWithin);
        PageSearchStatus.Text = PageSearch.StatusText(results.Count,
            (PageSearchResults.SelectedItem as PageSearchEntry)?.Title);
        UpdateSearchOpenHint();
    }

    // Painel e véu andam juntos: o véu escurece o conteúdo atrás da
    // paleta (pele Mac) e some com ela em todo caminho de fechamento
    // (abrir página, Esc, perda de foco). Fechar também apaga a linha
    // do destino no rodapé — ela é da seleção da sessão que acabou.
    private void SetSearchPanelOpen(bool open)
    {
        PageSearchPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        PageSearchVeil.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open) PageSearchOpenHint.Visibility = Visibility.Collapsed;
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

    private void PageSearchBox_KeyDown(object sender, KeyEventArgs e)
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
        try { PageSearchBox.Text = ""; }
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

    private void PageSearchBox_LostKeyboardFocus(object sender,
        KeyboardFocusChangedEventArgs e) =>
        HideSearchPanelOnFocusLeave(e.NewFocus as DependencyObject);

    private void PageSearchResults_LostKeyboardFocus(object sender,
        KeyboardFocusChangedEventArgs e) =>
        HideSearchPanelOnFocusLeave(e.NewFocus as DependencyObject);

    // Tab ou clique fora fecha o painel (antes ficava aberto sobre o
    // conteúdo); foco indo para dentro da busca mantém. A lista de
    // resultados precisa da mesma regra da caixa (C-31): tabular dela
    // para a barra superior não disparava o tratador da caixa, que já
    // tinha perdido o foco para a lista, e o painel ficava órfão.
    private void HideSearchPanelOnFocusLeave(DependencyObject? next)
    {
        if (next != null &&
            (next == PageSearchBox || next == PageSearchResults ||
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

