namespace ResetExplode;

/// <summary>
/// Regras puras da instalação de apps essenciais: pré-seleção, conflito
/// entre compactadores e texto final. Sem UI nem winget.
/// </summary>
internal static class AppsSelectionRules
{
    /// <summary>Pré-marcado só o que é sugerido e ainda não está instalado.</summary>
    internal static bool PreSelected(bool preSelect, bool installed) => preSelect && !installed;

    /// <summary>WinRAR e 7-Zip selecionados juntos (fazem a mesma coisa).</summary>
    internal static bool HasCompressorConflict(IEnumerable<string?> wingetIds)
    {
        bool winrar = false, sevenZip = false;
        foreach (string? id in wingetIds)
        {
            if (id == "RARLab.WinRAR") winrar = true;
            else if (id == "7zip.7zip") sevenZip = true;
        }
        return winrar && sevenZip;
    }

    /// <summary>Texto de estado inicial da página, com ou sem winget.</summary>
    internal static string InitialStatus(bool wingetAvailable, int installed, int total) =>
        wingetAvailable
            ? $"{installed} de {total} já instalados. Marque o que quer e clique em INSTALAR SELECIONADOS."
            : "O winget não foi encontrado. Em PC recém-formatado ele aparece depois que a Microsoft Store atualiza o " +
              "\"Instalador de Aplicativo\": use o botão abaixo, espere atualizar e abra esta página de novo.";

    /// <summary>Texto final da instalação: quantos foram, quem falhou e se parou no meio.</summary>
    internal static string Summary(int ok, int total, IReadOnlyList<string> failed, bool stopped) =>
        $"{ok} de {total} instalados." +
        (failed.Count > 0 ? $" Falharam: {string.Join(", ", failed)} (veja o motivo na lista)." : "") +
        (stopped ? " Instalação interrompida." : "");

    /// <summary>"Todos": marca só o que ainda não está instalado.</summary>
    internal static bool SelectAll(bool installed) => !installed;

    /// <summary>Fila instalável: marcado e ainda não instalado.</summary>
    internal static bool InQueue(bool selected, bool installed) =>
        selected && !installed;

    internal const string StoppingText = "Parando a instalação atual…";
    internal const string NoneSelectedText = "Nenhum app selecionado.";
    internal const string CompressorConflictText =
        "WinRAR e 7-Zip fazem a mesma coisa. Instalar os dois mesmo assim?";
    internal const string QueuedText = "Na fila.";
    internal const string InstallingText = "Instalando…";
    /// <summary>PARAR durante a instalação: matar a árvore do winget
    /// não para instalador MSI/elevado já iniciado — afirmar "não
    /// instalado" era falso quando ele concluía minutos depois.</summary>
    internal const string StoppedText =
        "Parada pedida; se já tinha começado, pode concluir — confira a lista.";
    internal const string NotStartedText = "Não instalado (parado antes de começar).";

    /// <summary>Status enquanto instala um app da fila.</summary>
    internal static string InstallingStatus(string name, int position, int total) =>
        $"Instalando {name} ({position} de {total})… baixando do site oficial, pode levar alguns minutos.";

    /// <summary>Fração de progresso da fila.</summary>
    internal static double ProgressFraction(int done, int total) =>
        total > 0 ? Math.Clamp((double)done / total, 0, 1) : 0;
}
