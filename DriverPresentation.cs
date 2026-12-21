using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura da aba RESET DRIVER: placa-mãe, mensagens por
/// fabricante, confirmações de instalação e lista do Windows Update.
/// Sem UI e sem rede: a janela coleta e atribui os textos retornados.
/// </summary>
internal static class DriverPresentation
{
    /// <summary>Fração de progresso limitada a 0–1 (NaN vira 0).</summary>
    internal static double ClampFraction(double fraction) =>
        double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);

    /// <summary>Progresso da consulta por GPU: de 0,4 a 0,9 ao longo da lista.</summary>
    internal static double ScanFraction(int index, int count) =>
        0.4 + 0.5 * Math.Max(0, index) / Math.Max(1, count);

    /// <summary>Texto da placa-mãe: fabricante/modelo, BIOS e reconhecimento.</summary>
    internal static string BoardText(string? maker, string? model, string? bios, string? brand) =>
        $"{maker} {model}\nBIOS: {(!string.IsNullOrEmpty(bios) ? bios : "—")}" +
        (!string.IsNullOrEmpty(brand) ? $"\nFabricante reconhecido: {brand}" : "\nFabricante não reconhecido");

    /// <summary>
    /// Mensagem para fabricantes sem consulta automática; null quando a
    /// consulta é automática (NVIDIA/AMD) e a mensagem vem do DriverManager.
    /// </summary>
    internal static string? VendorMessage(string? vendor, string? installed) => vendor switch
    {
        "NVIDIA" or "AMD" => null,
        "Intel" => $"{vendor}: use a página oficial para ver a versão mais recente (instalado: {installed}).",
        _ => "Fabricante não reconhecido.",
    };

    /// <summary>
    /// Página oficial a abrir: prefere GPU não-Intel com página, depois
    /// qualquer uma com página, senão a página de download da NVIDIA.
    /// </summary>
    internal static string GpuPageUrl(IEnumerable<(string Vendor, string OfficialPage)>? gpus)
    {
        var list = gpus?.ToList() ?? new List<(string, string)>();
        var pick = list.FirstOrDefault(g => g.OfficialPage.Length > 0 && g.Vendor != "Intel");
        if (pick.OfficialPage is not { Length: > 0 })
            pick = list.FirstOrDefault(g => g.OfficialPage.Length > 0);
        return pick.OfficialPage is { Length: > 0 } page
            ? page
            : "https://www.nvidia.com/Download/index.aspx";
    }

    /// <summary>
    /// Confirmação de download/instalação do driver de vídeo. Com o
    /// programa elevado, avisa que o instalador herdará administrador
    /// sem a tela do Windows (UAC) mostrar o publicador — a assinatura
    /// continua conferida antes de abrir, mas a decisão volta ao
    /// usuário, com a saída de reabrir sem administrador.
    /// </summary>
    internal static string InstallConfirm(
        string? vendor, string? latest, string? sizeText, string? installed, bool updateAvailable,
        bool isElevated = false)
    {
        string text = vendor == "AMD"
            ? $"Baixar e abrir o instalador AMD Software {latest}?\nO arquivo vem do servidor oficial da AMD."
            : updateAvailable
            ? $"Instalar o driver NVIDIA {latest} ({sizeText})?\nO instalador oficial será baixado e aberto."
            : $"Você já está com a versão {installed}. Baixar e abrir o instalador {latest} mesmo assim (reinstalação)?";
        if (isElevated)
            text += "\n\nAtenção: o RESET EXPLODE está aberto como administrador, " +
                    "então o instalador herdará administrador sem a tela do " +
                    "Windows (UAC) mostrar o publicador. A assinatura do " +
                    "fabricante é conferida antes de abrir; se preferir a " +
                    "conferência do Windows, cancele e reabra o RESET " +
                    "EXPLODE sem administrador.";
        return text;
    }

    /// <summary>Lista de drivers do Windows Update com tamanho em MB.</summary>
    internal static string WuListText(
        IEnumerable<(string Title, long SizeBytes)>? drivers, CultureInfo culture)
    {
        var list = drivers?.ToList() ?? new List<(string, long)>();
        if (list.Count == 0) return "Nenhum driver novo no Windows Update.";
        return string.Join("\n", list.Select(w =>
            "• " + w.Title + (w.SizeBytes > 0
                ? $" ({ByteSize.Binary(w.SizeBytes, culture)})"
                : "")));
    }

    /// <summary>Resumo da busca no Windows Update.</summary>
    internal static string WuFoundText(int count) =>
        $"{PluralText.Count(count, "driver encontrado", "drivers encontrados")}.";

    /// <summary>PARAR durante etapa do Windows Update: as chamadas COM
    /// são síncronas e não param no meio; o cancelamento vale entre as
    /// fases. Dizer só "Cancelando…" prometia parada imediata.</summary>
    internal static string WuStopText(string? stage) => stage switch
    {
        "buscar" => "PARAR registrado: a busca atual do Windows Update " +
                    "termina antes de cancelar (ela não para no meio).",
        "instalar" => "PARAR registrado: a fase atual do Windows Update " +
                      "(baixar ou instalar) termina antes de cancelar; " +
                      "a fase seguinte não será iniciada.",
        _ => "Cancelando…",
    };

    /// <summary>Desfecho do cancelamento no Windows Update, sem
    /// presumir o que a fase síncrona já fez.</summary>
    internal static string WuCancelledText(string? stage) => stage switch
    {
        "buscar" => "Busca cancelada.",
        "instalar" => "Cancelado antes de instalar: nada foi instalado " +
                      "nesta rodada.",
        _ => "Cancelado.",
    };

    /// <summary>Confirmação de instalação dos drivers do Windows Update.</summary>
    internal static string WuInstallConfirm(int count) =>
        $"Instalar {PluralText.Count(count, "driver", "drivers")} do Windows Update? Pode ser preciso reiniciar.";

    /// <summary>Botões da aba de drivers conforme o estado.</summary>
    internal sealed record ButtonStates(bool Scan, bool Backup,
        bool WuSearch, bool Install, bool WuInstall);

    /// <summary>
    /// Ocupado desliga tudo; instalar exige GPU com instalação automática;
    /// Windows Update exige lista não vazia.
    /// </summary>
    internal static ButtonStates Buttons(bool busy, bool anyCanAutoInstall, int wuCount) =>
        new(Scan: !busy, Backup: !busy, WuSearch: !busy,
            Install: !busy && anyCanAutoInstall,
            WuInstall: !busy && wuCount > 0);

    /// <summary>Qual consulta de driver fazer para o fabricante.</summary>
    internal enum VendorCheck { Nvidia, Amd, Other }

    /// <summary>Despacho por fabricante (comparação exata, como antes).</summary>
    internal static VendorCheck CheckFor(string? vendor) => vendor switch
    {
        "NVIDIA" => VendorCheck.Nvidia,
        "AMD" => VendorCheck.Amd,
        _ => VendorCheck.Other,
    };

    /// <summary>
    /// Notas por fabricante do cartão da placa de vídeo (frente S5,
    /// ficha-drivers item 17): cada nota só aparece quando há GPU do
    /// fabricante — sem GPU NVIDIA, nada de texto NVIDIA na tela (e o
    /// mesmo para AMD/Intel). Sem nenhuma GPU lida, todas aparecem:
    /// é o estado pré-verificação, igual ao comportamento anterior.
    /// </summary>
    internal static (bool Nvidia, bool Amd, bool Intel) VendorNotes(
        IEnumerable<string?>? vendors)
    {
        var list = vendors?.Where(v => !string.IsNullOrEmpty(v)).ToList()
            ?? new List<string?>();
        if (list.Count == 0) return (true, true, true);
        return (list.Contains("NVIDIA"), list.Contains("AMD"), list.Contains("Intel"));
    }
}

/// <summary>Tom de cor da pílula de estado da página de Drivers.
/// Público porque os testes de guarda o usam como parâmetro de
/// teoria (método público de teste não aceita tipo interno).</summary>
public enum DriverStatusTone
{
    Ok,
    Warn,
    Error,
    Neutral,
}

/// <summary>
/// Apresentação pura da pílula de estado da página de Drivers (frente
/// S5 da Onda Excelência Visual, ficha-drivers item 12): o tom nasce
/// SÓ do texto de estado que a página já produz — nenhuma regra de
/// negócio, limiar ou veredito muda. Texto fora do mapa conhecido cai
/// em neutro, nunca em cor inventada.
/// </summary>
internal static class DriverStatusPresentation
{
    internal static DriverStatusTone ToneFor(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return DriverStatusTone.Neutral;
        string t = text.Trim();
        if (t.StartsWith("Falhou", StringComparison.Ordinal)) return DriverStatusTone.Error;
        if (t.StartsWith("Pronto", StringComparison.Ordinal)) return DriverStatusTone.Ok;
        if (t.Contains("cancelad", StringComparison.OrdinalIgnoreCase)) return DriverStatusTone.Warn;
        if (t.Contains("PARAR registrado", StringComparison.Ordinal)) return DriverStatusTone.Warn;
        return DriverStatusTone.Neutral;
    }

    /// <summary>Chave do estilo da pílula para o tom (Theme.xaml).</summary>
    internal static string PillStyleKey(DriverStatusTone tone) => tone switch
    {
        DriverStatusTone.Ok => "StatePillOk",
        DriverStatusTone.Warn => "StatePillWarn",
        DriverStatusTone.Error => "StatePillError",
        _ => "StatePillNeutral",
    };

    /// <summary>Chave do estilo do ponto da pílula para o tom.</summary>
    internal static string DotStyleKey(DriverStatusTone tone) => tone switch
    {
        DriverStatusTone.Ok => "StatePillDotOk",
        DriverStatusTone.Warn => "StatePillDotWarn",
        DriverStatusTone.Error => "StatePillDotError",
        _ => "StatePillDotNeutral",
    };
}
