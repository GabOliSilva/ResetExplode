namespace ResetExplode;

/// <summary>
/// Chipset e controladoras da máquina: o chipset derivado do
/// nome da placa-mãe e as controladoras de armazenamento
/// (Win32_IDEController / Win32_SCSIController, onde moram
/// SATA e NVMe) e USB (Win32_USBController) nomeadas, com
/// fabricante, estado e versão do driver assinado. Funções
/// puras: a coleta WMI fica no SystemInfoCollector. Nome e
/// fabricante passam pela régua de placeholder do projeto
/// (NotebookProfile.Clean/DisplayMaker): placeholder vira
/// ausência honesta, nunca nome inventado. Controladora com
/// erro aparece com o estado relatado, não some.
/// </summary>
public static class ControllerInfo
{
    /// <summary>Texto da seção quando nem o chipset nem
    /// controladora legível foram coletados: ausência honesta,
    /// nunca "Erro ao ler" na tela/relatório.</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    /// <summary>Códigos de chipset que placas de varejo trazem no
    /// próprio nome do modelo (a "A320" da PRIME A320M-K, a "B75"
    /// da B75M-D3H). Lista fechada: código fora dela é ausência,
    /// nunca chute a partir de texto livre.</summary>
    private static readonly string[] ChipsetCodes =
    {
        // AMD (AM4/AM5 e HEDT)
        "A320", "A520", "A620", "B350", "B450", "B550", "B650",
        "B840", "B850", "X370", "X470", "X570", "X670", "X870",
        "TRX40",
        // Intel (LGA115x/1200/1700 e HEDT)
        "H61", "B75", "H77", "Z77", "H81", "B85", "H87", "Z87",
        "H97", "Z97", "H110", "B150", "H170", "Z170", "B250",
        "H270", "Z270", "H310", "B360", "B365", "H370", "Z370",
        "Z390", "H410", "B460", "H470", "Z490", "H510", "B560",
        "H570", "Z590", "H610", "B660", "H670", "Z690", "B760",
        "H770", "Z790", "X79", "X99", "X299",
    };

    /// <summary>Chipset pelo nome do modelo da placa-mãe: o
    /// modelo é quebrado em trechos separados por qualquer
    /// caractere que não seja letra ou dígito ("PRIME A320M-K/BR"
    /// vira PRIME/A320M/K/BR) e um trecho casa com um código da
    /// lista fechada quando é o código exato ou o código seguido
    /// só de letras (o "M" de micro-ATX em A320M/B550M, o "E" de
    /// Z790E). Dígito depois do código não casa ("A3200" não é
    /// A320, e "H610M" não casa com H61 porque o resto "0M" tem
    /// dígito — quem casa é o H610). O resultado sai marcado
    /// "(referência)": ele vem do nome que o fabricante deu à
    /// placa, não de uma leitura direta do chip — e a linha do
    /// modelo da placa continua na seção dela, sem duplicar o
    /// nome inteiro aqui. Sem casamento, null (ausência).</summary>
    internal static string? ChipsetText(string? boardModel)
    {
        if (NotebookProfile.Clean(boardModel) is not { } model) return null;
        string upper = model.ToUpperInvariant();
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (char c in upper)
        {
            if (char.IsLetterOrDigit(c)) current.Append(c);
            else if (current.Length > 0) { tokens.Add(current.ToString()); current.Clear(); }
        }
        if (current.Length > 0) tokens.Add(current.ToString());
        foreach (string token in tokens)
        {
            string? best = null;
            foreach (string code in ChipsetCodes)
            {
                if (token.Length < code.Length) continue;
                if (!token.StartsWith(code, StringComparison.Ordinal)) continue;
                string rest = token.Substring(code.Length);
                bool suffixOk = true;
                foreach (char c in rest)
                    if (!char.IsLetter(c)) { suffixOk = false; break; }
                if (!suffixOk) continue;
                if (best is null || code.Length > best.Length) best = code;
            }
            if (best is not null) return best + " (referência)";
        }
        return null;
    }

    /// <summary>Nome de exibição da controladora: o nome limpo
    /// do Windows; sem nome útil, o fabricante limpo; sem nenhum
    /// dos dois, null (a controladora não ganha linha com nome
    /// falso).</summary>
    internal static string? DisplayName(string? name, string? manufacturer)
    {
        if (NotebookProfile.Clean(name) is { } clean) return clean;
        return NotebookProfile.DisplayMaker(manufacturer);
    }

    /// <summary>Fabricante para a linha de detalhe: marca
    /// comercial (DisplayMaker). Quando o nome de exibição já
    /// começa com a marca, a linha é redundante e some (null).</summary>
    internal static string? MakerLine(string? displayName, string? manufacturer)
    {
        string? maker = NotebookProfile.DisplayMaker(manufacturer);
        if (maker is null) return null;
        if (displayName is not null &&
            displayName.StartsWith(maker, StringComparison.OrdinalIgnoreCase))
            return null;
        return maker;
    }

    /// <summary>Estado da controladora como o Windows relata
    /// (Status do WMI): OK vira "Funcionando"; erro e degradação
    /// são ditos com todas as letras, porque controladora em
    /// erro com disco sumindo é exatamente o diagnóstico que a
    /// pessoa procura. Estado fora do mapa é ausência (null),
    /// nunca tradução inventada.</summary>
    internal static string? StatusText(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        return status.Trim() switch
        {
            "OK" => "Funcionando",
            "Error" => "Com problema (o Windows relatou erro)",
            "Degraded" => "Funcionando com limitações",
            "Pred Fail" => "Com problema (o Windows relatou erro)",
            _ => null,
        };
    }

    /// <summary>Versão do driver (Win32_PnPSignedDriver.DriverVersion):
    /// só passa sequência numérica com pontos (ex.: "10.0.19041.1").
    /// A régua geral de texto não serve aqui, porque versão pura é
    /// rejeitada como placeholder de modelo; texto livre, vazio ou
    /// versão zerada é ausência (null).</summary>
    internal static string? DriverVersionText(string? version)
    {
        string t = (version ?? "").Trim();
        if (t.Length == 0) return null;
        string[] parts = t.Split('.');
        if (parts.Length < 2) return null;
        bool anyNonZero = false;
        foreach (string part in parts)
        {
            if (part.Length == 0) return null;
            foreach (char c in part)
                if (!char.IsDigit(c)) return null;
            if (part.TrimStart('0').Length > 0) anyNonZero = true;
        }
        return anyNonZero ? t : null;
    }

    /// <summary>Chave de deduplicação: o PNPDeviceID distingue a
    /// controladora SATA da NVMe e da USB — elas coexistem e
    /// nenhuma some; a mesma controladora vista por duas
    /// consultas (IDE e SCSI) tem o mesmo PNP e entra uma vez
    /// só. Sem PNP, o nome limpo. Sem nenhum dos dois, null:
    /// sem chave não há como saber se é repetição, e o item
    /// entra.</summary>
    internal static string? DedupeKey(string? pnpDeviceId, string? name)
    {
        if (NotebookProfile.Clean(pnpDeviceId) is { } pnp)
            return "pnp:" + pnp.ToUpperInvariant();
        if (NotebookProfile.Clean(name) is { } clean)
            return "nome:" + clean.ToUpperInvariant();
        return null;
    }
}
