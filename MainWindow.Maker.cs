using System.Diagnostics;
using System.IO;
using System.Windows;

namespace ResetExplode;

/// <summary>Aba RESET MAKER · Drivers seriais: CH340, CP210x, FTDI, Prolific, Arduino e Arduino IDE.</summary>
public partial class MainWindow
{
    private bool _makerInit, _makerBusy;
    private CancellationTokenSource? _makerCts;
    private List<SerialDeviceRow> _makerDevices = new();

    private void InitMakerDrivers()
    {
        if (_makerInit) { RefreshMakerDevices(); return; }
        _makerInit = true;
        BtnMakerScan_Click(this, new RoutedEventArgs());
    }

    private void MakerBusy(bool busy, string? status = null)
    {
        _makerBusy = busy;
        SetEnabledKeepingFocus(BtnMakerScan, !busy);
        SetEnabledKeepingFocus(BtnMakerBundleAll, !busy);
        SetEnabledKeepingFocus(BtnMakerIde, !busy);
        if (busy) BtnMakerStop.Visibility = Visibility.Visible;
        else HideKeepingFocus(BtnMakerStop, BtnMakerScan);
        if (busy) EnableRestoringFocus(BtnMakerStop);
        if (status != null) MakerStatus.Text = status;
    }

    private void BtnMakerStop_Click(object sender, RoutedEventArgs e)
    {
        if (_makerCts == null) return;
        _makerCts.Cancel();
        DisableKeepingFocus(BtnMakerStop);
        MakerStatus.Text = "Cancelando…";
        AnnounceImmediate("Cancelando a tarefa de drivers seriais…");
    }

    private async void BtnMakerScan_Click(object sender, RoutedEventArgs e)
    {
        if (_makerBusy) return;
        MakerBusy(true, "Verificando placas, conversores e drivers…");
        if (sender is System.Windows.Controls.Button) AnnounceImmediate(MakerStatus.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            RefreshMakerDevices();
            cts.Token.ThrowIfCancellationRequested();
            await RefreshMakerPackagesAsync(cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            RefreshMakerIde();
            int bad = _makerDevices.Count(d => !d.Ok);
            MakerStatus.Text = MakerPresentation.ScanStatus(_makerDevices.Count, bad);
            AnnounceTerminal(MakerStatus.Text);
        }
        catch (OperationCanceledException) { MakerStatus.Text = "Cancelado."; }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Verificação de drivers seriais falhou.", ex);
            MakerStatus.Text = $"Falhou: {ex.Message}";
            AnnounceTerminal(MakerStatus.Text);
        }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; MakerBusy(false); }
    }

    private void RefreshMakerDevices()
    {
        try { _makerDevices = MakerDrivers.ConnectedDevices(); }
        catch (Exception ex) { AppLog.Warn("maker", "Falha ao listar dispositivos seriais.", ex); MakerStatus.Text = $"Não foi possível listar os dispositivos: {ex.Message}"; _makerDevices = new(); }
        MakerDevices.ItemsSource = _makerDevices;
        MakerNoDevices.Visibility = _makerDevices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RefreshMakerPackagesAsync(CancellationToken ct)
    {
        List<SerialDriverPackage> pkgs;
        try { pkgs = await MakerDrivers.DriverPackagesAsync(_makerDevices, ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { AppLog.Warn("maker", "Falha ao ler pacotes de drivers seriais.", ex); MakerStatus.Text = $"Não foi possível ler os drivers: {ex.Message}"; pkgs = new(); }
        MakerPackages.ItemsSource = pkgs;
        MakerNoPackages.Visibility = pkgs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MakerBundled.ItemsSource = MakerDrivers.Bundled(pkgs);
        SetEnabledKeepingFocus(BtnMakerRestore, MakerDrivers.HasBackups);
    }

    private void RefreshMakerIde()
    {
        string? v = MakerDrivers.IdeVersion();
        MakerIde.Text = MakerPresentation.IdeLine(v, MakerDrivers.IdeRunning);
        BtnMakerIde.Content = MakerPresentation.IdeButton(v);
        MakerHolders.Text = MakerPresentation.HoldersLine(
            MakerDrivers.RunningPortHolders().Select(p => p.Name));
    }

    private async void MakerReinstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SerialDeviceRow row } || _makerBusy) return;
        if (!RequireAdmin(AdminAction.ReinstallSerialDriver)) return;
        MakerBusy(true, $"Reinstalando {row.Name}…");
        AnnounceImmediate(MakerStatus.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            try { MakerStatus.Text = await MakerDrivers.ReinstallAsync(row.Device, cts.Token); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao reinstalar driver serial.", ex); MakerStatus.Text = $"Falhou: {ex.Message}"; }
            AnnounceTerminal(MakerStatus.Text);
            await Task.Delay(1500, cts.Token); // dá tempo do Windows terminar a instalação antes de reler
            RefreshMakerDevices();
        }
        catch (OperationCanceledException) { MakerStatus.Text = "Cancelado."; }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; MakerBusy(false); }
    }

    private void MakerOfficial_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SerialChip chip }) return;
        if (!OfficialUrl.IsAllowed(chip.OfficialUrl))
        {
            MakerStatus.Text = "Página oficial indisponível para este item.";
            AnnounceTerminal(MakerStatus.Text);
            return;
        }
        try { if (!OfficialUrl.Open(chip.OfficialUrl)) throw new InvalidOperationException("URL recusada."); }
        catch (Exception ex) { AppLog.Warn("maker", "Falha ao abrir a página oficial do driver serial.", ex); MakerStatus.Text = $"Não foi possível abrir o navegador: {ex.Message}"; AnnounceTerminal(MakerStatus.Text); }
    }

    private async void MakerInstallBundled_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: BundledDriver b } || _makerBusy) return;
        if (!RequireAdmin(AdminAction.InstallSerialDriver)) return;
        await InstallBundledAsync(new[] { b.Chip });
    }

    private async void BtnMakerBundleAll_Click(object sender, RoutedEventArgs e)
    {
        if (_makerBusy || !RequireAdmin(AdminAction.InstallAllSerialDrivers)) return;
        var chips = MakerDrivers.Chips.Where(c => c.Bundle != null).ToList();
        await InstallBundledAsync(chips);
    }

    private async Task InstallBundledAsync(IReadOnlyList<SerialChip> chips)
    {
        var results = new List<string>();
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            foreach (var c in chips)
            {
                // Fechar/cancelar para entre um chip e outro: o que já
                // instalou fica, o restante não começa.
                cts.Token.ThrowIfCancellationRequested();
                MakerBusy(true, $"Instalando o driver do {c.Name}…");
                AnnounceImmediate(MakerStatus.Text);
                try { results.Add(await MakerDrivers.InstallBundledAsync(c, cts.Token)); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { AppLog.Warn("maker", $"Falha ao instalar o driver embutido do {c.Name}.", ex); results.Add($"{c.Name}: falhou ({ex.Message})"); }
            }
            await Task.Delay(1000, cts.Token);
            RefreshMakerDevices();
            await RefreshMakerPackagesAsync(cts.Token);
            string resumo = MakerPresentation.BundledSummary(results);
            // Resumo vazio (tudo "não incluído" ou nenhum chip) também é
            // desfecho: sem texto, o anúncio terminal era no-op e o leitor
            // de tela nunca ouvia o fim da tarefa.
            MakerStatus.Text = resumo.Length > 0 ? resumo : "Nenhum driver embutido foi instalado.";
            AnnounceTerminal(MakerStatus.Text);
        }
        catch (OperationCanceledException)
        {
            string feito = MakerPresentation.BundledSummary(results);
            MakerStatus.Text = feito.Length > 0 ? feito + " Cancelado: o restante não foi instalado." : "Cancelado.";
            AnnounceTerminal(MakerStatus.Text);
        }
        catch (Exception ex)
        {
            // Falha fora do catch por chip (reler dispositivos/pacotes,
            // anunciar): sem esta contenção escapava para o handler
            // global, o status congelava em "Instalando…" e os resultados
            // já obtidos sumiam sem anúncio.
            AppLog.Warn("maker", "Falha ao concluir a instalação dos drivers embutidos.", ex);
            string feito = MakerPresentation.BundledSummary(results);
            MakerStatus.Text = (feito.Length > 0 ? feito + " " : "")
                + $"Falhou ao concluir/atualizar a lista: {ex.Message}";
            AnnounceTerminal(MakerStatus.Text);
        }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; MakerBusy(false); }
    }

    private async void MakerRemovePackage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SerialDriverPackage p } || _makerBusy) return;
        if (!RequireAdmin(AdminAction.RemoveSerialDriverPackage)) return;
        var r = MessageBox.Show(this, MakerPresentation.RemovePackageConfirm(p.Title, p.PublishedName, p.InUse),
                                "RESET MAKER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        MakerBusy(true, $"Removendo {p.Title}…");
        AnnounceImmediate(MakerStatus.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            try { MakerStatus.Text = await MakerDrivers.RemovePackageAsync(p, cts.Token); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao remover pacote de driver serial.", ex); MakerStatus.Text = $"Falhou: {ex.Message}"; }
            AnnounceTerminal(MakerStatus.Text);
            await Task.Delay(1000, cts.Token);
            RefreshMakerDevices();
            await RefreshMakerPackagesAsync(cts.Token);
        }
        catch (OperationCanceledException) { MakerStatus.Text = "Cancelado."; }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; MakerBusy(false); }
    }

    private async void BtnMakerRestore_Click(object sender, RoutedEventArgs e)
    {
        if (_makerBusy || !RequireAdmin(AdminAction.RestoreSerialDrivers)) return;
        var candidates = MakerDrivers.RestoreCandidates();
        if (candidates.Count == 0)
        {
            MakerStatus.Text = "Nenhum backup de driver serial reconhecido para restaurar.";
            AnnounceTerminal(MakerStatus.Text);
            return;
        }
        string list = string.Join("\n", candidates.Select(
            p => "• " + Path.GetFileName(Path.GetDirectoryName(p)!) + "\\" + Path.GetFileName(p)));
        var r = MessageBox.Show(this,
            "Devolver ao Windows estes drivers seriais removidos pelo RESET MAKER?\n\n" + list,
            "RESET MAKER",
                                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        MakerBusy(true, "Restaurando drivers…");
        AnnounceImmediate(MakerStatus.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            try { MakerStatus.Text = await MakerDrivers.RestoreBackupsAsync(cts.Token); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao restaurar drivers seriais.", ex); MakerStatus.Text = $"Falhou: {ex.Message}"; }
            AnnounceTerminal(MakerStatus.Text);
            RefreshMakerDevices();
            await RefreshMakerPackagesAsync(cts.Token);
        }
        catch (OperationCanceledException) { MakerStatus.Text = "Cancelado."; }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; MakerBusy(false); }
    }

    private async void BtnMakerIde_Click(object sender, RoutedEventArgs e)
    {
        if (_makerBusy) return;
        bool installed = MakerDrivers.IdeVersion() != null;
        var gate = MakerPresentation.Gate(
            AppInstaller.WingetAvailable, MakerDrivers.IdeRunning, installed);
        if (gate is MakerPresentation.IdeGate.NoWinget or MakerPresentation.IdeGate.IdeRunning)
        {
            MakerIdeResult.Text = MakerPresentation.IdeGateText(gate);
            AnnounceImmediate(MakerIdeResult.Text);
            return;
        }
        var app = new InstallableApp { Name = "Arduino IDE", WingetId = "ArduinoSA.IDE.stable" };
        MakerBusy(true);
        MakerIdeResult.Text = MakerPresentation.IdeProgress(installed);
        AnnounceImmediate(MakerIdeResult.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            try
            {
                var (ok, msg) = await AppInstaller.InstallAsync(app, cts.Token, upgrade: installed);
                MakerIdeResult.Text = MakerPresentation.IdeInstallResult(installed, ok, msg);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao instalar/atualizar a Arduino IDE.", ex); MakerIdeResult.Text = $"Falhou: {ex.Message}"; }
            AnnounceTerminal(MakerIdeResult.Text);
            RefreshMakerIde();
        }
        catch (OperationCanceledException) { MakerIdeResult.Text = "Cancelado."; }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; MakerBusy(false); }
    }

    private bool _makerIdeBusy;

    // Detentores de porta e limpeza de cache fora da UI: listar
    // processos, fechar programa (espera) e varrer/apagar índices
    // travavam a janela inteira.
    private async void BtnMakerHolders_Click(object sender, RoutedEventArgs e)
    {
        if (_makerIdeBusy) return;
        _makerIdeBusy = true;
        try
        {
            var procs = await Task.Run(MakerDrivers.RunningPortHolders);
            if (procs.Count == 0) { MakerIdeResult.Text = "Nenhum programa conhecido prendendo portas COM."; AnnounceTerminal(MakerIdeResult.Text); RefreshMakerIde(); return; }
            var r = MessageBox.Show(this, MakerPresentation.HoldersConfirm(procs.Select(p => p.Name)),
                                    "RESET MAKER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
            int closed = await Task.Run(() =>
            {
                int n = 0;
                foreach (var p in procs)
                    if (MakerDrivers.ClosePortHolder(p)) n++;
                return n;
            });
            MakerIdeResult.Text = MakerPresentation.ClosedText(closed);
            AnnounceTerminal(MakerIdeResult.Text);
            RefreshMakerIde();
        }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao fechar programas que prendem portas COM.", ex);
            MakerIdeResult.Text = $"Falhou: {ex.Message}";
            AnnounceTerminal(MakerIdeResult.Text);
        }
        finally { _makerIdeBusy = false; }
    }

    private async void BtnMakerCache_Click(object sender, RoutedEventArgs e)
    {
        if (_makerIdeBusy) return;
        _makerIdeBusy = true;
        try
        {
            if (await Task.Run(() => MakerDrivers.IdeRunning)) { MakerIdeResult.Text = "Feche a Arduino IDE antes de limpar o cache."; AnnounceImmediate(MakerIdeResult.Text); return; }
            try { MakerIdeResult.Text = await Task.Run(MakerDrivers.ClearIdeCache); }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao limpar o cache da Arduino IDE.", ex); MakerIdeResult.Text = $"Falhou: {ex.Message}"; }
            AnnounceTerminal(MakerIdeResult.Text);
        }
        finally { _makerIdeBusy = false; }
    }
}
