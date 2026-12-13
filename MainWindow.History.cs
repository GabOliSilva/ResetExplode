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

    private void ThermalAlerts_Changed(object sender, RoutedEventArgs e)
    {
        _settings.ThermalAlertsEnabled = ChkThermalAlerts.IsChecked == true;
        _settings.Save();
        if (!_settings.ThermalAlertsEnabled) _thermalAlerts.Reset();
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
