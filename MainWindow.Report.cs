using System.Windows;
using System.Windows.Controls;

namespace ResetExplode;

/// <summary>
/// Página Relatório: o lugar único para exportar (pedido de
/// Gabriel em 2026-12-17). O botão principal gera o mesmo relatório
/// da página Sistema pelo núcleo compartilhado; os itens individuais
/// abrem a página de origem, onde o botão de cada export continua.
/// O pacote "exportar tudo de uma vez" entra em frente própria.
/// </summary>
public partial class MainWindow
{
    private async void BtnReportMain_Click(object sender, RoutedEventArgs e)
    {
        string? path = await ExportMainReportAsync(BtnReportMain);
        ReportPageStatus.Text = path != null
            ? $"Relatório salvo em {path}. Envie esse arquivo para quem está te ajudando."
            : "O relatório não foi salvo. Se você cancelou, é só tentar de novo.";
    }

    /// <summary>Abre a página de origem de um export individual
    /// marcando o item de navegação dela (o Nav_Checked mostra a
    /// página e carrega o que ela precisa).</summary>
    private void BtnReportGoto_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string page }) return;
        if (HistoryPresentation.NavNameFor(page) is { } navName
            && FindName(navName) is RadioButton nav)
            nav.IsChecked = true;
    }
}
