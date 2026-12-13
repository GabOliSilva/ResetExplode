using System.Globalization;
using System.Text;

namespace ResetExplode.Core;

/// <summary>Exportacao CSV do historico: uma linha por medicao, honesta.</summary>
public static class RelatorioCsv
{
    public static string Gerar(IEnumerable<Medicao> medicoes)
    {
        var sb = new StringBuilder();
        sb.AppendLine("sensor;valor;unidade;disponivel;qualidade;origem;medido_em");
        foreach (Medicao m in medicoes)
        {
            string valor = m.Valor?.ToString("0.0", CultureInfo.InvariantCulture) ?? "";
            sb.AppendLine(string.Join(';',
                m.Sensor, valor, m.Unidade, m.Disponivel ? "sim" : "nao",
                m.Qualidade, m.Origem, m.MedidoEm.ToString("o")));
        }
        return sb.ToString();
    }
}
