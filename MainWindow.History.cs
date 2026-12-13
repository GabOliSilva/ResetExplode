using System.Windows;
using System.Windows.Controls;

namespace ResetExplode;

/// <summary>Histórico unificado e central de recomendações baseados em eventos locais.</summary>
public partial class MainWindow
{
    public sealed record HistoryRow(string When, string Category, string Title, string Summary, string Severity)
    {
        public string Headline => $"{When} · {Category.ToUpperInvariant()} · {Severity.ToUpperInvariant()}";
    }

    private string? _historyCategory;

    private void RefreshHistory()
    {
        IReadOnlyList<HistoryEvent> all = History.QuerySafe(take: HistoryStore.MaxEvents);
        IReadOnlyList<HistoryEvent> shown = _historyCategory == null
            ? all.Take(100).ToList()
            : all.Where(e => e.Category.Equals(_historyCategory, StringComparison.OrdinalIgnoreCase)).Take(100).ToList();

        HistorySummary.Text = all.Count == 0
            ? "Nenhum evento registrado ainda. Benchmarks, relatórios, diagnósticos e verificações passarão a aparecer aqui."
            : $"{all.Count} evento(s) no histórico local · mostrando {shown.Count} mais recente(s)" +
              (_historyCategory == null ? "." : $" da categoria {_historyCategory}.");
        if (History.LoadWarningSafe is string warning)
            HistorySummary.Text += " " + warning;

        HistoryList.ItemsSource = shown.Select(e => new HistoryRow(
            e.TimestampUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
            e.Category,
            e.Title,
            e.Summary,
            e.Severity)).ToList();

        RecommendationList.ItemsSource = RecommendationEngine.Build(all);
    }

    private void HistoryFilter_Click(object sender, RoutedEventArgs e)
    {
        string? tag = (sender as FrameworkElement)?.Tag as string;
        _historyCategory = string.IsNullOrWhiteSpace(tag) ? null : tag;
        RefreshHistory();
    }

    private void BtnHistoryRefresh_Click(object sender, RoutedEventArgs e) => RefreshHistory();

    private void RecommendationAction_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string page) return;
        RadioButton? nav = FindName("Nav" + page[4..]) as RadioButton;
        if (nav != null)
            nav.IsChecked = true; // dispara Nav_Checked, título e carregamento da página
        else
            ShowPage(page);
    }
}
