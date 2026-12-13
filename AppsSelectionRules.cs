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
}
