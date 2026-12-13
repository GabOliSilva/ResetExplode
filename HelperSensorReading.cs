using System.Diagnostics;
using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Leitura de sensores recebida do Helper, com instante de recepção.
/// Valor antigo expira e sensor indisponível limpa o valor anterior:
/// a interface nunca apresenta leitura velha como se fosse atual (I-5).
/// </summary>
internal sealed class HelperSensorReading
{
    internal static readonly TimeSpan Validade = TimeSpan.FromSeconds(6);

    internal float? Temperatura { get; private init; }
    internal float? Potencia { get; private init; }
    internal long RecebidoEmTimestamp { get; private init; }
    internal DateTimeOffset RecebidoEmUtc { get; private init; }

    internal bool Fresca(long agoraTimestamp)
    {
        long idade = agoraTimestamp - RecebidoEmTimestamp;
        return idade >= 0 && idade <= Validade.TotalSeconds * Stopwatch.Frequency;
    }

    internal float? TemperaturaFresca(long agoraTimestamp) =>
        Fresca(agoraTimestamp) ? Temperatura : null;

    internal float? PotenciaFresca(long agoraTimestamp) =>
        Fresca(agoraTimestamp) ? Potencia : null;

    internal static HelperSensorReading? Parse(string resposta, long agoraTimestamp)
    {
        if (string.IsNullOrWhiteSpace(resposta) ||
            resposta.StartsWith("erro:", StringComparison.OrdinalIgnoreCase))
            return null;

        float? temperatura = null;
        float? potencia = null;
        bool reconheceu = false;

        foreach (string item in resposta.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = item.Split('=', 2);
            if (kv.Length != 2)
                continue;

            string brutoNome = kv[0].Trim();
            string brutoValor = kv[1].Trim();
            bool unidadeTemperatura = brutoValor.EndsWith('C');
            bool unidadePotencia = brutoValor.EndsWith('W');
            bool ehTemperatura = unidadeTemperatura &&
                (brutoNome.Contains("tdie", StringComparison.OrdinalIgnoreCase) ||
                 brutoNome.Contains("tctl", StringComparison.OrdinalIgnoreCase) ||
                 brutoNome.Contains("package", StringComparison.OrdinalIgnoreCase));
            bool ehPotencia = unidadePotencia &&
                brutoNome.Contains("package", StringComparison.OrdinalIgnoreCase);
            if (!ehTemperatura && !ehPotencia)
                continue;

            reconheceu = true;
            float? valor = null;
            if (!brutoValor.StartsWith("indisponivel", StringComparison.OrdinalIgnoreCase))
            {
                string numero = brutoValor.TrimEnd('C', 'W', '%');
                if (float.TryParse(numero, NumberStyles.Float,
                        CultureInfo.InvariantCulture, out float parsed) &&
                    float.IsFinite(parsed) && parsed > 0)
                    valor = parsed;
            }

            // Entre duplicados da mesma grandeza, um indisponivel posterior
            // nao apaga um valor valido ja recebido nesta resposta.
            if (ehTemperatura && (temperatura == null || valor != null))
                temperatura = valor;
            if (ehPotencia && (potencia == null || valor != null))
                potencia = valor;
        }

        return reconheceu
            ? new HelperSensorReading
            {
                Temperatura = temperatura,
                Potencia = potencia,
                RecebidoEmTimestamp = agoraTimestamp,
                RecebidoEmUtc = DateTimeOffset.UtcNow,
            }
            : null;
    }
}
