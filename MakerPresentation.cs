namespace ResetExplode;

/// <summary>
/// Apresentação pura da aba RESET MAKER: textos de status, confirmações e
/// resumos. Sem UI: a janela coleta dispositivos/processos e atribui os
/// textos retornados.
/// </summary>
internal static class MakerPresentation
{
    /// <summary>Resumo da varredura de placas/conversores conectados.</summary>
    internal static string ScanStatus(int total, int bad, bool readFailed = false)
    {
        // Falha de leitura não é ausência: lista vazia por erro não
        // pode virar "nenhuma placa conectada".
        if (readFailed)
            return "Não foi possível verificar tudo agora: parte da leitura falhou, " +
                   "então as listas podem estar incompletas. Tente verificar de novo.";
        if (total <= 0) return "Nenhuma placa conectada agora. Os drivers instalados aparecem abaixo.";
        int problems = Math.Clamp(bad, 0, total);
        return problems == 0
            ? total == 1 ? "1 conectado, funcionando." : $"{total} conectados, todos funcionando."
            : $"{problems} de {total} com problema: veja a orientação em cada um.";
    }

    /// <summary>Linha da Arduino IDE instalada (ou não) e se está aberta.</summary>
    internal static string IdeLine(string? version, bool running) =>
        string.IsNullOrWhiteSpace(version)
            ? "Arduino IDE não instalada."
            : $"Arduino IDE {version.Trim()} instalada{(running ? " · aberta agora" : "")}.";

    /// <summary>Rótulo do botão da IDE conforme já esteja instalada.</summary>
    internal static string IdeButton(string? version) =>
        string.IsNullOrWhiteSpace(version) ? "Instalar a IDE" : "Atualizar a IDE";

    /// <summary>Nomes distintos, na ordem de aparição, sem vazios.</summary>
    internal static List<string> DistinctNames(IEnumerable<string?>? names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        if (names == null) return result;
        foreach (string? name in names)
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            string trimmed = name.Trim();
            if (seen.Add(trimmed)) result.Add(trimmed);
        }
        return result;
    }

    /// <summary>
    /// Linha do driver em uso: "sem driver" só quando não há driver;
    /// registro ilegível é outro estado e não empurra para reinstalar.
    /// </summary>
    internal static string DriverLine(
        string? provider, string? version, string? inf, bool unreadable)
    {
        if (!string.IsNullOrWhiteSpace(inf))
            return $"{provider} {version} · {inf}".Trim();
        return unreadable ? "driver não foi possível ler" : "sem driver";
    }

    /// <summary>Linha dos programas que podem estar prendendo portas COM.</summary>
    internal static string HoldersLine(IEnumerable<string?>? processNames)
    {
        var names = DistinctNames(processNames);
        return names.Count == 0
            ? "Nenhum programa conhecido prendendo portas COM agora."
            : "Podem estar prendendo a porta: " + string.Join(", ", names) + ".";
    }

    /// <summary>Confirmação para fechar os programas que prendem portas COM.</summary>
    internal static string HoldersConfirm(IEnumerable<string?>? processNames) =>
        "Fechar estes programas? Trabalho não salvo neles pode ser perdido.\n\n" +
        string.Join("\n", DistinctNames(processNames).Select(n => "  • " + n));

    /// <summary>Resultado do fechamento dos programas que prendiam portas.</summary>
    internal static string ClosedText(int closed) =>
        closed == 1 ? "1 programa fechado. Tente o upload de novo."
                    : $"{Math.Max(0, closed)} programas fechados. Tente o upload de novo.";

    /// <summary>
    /// Resumo da instalação dos drivers embutidos: omite os chips que não
    /// estão incluídos no pacote e entradas vazias.
    /// </summary>
    internal static string BundledSummary(IEnumerable<string?>? results) =>
        results == null ? "" : string.Join(" ", results
            .Where(r => !string.IsNullOrWhiteSpace(r) && !r!.Contains("não está incluído", StringComparison.Ordinal))
            .Select(r => r!.Trim()));

    /// <summary>Confirmação de remoção de um pacote de driver do Windows.</summary>
    internal static string RemovePackageConfirm(string? title, string? publishedName, bool inUse) =>
        $"Remover o driver {title} ({publishedName}) do Windows?\n\n" +
        (inUse ? "Ele está EM USO por uma placa conectada: o Windows troca para outra versão guardada, " +
                 "ou a placa fica sem driver se esta for a única.\n\n" : "") +
        "Um backup é feito antes; dá para desfazer em \"Restaurar removidos\".";

    /// <summary>Confirmação da reinstalação de um dispositivo
    /// serial: o passo remove o dispositivo do Windows
    /// (pnputil /remove-device) e manda redetectar — era o único
    /// fluxo destrutivo da casa sem confirmação (E1-02/L2).</summary>
    internal static string ReinstallConfirm(string? name) =>
        $"Reinstalar {(!string.IsNullOrWhiteSpace(name) ? name.Trim() : "este dispositivo")}?\n\n" +
        "O Windows remove o dispositivo e detecta de novo para o driver ser reinstalado: " +
        "a porta some por alguns segundos e volta em seguida.\n\n" +
        "Feche os programas que estão usando a porta antes de continuar.";

    /// <summary>Texto de progresso da instalação/atualização da IDE.</summary>
    internal static string IdeProgress(bool installed) =>
        installed ? "Atualizando a Arduino IDE… (pode levar alguns minutos)"
                  : "Instalando a Arduino IDE… (pode levar alguns minutos)";

    /// <summary>
    /// Resultado da IDE via winget: "upgrade" sem versão nova responde com
    /// sucesso e mensagem diferente de "Instalado.".
    /// </summary>
    internal static string IdeInstallResult(bool installed, bool ok, string? message) =>
        installed && ok && message != "Instalado."
            ? "A IDE já está na versão mais recente."
            : message ?? "";

    /// <summary>Portão da instalação/atualização da Arduino IDE.</summary>
    internal enum IdeGate { NoWinget, IdeRunning, Install, Upgrade }

    /// <summary>Ordem do portão: winget, IDE aberta, instalar ou atualizar.</summary>
    internal static IdeGate Gate(bool wingetAvailable, bool ideRunning, bool installed) =>
        !wingetAvailable ? IdeGate.NoWinget
        : ideRunning ? IdeGate.IdeRunning
        : installed ? IdeGate.Upgrade
        : IdeGate.Install;

    /// <summary>Texto quando o portão barra a IDE (vazio quando libera).</summary>
    internal static string IdeGateText(IdeGate gate) => gate switch
    {
        IdeGate.NoWinget =>
            "O winget não foi encontrado: abra RESET FERRAMENTAS › Instalar apps para ver como resolver, ou baixe a IDE no site.",
        IdeGate.IdeRunning =>
            "Feche a Arduino IDE antes (salve o sketch) e clique de novo.",
        _ => "",
    };

    /// <summary>
    /// Tom da pílula de estado das listas de Portas (frente S12, ficha
    /// de Portas itens 34/35): nasce SÓ do texto de estado que
    /// SerialDeviceRow.State e BundledDriver.State já produzem —
    /// nenhuma regra muda. Mapa fechado dos valores reais:
    /// FUNCIONANDO e JÁ INSTALADO são o verde; COM PROBLEMA é erro;
    /// qualquer outro texto, vazio ou ausente cai em neutro, nunca
    /// em cor inventada (nos incluídos, o vazio recolhe a pílula).
    /// </summary>
    internal static MakerStateTone PortsStateTone(string? state) =>
        state?.Trim() switch
        {
            "FUNCIONANDO" => MakerStateTone.Ok,
            "JÁ INSTALADO" => MakerStateTone.Ok,
            "COM PROBLEMA" => MakerStateTone.Error,
            _ => MakerStateTone.Neutral,
        };

    /// <summary>Nome do tom, como os DataTriggers do template leem.</summary>
    internal static string ToneName(MakerStateTone tone) => tone.ToString();
}

/// <summary>Tom da pílula de estado das listas da página Portas (S12).</summary>
public enum MakerStateTone
{
    Neutral,
    Ok,
    Error,
}

/// <summary>
/// Conversor dos templates das listas de Portas: liga o texto de
/// estado da linha ao nome do tom da pílula (frente S12, molde do
/// StartupStateToneConverter da S11). ConvertBack não existe: a
/// pílula é só leitura.
/// </summary>
public sealed class PortsStateToneConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        MakerPresentation.ToneName(MakerPresentation.PortsStateTone(value as string));

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}
