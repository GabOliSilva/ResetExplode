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
    OverlaySync,
    BenchHistory,
    SensorsSession,
    Settings,
    MyHome,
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
        "PageDash", "PageSettings", "PageHistory", "PageReport", "PageMyHome", "PageSystem", "PageSensors", "PageComponents",
        "PageGames", "PageOverlay", "PageBench",
        "PageOptimize", "PageOc", "PageInteg", "PageLauncher", "PageDriver",
        "PageStartup", "PageApps", "PageMakerPorts",
        "PageEnergy", "PageStress",
    };

    /// <summary>Só a página escolhida fica visível.</summary>
    internal static bool IsVisible(string pageName, string? selected) =>
        pageName == selected;

    /// <summary>Ações de abertura da página (vazio: nada a carregar).</summary>
    internal static PageOpenAction[] OnOpen(string? page) => page switch
    {
        "PageDash" => new[] { PageOpenAction.Dashboard },
        "PageHistory" => new[] { PageOpenAction.History },
        "PageSettings" => new[] { PageOpenAction.Settings },
        "PageSensors" => new[] { PageOpenAction.SensorsSession },
        "PageComponents" => new[] { PageOpenAction.DiskHealth },
        "PageEnergy" => new[] { PageOpenAction.Energy },
        "PageSystem" => new[] { PageOpenAction.Notebook },
        "PageMyHome" => new[] { PageOpenAction.MyHome },
        "PageOc" => new[] { PageOpenAction.OcGpuState, PageOpenAction.RecentErrors },
        "PageInteg" => new[] { PageOpenAction.Integ },
        "PageLauncher" => new[] { PageOpenAction.Launcher },
        "PageDriver" => new[] { PageOpenAction.Driver },
        "PageStartup" => new[] { PageOpenAction.Startup },
        "PageApps" => new[] { PageOpenAction.Apps },
        "PageMakerPorts" => new[] { PageOpenAction.UsbScan, PageOpenAction.MakerDrivers },
        "PageOptimize" => new[] { PageOpenAction.Optimize },
        "PageStress" => new[] { PageOpenAction.StressHardware },
        "PageGames" => new[] { PageOpenAction.GamesFps },
        "PageOverlay" => new[] { PageOpenAction.OverlaySync },
        "PageBench" => new[] { PageOpenAction.BenchHistory },
        // PageReport NAO carrega nada ao abrir, por desenho: o conteudo
        // nasce dos botoes de gerar/exportar da propria pagina e nenhum
        // ajuste e exibido nela. O braco explicito fecha o mapa — pagina
        // nova entra com braco proprio ou com a justificativa aqui.
        "PageReport" => Array.Empty<PageOpenAction>(),
        _ => Array.Empty<PageOpenAction>(),
    };
}

