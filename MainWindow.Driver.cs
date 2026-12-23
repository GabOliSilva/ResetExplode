using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;

namespace ResetExplode;

/// <summary>Aba RESET DRIVER: inventário, NVIDIA (verifica e instala), AMD/placa-mãe (página oficial), Windows Update e backup.</summary>
public partial class MainWindow
{
    private bool _drvInit, _drvBusy;
    private List<GpuDriverStatus> _drvGpus = new();
    private BoardInfo _drvBoardInfo = new();
    private List<WuDriver> _drvWu = new();
    private CancellationTokenSource? _drvCts;
    private string? _drvWuStage;
    private int _drvMilestone;
    private string _drvTask = "Drivers";
    private string _dduPath = "";
    private string _dduHash = "";
    private string _dduSigner = "";

    private void InitDriver()
    {
        if (_drvInit) return;
        _drvInit = true;
        DduWhen.Text = DduGuide.WhenToUse;
        DduNotOurs.Text = DduGuide.NotOurs;
        DduSteps.Text = string.Join("\n", DduGuide.Steps);
        // Checklist com fonte única: o texto exibido é o de
        // DduGuide.Checklist (o Content do XAML é só reserva pré-init).
        System.Windows.Controls.CheckBox[] dduChecks = { DduCheck1, DduCheck2, DduCheck3, DduCheck4, DduCheck5 };
        for (int i = 0; i < dduChecks.Length && i < DduGuide.Checklist.Length; i++)
            dduChecks[i].Content = DduGuide.Checklist[i];
        DduRefresh();
        BtnDrvScan_Click(this, new RoutedEventArgs());
    }

    private void DrvSet(string text, double? frac = null)
    {
        // Pilula de estado da S5 (ficha-drivers item 12): o texto segue
        // o mesmo, quem muda e a forma — pilula tingida com ponto, tom
        // puro derivado do proprio texto em DriverStatusPresentation.
        DrvStatusText.Text = text;
        var drvTone = DriverStatusPresentation.ToneFor(text);
        DrvStatus.Style = (System.Windows.Style)FindResource(
            DriverStatusPresentation.PillStyleKey(drvTone));
        DrvStatusDot.Style = (System.Windows.Style)FindResource(
            DriverStatusPresentation.DotStyleKey(drvTone));
        if (frac.HasValue)
        {
            double f = DriverPresentation.ClampFraction(frac.Value);
            DrvProgress.Value = AccessibleProgress.Percent(f);
            AnnounceProgress(_drvTask, f, ref _drvMilestone);
        }
    }

    private void DrvProgressName(string task)
    {
        _drvMilestone = 0;
        _drvTask = task switch
        {
            "drivers-verificar" => "Verificação de drivers",
            "drivers-instalar" => "Instalação do driver",
            "drivers-wu-buscar" => "Busca no Windows Update",
            "drivers-wu-instalar" => "Instalação pelo Windows Update",
            "drivers-backup" => "Backup de drivers",
            _ => "Drivers",
        };
        System.Windows.Automation.AutomationProperties.SetName(DrvProgress, AccessibleProgress.ProgressName(task));
    }

    private void DrvBusy(bool busy)
    {
        // Quem acionou pelo teclado fica sem foco quando o botão focado
        // desabilita; o PARAR aparece mas nunca recebia foco (o
        // EnableRestoringFocus nele era no-op: ele nunca foi registrado
        // como desabilitado com foco).
        bool focusInSet = busy && new FrameworkElement[]
            {
                BtnDrvScan, BtnDrvBackup, BtnDrvWuSearch, BtnDrvInstall,
                BtnDduLocate, BtnDduVerify, BtnDduOpen, BtnDrvWuInstall,
            }.Any(b => b.IsKeyboardFocusWithin);
        _drvBusy = busy;
        DrvProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        var buttons = DriverPresentation.Buttons(
            busy, _drvGpus.Any(g => g.CanAutoInstall), _drvWu.Count);
        SetEnabledKeepingFocus(BtnDrvScan, buttons.Scan);
        SetEnabledKeepingFocus(BtnDrvBackup, buttons.Backup);
        SetEnabledKeepingFocus(BtnDrvWuSearch, buttons.WuSearch);
        SetEnabledKeepingFocus(BtnDrvInstall, buttons.Install);
        SetEnabledKeepingFocus(BtnDduLocate, !busy);
        SetEnabledKeepingFocus(BtnDduVerify, !busy);
        if (busy) SetEnabledKeepingFocus(BtnDduOpen, false);
        else DduRefresh();
        SetEnabledKeepingFocus(BtnDrvWuInstall, buttons.WuInstall);
        if (busy) BtnDrvStop.Visibility = Visibility.Visible;
        else HideKeepingFocus(BtnDrvStop, BtnDrvScan);
        if (busy)
        {
            SetEnabledKeepingFocus(BtnDrvStop, true);
            if (AccessibleProgress.ShouldFocusStop(focusInSet))
                BtnDrvStop.Focus();
        }
    }

    private void BtnDrvStop_Click(object sender, RoutedEventArgs e)
    {
        if (_drvCts == null) return;
        _drvCts.Cancel();
        DisableKeepingFocus(BtnDrvStop);
        // Etapa do Windows Update não para no meio (COM síncrono):
        // o texto diz isso em vez de prometer parada imediata.
        string stopText = DriverPresentation.WuStopText(_drvWuStage);
        DrvSet(stopText);
        AnnounceImmediate(stopText);
    }

    private async void BtnDrvScan_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-verificar");
        // A primeira abertura da aba chama sem botão: não anuncia o início.
        if (sender is System.Windows.Controls.Button) AnnounceImmediate("Verificação de drivers iniciada.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            DrvSet("Lendo drivers instalados…", 0.1);
            var inv = await Task.Run(DriverManager.Inventory, cts.Token);
            DrvList.ItemsSource = inv;
            // Inventario vazio explica o cartao em vez de deixar o
            // espaco em branco parecendo pagina quebrada.
            DrvListEmpty.Visibility = inv.Count == 0
                ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

            cts.Token.ThrowIfCancellationRequested();
            DrvSet("Lendo placa de vídeo e placa-mãe…", 0.3);
            _drvGpus = await Task.Run(DriverManager.ReadGpus, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            _drvBoardInfo = await Task.Run(DriverManager.ReadBoard, cts.Token);
            ShowBoard();

            // Studio só existe para NVIDIA: sem GPU NVIDIA o interruptor
            // fica escondido (a spec manda esconder, não desabilitar);
            // com NVIDIA ele aparece antes de o valor ser lido, como hoje.
            DrvStudio.Visibility = _drvGpus.Any(g =>
                DriverPresentation.CheckFor(g.Vendor) == DriverPresentation.VendorCheck.Nvidia)
                ? Visibility.Visible : Visibility.Collapsed;

            // Notas por fabricante (S5, ficha-drivers item 17): a nota
            // de cada fabricante so aparece com GPU dele presente —
            // nada de texto NVIDIA em PC so AMD, como o Studio acima.
            var drvNotes = DriverPresentation.VendorNotes(
                _drvGpus.Select(g => g.Vendor));
            DrvNoteNvidia.Visibility = drvNotes.Nvidia
                ? Visibility.Visible : Visibility.Collapsed;
            DrvNoteAmd.Visibility = drvNotes.Amd
                ? Visibility.Visible : Visibility.Collapsed;
            DrvNoteIntel.Visibility = drvNotes.Intel
                ? Visibility.Visible : Visibility.Collapsed;

            bool studio = DrvStudio.IsChecked == true;
            int i = 0;
            foreach (var g in _drvGpus)
            {
                cts.Token.ThrowIfCancellationRequested();
                DrvSet($"Consultando {g.Vendor.ToUpperInvariant()} para {g.GpuName}…",
                       DriverPresentation.ScanFraction(i, _drvGpus.Count));
                switch (DriverPresentation.CheckFor(g.Vendor))
                {
                    case DriverPresentation.VendorCheck.Nvidia:
                        await DriverManager.CheckNvidiaAsync(g, studio, cts.Token);
                        break;
                    case DriverPresentation.VendorCheck.Amd:
                        await DriverManager.CheckAmdAsync(g, cts.Token);
                        break;
                    default:
                        g.Message = DriverPresentation.VendorMessage(g.Vendor, g.Installed) ?? g.Message;
                        break;
                }
                i++;
            }
            DrvGpus.ItemsSource = null;
            DrvGpus.ItemsSource = _drvGpus;
            DrvSet($"Pronto às {DateTime.Now:HH:mm:ss}.", 1);
            AnnounceTerminal("Verificação de drivers concluída.");
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); if (!_closed) AnnounceTerminal("Tarefa de drivers cancelada."); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao verificar drivers de GPU.", ex); DrvSet("Falhou: " + UserErrorText.From(ex), 0); AnnounceTerminal("Verificação de drivers falhou: " + UserErrorText.From(ex)); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    private void ShowBoard()
    {
        var b = _drvBoardInfo;
        DrvBoard.Text = DriverPresentation.BoardText(b.Maker, b.Model, b.Bios, b.Brand);
        SetEnabledKeepingFocus(BtnDrvBoardPage, b.SupportUrl.Length > 0);
    }

    private void OpenUrl(string url)
    {
        if (!OfficialUrl.IsAllowed(url))
        {
            DrvSet("Página oficial indisponível para este item.", 0);
            AnnounceTerminal("Página oficial indisponível para este item.");
            return;
        }
        try { if (!OfficialUrl.Open(url)) throw new InvalidOperationException("URL recusada."); }
        catch (Exception ex)
        {
            AppLog.Warn("drivers", "Falha ao abrir página oficial no navegador.", ex);
            DrvSet("Não foi possível abrir o navegador.", 0);
            AnnounceTerminal("Não foi possível abrir o navegador.");
        }
    }

    private void BtnDrvGpuPage_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl(DriverPresentation.GpuPageUrl(_drvGpus.Select(x => (x.Vendor, x.OfficialPage))));
    }

    private void BtnDrvBoardPage_Click(object sender, RoutedEventArgs e) => OpenUrl(_drvBoardInfo.SupportUrl);

    private async void BtnDrvInstall_Click(object sender, RoutedEventArgs e)
    {
        var g = _drvGpus.FirstOrDefault(x => x.CanAutoInstall);
        if (g == null || _drvBusy) return;
        string msg = DriverPresentation.InstallConfirm(
            g.Vendor, g.Latest, g.SizeText, g.Installed, g.UpdateAvailable,
            Privilege.IsElevated);
        if (MessageBox.Show(this, msg, "RESET DRIVER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        DrvBusy(true);
        DrvProgressName("drivers-instalar");
        AnnounceImmediate("Instalação do driver iniciada.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.DownloadAndLaunchAsync(g, (t, f) => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, f))), cts.Token);
            DrvSet(r, 1);
            AnnounceTerminal(r);
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); if (!_closed) AnnounceTerminal("Tarefa de drivers cancelada."); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao baixar/instalar driver de GPU.", ex); DrvSet("Falhou: " + UserErrorText.From(ex), 0); AnnounceTerminal("Instalação do driver falhou: " + UserErrorText.From(ex)); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    private async void BtnDrvWuSearch_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-wu-buscar");
        _drvWuStage = "buscar";
        DrvSet("Procurando drivers no Windows Update (pode levar 1 minuto)…", 0.3);
        AnnounceImmediate(DrvStatusText.Text);
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            var found = await DriverManager.SearchWindowsUpdateAsync(cts.Token);
            if (_closed) return;
            DriverManager.ReleaseWuDrivers(_drvWu); // lista antiga descartada
            _drvWu = found;
            DrvWuList.Text = DriverPresentation.WuListText(
                _drvWu.Select(w => (w.Title, w.SizeBytes)),
                System.Globalization.CultureInfo.CurrentCulture);
            DrvSet(DriverPresentation.WuFoundText(_drvWu.Count), 1);
            AnnounceTerminal(DrvStatusText.Text);
        }
        catch (OperationCanceledException)
        {
            if (_closed) return;
            DrvSet(DriverPresentation.WuCancelledText(_drvWuStage), 0);
            AnnounceTerminal(DrvStatusText.Text);
        }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao buscar drivers no Windows Update.", ex); if (_closed) return; DrvWuList.Text = "Falhou: " + UserErrorText.From(ex); DrvSet("Falhou: " + UserErrorText.From(ex), 0); AnnounceTerminal("Busca no Windows Update falhou: " + UserErrorText.From(ex)); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; _drvWuStage = null; if (!_closed) DrvBusy(false); }
    }

    private async void BtnDrvWuInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy || _drvWu.Count == 0) return;
        if (MessageBox.Show(this, DriverPresentation.WuInstallConfirm(_drvWu.Count), "RESET DRIVER",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        DrvBusy(true);
        DrvProgressName("drivers-wu-instalar");
        _drvWuStage = "instalar";
        AnnounceImmediate("Instalação pelo Windows Update iniciada.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            DriverManager.WuInstallResult r = await DriverManager.InstallWindowsUpdateAsync(_drvWu,
                (t, f) => Dispatcher.BeginInvoke(new Action(() => { if (!_closed) DrvSet(t, f); })), cts.Token);
            if (_closed) return;
            // Só sucesso total descarta a lista: com erros/falha ela
            // fica para tentar de novo sem buscar tudo outra vez.
            string text = r.FullySucceeded
                ? r.Text
                : r.Text + " A lista foi mantida: você pode tentar instalar de novo.";
            DrvSet(text, r.FullySucceeded ? 1 : 0);
            if (r.FullySucceeded)
            {
                DriverManager.ReleaseWuDrivers(_drvWu); // instalados: COM liberado
                _drvWu = new();
                DrvWuList.Text = text;
            }
            AnnounceTerminal(text);
        }
        catch (OperationCanceledException)
        {
            if (_closed) return;
            DrvSet(DriverPresentation.WuCancelledText(_drvWuStage), 0);
            AnnounceTerminal(DrvStatusText.Text);
        }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha ao instalar drivers pelo Windows Update.", ex); if (_closed) return; DrvSet("Falhou: " + UserErrorText.From(ex), 0); AnnounceTerminal("Instalação pelo Windows Update falhou: " + UserErrorText.From(ex)); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; _drvWuStage = null; if (!_closed) DrvBusy(false); }
    }

    private async void BtnDrvBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy) return;
        DrvBusy(true);
        DrvProgressName("drivers-backup");
        AnnounceImmediate("Backup de drivers iniciado.");
        var cts = _drvCts = new CancellationTokenSource();
        try
        {
            string r = await DriverManager.BackupAsync(t => Dispatcher.BeginInvoke(new Action(() => DrvSet(t, 0.5))), cts.Token);
            DrvSet(r, 1);
            AnnounceTerminal(r);
        }
        catch (OperationCanceledException) { DrvSet("Cancelado.", 0); if (!_closed) AnnounceTerminal("Tarefa de drivers cancelada."); }
        catch (Exception ex) { AppLog.Warn("drivers", "Falha no backup de drivers.", ex); DrvSet("Falhou: " + UserErrorText.From(ex), 0); AnnounceTerminal("Backup de drivers falhou: " + UserErrorText.From(ex)); }
        finally { cts.Dispose(); if (_drvCts == cts) _drvCts = null; DrvBusy(false); }
    }

    // ---- Assistente DDU guiado (GAB-8): sem embutir/baixar/redistribuir ----

    private bool[] DduChecks() => new[]
    {
        DduCheck1.IsChecked == true, DduCheck2.IsChecked == true,
        DduCheck3.IsChecked == true, DduCheck4.IsChecked == true,
        DduCheck5.IsChecked == true,
    };

    private void DduRefresh()
    {
        bool located = _dduPath.Length > 0;
        DduStatus.Text = DduGuide.MissingText(DduChecks(), located)
            + (located ? " DDU localizado e conferido; o caminho fica só nesta tela." : "");
        SetEnabledKeepingFocus(BtnDduOpen,
            !_drvBusy && located && DduGuide.Ready(DduChecks()));
    }

    private void DduCheck_Changed(object sender, RoutedEventArgs e)
    {
        DduRefresh();
        // Quem usa leitor de tela precisa saber o que falta — e quando
        // o último item libera o ABRIR DDU (o status não é região viva).
        AnnounceImmediate(DduStatus.Text);
    }

    private void BtnDduPage_Click(object sender, RoutedEventArgs e)
    {
        if (!DduGuide.IsOfficialUrl(DduGuide.OfficialPage)) return;
        OpenUrl(DduGuide.OfficialPage);
        History.RecordSafe("diagnostico", "Assistente DDU guiado",
            DduGuide.HistorySummary(opened: false), "info");
        AnnounceTerminal("Página oficial do DDU aberta no navegador. Baixe e extraia numa pasta local limpa, depois volte e use LOCALIZAR DDU BAIXADO.");
    }

    private void BtnDduGuide_Click(object sender, RoutedEventArgs e)
    {
        if (!DduGuide.IsOfficialUrl(DduGuide.OfficialGuide)) return;
        OpenUrl(DduGuide.OfficialGuide);
        AnnounceTerminal("Guia oficial de uso do DDU aberto no navegador.");
    }

    private void BtnDduVerify_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy)
        {
            AnnounceImmediate("Aguarde a tarefa de drivers em andamento terminar para conferir.");
            return;
        }
        BtnDrvScan_Click(BtnDduVerify, new RoutedEventArgs());
    }

    private void BtnDduLocate_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy)
        {
            AnnounceImmediate("Aguarde a tarefa de drivers em andamento terminar para localizar o DDU.");
            return;
        }
        string? found = FindDduCandidate();
        if (found != null)
        {
            AcceptDdu(found);
            return;
        }
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Escolha o Display Driver Uninstaller.exe extraído do pacote oficial",
            Filter = "Display Driver Uninstaller|Display Driver Uninstaller.exe|Programas (*.exe)|*.exe",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) == true) AcceptDdu(dlg.FileName);
        else AnnounceImmediate("Localização do DDU cancelada.");
    }

    /// <summary>
    /// Detecção assistida só sob clique: pastas comuns, um nível de
    /// subpasta, teto de candidatos. Mais de um nunca autoseleciona
    /// (versão velha pode estar no meio): cai para a escolha manual.
    /// </summary>
    private string? FindDduCandidate()
    {
        string downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var found = new List<string>();
        bool truncatedAny = false;
        foreach (string folder in DduGuide.SearchFolders(
                     Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                     downloads,
                     Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                     Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))
        {
            try
            {
                string direct = Path.Combine(folder, DduGuide.ExecutableName);
                if (File.Exists(direct)) found.Add(direct);
                var subs = DduGuide.TakeCapped(
                    Directory.EnumerateDirectories(folder),
                    DduGuide.MaxFolderScan, out bool truncated);
                if (truncated && !truncatedAny)
                {
                    truncatedAny = true;
                    AppLog.WarnOnce("drivers",
                        $"Busca do DDU com subpastas demais numa pasta comum: só as primeiras {DduGuide.MaxFolderScan} foram examinadas.");
                }
                foreach (string sub in subs)
                {
                    string candidate = Path.Combine(sub, DduGuide.ExecutableName);
                    if (File.Exists(candidate)) found.Add(candidate);
                    if (found.Count > 4) break;
                }
            }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException or ArgumentException)
            {
                AppLog.Warn("drivers", "Falha ao procurar o DDU numa pasta comum.", ex);
            }
            if (found.Count > 4) break;
        }
        var distinct = found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        // Truncou: pode haver outro DDU além do teto, então um único
        // achado não autoseleciona (falha fechada, escolha manual).
        if (distinct.Count == 1 && !truncatedAny) return distinct[0];
        if (distinct.Count > 1)
            AnnounceImmediate("Encontrei mais de um DDU extraído; escolha manualmente o mais recente baixado da página oficial.");
        else if (truncatedAny)
            AnnounceImmediate("Há subpastas demais nas pastas comuns para conferir tudo; escolha manualmente o DDU extraído da página oficial.");
        return null;
    }

    private void AcceptDdu(string path)
    {
        string? error = ValidateDduFile(path, out string hash, out string signer);
        if (error != null)
        {
            _dduPath = "";
            _dduHash = "";
            _dduSigner = "";
            DduRefresh();
            DduStatus.Text = error;
            AnnounceTerminal(error);
            return;
        }
        _dduPath = Path.GetFullPath(path);
        _dduHash = hash;
        _dduSigner = signer;
        DduRefresh();
        AnnounceTerminal("DDU localizado e conferido. Complete o preparo para liberar ABRIR DDU.");
    }

    /// <summary>
    /// Nome/caminho local, sem rede nem link, metadados do produto e
    /// assinatura de fabricante da lista fechada. Devolve o erro para a
    /// tela ou null com o SHA-256 para reconferir antes de abrir e o
    /// assinante real (CN/O) para exibir na confirmação.
    /// </summary>
    private static string? ValidateDduFile(string path, out string hash, out string signerDisplay)
    {
        hash = "";
        signerDisplay = "";
        if (!DduGuide.IsCandidatePath(path, out string error)) return error;
        string full = Path.GetFullPath(path);
        if (!File.Exists(full))
            return "O arquivo localizado não existe mais. Baixe da página oficial, extraia e localize de novo.";
        try
        {
            string root = Path.GetPathRoot(full) ?? "";
            if (root.Length > 0 &&
                new DriveInfo(root).DriveType == DriveType.Network)
                return "O DDU precisa estar extraído num disco local, não numa unidade de rede.";
            // Link (symlink/junction) no arquivo ou em ancestral pode
            // apontar para outro lugar entre conferir e abrir.
            string? current = full;
            while (!string.IsNullOrEmpty(current))
            {
                var info = new FileInfo(current);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    return "O caminho do DDU passa por um link. Extraia o pacote oficial numa pasta local comum e localize de novo.";
                current = Path.GetDirectoryName(current);
            }
            FileVersionInfo version = FileVersionInfo.GetVersionInfo(full);
            string product = version.ProductName ?? "";
            string company = version.CompanyName ?? "";
            bool metadata = product.Contains("Display Driver Uninstaller", StringComparison.OrdinalIgnoreCase)
                || company.Contains("Wagnard", StringComparison.OrdinalIgnoreCase);
            if (!metadata)
                return "Os metadados desse executável não são do Display Driver Uninstaller. Baixe de novo da página oficial.";
            string signer = "";
            foreach (string publisher in DduGuide.Publishers)
            {
                AuthenticodeSigner.Result result = AuthenticodeSigner.Verify(
                    full, publisher,
                    ex => AppLog.Warn("drivers", "Falha ao ler o certificado do DDU localizado.", ex));
                signer = result.Signer;
                if (result.IsValid)
                {
                    using var stream = File.OpenRead(full);
                    hash = Convert.ToHexString(SHA256.HashData(stream));
                    signerDisplay = DduGuide.SignerDisplay(result.Signer);
                    return null;
                }
            }
            string shown = DduGuide.SignerDisplay(signer);
            return shown.Length > 0
                ? $"Não vou abrir pelo programa: a assinatura é de \"{shown}\", fora da lista esperada do DDU. Se você baixou da página oficial, confira em Propriedades > Assinaturas Digitais e, se estiver certo, abra o DDU manualmente."
                : "Não vou abrir pelo programa: esse executável não tem assinatura digital válida do DDU. Baixe de novo somente da página oficial.";
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException or ArgumentException
            or NotSupportedException)
        {
            AppLog.Warn("drivers", "Falha ao conferir o DDU localizado.", ex);
            return "Não foi possível conferir esse arquivo. Extraia o pacote oficial numa pasta local e tente de novo.";
        }
    }

    private void BtnDduOpen_Click(object sender, RoutedEventArgs e)
    {
        if (_drvBusy || _dduPath.Length == 0 || !DduGuide.Ready(DduChecks()))
        {
            DduRefresh();
            AnnounceImmediate(DduStatus.Text);
            return;
        }
        // Confirmação primeiro (assinante real, aviso de elevação
        // herdada): ela pode ficar aberta por tempo ilimitado, então a
        // reconferência de hash + assinatura vem depois do "Sim",
        // colada no lançamento, sem diálogo no meio. Arquivo trocado
        // enquanto a confirmação esperava não passa.
        string confirm = DduGuide.OpenConfirm(_dduSigner, Privilege.IsElevated);
        if (MessageBox.Show(this, confirm, "RESET DRIVER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            AnnounceImmediate("Abertura do DDU cancelada.");
            return;
        }
        string? launchError = null;
        // Mesma trava do instalador de driver: entre reconferir hash/
        // assinatura e lançar, ninguém troca o arquivo (TOCTOU).
        FileStream hold;
        try { hold = DriverManager.HoldForLaunch(_dduPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            AppLog.Warn("drivers", "Falha ao travar o DDU para abertura.", ex);
            _dduPath = "";
            _dduHash = "";
            _dduSigner = "";
            DduRefresh();
            DduStatus.Text = "Não foi possível conferir esse arquivo. Localize o DDU de novo.";
            AnnounceTerminal(DduStatus.Text);
            return;
        }
        string? error;
        using (hold)
        {
            error = DduGuide.RecheckThenLaunch(
            () =>
            {
                string? e = ValidateDduFile(_dduPath, out string hash, out _);
                if (e != null) return e;
                return string.Equals(hash, _dduHash, StringComparison.Ordinal)
                    ? null
                    : "O arquivo do DDU mudou desde que foi localizado. Localize de novo para conferir.";
            },
            () =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(_dduPath)
                    {
                        UseShellExecute = true,
                        WorkingDirectory = Path.GetDirectoryName(_dduPath) ?? "",
                    })?.Dispose();
                }
                catch (Exception ex)
                {
                    AppLog.Warn("drivers", "Falha ao abrir o DDU localizado.", ex);
                    launchError = "Não foi possível abrir o DDU localizado.";
                }
            });
        }
        if (error != null)
        {
            _dduPath = "";
            _dduHash = "";
            _dduSigner = "";
            DduRefresh();
            DduStatus.Text = error;
            AnnounceTerminal(error);
            return;
        }
        if (launchError != null)
        {
            AnnounceTerminal(launchError);
            return;
        }
        History.RecordSafe("diagnostico", "Assistente DDU guiado",
            DduGuide.HistorySummary(opened: true), "info");
        DduStatus.Text = "DDU aberto. Siga os passos abaixo: modo de segurança, GPU e marca certa, Clean and restart; depois instale o driver novo, reconecte a internet e use CONFERIR DRIVER AGORA.";
        AnnounceTerminal(DduStatus.Text);
    }
}
