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

    /// <summary>Prazo total da leitura de energia (P0, 2026-12-21).
    /// Conta do pior caso real da leitura corrigida, com os tetos
    /// internos de cada peça: consultas WMI em paralelo = teto de UMA
    /// consulta (10 s, WmiQuery); resgate do plano por powercfg com
    /// orçamento próprio (BatteryInfo.PlanFromPowerCfg) = até 23 s
    /// (1ª chamada rápida ≤5 s + 2ª no teto dela: prazo de 3 s + 5 s
    /// de espera pós-kill + 5 s + 5 s de drenos do ExternalProcess;
    /// ou a 1ª sozinha no teto, 18 s). Total ≤33 s; o prazo de 35 s
    /// fica acima disso e na metade da soma sequencial antiga
    /// (nominal ~70 s), que deixava a página parada em
    /// "Lendo bateria e energia…".</summary>
    internal static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(35);

    /// <summary>Estado vazio da página Energia: sem nenhum cartão, a
    /// página mostra a frase própria em vez de só o subtítulo e o
    /// rodapé (MF-ESTADOS-VAZIO-PADRAO, fatia Energia). Com 1 cartão
    /// ou mais, a frase some.</summary>
    internal static bool ShowEnergyEmpty(int cardCount) => cardCount <= 0;

    /// <summary>Texto do estado vazio da Energia: durante a leitura,
    /// diz que está lendo; sem leitura em curso, aponta a saída
    /// (ATUALIZAR) sem fingir dado que não existe.</summary>
    internal static string EnergyEmptyText(bool reading) => reading
        ? "Lendo bateria e energia… Os cartões aparecem aqui quando a leitura terminar."
        : "Nenhum cartão de energia para mostrar nesta abertura. Toque em ATUALIZAR para ler de novo.";

    /// <summary>Status honesto de prazo esgotado: a leitura não
    /// terminou, a tela diz isso e aponta a saída (ATUALIZAR). Nunca
    /// finge leitura feita nem some em silêncio.</summary>
    internal static string EnergyTimeoutStatus() =>
        FormattableString.Invariant(
            $"A leitura de energia demorou mais de {ReadTimeout.TotalSeconds:0} s e foi interrompida nesta tela. Toque em ATUALIZAR para tentar de novo.");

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
