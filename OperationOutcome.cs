namespace ResetExplode;

/// <summary>Os três desfechos nomeados de uma operação longa
/// (MF-ESTADO-CANCELADO-PADRAO, achado A3 do E1-06): toda operação
/// acima de poucos segundos termina dizendo um deles — concluído,
/// cancelado por você ou falhou (com motivo) — nunca some em
/// silêncio nem disfarça cancelamento de erro.</summary>
internal enum OperationOutcome
{
    Concluido,
    Cancelado,
    Falhou,
}

/// <summary>Texto padrão dos três desfechos. O formato põe o
/// desfecho primeiro ("Cancelado por você: ...") para a frase não
/// depender de concordância com o nome da operação e para o leitor
/// de tela anunciar o resultado antes do detalhe.</summary>
internal static class OperationOutcomeText
{
    internal static string Describe(
        OperationOutcome outcome, string? operation, string? failureReason = null)
    {
        string op = string.IsNullOrWhiteSpace(operation)
            ? "operação" : operation.Trim();
        return outcome switch
        {
            OperationOutcome.Concluido => $"Concluído: {op}.",
            OperationOutcome.Cancelado => $"Cancelado por você: {op}.",
            _ => string.IsNullOrWhiteSpace(failureReason)
                ? $"Falhou: {op}."
                : $"Falhou: {op} — {failureReason.Trim()}.",
        };
    }
}
