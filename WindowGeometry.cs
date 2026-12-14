namespace ResetExplode;

/// <summary>
/// Regras puras da casca da janela: área máxima sem cobrir a barra de
/// tarefas, classificação das mensagens do hook do Windows e qual painel
/// do RESET BENCH fica visível. Sem UI: a janela coleta e atribui.
/// </summary>
internal static class WindowGeometry
{
    /// <summary>WM_GETMINMAXINFO: o Windows pergunta o tamanho máximo.</summary>
    internal const int WmGetMinMaxInfo = 0x0024;
    /// <summary>WM_HOTKEY: o atalho global foi pressionado.</summary>
    internal const int WmHotkey = 0x0312;
    /// <summary>WM_DEVICECHANGE: um dispositivo entrou ou saiu.</summary>
    internal const int WmDeviceChange = 0x0219;
    /// <summary>WM_MOUSEWHEEL: a rodinha do mouse girou sobre a janela.</summary>
    internal const int WmMouseWheel = 0x020A;

    /// <summary>
    /// Os 32 bits baixos do wParam, sem nunca estourar. O hook recebe
    /// TODAS as mensagens da janela, e em algumas o wParam não cabe num
    /// int: na rodinha para baixo o delta assinado (-120) vai no HIWORD
    /// e o wParam vira 0xFF880000, maior que int.MaxValue — converter
    /// com ToInt32() lançava OverflowException e a mensagem morria antes
    /// de a página rolar (GAB-6, log real pós-PR #478: subir com delta
    /// 240 funcionava, descer só gerava a exceção contida). Truncar os
    /// bits baixos preserva o id do atalho e o código de dispositivo,
    /// que vivem nesses bits.
    /// </summary>
    internal static int WParamLow32(long wParam) => unchecked((int)wParam);

    /// <summary>
    /// Delta assinado da rodinha no HIWORD do wParam de WM_MOUSEWHEEL:
    /// negativo desce (-120 por clique), positivo sobe (+120/+240).
    /// A leitura passa por short para o sinal sobreviver à conversão.
    /// </summary>
    internal static short WheelDelta(long wParam) =>
        unchecked((short)(wParam >> 16));

    /// <summary>
    /// Posição e tamanho máximos relativos ao monitor: a área útil (sem a
    /// barra de tarefas, em qualquer lado) deslocada pela origem do monitor.
    /// </summary>
    internal static (int X, int Y, int Width, int Height) MaximizeArea(
        int monitorLeft, int monitorTop,
        int workLeft, int workTop, int workRight, int workBottom) =>
        (workLeft - monitorLeft, workTop - monitorTop,
         workRight - workLeft, workBottom - workTop);

    /// <summary>É a mensagem do atalho global registrado (id esperado)?</summary>
    internal static bool IsHotkey(int msg, int wParam, int hotkeyId) =>
        msg == WmHotkey && wParam == hotkeyId;

    /// <summary>É a mensagem de mudança de dispositivo?</summary>
    internal static bool IsDeviceChange(int msg) => msg == WmDeviceChange;

    /// <summary>É o pedido de tamanho máximo da janela?</summary>
    internal static bool IsGetMinMaxInfo(int msg) => msg == WmGetMinMaxInfo;

    /// <summary>Painéis do RESET BENCH, na ordem das abas.</summary>
    internal static readonly string[] BenchPanels =
        { "render", "gpu", "rt", "sim", "mem", "disk" };

    /// <summary>O painel do teste escolhido fica visível; os demais, não.</summary>
    internal static bool BenchPanelVisible(string? selectedTest, string panel) =>
        selectedTest == panel;
}
