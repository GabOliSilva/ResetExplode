using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura da página de jogos (FPS esperado): gargalo, fonte dos
/// dados e resumo/erro da API HowManyFPS. Sem UI e sem rede.
/// </summary>
internal static class GamePresentation
{
    /// <summary>Texto do gargalo da estimativa local.</summary>
    internal static string LimiterText(Bottleneck limiter, double engineCap, CultureInfo culture) =>
        limiter switch
        {
            Bottleneck.Cpu => "gargalo: CPU",
            Bottleneck.Gpu => "gargalo: GPU",
            Bottleneck.Engine => $"trava do jogo em {engineCap.ToString("0", culture)} FPS",
            _ => "",
        };

    /// <summary>Bloco da fonte dos dados conforme a chave da API esteja configurada.</summary>
    internal sealed record Source(string Title, string Text, string Button);

    internal static Source SourceFor(bool apiConfigured) => apiConfigured
        ? new Source(
            "Fonte: HowManyFPS (dados reais)",
            "FPS médio e 1% low medidos em sessões reais de jogo. Respostas ficam em cache por 7 dias. " +
            "A API usa as configurações gráficas dela; \"Gráficos\" vale só para a estimativa.",
            "ATUALIZAR CHAVE")
        : new Source(
            "Fonte: estimativa local (aproximada)",
            "Calculada a partir do desempenho relativo da sua GPU e CPU. Para FPS medido em jogo, " +
            "peça uma chave da API em info@howmanyfps.com e cole ao lado.",
            "SALVAR CHAVE");

    /// <summary>Subtítulo da página com GPU/CPU curtas.</summary>
    internal static string Subtitle(string gpuShort, string cpuShort) =>
        $"FPS esperado no seu PC · {gpuShort} · {cpuShort}";

    /// <summary>Modelo fora da tabela: sem estimativa local, dito na
    /// página em vez de índice inventado. Vazio se os dois conhecidos.</summary>
    internal static string UnknownHardwareText(double gpuIdx, double cpuIdx) =>
        (gpuIdx <= 0, cpuIdx <= 0) switch
        {
            (true, true) => " · GPU e CPU fora da tabela de desempenho: sem estimativa local.",
            (true, false) => " · GPU fora da tabela de desempenho: sem estimativa local.",
            (false, true) => " · CPU fora da tabela de desempenho: sem estimativa local.",
            _ => "",
        };

    /// <summary>Erro da API que não adianta repetir nos outros jogos (chave/cota).</summary>
    internal static bool IsFatalApiError(string? message) =>
        message != null && (message.Contains("chave", StringComparison.Ordinal) || message.Contains("cota", StringComparison.Ordinal));

    /// <summary>Texto quando a API recusa a consulta.</summary>
    internal static string ApiRefusedText(string message) =>
        $"A API recusou a consulta ({message}). Mostrando a estimativa local.";

    /// <summary>Busca na página de jogos sem resultado: a grade vazia
    /// muda parecia página quebrada. Vazio = sem texto (há jogos ou
    /// busca vazia). A consulta é cortada para não estourar a linha.</summary>
    internal static string SearchEmptyText(string? query, int total, int shown)
    {
        string q = (query ?? "").Trim();
        if (shown > 0 || q.Length == 0) return "";
        string shownQuery = q.Length <= 40 ? q : q[..40] + "…";
        return total == 0
            ? "Nenhum jogo na lista."
            : $"Nenhum jogo encontrado para \"{shownQuery}\". " +
              $"Apague a busca para ver {PluralText.Count(total, "jogo", "jogos")}.";
    }

    /// <summary>Confirmação ao salvar/remover a chave da API: antes o
    /// clique não dizia nada e chave vazia apagava a salva em silêncio.</summary>
    internal static string ApiKeySavedText(bool configured) => configured
        ? "Chave salva neste usuário do Windows. Buscando os dados da HowManyFPS…"
        : "Chave removida. Voltando para a estimativa local.";

    /// <summary>Texto enquanto a busca na API roda: os cartões ainda
    /// mostram a estimativa local, então a fonte não pode se declarar
    /// "dados reais" antes da resposta chegar.</summary>
    internal static string FetchingText() =>
        "Buscando os dados reais na HowManyFPS… os números abaixo ainda são a estimativa local.";

    /// <summary>Resumo da busca na API.</summary>
    internal static string FetchSummary(int ok, int total) =>
        $"{ok} de {total} jogos com dados da HowManyFPS; os demais usam a estimativa local.";
}
