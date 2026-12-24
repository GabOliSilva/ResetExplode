using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ResetExplode;

/// <summary>
/// Ficha da máquina, na página "Minha máquina" (fusão de Sistema com
/// Meu notebook na repaginação aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md §02/§07): modelo
/// detectado, configuração, limites e capacidades a partir dos testes
/// já feitos no Reset, busca do mesmo modelo nas lojas (sem afiliado)
/// e resumo para recomendar a um amigo. Em PC de mesa, as seções
/// próprias de notebook somem e a ficha mostra a mesa, sem quebrar nada.
/// </summary>
public partial class MainWindow
{
    private bool _notebookBusy;
    private DateTimeOffset? _notebookReadAt;
    private NotebookCollector.Result? _notebook;
    private NotebookVerdict? _notebookVerdict;
    private IReadOnlyList<StoreSearch> _notebookStores = Array.Empty<StoreSearch>();

    private async Task RefreshNotebookAsync(bool anunciar = false)
    {
        if (_notebookBusy) return;
        // Página quase estática (O-4): reabrir dentro da validade
        // mostra a leitura já feita, sem repetir as ~15 consultas WMI.
        // O botão ATUALIZAR (anunciar) força a releitura.
        if (_notebook != null &&
            StaticPageCache.IsFresh(_notebookReadAt, anunciar, DateTimeOffset.Now))
            return;
        _notebookBusy = true;
        DisableKeepingFocus(BtnNotebookRefresh);
        // Durante a leitura, copiar/PNG/lojas não agem sobre dado velho.
        SetNotebookActionsEnabled(false);
        NotebookStatus.Text = "Lendo a ficha da máquina…";
        if (anunciar) AnnounceImmediate(NotebookStatus.Text);
        try
        {
            var records = _settings.BenchRecords.ToList();
            var events = History.QuerySafe(take: HistoryStore.MaxEvents);
            NotebookCollector.Result result =
                await Task.Run(NotebookCollector.Collect);
            if (_closed) return; // janela fechou durante a leitura WMI
            _notebook = result;
            _notebookReadAt = DateTimeOffset.Now;
            NotebookEvidence evidence =
                NotebookProfile.EvidenceFrom(records, events);
            _notebookVerdict = NotebookProfile.Verdict(
                result.Specs, evidence, CultureInfo.CurrentCulture,
                result.Identity.Kind);
            _notebookStores = NotebookProfile.StoreSearches(result.Identity);
            ShowNotebook(result, _notebookVerdict);
            // A frase do tipo mora no cartão de identidade
            // ("Notebook detectado pelo Windows" / "PC de mesa
            // detectado pelo Windows."): a linha de status anuncia
            // a conclusão da leitura sem repeti-la — no rodízio de
            // 2026-12-23 (defeito 7) as duas saíam juntas na tela,
            // a do status sendo a do cartão truncada.
            NotebookStatus.Text = result.Identity.Kind switch
            {
                NotebookKind.Notebook or NotebookKind.Desktop =>
                    "Ficha da máquina lida.",
                _ => "Não deu para confirmar se este PC é um notebook.",
            };
            if (anunciar) AnnounceTerminal(NotebookStatus.Text);
        }
        catch (Exception ex)
        {
            AppLog.Warn("notebook", "Falha ao ler o notebook.", ex);
            if (_closed) return;
            NotebookStatus.Text = "Falhou: " + UserErrorText.From(ex) +
                (_notebook != null
                    ? " Mostrando a leitura anterior."
                    : " Toque em ATUALIZAR para tentar de novo.");
            if (anunciar) AnnounceTerminal(NotebookStatus.Text);
        }
        finally
        {
            _notebookBusy = false;
            if (!_closed)
            {
                EnableRestoringFocus(BtnNotebookRefresh);
                SetNotebookActionsEnabled(_notebook != null);
            }
        }
    }

    private void ShowNotebook(
        NotebookCollector.Result result, NotebookVerdict verdict)
    {
        NotebookIdentity identity = result.Identity;
        NotebookSpecs specs = result.Specs;
        CultureInfo culture = CultureInfo.CurrentCulture;

        NotebookModel.Text = identity.DisplayName
            ?? "Modelo não identificado pelo Windows";
        NotebookKindText.Text = identity.Kind switch
        {
            NotebookKind.Notebook => "Notebook detectado pelo Windows",
            NotebookKind.Desktop =>
                "PC de mesa detectado pelo Windows.",
            _ => "O Windows não confirmou se é notebook ou PC de mesa.",
        };

        var config = new List<KeyValuePair<string, string>>();
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                config.Add(new KeyValuePair<string, string>(key, value.Trim()));
        }
        Add("Processador", specs.Cpu);
        Add("Placa de vídeo", specs.Gpus.Count > 0
            ? string.Join(" · ", specs.Gpus) : null);
        Add("Memória RAM", specs.RamGb > 0
            ? $"{specs.RamGb.ToString("0", culture)} GB" : null);
        Add("Armazenamento", specs.StorageText);
        Add("Tela", specs.ScreenText);
        Add("Bateria", identity.Kind == NotebookKind.Desktop
            ? null
            : NotebookCollector.BatteryText(specs.BatteryWearPercent, culture));
        NotebookConfig.ItemsSource = config;

        NotebookHeadline.Text = verdict.Headline;
        NotebookCapacities.ItemsSource = verdict.Capacities;
        NotebookCapacitiesPanel.Visibility = verdict.Capacities.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;
        NotebookLimits.ItemsSource = verdict.Limits;
        NotebookLimitsPanel.Visibility = verdict.Limits.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;
        NotebookMeasurements.ItemsSource = verdict.Measurements;
        NotebookMeasurementsPanel.Visibility = verdict.Measurements.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;

        // USB/USB-C vale para notebook e PC de mesa: seção sempre
        // visível, com estado honesto quando a leitura não veio.
        NotebookUsb.ItemsSource = result.Usb.Lines;
        NotebookUsbEmpty.Visibility = result.Usb.HasReading
            ? Visibility.Collapsed : Visibility.Visible;

        bool hasStores = _notebookStores.Count > 0 &&
                         identity.Kind != NotebookKind.Desktop;
        NotebookStoresPanel.Visibility = hasStores
            ? Visibility.Visible : Visibility.Collapsed;
        Button[] buttons = { BtnStore0, BtnStore1, BtnStore2, BtnStore3 };
        for (int i = 0; i < buttons.Length; i++)
        {
            bool show = hasStores && i < _notebookStores.Count;
            buttons[i].Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show)
            {
                buttons[i].Content = _notebookStores[i].Store.ToUpper(culture);
                System.Windows.Automation.AutomationProperties.SetName(buttons[i],
                    $"Buscar este modelo no {_notebookStores[i].Store} (abre o navegador)");
            }
        }
        NotebookNoModelText.Visibility =
            identity.DisplayName == null && identity.Kind != NotebookKind.Desktop
                ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetNotebookActionsEnabled(bool enabled)
    {
        SetEnabledKeepingFocus(BtnNotebookCopy, enabled);
        SetEnabledKeepingFocus(BtnNotebookPng, enabled);
        foreach (Button btn in new[] { BtnStore0, BtnStore1, BtnStore2, BtnStore3 })
            SetEnabledKeepingFocus(btn, enabled);
    }

    private void BtnNotebookRefresh_Click(object sender, RoutedEventArgs e) =>
        _ = RefreshNotebookAsync(anunciar: true);

    private void BtnNotebookStore_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } ||
            !int.TryParse(tag, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int index) ||
            index < 0 || index >= _notebookStores.Count)
        {
            NotebookStatus.Text = "Aguarde a leitura terminar.";
            AnnounceTerminal(NotebookStatus.Text);
            return;
        }
        string url = _notebookStores[index].Url;
        try
        {
            if (!OfficialUrl.Open(url))
                throw new InvalidOperationException("URL recusada.");
            NotebookStatus.Text =
                $"Abrindo a busca no {_notebookStores[index].Store}…";
            AnnounceTerminal(NotebookStatus.Text);
        }
        catch (Exception ex)
        {
            AppLog.Warn("notebook", "Falha ao abrir a busca da loja.", ex);
            NotebookStatus.Text = "Não foi possível abrir o navegador.";
            AnnounceTerminal(NotebookStatus.Text);
        }
    }

    private void BtnNotebookCopy_Click(object sender, RoutedEventArgs e)
    {
        if (_notebook == null || _notebookVerdict == null)
        {
            NotebookStatus.Text = "Aguarde a leitura terminar.";
            AnnounceTerminal(NotebookStatus.Text);
            return;
        }
        string text = NotebookProfile.ShareText(
            _notebook.Identity, _notebook.Specs, _notebookVerdict,
            CultureInfo.CurrentCulture, _notebook.Usb);
        try
        {
            Clipboard.SetText(text);
            NotebookStatus.Text =
                "Resumo copiado: é só colar na conversa com o seu amigo.";
        }
        catch (Exception ex)
        {
            AppLog.Warn("notebook", "Falha ao copiar o resumo do notebook.", ex);
            NotebookStatus.Text = "Não foi possível copiar o resumo.";
        }
        AnnounceTerminal(NotebookStatus.Text);
    }

    private void BtnNotebookPng_Click(object sender, RoutedEventArgs e)
    {
        if (_notebook == null)
        {
            NotebookStatus.Text = "Aguarde a leitura terminar.";
            AnnounceTerminal(NotebookStatus.Text);
            return;
        }
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Imagem PNG|*.png",
            FileName = "meu-notebook.png",
            Title = "Salvar cartão do notebook",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            SaveNotebookPng(dlg.FileName);
            NotebookStatus.Text = "Cartão salvo como imagem PNG.";
        }
        catch (Exception ex)
        {
            AppLog.Warn("notebook", "Falha ao salvar o cartão do notebook.", ex);
            NotebookStatus.Text = "Não foi possível salvar a imagem.";
        }
        AnnounceTerminal(NotebookStatus.Text);
    }

    /// <summary>Renderiza o cartão da página em PNG (sem serial nem caminho).</summary>
    private void SaveNotebookPng(string path)
    {
        NotebookCard.UpdateLayout();
        double width = Math.Max(1, NotebookCard.ActualWidth);
        double height = Math.Max(1, NotebookCard.ActualHeight);
        // Cartão muito alto (janela estreita) não estoura o limite de
        // bitmap: a escala cai para caber em 4000 px por lado.
        double scale = Math.Min(2, 4000 / Math.Max(width, height));
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * scale),
            (int)Math.Ceiling(height * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            var brush = new VisualBrush(NotebookCard);
            context.DrawRectangle(brush, null, new Rect(0, 0, width, height));
        }
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        // Codifica em memória e grava atômico: falha no meio não
        // destrói o PNG anterior nem deixa parcial com cara de pronto.
        using var memory = new System.IO.MemoryStream();
        encoder.Save(memory);
        AtomicFile.WriteBytes(path, memory.ToArray());
    }
}


