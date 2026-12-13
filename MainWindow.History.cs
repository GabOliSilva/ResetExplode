using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace ResetExplode;

/// <summary>Histórico unificado e central de recomendações baseados em eventos locais.</summary>
public partial class MainWindow
{
    private string? _historyCategory;

    private void RefreshHistory()
    {
        IReadOnlyList<HistoryEvent> all = History.QuerySafe(take: HistoryStore.MaxEvents);
        IReadOnlyList<HistoryEvent> shown = HistoryPresentation.Filter(all, _historyCategory);

        ChkThermalAlerts.IsChecked = _settings.ThermalAlertsEnabled;
        ChkBatteryAlerts.IsChecked = _settings.BatteryAlertsEnabled;
        HistorySummary.Text = HistoryPresentation.Summary(
            all.Count, shown.Count, _historyCategory, History.LoadWarningSafe);
        HistoryList.ItemsSource = HistoryPresentation.Rows(shown);
        RecommendationList.ItemsSource = RecommendationEngine.Build(all);
    }

    private void HistoryFilter_Click(object sender, RoutedEventArgs e)
    {
        string? tag = (sender as FrameworkElement)?.Tag as string;
        _historyCategory = string.IsNullOrWhiteSpace(tag) ? null : tag;
        RefreshHistory();
    }

    private void BtnHistoryRefresh_Click(object sender, RoutedEventArgs e) => RefreshHistory();

    private void BtnHistoryExport_Click(object sender, RoutedEventArgs e)
    {
        string? json = History.ExportJsonSafe();
        if (json == null)
        {
            HistorySummary.Text = "Não foi possível exportar o histórico.";
            return;
        }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar histórico",
            Filter = "Histórico JSON (*.json)|*.json",
            DefaultExt = ".json",
            FileName = "reset-explode-historico.json",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, json);
            HistorySummary.Text = "Histórico exportado para o arquivo escolhido.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HistorySummary.Text = "Não foi possível gravar o arquivo do histórico: " + ex.Message;
        }
    }

    private void BtnHistoryClear_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(this,
            "Apagar todo o histórico local e as recomendações derivadas dele? " +
            "Isso não apaga configurações nem relatórios já exportados, e não pode ser desfeito.",
            "RESET EXPLODE · Limpar histórico", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;
        bool ok = History.ClearSafe();
        RefreshHistory();
        if (!ok) HistorySummary.Text = "Não foi possível limpar o histórico.";
    }

    private void ThermalAlerts_Changed(object sender, RoutedEventArgs e)
    {
        _settings.ThermalAlertsEnabled = ChkThermalAlerts.IsChecked == true;
        _settings.Save();
        if (!_settings.ThermalAlertsEnabled) _thermalAlerts.Reset();
    }

    private void BatteryAlerts_Changed(object sender, RoutedEventArgs e)
    {
        _settings.BatteryAlertsEnabled = ChkBatteryAlerts.IsChecked == true;
        _settings.Save();
        if (!_settings.BatteryAlertsEnabled) _batteryAlerts.Reset();
    }

    private void RecommendationAction_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string page) return;
        string? navName = HistoryPresentation.NavNameFor(page);
        if (navName == null) return; // etiqueta fora do padrão Page...: nada a abrir
        RadioButton? nav = FindName(navName) as RadioButton;
        if (nav != null)
            nav.IsChecked = true; // dispara Nav_Checked, título e carregamento da página
        else
            ShowPage(page);
    }
}
