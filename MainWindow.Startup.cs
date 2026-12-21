using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>Aba RESET FERRAMENTAS · Inicialização: programas que abrem junto com o Windows.</summary>
public partial class MainWindow
{
    /// <summary>Geração da varredura de inicialização: varredura nova
    /// invalida a anterior (alternar/remover/restaurar disparam outra),
    /// e resultado de varredura velha nunca sobrescreve lista nem foco.</summary>
    private int _startupScanGen;

    private void ScanStartup(bool anunciar = false,
        string? focusKey = null, int focusIndex = -1) =>
        _ = ScanStartupContidoAsync(anunciar, focusKey, focusIndex);

    /// <summary>Rede de segurança da varredura: falha inesperada fora
    /// do caminho tratado registra no log em vez de escapar do
    /// fire-and-forget (mesmo padrão de ScanUsbContidoAsync).</summary>
    private async Task ScanStartupContidoAsync(bool anunciar,
        string? focusKey, int focusIndex)
    {
        try { await ScanStartupAsync(anunciar, focusKey, focusIndex); }
        catch (Exception ex)
        {
            AppLog.Warn("inicializacao", "Falha ao varrer programas de inicialização.", ex);
        }
    }

    private async Task ScanStartupAsync(bool anunciar,
        string? focusKey, int focusIndex)
    {
        int gen = ++_startupScanGen;
        List<StartupEntry> list;
        IReadOnlyList<string> failedSources;
        try
        {
            // StartupManager.List abre chaves do registro por item,
            // lê metadados de arquivo e resolve atalhos via COM: fora
            // da UI — a varredura síncrona congelava a janela na
            // abertura da aba e após cada ação (mesmo perfil do P0;
            // a página Otimização já lista assim, em Task.Run).
            var scan = await Task.Run(() =>
            {
                var l = StartupManager.List(out var f);
                return (List: l, Failed: f);
            });
            list = scan.List;
            failedSources = scan.Failed;
        }
        catch (Exception ex)
        {
            // Mesma guarda do caminho de sucesso (padrão ScanUsbAsync):
            // erro de varredura velha não sobrescreve a tela da nova,
            // e janela fechada não recebe texto nem anúncio.
            if (gen != _startupScanGen || _closed) return;
            AppLog.Warn("inicializacao", "Falha ao listar programas de inicialização.", ex);
            StartupResult.Text = $"Não foi possível listar: {UserErrorText.From(ex)}";
            // Estado de erro desenhado (S11, ficha #33): a mesma
            // mensagem ganha a caixa com tinta e ponto de erro; a
            // caixa de vazio não fala junto de uma falha de listagem.
            StartupErrorText.Text = StartupResult.Text;
            StartupErrorState.Visibility = Visibility.Visible;
            StartupEmptyState.Visibility = Visibility.Collapsed;
            if (anunciar) AnnounceTerminal(StartupResult.Text); return;
        }
        if (gen != _startupScanGen || _closed) return;

        StartupList.ItemsSource = list;
        int on = list.Count(e => e.Enabled && !e.ApprovalUnreadable);
        int stateUnread = list.Count(e => e.ApprovalUnreadable);
        StartupSummary.Text = StartupPresentation.Summary(list.Count, on, stateUnread, failedSources);
        // Estados desenhados (S11, ficha #32/#33): sucesso recolhe a
        // caixa de erro; o bloco de vazio só aparece com a lista
        // vazia E nenhuma fonte falhou — com falha, quem fala é o
        // resumo honesto acima, não o vazio.
        StartupErrorState.Visibility = Visibility.Collapsed;
        StartupEmptyState.Visibility = list.Count == 0 && failedSources.Count == 0
            ? Visibility.Visible : Visibility.Collapsed;
        bool restoreHadFocus = BtnStartupRestore.IsKeyboardFocusWithin;
        SetEnabledKeepingFocus(BtnStartupRestore, _settings.StartupRemoved.Count > 0);
        if (restoreHadFocus && !BtnStartupRestore.IsEnabled)
        {
            // Restaurar o último removido desabilita o botão focado
            // para sempre: sem destino, o teclado voltava ao começo
            // da janela. O destino é ATUALIZAR, vizinho sempre ativo.
            _focusToRestore.Remove(BtnStartupRestore);
            BtnStartupScan.Focus();
        }
        BtnStartupRestore.Content = StartupPresentation.RestoreLabel(_settings.StartupRemoved.Count);
        System.Windows.Automation.AutomationProperties.SetName(BtnStartupRestore,
            StartupPresentation.RestoreAccessibleName(_settings.StartupRemoved.Count));
        if (anunciar) AnnounceTerminal(StartupSummary.Text);
        // Reconstruir a lista destruía o controle focado e o teclado
        // voltava para o começo da janela: devolve o foco à mesma
        // entrada (ou a quem ocupou o lugar da removida).
        int focus = StartupPresentation.FocusIndex(
            list.Select(e => StartupPresentation.EntryKey(e.Name, e.Source, e.Command)).ToList(),
            focusKey, focusIndex);
        if (focus >= 0)
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Background,
                () => FocusStartupCheckBox(focus));
    }

    private void FocusStartupCheckBox(int index)
    {
        StartupList.UpdateLayout();
        if (StartupList.ItemContainerGenerator.ContainerFromIndex(index)
                is not FrameworkElement container) return;
        FindCheckBox(container)?.Focus();
    }

    private static CheckBox? FindCheckBox(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is CheckBox box) return box;
            if (FindCheckBox(child) is { } found) return found;
        }
        return null;
    }

    private void BtnStartupScan_Click(object sender, RoutedEventArgs e)
    {
        StartupResult.Text = "";
        ScanStartup(anunciar: true);
    }

    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: StartupEntry item } box) return;
        bool turnOn = box.IsChecked == true;
        if (StartupPresentation.NeedsAdmin(item.Machine) && !RequireAdmin(AdminAction.ToggleMachineStartup)) { box.IsChecked = item.Enabled; AnnounceTerminal($"{item.Name}: requer administrador; nenhuma alteração foi feita."); return; }
        try
        {
            StartupManager.SetEnabled(item, turnOn);
            StartupResult.Text = StartupPresentation.ToggleResult(item.Name, turnOn);
            History.RecordSafe("sistema", "Inicialização",
                StartupPresentation.HistoryToggle(item.Name, turnOn), "sucesso");
        }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao alternar programa de inicialização.", ex); StartupResult.Text = StartupPresentation.ToggleFailed(item.Name, UserErrorText.From(ex)); }
        AnnounceTerminal(StartupResult.Text);
        ScanStartup(focusKey: StartupPresentation.EntryKey(item.Name, item.Source, item.Command));
    }

    private void StartupRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: StartupEntry item }) return;
        if (StartupPresentation.NeedsAdmin(item.Machine) && !RequireAdmin(AdminAction.RemoveMachineStartup)) return;
        int removedIndex = (StartupList.ItemsSource as IEnumerable<StartupEntry>)?
            .ToList().FindIndex(e => ReferenceEquals(e, item)) ?? -1;
        var r = MessageBox.Show(this, StartupPresentation.RemoveConfirm(item.Name, item.Command),
                                "Inicialização", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        try
        {
            _settings.StartupRemoved.Add(StartupManager.Remove(item));
            try
            {
                _settings.Save();
                StartupResult.Text = StartupPresentation.RemoveResult(item.Name);
            }
            catch (Exception saveEx)
            {
                // A entrada já saiu: dizer "falhou ao remover" era falso
                // e o registro de restauração só existe em memória.
                AppLog.Warn("inicializacao", "Removido, mas o registro de restauração não foi gravado.", saveEx);
                StartupResult.Text = $"{item.Name} foi removido, mas não consegui gravar o registro de restauração ({UserErrorText.From(saveEx)}). Não feche o programa antes de tentar de novo, ou a restauração se perde.";
            }
            History.RecordSafe("sistema", "Inicialização",
                StartupPresentation.HistoryRemove(item.Name), "sucesso");
        }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao remover programa de inicialização.", ex); StartupResult.Text = StartupPresentation.RemoveFailed(item.Name, UserErrorText.From(ex)); }
        AnnounceTerminal(StartupResult.Text);
        ScanStartup(focusIndex: removedIndex);
    }

    private void BtnStartupRestore_Click(object sender, RoutedEventArgs e)
    {
        var removed = _settings.StartupRemoved;
        if (removed.Count == 0) return;
        // Só o lote exibido na confirmação volta neste clique.
        var batch = removed.Take(StartupPresentation.RestoreBatchSize).ToList();
        if (StartupPresentation.RestoreNeedsAdmin(batch.Select(b => b.Machine)) && !RequireAdmin(AdminAction.RestoreMachineStartup)) return;
        var r = MessageBox.Show(this, StartupPresentation.RestoreConfirm(removed),
                                "Inicialização", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;

        var failed = new List<string>();
        foreach (var b in batch)
        {
            try { StartupManager.Restore(b); removed.Remove(b); }
            catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao restaurar programa de inicialização.", ex); failed.Add($"{b.Name} ({UserErrorText.From(ex)})"); }
        }
        string saveWarning = "";
        try { _settings.Save(); }
        catch (Exception saveEx)
        {
            AppLog.Warn("inicializacao", "Restauração feita, mas a lista atualizada não foi gravada.", saveEx);
            saveWarning = $" Não consegui gravar a lista atualizada ({UserErrorText.From(saveEx)}); ao reabrir, itens já restaurados podem reaparecer na lista.";
        }
        StartupResult.Text = StartupPresentation.RestoreResult(failed) + saveWarning;
        int restoredCount = batch.Count - failed.Count;
        if (restoredCount > 0 || failed.Count > 0)
            History.RecordSafe("sistema", "Inicialização",
                StartupPresentation.HistoryRestore(restoredCount, failed.Count),
                failed.Count == 0 ? "sucesso" : "aviso");
        AnnounceTerminal(StartupResult.Text);
        ScanStartup();
    }
}

