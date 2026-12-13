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
}
