namespace ResetExplode;

/// <summary>
/// Identidade do nobreak (UPS) a partir do
/// Win32_UninterruptiblePowerSupply: nome, estado, carga e
/// autonomia que o Windows relata. Funções puras: a coleta WMI
/// fica no SystemInfoCollector. A seção só existe quando há um
/// nobreak de verdade — desktop sem UPS não ganha seção vazia
/// nem linha de ausência. Nome passa pela régua de placeholder
/// do projeto (NotebookProfile.Clean): placeholder vira
/// ausência, nunca nome inventado. Carga e autonomia só viram
/// número dentro da faixa plausível: sentinela do driver
/// (4294967295 e afins) é ausência, não autonomia de milênios.
/// </summary>
public static class UpsInfo
{
    /// <summary>Título da seção, exibida somente com nobreak.</summary>
    internal const string SectionTitle = "Nobreak (UPS)";

    /// <summary>A seção só entra na ficha quando algo foi
    /// coletado: sem nobreak, nenhuma seção (nem vazia).</summary>
    internal static bool ShouldShowSection(int collected) => collected > 0;

    /// <summary>Nome de exibição do nobreak: o nome limpo do
    /// Windows; sem nome útil, a descrição limpa; sem nenhum dos
    /// dois, null (o aparelho não ganha linha com nome falso).</summary>
    internal static string? DisplayName(string? name, string? description)
    {
        if (NotebookProfile.Clean(name) is { } clean) return clean;
        return NotebookProfile.Clean(description);
    }

    /// <summary>Estado como o Windows relata
    /// (Win32_UninterruptiblePowerSupply.Status): OK vira
    /// "Funcionando"; erro e degradação ditos com todas as
    /// letras. Estado fora do mapa é ausência (null), nunca
    /// tradução inventada.</summary>
    internal static string? StatusText(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        return status.Trim() switch
        {
            "OK" => "Funcionando",
            "Error" => "Com problema (o Windows relatou erro)",
            "Degraded" => "Funcionando com limitações",
            "Pred Fail" => "Com problema (o Windows relatou erro)",
            _ => null,
        };
    }

    /// <summary>Disponibilidade (Availability, valores
    /// documentados da classe CIM): só os valores com leitura
    /// segura viram texto; o resto é ausência. 3 é "em operação
    /// com energia plena" e 8 é Off Line — dito como o Windows
    /// relatou, sem afirmar a causa (pode ser bateria,
    /// manutenção ou o aparelho fora da rede).</summary>
    internal static string? AvailabilityText(int? availability) => availability switch
    {
        3 => "Funcionando",
        4 => "Com aviso do Windows",
        7 => "Desligado",
        8 => "Fora de linha (o Windows relatou Off Line)",
        10 => "Funcionando com limitações",
        11 => "Não instalado",
        12 => "Com problema (erro de instalação)",
        _ => null,
    };

    /// <summary>Carga estimada da bateria do nobreak
    /// (EstimatedChargeRemaining, em %): só 0–100 vira número.
    /// Fora da faixa é ausência — driver que não sabe costuma
    /// devolver sentinela, não uma carga real.</summary>
    internal static string? ChargeText(int? percent)
    {
        if (percent is not { } p || p < 0 || p > 100) return null;
        return $"{p} %";
    }

    /// <summary>Duração legível a partir de minutos plausíveis:
    /// abaixo de 1 h, "45 min"; com horas, "2 h" ou "2 h 05 min".
    /// Fora de 0–10080 min (7 dias, teto de sanidade para
    /// autonomia de nobreak) é ausência: a sentinela de
    /// "desconhecido" dos drivers é 4294967295.</summary>
    internal static string? DurationText(int? minutes)
    {
        if (minutes is not { } m || m < 0 || m > 10080) return null;
        int h = m / 60, rest = m % 60;
        if (h == 0) return $"{m} min";
        if (rest == 0) return $"{h} h";
        return $"{h} h {rest:00} min";
    }

    /// <summary>Autonomia estimada com a carga atual
    /// (EstimatedRunTime, em minutos).</summary>
    internal static string? RuntimeText(int? minutes) => DurationText(minutes);

    /// <summary>Tempo rodando na bateria (TimeOnBackup, em
    /// segundos): zero significa "na rede elétrica" e não vira
    /// linha (não é autonomia nem falta dela); acima de zero,
    /// a duração em minutos. Sentinela vira ausência.</summary>
    internal static string? OnBackupText(int? seconds)
    {
        if (seconds is not { } s || s <= 0 || s > 604800) return null;
        if (s < 60) return "menos de 1 min";
        return DurationText(s / 60);
    }

    /// <summary>Chave de deduplicação: o PNPDeviceID distingue
    /// dois nobreaks; sem PNP, o nome limpo em minúsculas. Sem
    /// nenhum dos dois, null: sem chave não há como saber se é
    /// repetição, e o item entra.</summary>
    internal static string? DedupeKey(string? pnpDeviceId, string? name)
    {
        if (NotebookProfile.Clean(pnpDeviceId) is { } pnp)
            return "pnp:" + pnp.ToUpperInvariant();
        if (NotebookProfile.Clean(name) is { } clean)
            return "nome:" + clean.ToUpperInvariant();
        return null;
    }
}
