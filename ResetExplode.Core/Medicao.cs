namespace ResetExplode.Core;

/// <summary>
/// Medição com honestidade (I-5): valor ausente é null + Disponível=false,
/// nunca zero. Espelha data/schema.sql.
/// </summary>
public sealed record Medicao(
    string Sensor,
    double? Valor,
    string Unidade,
    bool Disponivel,
    string Qualidade,
    string Origem,
    DateTimeOffset MedidoEm)
{
    public static Medicao DeValor(string sensor, double valor, string unidade,
        string origem) =>
        new(sensor, valor, unidade, true, "boa", origem, DateTimeOffset.UtcNow);

    public static Medicao Indisponivel(string sensor, string unidade, string origem) =>
        new(sensor, null, unidade, false, "invalida", origem, DateTimeOffset.UtcNow);

    public bool Valida() =>
        Disponivel == (Valor != null)
        && (Valor == null || double.IsFinite(Valor.Value))
        && Qualidade is "boa" or "degradada" or "invalida"
        && !string.IsNullOrWhiteSpace(Sensor)
        && !string.IsNullOrWhiteSpace(Origem);
}
