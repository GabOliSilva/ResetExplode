using System.Globalization;
using System.Text;

namespace ResetExplode.Core;

/// <summary>
/// Exportação CSV do histórico: uma linha por medição, honesta.
/// Indisponível tem valor vazio, nunca zero. Campos são escapados e o valor
/// preserva precisão completa em cultura invariante.
/// </summary>
public static class RelatorioCsv
{
    public static string Gerar(IEnumerable<Medicao> medicoes) =>
        Gerar(medicoes, "Este computador");

    public static string Gerar(IEnumerable<Medicao> medicoes, string computador)
    {
        var sb = new StringBuilder();
        sb.AppendLine("computador;sensor;valor;unidade;disponivel;qualidade;origem;medido_em");
        foreach (Medicao m in medicoes)
        {
            string valor = m.Valor?.ToString("R", CultureInfo.InvariantCulture) ?? "";
            sb.AppendLine(string.Join(';',
                Escapar(computador),
                Escapar(m.Sensor),
                valor,
                Escapar(m.Unidade),
                m.Disponivel ? "sim" : "nao",
                Escapar(m.Qualidade),
                Escapar(m.Origem),
                m.MedidoEm.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture)));
        }
        return sb.ToString();
    }

    private static string Escapar(string campo)
    {
        string seguro = campo.Length > 0 && campo[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? "'" + campo
            : campo;
        if (!seguro.Contains(';') && !seguro.Contains('"') &&
            !seguro.Contains('\r') && !seguro.Contains('\n'))
            return seguro;
        return "\"" + seguro.Replace("\"", "\"\"") + "\"";
    }
}
