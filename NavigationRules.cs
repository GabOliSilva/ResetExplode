namespace ResetExplode;

/// <summary>O que carregar quando uma página é aberta.</summary>
internal enum PageOpenAction
{
    None,
    Dashboard,
    History,
    DiskHealth,
    Energy,
    Notebook,
    OcGpuState,
    RecentErrors,
    Integ,
    Launcher,
    Driver,
    Startup,
    Apps,
    UsbScan,
    MakerDrivers,
    Optimize,
    StressHardware,
    GamesFps,
    SensorsSession,
}

/// <summary>
/// Mapa puro da navegação: páginas existentes, qual fica visível e o que
/// cada uma carrega ao abrir. A janela executa as ações.
/// </summary>
internal static class NavigationRules
{
    /// <summary>Todas as páginas da janela, na ordem do menu.</summary>
    internal static readonly string[] Pages =
    {
        "PageDash", "PageSettings", "PageHistory", "PageReport", "PageSystem", "PageSensors", "PageGpu",
        "PageGames", "PageBottleneck", "PageOverlay", "PageBench",
        "PageOptimize", "PageOc", "PageInteg", "PageLauncher", "PageDriver",
        "PageStartup", "PageApps", "PageMakerPorts", "PageMakerDrv",
        "PageDisks", "PageEnergy", "PageNotebook", "PageNet", "PageStress",
    };

    /// <summary>Só a página escolhida fica visível.</summary>
    internal static bool IsVisible(string pageName, string? selected) =>
        pageName == selected;

    /// <summary>Ações de abertura da página (vazio: nada a carregar).</summary>
    internal static PageOpenAction[] OnOpen(string? page) => page switch
    {
        "PageDash" => new[] { PageOpenAction.Dashboard },
        "PageHistory" => new[] { PageOpenAction.History },
        "PageSensors" => new[] { PageOpenAction.SensorsSession },
        "PageDisks" => new[] { PageOpenAction.DiskHealth },
        "PageEnergy" => new[] { PageOpenAction.Energy },
        "PageNotebook" => new[] { PageOpenAction.Notebook },
        "PageOc" => new[] { PageOpenAction.OcGpuState, PageOpenAction.RecentErrors },
        "PageInteg" => new[] { PageOpenAction.Integ },
        "PageLauncher" => new[] { PageOpenAction.Launcher },
        "PageDriver" => new[] { PageOpenAction.Driver },
        "PageStartup" => new[] { PageOpenAction.Startup },
        "PageApps" => new[] { PageOpenAction.Apps },
        "PageMakerPorts" => new[] { PageOpenAction.UsbScan },
        "PageMakerDrv" => new[] { PageOpenAction.MakerDrivers },
        "PageOptimize" => new[] { PageOpenAction.Optimize },
        "PageStress" => new[] { PageOpenAction.StressHardware },
        "PageGames" => new[] { PageOpenAction.GamesFps },
        _ => Array.Empty<PageOpenAction>(),
    };
}

