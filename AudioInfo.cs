namespace ResetExplode;

/// <summary>
/// Identidade do dispositivo de som a partir do Win32_SoundDevice:
/// nome, fabricante e estado que o Windows relata. Funções puras:
/// a coleta WMI fica no SystemInfoCollector. Nome e fabricante
/// passam pela régua de placeholder do projeto
/// (NotebookProfile.Clean/DisplayMaker): placeholder vira ausência
/// honesta, nunca nome inventado. Dispositivo com erro aparece com
/// o estado relatado, não some como se não existisse.
/// </summary>
public static class AudioInfo
{
    /// <summary>Texto da seção quando nenhum dispositivo de som
    /// legível foi coletado: ausência honesta, nunca "Erro ao ler"
    /// na tela/relatório.</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    /// <summary>Nome de exibição do dispositivo: o nome limpo do
    /// Windows; sem nome útil, o fabricante limpo; sem nenhum dos
    /// dois, null (o dispositivo não ganha linha com nome falso).</summary>
    internal static string? DisplayName(string? name, string? manufacturer)
    {
        if (NotebookProfile.Clean(name) is { } clean) return clean;
        return NotebookProfile.DisplayMaker(manufacturer);
    }

    /// <summary>Fabricante para a linha de detalhe: marca comercial
    /// (DisplayMaker). Quando o nome de exibição já começa com a
    /// marca, a linha é redundante e some (null).</summary>
    internal static string? MakerLine(string? displayName, string? manufacturer)
    {
        string? maker = NotebookProfile.DisplayMaker(manufacturer);
        if (maker is null) return null;
        if (displayName is not null &&
            displayName.StartsWith(maker, StringComparison.OrdinalIgnoreCase))
            return null;
        return maker;
    }

    /// <summary>Estado do dispositivo como o Windows relata
    /// (Win32_SoundDevice.Status): OK vira "Funcionando"; erro e
    /// degradação são ditos com todas as letras, porque "sem som"
    /// com dispositivo em erro é exatamente o diagnóstico que a
    /// pessoa procura. Estado fora do mapa é ausência (null),
    /// nunca tradução inventada.</summary>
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

    /// <summary>Chave de deduplicação: o PNPDeviceID distingue o
    /// chip de som da placa (Realtek) da saída HDMI da placa de
    /// vídeo — os dois coexistem e nenhum some. Sem PNP, o nome
    /// limpo em minúsculas. Sem nenhum dos dois, null: sem chave
    /// não há como saber se é repetição, e o item entra.</summary>
    internal static string? DedupeKey(string? pnpDeviceId, string? name)
    {
        if (NotebookProfile.Clean(pnpDeviceId) is { } pnp)
            return "pnp:" + pnp.ToUpperInvariant();
        if (NotebookProfile.Clean(name) is { } clean)
            return "nome:" + clean.ToUpperInvariant();
        return null;
    }
}
