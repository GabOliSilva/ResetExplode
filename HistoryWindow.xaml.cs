using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ResetExplode.Core;

namespace ResetExplode;

public partial class HistoryWindow : Window
{
    private sealed record Linha(
        DateTimeOffset Quando, string Sensor, double? Valor,
        string Unidade, string Qualidade, string Origem);

    private List<Medicao> _medicoes = new();
    private Historico.Resumo? _resumo;
    private int _geracao;
    private bool _carregando;
    private bool _recarregarPendente;

    public HistoryWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await CarregarAsync();
    }

    private string? SensorSelecionado =>
        SensorFilter.SelectedItem is ComboBoxItem { Tag: string tag } && tag.Length > 0
            ? tag
            : null;

    private DateTimeOffset? DesdeSelecionado =>
        PeriodFilter.SelectedItem is ComboBoxItem { Tag: string tag } &&
        double.TryParse(tag, CultureInfo.InvariantCulture, out double horas)
            ? DateTimeOffset.UtcNow.AddHours(-horas)
            : null;

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
            await CarregarAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await CarregarAsync();

    private static string CaminhoBanco() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ResetExplode", "historico.db");

    private async Task CarregarAsync()
    {
        int geracao = ++_geracao;
        if (_carregando)
        {
            _recarregarPendente = true;
            return;
        }
        _carregando = true;
        ExportButton.IsEnabled = false;
        StatusText.Text = "Carregando…";
        try
        {
            do
            {
                _recarregarPendente = false;
                geracao = _geracao;
                string? sensor = SensorSelecionado;
                DateTimeOffset? desde = DesdeSelecionado;
                var (medicoes, resumo) = await Task.Run(() =>
                {
                    using var historico = new Historico(CaminhoBanco());
                    long pc = historico.ObterOuRegistrarComputador("Este computador");
                    return (historico.Consultar(pc, sensor, desde, limite: 1000),
                            historico.Resumir(pc, sensor, desde));
                });
                if (geracao != _geracao)
                    continue;

                _medicoes = medicoes;
                _resumo = resumo;
                HistoryGrid.ItemsSource = _medicoes.Select(m => new Linha(
                    m.MedidoEm.ToLocalTime(), m.Sensor, m.Valor,
                    m.Unidade, m.Qualidade, m.Origem)).ToList();

                if (sensor != null && resumo.Disponiveis > 0 &&
                    resumo.Minimo != null && resumo.Media != null && resumo.Maximo != null)
                {
                    string unidade = _medicoes.FirstOrDefault(m => m.Valor != null)?.Unidade ?? "";
                    SummaryText.Text =
                        $"{resumo.Total} medições no filtro · {resumo.Disponiveis} disponíveis · " +
                        $"mín. {resumo.Minimo:0.0} {unidade} · média {resumo.Media:0.0} {unidade} · " +
                        $"máx. {resumo.Maximo:0.0} {unidade}";
                }
                else
                {
                    SummaryText.Text = resumo.Total == 0
                        ? "Nenhuma medição neste filtro ainda. Ative o monitoramento pelo botão CORRIGIR e aguarde as amostras."
                        : $"{resumo.Total} medições no filtro · {resumo.Disponiveis} disponíveis · " +
                          $"{resumo.Total - resumo.Disponiveis} indisponíveis registradas como ausência, não zero.";
                }
                StatusText.Text = "Atualizado " + DateTime.Now.ToString("HH:mm:ss") +
                    $" · grade com as {_medicoes.Count} mais recentes de {resumo.Total} no filtro.";
            }
            while (_recarregarPendente);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _medicoes = new();
            _resumo = null;
            HistoryGrid.ItemsSource = null;
            SummaryText.Text = "Histórico indisponível.";
            StatusText.Text = "Não foi possível ler o histórico: " + ex.Message;
        }
        finally
        {
            _carregando = false;
            ExportButton.IsEnabled = true;
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_carregando)
            return;
        string? sensor = SensorSelecionado;
        DateTimeOffset? desde = DesdeSelecionado;
        ExportButton.IsEnabled = false;
        try
        {
            const int limiteExportacao = 100_000;
            var (medicoes, resumo) = await Task.Run(() =>
            {
                using var historico = new Historico(CaminhoBanco());
                long pc = historico.ObterOuRegistrarComputador("Este computador");
                return (historico.Consultar(pc, sensor, desde, limiteExportacao),
                        historico.Resumir(pc, sensor, desde));
            });
            if (medicoes.Count == 0)
            {
                MessageBox.Show("Não há medições neste filtro para exportar.",
                    "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (resumo.Total > medicoes.Count)
            {
                var resposta = MessageBox.Show(
                    $"O filtro tem {resumo.Total} medições. O CSV exportará as " +
                    $"{medicoes.Count} mais recentes. Continuar?",
                    "RESET EXPLODE", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (resposta != MessageBoxResult.Yes)
                    return;
            }
            var dialogo = new SaveFileDialog
            {
                Title = "Exportar histórico",
                Filter = "CSV (*.csv)|*.csv",
                FileName = "reset-explode-historico-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv",
            };
            if (dialogo.ShowDialog(this) != true)
                return;

            string temporario = dialogo.FileName + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                await File.WriteAllTextAsync(temporario,
                    RelatorioCsv.Gerar(medicoes, "Este computador"),
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                File.Move(temporario, dialogo.FileName, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporario))
                    File.Delete(temporario);
            }
            StatusText.Text = $"CSV exportado com {medicoes.Count} medições: {dialogo.FileName}";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MessageBox.Show("Não foi possível exportar o CSV: " + ex.Message,
                "RESET EXPLODE", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }
}
