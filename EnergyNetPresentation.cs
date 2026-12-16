using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura das páginas Energia e Rede e do botão de tema.
/// Sem UI: a janela coleta e atribui os textos/valores retornados.
/// </summary>
internal static class EnergyNetPresentation
{
    /// <summary>Há bateria quando há mais de um cartão (o primeiro é a fonte).</summary>
    internal static bool HasBattery(int cardCount) => cardCount > 1;

    /// <summary>Status da leitura de energia com o horário.</summary>
    internal static string EnergyStatus(
        int cardCount, DateTime when, CultureInfo culture, bool batteryReadFailed = false) =>
        (batteryReadFailed && !HasBattery(cardCount)
            ? "Não foi possível verificar a bateria"
            : HasBattery(cardCount) ? "Bateria detectada" : "Nenhuma bateria (PC de mesa)") +
        $" · lido às {when.ToString("HH:mm:ss", culture)}";

    /// <summary>Fração de progresso limitada a 0–1 (NaN vira 0).</summary>
    internal static double ClampFraction(double fraction) =>
        double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);

    /// <summary>Status de conclusão do teste de rede com o horário.</summary>
    internal static string NetCompleted(DateTime when, CultureInfo culture) =>
        $"Concluído às {when.ToString("HH:mm:ss", culture)}. O resultado entra no relatório exportado.";

    /// <summary>Ícone do botão de tema: mostra o modo para onde o clique leva.</summary>
    internal static string ThemeIcon(bool light) => light ? "\uE708" : "\uE706";

    /// <summary>Dica do botão de tema: o modo para onde o clique leva.</summary>
    internal static string ThemeTooltip(bool light, bool highContrast = false) =>
        highContrast ? "Tema segue o alto contraste do Windows" : light ? "Modo escuro" : "Modo claro";

    /// <summary>Nome acessível do botão de tema: diz a ação, não só "alternar".</summary>
    internal static string ThemeAccessibleName(bool light, bool highContrast = false) =>
        highContrast
            ? "Tema segue o alto contraste do Windows; a preferência escuro ou claro fica salva para quando ele sair"
            : light ? "Usar tema escuro" : "Usar tema claro";

    /// <summary>Nome acessível de maximizar/restaurar conforme o estado da janela.</summary>
    internal static string MaximizeAccessibleName(bool maximized) =>
        maximized ? "Restaurar janela" : "Maximizar janela";

    /// <summary>Logo conforme o tema (escuro sobre fundo claro e vice-versa).</summary>
    internal static string ThemeLogoUri(bool light) => light
        ? "pack://application:,,,/Assets/logo-dark.png"
        : "pack://application:,,,/Assets/logo.png";
}
