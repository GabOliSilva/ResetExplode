using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ResetExplode;

/// <summary>
/// Página Relatório: o lugar único para exportar (pedido de
/// Gabriel em 2026-12-17). O botão principal gera o mesmo relatório
/// da página Sistema pelo núcleo compartilhado; os itens individuais
/// abrem a página de origem, onde o botão de cada export continua;
/// e o pacote "tudo de uma vez" junta em um zip só o que já existe,
/// avisando o que ficou de fora — nunca arquivo vazio fingindo ser
/// export. Tudo segue anonimizado, como nas exportações de origem.
/// </summary>
public partial class MainWindow
{
    private async void BtnReportMain_Click(object sender, RoutedEventArgs e)
    {
        string? path = await ExportMainReportAsync(BtnReportMain);
        ReportPageStatus.Text = path != null
            ? $"Relatório salvo em {path}. Envie esse arquivo para quem está te ajudando."
            : "O relatório não foi salvo. Se você cancelou, é só tentar de novo.";
        AnnounceTerminal(ReportPageStatus.Text);
    }

    /// <summary>Abre a página de origem de um export individual
    /// marcando o item de navegação dela (o Nav_Checked mostra a
    /// página e carrega o que ela precisa).</summary>
    private void BtnReportGoto_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string page }) return;
        if (_settings.LowModeEnabled && !LowMode.IsPageVisible(page))
        {
            // C-19: no Low, item individual nao leva a pagina fora
            // do mapa simples (gargalo/overclock); explica no lugar.
            ReportPageStatus.Text =
                "Essa área fica no modo completo. No modo Low, use o " +
                "relatório principal, que já junta o essencial.";
            AnnounceTerminal(ReportPageStatus.Text);
            return;
        }
        if (HistoryPresentation.NavNameFor(page) is { } navName
            && FindName(navName) is RadioButton nav)
            nav.IsChecked = true;
    }

    private async void BtnReportBundle_Click(object sender, RoutedEventArgs e)
    {
        string? historyJson = History.ExportJsonSafe();
        var available = new Dictionary<ReportExportKind, bool>
        {
            [ReportExportKind.MainReport] = true,
            [ReportExportKind.HistoryJson] = historyJson != null,
            [ReportExportKind.SessionSensorsCsv] = _session.Samples.Count > 0,
            [ReportExportKind.BottleneckCsv] =
                ReportPage.ExportIncludedInBundle(
                    ReportExportKind.BottleneckCsv,
                    _settings.LowModeEnabled, _lastBnSession != null),
            [ReportExportKind.EpisodeSummary] =
                ReportPage.ExportIncludedInBundle(
                    ReportExportKind.EpisodeSummary,
                    _settings.LowModeEnabled, true),
            [ReportExportKind.Preferences] = true,
            [ReportExportKind.NotebookSummary] =
                _notebook != null && _notebookVerdict != null,
        };
        var plan = ReportPage.BundlePlan(available);
        var skipped = ReportPage.BundleSkipped(available);
        if (plan.Count == 0)
        {
            ReportPageStatus.Text = ReportPage.BundleSummary(plan, skipped);
            AnnounceTerminal(ReportPageStatus.Text);
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar tudo de uma vez",
            Filter = "Pacote ZIP (*.zip)|*.zip",
            DefaultExt = ".zip",
            FileName = ReportPage.BundleFileName(DateTime.Now),
        };
        if (dlg.ShowDialog(this) != true) return;

        DisableKeepingFocus(BtnReportBundle);
        BtnReportBundle.Content = "JUNTANDO…";
        AnnounceImmediate("Juntando os relatórios em um arquivo só…");
        try
        {
            var contents = new Dictionary<string, string>();
            foreach (ReportExportItem item in plan)
            {
                string? text = item.Kind switch
                {
                    ReportExportKind.MainReport => ReportBuilder.Render(
                        DiskPresentation.ReportFormat(".html"),
                        await BuildReportDataAsync()),
                    ReportExportKind.HistoryJson => historyJson,
                    ReportExportKind.SessionSensorsCsv => _session.ToCsv(),
                    ReportExportKind.BottleneckCsv =>
                        SessionExport.Csv(_lastBnSession!),
                    ReportExportKind.EpisodeSummary =>
                        await BuildEpisodePackAsync(),
                    ReportExportKind.Preferences =>
                        SettingsTransfer.Export(_settings),
                    ReportExportKind.NotebookSummary => NotebookProfile.ShareText(
                        _notebook!.Identity, _notebook.Specs, _notebookVerdict!,
                        CultureInfo.CurrentCulture, _notebook.Usb),
                    _ => null,
                };
                if (text != null) contents[item.BundleFileName] = text;
            }
            if (_closed) return;
            var included = plan
                .Where(i => contents.ContainsKey(i.BundleFileName)).ToList();
            var allSkipped = skipped.Concat(plan
                .Where(i => !contents.ContainsKey(i.BundleFileName))).ToList();
            byte[] zip = BuildBundleZip(contents);
            await Task.Run(() => AtomicFile.WriteBytes(dlg.FileName, zip));
            string summary = ReportPage.BundleSummary(included, allSkipped);
            History.RecordSafe("relatorio", "Pacote de relatórios exportado",
                summary, "sucesso");
            string lowNote = _settings.LowModeEnabled && allSkipped.Any(
                    i => !ReportPage.ExportVisibleInLow(i.Kind))
                ? " No modo Low, sessão de jogo e resumo do episódio ficam fora do pacote."
                : "";
            ReportPageStatus.Text = summary + lowNote +
                $" Arquivo: {dlg.FileName}. Envie esse arquivo para quem está te ajudando.";
            AnnounceTerminal(ReportPageStatus.Text);
        }
        catch (Exception ex)
        {
            // Captura ampla de proposito: este handler e um
            // manipulador de evento e a montagem (relatorio,
            // episodio, notebook, zip) pode
            // falhar fora de IO/memoria; excecao nao tratada aqui
            // encerraria o app ou deixaria o botao preso em
            // "JUNTANDO..." sem veredito. O export principal ja
            // captura Exception pelo mesmo motivo.
            AppLog.Warn("relatorio", "Falha ao montar ou gravar o pacote de relatórios.", ex);
            ReportPageStatus.Text =
                "Não foi possível juntar o pacote: " + UserErrorText.From(ex);
            AnnounceTerminal(ReportPageStatus.Text);
        }
        finally
        {
            BtnReportBundle.Content = ReportPage.BundleButtonText;
            EnableRestoringFocus(BtnReportBundle);
        }
    }

    /// <summary>Zip em memória com os textos do pacote (UTF-8).</summary>
    private static byte[] BuildBundleZip(Dictionary<string, string> contents)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in contents)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
                using var writer = new StreamWriter(
                    entry.Open(), new UTF8Encoding(true));
                writer.Write(text);
            }
        }
        return ms.ToArray();
    }
}


