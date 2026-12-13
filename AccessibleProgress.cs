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

    /// <summary>Texto do anúncio de marco, ex.: "Instalação de aplicativos: 50% concluído."</summary>
    internal static string AnnouncementText(string task, double fraction) =>
        $"{task}: {Milestone(fraction)}% concluído.";
}
