using System.Diagnostics;
using System.Windows;

namespace ResetExplode;

/// <summary>Aba RESET FERRAMENTAS · Instalar apps: essenciais pós-formatação pelo winget.</summary>
public partial class MainWindow
{
    private List<InstallableApp>? _installApps;
    private bool _appsBusy, _appsStop, _appsScanning;
    private CancellationTokenSource? _appsCts;

    private void SetAppsSelectionLocked(bool locked)
    {
        if (_installApps != null)
            foreach (var a in _installApps) a.SelectionLocked = locked;
        SetEnabledKeepingFocus(BtnAppsAll, !locked);
        SetEnabledKeepingFocus(BtnAppsNone, !locked);
    }

    private async Task InitApps()
    {
        if (_appsBusy || _appsScanning) return;
        bool first = _installApps == null;
        if (first)
        {
            _installApps = AppInstaller.Catalog();
            AppsList.ItemsSource = _installApps;
        }
        var apps = _installApps!;
        bool winget = AppInstaller.WingetAvailable;
        BtnAppsStore.Visibility = winget ? Visibility.Collapsed : Visibility.Visible;
        // Varredura do Uninstall (3 fontes do registro) fora da UI:
        // abrir a página não pode prender a janela. Instalar espera a
        // leitura para não oferecer o que já está instalado.
        _appsScanning = true;
        SetAppsSelectionLocked(true);
        SetEnabledKeepingFocus(BtnAppsInstall, false);
        AppsStatus.Text = "Verificando aplicativos instalados…";
        try
        {
            await RefreshAppsInstalledAsync();
            if (_closed) return; // janela fechou durante a varredura: nada de tela
            if (first)
                foreach (var a in apps) a.Selected = AppsSelectionRules.PreSelected(a.PreSelect, a.Installed);
            int installed = apps.Count(a => a.Installed);
            AppsStatus.Text = AppsSelectionRules.InitialStatus(winget, installed, apps.Count);
        }
        catch (Exception ex)
        {
            AppLog.Warn("apps", "Falha ao verificar aplicativos instalados.", ex);
            if (_closed) return; // nada de tela com a janela fechada
            AppsStatus.Text = "Não foi possível verificar os aplicativos instalados.";
        }
        finally
        {
            _appsScanning = false;
            if (!_appsBusy && !_closed)
            {
                SetAppsSelectionLocked(false);
                SetEnabledKeepingFocus(BtnAppsInstall, winget);
            }
        }
    }

    /// <summary>Registro fora da UI; aplicar nas linhas (INPC) na UI.</summary>
    private async Task RefreshAppsInstalledAsync()
    {
        if (_installApps == null) return;
        var apps = _installApps;
        var names = await Task.Run(AppInstaller.InstalledNames);
        AppInstaller.ApplyInstalled(apps, names);
    }

    private void BtnAppsAll_Click(object sender, RoutedEventArgs e)
    {
        if (_installApps == null || _appsBusy) return;
        foreach (var a in _installApps) a.Selected = AppsSelectionRules.SelectAll(a.Installed);
        AnnounceImmediate($"{PluralText.Count(_installApps.Count(a => a.Selected), "aplicativo selecionado", "aplicativos selecionados")}.");
    }

    private void BtnAppsNone_Click(object sender, RoutedEventArgs e)
    {
        if (_installApps == null || _appsBusy) return;
        foreach (var a in _installApps) a.Selected = false;
        AnnounceImmediate("Nenhum aplicativo selecionado.");
    }

    private void BtnAppsStore_Click(object sender, RoutedEventArgs e)
    {
        // Página do "Instalador de Aplicativo" (App Installer), que traz o winget.
        try { Process.Start(new ProcessStartInfo("ms-windows-store://pdp/?productid=9NBLGGH4NNS1") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { AppLog.Warn("apps", "Falha ao abrir a Microsoft Store.", ex); AppsStatus.Text = $"Não foi possível abrir a Microsoft Store: {UserErrorText.From(ex)}"; AnnounceTerminal(AppsStatus.Text); }
    }

    private async void BtnAppsInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_installApps == null) return;
        if (_appsBusy) { _appsStop = true; _appsCts?.Cancel(); DisableKeepingFocus(BtnAppsInstall); System.Windows.Automation.AutomationProperties.SetName(BtnAppsInstall, "Parando instalação de aplicativos"); AppsStatus.Text = AppsSelectionRules.StoppingText; AnnounceImmediate(AppsStatus.Text); return; }

        var sel = _installApps.Where(a => AppsSelectionRules.InQueue(a.Selected, a.Installed)).ToList();
        if (sel.Count == 0) { AppsStatus.Text = AppsSelectionRules.NoneSelectedText; AnnounceImmediate(AppsStatus.Text); return; }
        if (AppsSelectionRules.HasCompressorConflict(sel.Select(a => a.WingetId)))
        {
            var r = MessageBox.Show(this, AppsSelectionRules.CompressorConflictText, "Instalar apps",
                                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
        }

        _appsBusy = true; _appsStop = false;
        SetAppsSelectionLocked(true);
        _appsCts?.Dispose(); _appsCts = new CancellationTokenSource();
        SetActionState(BtnAppsInstall, true, "Instalar selecionados", "Instalar selecionados aplicativos", "Parar", "Parar instalação de aplicativos");
        AnnounceImmediate($"Instalação de {PluralText.Count(sel.Count, "aplicativo", "aplicativos")} iniciada. O botão agora para a instalação.");
        foreach (var a in sel) a.Status = AppsSelectionRules.QueuedText;
        int ok = 0, done = 0;
        var failed = new List<string>();
        AppsProgress.Value = AccessibleProgress.Percent(0);
        int appsMilestone = 0;

        try
        {
        foreach (var app in sel)
        {
            if (_appsStop) { app.Status = AppsSelectionRules.NotStartedText; continue; }
            AppsStatus.Text = AppsSelectionRules.InstallingStatus(app.Name, done + 1, sel.Count);
            app.Status = AppsSelectionRules.InstallingText;
            try
            {
                var (success, msg) = await AppInstaller.InstallAsync(app, _appsCts.Token);
                if (_closed) return; // janela fechou durante a instalacao: nada de tela nem de resumo
                app.Status = msg;
                if (success) { ok++; app.Selected = false; }
                else failed.Add(app.Name);
            }
            catch (OperationCanceledException) { if (_closed) return; app.Status = AppsSelectionRules.StoppedText; }
            catch (Exception ex) { AppLog.Warn("apps", $"Falha ao instalar aplicativo ({app.Name}).", ex); if (_closed) return; app.Status = $"Falhou: {UserErrorText.From(ex)}"; failed.Add(app.Name); }
            done++;
            AppsProgress.Value = AccessibleProgress.Percent(AppsSelectionRules.ProgressFraction(done, sel.Count));
            AnnounceProgress("Instalação de aplicativos", AppsSelectionRules.ProgressFraction(done, sel.Count), ref appsMilestone);
        }

        if (_closed) return; // fechou durante o laco: sem resumo nem nova varredura em tela
        string summary = AppsSelectionRules.Summary(ok, sel.Count, failed, _appsStop);
        AnnounceTerminal(summary);
        await RefreshAppsInstalledAsync();
        if (_closed) return; // fechou durante a nova varredura: nada de tela
        AppsStatus.Text = summary;
        }
        finally
        {
            // Estado sempre restaurado: exceção no laço/resumo não pode
            // deixar _appsBusy preso com o botão em PARAR para sempre.
            _appsCts?.Dispose(); _appsCts = null;
            _appsBusy = false;
            if (!_closed)
            {
                SetAppsSelectionLocked(false);
                SetActionState(BtnAppsInstall, false, "Instalar selecionados", "Instalar selecionados aplicativos", "Parar", "Parar instalação de aplicativos");
                EnableRestoringFocus(BtnAppsInstall);
            }
        }
    }
}
