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
        // Mesmo defeito dos Drivers: PARAR aparecia sem receber o foco
        // de quem acionou pelo teclado.
        bool focusInSet = busy && new FrameworkElement[]
            {
                BtnMakerScan, BtnMakerBundleAll, BtnMakerIde,
                BtnMakerHolders, BtnMakerCache, BtnMakerRestore,
                MakerDevices, MakerBundled, MakerPackages,
            }.Any(b => b.IsKeyboardFocusWithin);
        _makerBusy = busy;
        SetEnabledKeepingFocus(BtnMakerScan, !busy);
        SetEnabledKeepingFocus(BtnMakerBundleAll, !busy);
        SetEnabledKeepingFocus(BtnMakerIde, !busy);
        SetEnabledKeepingFocus(BtnMakerHolders, !busy);
        SetEnabledKeepingFocus(BtnMakerCache, !busy);
        // RESTAURAR e botões de linha também: ativos durante a tarefa,
        // o clique caía no guard _makerBusy em silêncio.
        SetEnabledKeepingFocus(BtnMakerRestore, !busy);
        SetEnabledKeepingFocus(MakerDevices, !busy);
        SetEnabledKeepingFocus(MakerBundled, !busy);
        SetEnabledKeepingFocus(MakerPackages, !busy);
        if (busy) BtnMakerStop.Visibility = Visibility.Visible;
        else HideKeepingFocus(BtnMakerStop, BtnMakerScan);
        if (busy)
        {
            SetEnabledKeepingFocus(BtnMakerStop, true);
            if (AccessibleProgress.ShouldFocusStop(focusInSet))
                BtnMakerStop.Focus();
        }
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
            bool devicesOk = await RefreshMakerDevicesAsync();
            cts.Token.ThrowIfCancellationRequested();
            bool packagesOk = await RefreshMakerPackagesAsync(cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            await RefreshMakerIdeAsync();
            int bad = _makerDevices.Count(d => !d.Ok);
            // Falha parcial não é sobrescrita pelo resumo de ausência.
            MakerStatus.Text = MakerPresentation.ScanStatus(
                _makerDevices.Count, bad, readFailed: !devicesOk || !packagesOk);
            AnnounceTerminal(MakerStatus.Text);
        }
        catch (OperationCanceledException) { if (!_closed) { MakerStatus.Text = "Cancelado."; AnnounceTerminal(MakerStatus.Text); } }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Verificação de drivers seriais falhou.", ex);
            if (!_closed)
            {
                MakerStatus.Text = $"Falhou: {UserErrorText.From(ex)}";
                AnnounceTerminal(MakerStatus.Text);
            }
        }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; if (_closed) _makerBusy = false; else MakerBusy(false); }
    }

    private int _makerDevicesGen;

    // Enumeração SetupAPI fora da UI (mesmo molde do ScanUsbAsync):
    // ConnectedDevices varre todos os dispositivos e travava a janela
    // a cada abertura da aba, clique e plug/unplug. Geração descarta
    // resultado velho se outra varredura começou.
    private async Task<bool> RefreshMakerDevicesAsync()
    {
        int gen = ++_makerDevicesGen;
        List<SerialDeviceRow> devices;
        bool ok = true;
        try { devices = await Task.Run(MakerDrivers.ConnectedDevices); }
        catch (Exception ex)
        {
            if (gen != _makerDevicesGen) return true; // leitura velha: a nova decide
            AppLog.Warn("maker", "Falha ao listar dispositivos seriais.", ex);
            devices = new();
            ok = false;
            if (_closed) return ok; // nada de tela com a janela fechada
            MakerStatus.Text = $"Não foi possível listar os dispositivos: {UserErrorText.From(ex)}";
        }
        if (gen != _makerDevicesGen) return true;
        if (_closed) return ok; // janela fechou durante a enumeracao: nada de tela
        _makerDevices = devices;
        MakerDevices.ItemsSource = _makerDevices;
        MakerNoDevices.Visibility = ok && _makerDevices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        return ok;
    }

    private void RefreshMakerDevices() => _ = RefreshMakerDevicesContidoAsync();

    private async Task RefreshMakerDevicesContidoAsync()
    {
        try { await RefreshMakerDevicesAsync(); }
        catch (Exception ex) { AppLog.Warn("maker", "Falha inesperada ao listar dispositivos seriais.", ex); }
    }

    private async Task<bool> RefreshMakerPackagesAsync(CancellationToken ct)
    {
        List<SerialDriverPackage> pkgs;
        bool ok = true;
        try { (pkgs, bool readFailed) = await MakerDrivers.DriverPackagesAsync(_makerDevices, ct); ok = !readFailed; }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { AppLog.Warn("maker", "Falha ao ler pacotes de drivers seriais.", ex); if (!_closed) MakerStatus.Text = $"Não foi possível ler os drivers: {UserErrorText.From(ex)}"; pkgs = new(); ok = false; }
        if (_closed) return ok;
        MakerPackages.ItemsSource = pkgs;
        MakerNoPackages.Visibility = ok && pkgs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MakerBundled.ItemsSource = MakerDrivers.Bundled(pkgs);
        // HasBackups varre manifesto/.cat (WinVerifyTrust): fora da UI.
        bool hasBackups = await Task.Run(() => MakerDrivers.HasBackups);
        if (_closed) return ok;
        SetEnabledKeepingFocus(BtnMakerRestore, hasBackups);
        return ok;
    }

    // Varredura do registro Uninstall + processos fora da UI, pelo
    // mesmo motivo da enumeração de dispositivos acima.
    private async Task RefreshMakerIdeAsync()
    {
        var (v, running, holders) = await Task.Run(() => (
            MakerDrivers.IdeVersion(), MakerDrivers.IdeRunning,
            MakerDrivers.RunningPortHolders().Select(p => p.Name).ToList()));
        if (_closed) return; // janela fechou durante a leitura: nada de tela
        MakerIde.Text = MakerPresentation.IdeLine(v, running);
        BtnMakerIde.Content = MakerPresentation.IdeButton(v);
        MakerHolders.Text = MakerPresentation.HoldersLine(holders);
    }

    private void RefreshMakerIde() => _ = RefreshMakerIdeContidoAsync();

    private async Task RefreshMakerIdeContidoAsync()
    {
        try { await RefreshMakerIdeAsync(); }
        catch (Exception ex) { AppLog.Warn("maker", "Falha inesperada ao ler a Arduino IDE.", ex); }
    }

    private async void MakerReinstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SerialDeviceRow row } || _makerBusy) return;
        if (!RequireAdmin(AdminAction.ReinstallSerialDriver)) return;
        // MF-MAKER-REINSTALAR-CONFIRMA (E1-02/L2): remover o
        // dispositivo e destrutivo — com o app ja elevado, um clique
        // rodava o /remove-device sem perguntar. Confirmacao no
        // padrao da casa (a de remover pacote, aqui ao lado): Sim/Nao
        // com padrao Nao; o Nao devolve sem tocar em nada.
        var r = MessageBox.Show(this, MakerPresentation.ReinstallConfirm(row.Name),
                                "RESET MAKER", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;
        MakerBusy(true, $"Reinstalando {row.Name}…");
        AnnounceImmediate(MakerStatus.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            try { string res = await MakerDrivers.ReinstallAsync(row.Device, cts.Token); if (_closed) return; MakerStatus.Text = res; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao reinstalar driver serial.", ex); if (_closed) return; MakerStatus.Text = $"Falhou: {UserErrorText.From(ex)}"; }
            if (_closed) return;
            AnnounceTerminal(MakerStatus.Text);
            // Desfecho já anunciado: PARAR agora não transforma o
            // veredito (sucesso ou falha) em "Cancelado." — a remoção
            // já aconteceu e o texto precisa continuar dizendo isso.
            try
            {
                await Task.Delay(1500, cts.Token); // dá tempo do Windows terminar a instalação antes de reler
                await RefreshMakerDevicesAsync();
            }
            catch (OperationCanceledException) { AppLog.Info("maker", "Atualização da lista Maker cancelada após o desfecho; resultado mantido."); }
        }
        catch (OperationCanceledException) { if (_closed) return; MakerStatus.Text = "Cancelado."; AnnounceTerminal(MakerStatus.Text); }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; if (_closed) _makerBusy = false; else MakerBusy(false); }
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
        catch (Exception ex) { AppLog.Warn("maker", "Falha ao abrir a página oficial do driver serial.", ex); MakerStatus.Text = $"Não foi possível abrir o navegador: {UserErrorText.From(ex)}"; AnnounceTerminal(MakerStatus.Text); }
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
                try { string res = await MakerDrivers.InstallBundledAsync(c, cts.Token); if (_closed) return; results.Add(res); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { AppLog.Warn("maker", $"Falha ao instalar o driver embutido do {c.Name}.", ex); if (_closed) return; results.Add($"{c.Name}: falhou ({UserErrorText.From(ex)})"); }
            }
            await Task.Delay(1000, cts.Token);
            if (_closed) return; // janela fechou: sem reler listas nem resumo em tela
            await RefreshMakerDevicesAsync();
            await RefreshMakerPackagesAsync(cts.Token);
            if (_closed) return;
            string resumo = MakerPresentation.BundledSummary(results);
            // Resumo vazio (tudo "não incluído" ou nenhum chip) também é
            // desfecho: sem texto, o anúncio terminal era no-op e o leitor
            // de tela nunca ouvia o fim da tarefa.
            MakerStatus.Text = resumo.Length > 0 ? resumo : "Nenhum driver embutido foi instalado.";
            AnnounceTerminal(MakerStatus.Text);
        }
        catch (OperationCanceledException)
        {
            if (_closed) return; // fechamento nao anuncia em janela morta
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
            if (_closed) return; // nada de tela com a janela fechada
            string feito = MakerPresentation.BundledSummary(results);
            MakerStatus.Text = (feito.Length > 0 ? feito + " " : "")
                + $"Falhou ao concluir/atualizar a lista: {UserErrorText.From(ex)}";
            AnnounceTerminal(MakerStatus.Text);
        }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; if (_closed) _makerBusy = false; else MakerBusy(false); }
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
            try { string res = await MakerDrivers.RemovePackageAsync(p, cts.Token); if (_closed) return; MakerStatus.Text = res; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao remover pacote de driver serial.", ex); if (_closed) return; MakerStatus.Text = $"Falhou: {UserErrorText.From(ex)}"; }
            if (_closed) return;
            AnnounceTerminal(MakerStatus.Text);
            // Desfecho já anunciado: atualizar a lista não pode
            // transformar sucesso em "Cancelado" se o PARAR vier agora.
            try
            {
                await Task.Delay(1000, cts.Token);
                await RefreshMakerDevicesAsync();
                await RefreshMakerPackagesAsync(cts.Token);
            }
            catch (OperationCanceledException) { AppLog.Info("maker", "Atualização da lista Maker cancelada após o desfecho; resultado mantido."); }
        }
        catch (OperationCanceledException) { if (_closed) return; MakerStatus.Text = "Cancelado."; AnnounceTerminal(MakerStatus.Text); }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; if (_closed) _makerBusy = false; else MakerBusy(false); }
    }

    private async void BtnMakerRestore_Click(object sender, RoutedEventArgs e)
    {
        if (_makerBusy || !RequireAdmin(AdminAction.RestoreSerialDrivers)) return;
        // Varredura de manifesto/.cat fora da UI, sem clique duplo.
        MakerBusy(true, "Procurando backups restauráveis…");
        AnnounceImmediate(MakerStatus.Text);
        List<string> candidates;
        try { candidates = await Task.Run(() => MakerDrivers.RestoreCandidates()); }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao procurar backups restauráveis.", ex);
            if (!_closed)
            {
                MakerBusy(false);
                MakerStatus.Text = $"Falhou: {UserErrorText.From(ex)}";
                AnnounceTerminal(MakerStatus.Text);
            }
            return;
        }
        if (_closed) return;
        MakerBusy(false);
        if (candidates.Count == 0)
        {
            MakerStatus.Text = "Nenhum backup de driver serial reconhecido para restaurar.";
            AnnounceTerminal(MakerStatus.Text);
            BtnMakerRestore.Focus();
            return;
        }
        string list = string.Join("\n", candidates.Select(
            p => "• " + Path.GetFileName(Path.GetDirectoryName(p)!) + "\\" + Path.GetFileName(p)));
        var r = MessageBox.Show(this,
            "Devolver ao Windows estes drivers seriais removidos pelo RESET MAKER?\n\n" + list,
            "RESET MAKER",
                                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) { BtnMakerRestore.Focus(); return; }
        MakerBusy(true, "Restaurando drivers…");
        AnnounceImmediate(MakerStatus.Text);
        var cts = _makerCts = new CancellationTokenSource();
        try
        {
            try { string res = await MakerDrivers.RestoreBackupsAsync(cts.Token); if (_closed) return; MakerStatus.Text = res; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao restaurar drivers seriais.", ex); if (_closed) return; MakerStatus.Text = $"Falhou: {UserErrorText.From(ex)}"; }
            if (_closed) return;
            AnnounceTerminal(MakerStatus.Text);
            try
            {
                await RefreshMakerDevicesAsync();
                await RefreshMakerPackagesAsync(cts.Token);
            }
            catch (OperationCanceledException) { AppLog.Info("maker", "Atualização da lista Maker cancelada após o desfecho; resultado mantido."); }
            if (_closed) return;
        }
        catch (OperationCanceledException) { if (!_closed) { MakerStatus.Text = "Cancelado."; AnnounceTerminal(MakerStatus.Text); } }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; if (_closed) _makerBusy = false; else MakerBusy(false); }
    }

    private async void BtnMakerIde_Click(object sender, RoutedEventArgs e)
    {
        if (_makerBusy || _makerIdeBusy) return;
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
                if (_closed) return;
                MakerIdeResult.Text = MakerPresentation.IdeInstallResult(installed, ok, msg);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao instalar/atualizar a Arduino IDE.", ex); if (_closed) return; MakerIdeResult.Text = $"Falhou: {UserErrorText.From(ex)}"; }
            if (_closed) return;
            AnnounceTerminal(MakerIdeResult.Text);
            await RefreshMakerIdeAsync();
        }
        catch (OperationCanceledException) { if (_closed) return; MakerIdeResult.Text = "Parada pedida; se a instalação já tinha começado, ela pode concluir — confira a versão acima."; AnnounceTerminal(MakerIdeResult.Text); }
        finally { cts.Dispose(); if (_makerCts == cts) _makerCts = null; if (_closed) _makerBusy = false; else MakerBusy(false); }
    }

    private bool _makerIdeBusy;

    // Detentores de porta e limpeza de cache fora da UI: listar
    // processos, fechar programa (espera) e varrer/apagar índices
    // travavam a janela inteira.
    private async void BtnMakerHolders_Click(object sender, RoutedEventArgs e)
    {
        // Trava cruzada: fechar detentores (a própria IDE) ou limpar
        // cache no meio da instalação via winget corrompe a operação.
        if (_makerIdeBusy || _makerBusy) return;
        _makerIdeBusy = true;
        try
        {
            var procs = await Task.Run(MakerDrivers.RunningPortHolders);
            if (_closed) return; // janela fechou: sem tela nem modal de confirmacao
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
            if (_closed) return; // janela fechou ao fechar os programas: nada de tela
            MakerIdeResult.Text = MakerPresentation.ClosedText(closed);
            AnnounceTerminal(MakerIdeResult.Text);
            await RefreshMakerIdeAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao fechar programas que prendem portas COM.", ex);
            if (_closed) return;
            MakerIdeResult.Text = $"Falhou: {UserErrorText.From(ex)}";
            AnnounceTerminal(MakerIdeResult.Text);
        }
        finally { _makerIdeBusy = false; }
    }

    private async void BtnMakerCache_Click(object sender, RoutedEventArgs e)
    {
        if (_makerIdeBusy || _makerBusy) return;
        _makerIdeBusy = true;
        try
        {
            if (await Task.Run(() => MakerDrivers.IdeRunning)) { MakerIdeResult.Text = "Feche a Arduino IDE antes de limpar o cache."; AnnounceImmediate(MakerIdeResult.Text); return; }
            try { MakerIdeResult.Text = await Task.Run(MakerDrivers.ClearIdeCache); }
            catch (Exception ex) { AppLog.Warn("maker", "Falha ao limpar o cache da Arduino IDE.", ex); MakerIdeResult.Text = $"Falhou: {UserErrorText.From(ex)}"; }
            AnnounceTerminal(MakerIdeResult.Text);
        }
        finally { _makerIdeBusy = false; }
    }
}
