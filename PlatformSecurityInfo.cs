namespace ResetExplode;

/// <summary>
/// Segurança da plataforma: TPM (Win32_Tpm), Secure Boot (estado
/// UEFI guardado pelo Windows) e modo de firmware (UEFI ou BIOS
/// antiga). Funções puras: a coleta fica no SystemInfoCollector.
/// Cada fato é dito sozinho, com a ressalva dele: TPM presente não
/// é veredito de aptidão ao Windows 11 (a lista oficial de
/// processadores é outra barreira, que esta seção não julga), e
/// Secure Boot desligado não é defeito — é um fato da configuração.
/// Valor fora do mapa documentado é ausência honesta, nunca
/// rótulo chutado.
/// </summary>
public static class PlatformSecurityInfo
{
    /// <summary>Texto da seção quando nenhuma das três leituras
    /// rendeu fato legível: ausência honesta, nunca "Erro ao ler"
    /// na tela/relatório.</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>Linha do TPM quando a consulta não devolveu
    /// nenhuma instância: o Windows não enxerga TPM nesta máquina
    /// (chip ausente, desligado na BIOS ou escondido pelo
    /// firmware). É dito como fato da leitura, sem afirmar que a
    /// placa não tem o chip soldado.</summary>
    internal const string TpmAbsentText =
        "Não encontrado (o Windows não enxerga um TPM nesta máquina)";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    /// <summary>Versão do TPM pelo SpecVersion do Win32_Tpm:
    /// "2.0" e "1.2" são as especificações reais; o campo pode vir
    /// composto ("2.0, 0, 1.38"), e só o primeiro número vale.
    /// Qualquer outra coisa é ausência (null), nunca versão
    /// inventada a partir de texto livre.</summary>
    internal static string? TpmVersionText(string? specVersion)
    {
        string t = (specVersion ?? "").Trim();
        if (t.Length == 0) return null;
        string first = t.Split(',')[0].Trim();
        return first switch
        {
            "2.0" => "TPM 2.0",
            "1.2" => "TPM 1.2",
            _ => null,
        };
    }

    /// <summary>Estado booleano do TPM (IsEnabled_InitialValue /
    /// IsActivated_InitialValue do Win32_Tpm): verdadeiro é "Sim"
    /// e falso é "Não" — os dois são fato. Ausente ou de outro
    /// tipo é ausência (null): sem leitura não vira "Não".</summary>
    internal static string? FlagText(object? value) => value switch
    {
        true => "Sim",
        false => "Não",
        _ => null,
    };

    /// <summary>Secure Boot pelo UEFISecureBootEnabled que o
    /// próprio Windows guarda: 1 é ligado e 0 é desligado — os
    /// dois são fato e nenhum dos dois é defeito. Valor ausente
    /// (máquina BIOS antiga não tem o valor) ou fora de 0/1 é
    /// ausência (null), nunca estado chutado.</summary>
    internal static string? SecureBootText(int? state) => state switch
    {
        1 => "Ligado",
        0 => "Desligado",
        _ => null,
    };

    /// <summary>Modo de firmware pelo tipo que o Windows expõe:
    /// 2 é UEFI e 1 é a BIOS antiga (Legacy/CSM). Código
    /// desconhecido ou ausente é ausência (null).</summary>
    internal static string? FirmwareModeText(int? firmwareType) => firmwareType switch
    {
        2 => "UEFI",
        1 => "BIOS antiga (Legacy/CSM)",
        _ => null,
    };
}
