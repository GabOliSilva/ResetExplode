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

    /// <summary>Erro da API que não adianta repetir nos outros jogos (chave/cota).</summary>
    internal static bool IsFatalApiError(string? message) =>
        message != null && (message.Contains("chave", StringComparison.Ordinal) || message.Contains("cota", StringComparison.Ordinal));

    /// <summary>Texto quando a API recusa a consulta.</summary>
    internal static string ApiRefusedText(string message) =>
        $"A API recusou a consulta ({message}). Mostrando a estimativa local.";

    /// <summary>Resumo da busca na API.</summary>
    internal static string FetchSummary(int ok, int total) =>
        $"{ok} de {total} jogos com dados da HowManyFPS; os demais usam a estimativa local.";
}
