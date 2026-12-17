namespace ResetExplode;

/// <summary>
/// Progresso acessível: converte a fração interna (0–1) das tarefas longas
/// para o percentual (0–100) exposto pelas barras de progresso, para o
/// leitor de tela poder consultar o avanço. Sem UI: a janela atribui o
/// valor retornado à barra correspondente.
/// </summary>
internal static class AccessibleProgress
{
    /// <summary>Percentual 0–100 a partir da fração; NaN e infinito viram limites seguros.</summary>
    internal static double Percent(double fraction)
    {
        if (double.IsNaN(fraction)) return 0;
        if (double.IsPositiveInfinity(fraction)) return 100;
        if (double.IsNegativeInfinity(fraction)) return 0;
        return Math.Clamp(fraction, 0, 1) * 100;
    }

    /// <summary>
    /// Nome acessível do botão de ação conforme o estado: parado anuncia o
    /// início, rodando anuncia a parada. Sem isso o leitor de tela dizia
    /// "INICIAR" durante a execução, quando o botão já era PARAR/CANCELAR.
    /// </summary>
    internal static string ActionName(string startName, string stopName, bool running) =>
        running ? stopName : startName;

    /// <summary>Marco de anúncio (0, 25, 50, 75 ou 100) da fração atual.</summary>
    internal static int Milestone(double fraction) =>
        (int)(Percent(fraction) / 25) * 25;

    /// <summary>
    /// Anuncia só ao cruzar um marco novo (25/50/75), nunca a cada tick do
    /// timer e nunca repetindo marco já anunciado; o fim da tarefa é
    /// anunciado pelo texto terminal de quem chama.
    /// </summary>
    internal static bool ShouldAnnounce(int lastMilestone, double fraction)
    {
        int milestone = Milestone(fraction);
        return milestone > lastMilestone && milestone < 100;
    }

    /// <summary>
    /// Nome acessível da barra reaproveitada conforme a tarefa em curso:
    /// a mesma barra serve a benchmark e verificação de disco, e a de
    /// drivers serve a verificar, instalar, Windows Update e backup.
    /// Chave desconhecida cai num nome genérico, nunca no de outra tarefa.
    /// </summary>
    internal static string ProgressName(string task) => task switch
    {
        "disco-benchmark" => "Progresso do benchmark de disco",
        "disco-superficie" => "Progresso da verificação de superfície do disco",
        "drivers-verificar" => "Progresso da verificação de drivers",
        "drivers-instalar" => "Progresso do download e instalação do driver",
        "drivers-wu-buscar" => "Progresso da busca de drivers no Windows Update",
        "drivers-wu-instalar" => "Progresso da instalação de drivers do Windows Update",
        "drivers-backup" => "Progresso do backup de drivers",
        _ => "Progresso da tarefa",
    };

    /// <summary>
    /// Texto terminal repetido ("Cancelado." duas vezes seguidas) não gera
    /// mudança na região ao vivo e pode não ser relido: nesse caso o
    /// anunciador precisa limpar antes de escrever de novo.
    /// </summary>
    internal static bool NeedsClear(string? previous, string? next) =>
        !string.IsNullOrEmpty(next) && string.Equals(previous, next, StringComparison.Ordinal);

    /// <summary>
    /// Desabilitar o controle focado derruba o foco de teclado para a
    /// janela e ele não volta ao reabilitar: quem desabilitou com foco
    /// dentro deve devolver o foco ao reabilitar.
    /// </summary>
    /// <summary>O botão PARAR recebe o foco ao aparecer só se o foco
    /// estava num dos botões que a tarefa desabilitou; tarefa iniciada
    /// sozinha (abertura da página) não rouba o foco de onde a pessoa
    /// está.</summary>
    internal static bool ShouldFocusStop(bool focusWasInDisabledSet) =>
        focusWasInDisabledSet;

    internal static bool ShouldRestoreFocus(
        bool wasFocusedWhenDisabled, bool nowEnabled, bool focusLost = true) =>
        // Só devolve se o foco realmente se perdeu: quem já navegou
        // para outro controle durante a tarefa não é puxado de volta.
        wasFocusedWhenDisabled && nowEnabled && focusLost;

    /// <summary>Índice que recebe o foco após remover o item focado:
    /// quem ocupou o lugar dele, ou o último se ele era o último;
    /// -1 sem itens restantes (foco vai para a ação vizinha).</summary>
    internal static int TerminalFocusIndex(int removedIndex, int remainingCount) =>
        remainingCount <= 0 ? -1
        : Math.Clamp(removedIndex, 0, remainingCount - 1);

    /// <summary>Texto do anúncio de marco, ex.: "Instalação de aplicativos: 50% concluído."</summary>
    internal static string AnnouncementText(string task, double fraction) =>
        $"{task}: {Milestone(fraction)}% concluído.";
}
