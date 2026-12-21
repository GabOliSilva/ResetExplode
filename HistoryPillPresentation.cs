using System.Globalization;
using System.Windows.Data;

namespace ResetExplode;

/// <summary>Tom de cor de uma pílula de estado da página de Histórico.
/// Público porque os testes de guarda o usam como parâmetro de
/// teoria (método público de teste não aceita tipo interno).</summary>
public enum HistoryPillTone
{
    Ok,
    Warn,
    Error,
    Neutral,
}

/// <summary>
/// Apresentação pura das pílulas da página de Histórico (frente S4 da
/// Onda Excelência Visual, ficha-hist-rico.md itens 16/25/26): o tom
/// nasce SÓ do texto de estado que a página já produz — nenhuma regra
/// de negócio, limiar ou veredito muda. Texto fora do mapa conhecido
/// cai em neutro, nunca em cor inventada.
/// </summary>
internal static class HistoryPillPresentation
{
    /// <summary>
    /// Tom da direção de uma comparação. O texto chega composto
    /// ("Maior é melhor · melhorou", "este PC melhor",
    /// "outro PC melhor", "sem par no relatório"): vale o veredito,
    /// que é o trecho depois do último "·" (ou o texto inteiro).
    /// </summary>
    internal static HistoryPillTone DirectionTone(string? direction)
    {
        if (string.IsNullOrWhiteSpace(direction))
            return HistoryPillTone.Neutral;
        string verdict = direction.Split('·')[^1].Trim();
        return verdict switch
        {
            "melhorou" => HistoryPillTone.Ok,
            "este PC melhor" => HistoryPillTone.Ok,
            "piorou" => HistoryPillTone.Warn,
            "outro PC melhor" => HistoryPillTone.Warn,
            _ => HistoryPillTone.Neutral,
        };
    }

    /// <summary>Tom da tendência de saúde (HealthTrend.Direction).</summary>
    internal static HistoryPillTone TrendTone(string? direction) =>
        direction?.Trim().ToLowerInvariant() switch
        {
            "melhorando" => HistoryPillTone.Ok,
            "piorando" => HistoryPillTone.Warn,
            _ => HistoryPillTone.Neutral,
        };

    /// <summary>Tom da prioridade da recomendação (PriorityLabel).</summary>
    internal static HistoryPillTone PriorityTone(string? label) =>
        label?.Trim().ToUpperInvariant() switch
        {
            "URGENTE" => HistoryPillTone.Error,
            "IMPORTANTE" => HistoryPillTone.Warn,
            _ => HistoryPillTone.Neutral,
        };

    /// <summary>Nome do tom, como os DataTriggers dos templates leem.</summary>
    internal static string ToneName(HistoryPillTone tone) => tone.ToString();

    /// <summary>
    /// Só o veredito da direção ("melhorou", "este PC melhor") — é o
    /// texto que vai DENTRO da pílula (correção C4 do Fiscal 1001).
    /// </summary>
    internal static string VerdictText(string? direction)
    {
        if (string.IsNullOrWhiteSpace(direction)) return "";
        return direction.Split('·')[^1].Trim();
    }

    /// <summary>
    /// A régua da direção ("Maior é melhor"), que segue como texto
    /// FORA da pílula; vazio quando a direção não é composta.
    /// </summary>
    internal static string RuleText(string? direction)
    {
        if (string.IsNullOrWhiteSpace(direction)) return "";
        string[] partes = direction.Split('·');
        return partes.Length > 1 ? partes[0].Trim() : "";
    }
}

/// <summary>
/// Conversor dos templates da página de Histórico: liga o texto de
/// direção/prioridade da linha ao nome do tom da pílula.
/// ConverterParameter="Priority" lê prioridade; qualquer outro valor
/// (ou nenhum) lê direção, que é o caso dos dois templates de
/// comparação. ConvertBack não existe: a pílula é só leitura.
/// </summary>
public sealed class HistoryPillToneConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string? text = value as string;
        HistoryPillTone tone = (parameter as string) switch
        {
            "Priority" => HistoryPillPresentation.PriorityTone(text),
            _ => HistoryPillPresentation.DirectionTone(text),
        };
        return HistoryPillPresentation.ToneName(tone);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Conversor dos templates de comparação da página de Histórico:
/// separa a direção composta em veredito (dentro da pílula) e régua
/// (texto ao lado). ConverterParameter="Verdict" devolve o veredito;
/// "Rule" devolve a régua. ConvertBack não existe: é só leitura.
/// </summary>
public sealed class HistoryDirectionTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string? text = value as string;
        return (parameter as string) == "Rule"
            ? HistoryPillPresentation.RuleText(text)
            : HistoryPillPresentation.VerdictText(text);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
