using System.Windows;
using System.Windows.Controls;

namespace ResetExplode;

/// <summary>Aba RESET FERRAMENTAS · Inicialização: programas que abrem junto com o Windows.</summary>
public partial class MainWindow
{
    private void ScanStartup(bool anunciar = false)
    {
        List<StartupEntry> list;
        try { list = StartupManager.List(); }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao listar programas de inicialização.", ex); StartupResult.Text = $"Não foi possível listar: {UserErrorText.From(ex)}"; if (anunciar) AnnounceTerminal(StartupResult.Text); return; }

        StartupList.ItemsSource = list;
        int on = list.Count(e => e.Enabled);
        StartupSummary.Text = StartupPresentation.Summary(list.Count, on);
        SetEnabledKeepingFocus(BtnStartupRestore, _settings.StartupRemoved.Count > 0);
        BtnStartupRestore.Content = StartupPresentation.RestoreLabel(_settings.StartupRemoved.Count);
        System.Windows.Automation.AutomationProperties.SetName(BtnStartupRestore,
            StartupPresentation.RestoreAccessibleName(_settings.StartupRemoved.Count));
        if (anunciar) AnnounceTerminal(StartupSummary.Text);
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
        }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao alternar programa de inicialização.", ex); StartupResult.Text = StartupPresentation.ToggleFailed(item.Name, UserErrorText.From(ex)); }
        AnnounceTerminal(StartupResult.Text);
        ScanStartup();
    }

    private void StartupRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: StartupEntry item }) return;
        if (StartupPresentation.NeedsAdmin(item.Machine) && !RequireAdmin(AdminAction.RemoveMachineStartup)) return;
        var r = MessageBox.Show(this, StartupPresentation.RemoveConfirm(item.Name, item.Command),
                                "Inicialização", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        try
        {
            _settings.StartupRemoved.Add(StartupManager.Remove(item));
            _settings.Save();
            StartupResult.Text = StartupPresentation.RemoveResult(item.Name);
        }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao remover programa de inicialização.", ex); StartupResult.Text = StartupPresentation.RemoveFailed(item.Name, UserErrorText.From(ex)); }
        AnnounceTerminal(StartupResult.Text);
        ScanStartup();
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
        _settings.Save();
        StartupResult.Text = StartupPresentation.RestoreResult(failed);
        AnnounceTerminal(StartupResult.Text);
        ScanStartup();
    }
}
