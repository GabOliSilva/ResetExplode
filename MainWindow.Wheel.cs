using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ResetExplode;

/// <summary>
/// Rodinha do mouse explícita (GAB-6): em validação real a rodinha para
/// baixo não descia nenhuma página, embora para cima, arrastar a barra e
/// Page Down funcionassem — e continuou assim mesmo depois da primeira
/// interceptação (PR #470). Esta versão cobre as causas que sobraram:
/// resíduo fracionário de rodinha de alta resolução acumulado em vez de
/// relido do offset truncado (descer 0,4 px truncava para o mesmo lugar,
/// subir 0,4 px movia: assimetria perfeita), alvo interno que absorve o
/// evento sem mover (só marca tratado se o offset mudou de fato, senão o
/// próximo ScrollViewer ancestral assume) e cadeia de origem que não
/// passa pela página (busca o ScrollViewer visível sob o ponteiro).
/// Cada sentido registra uma linha de diagnóstico no log local (delta,
/// alvo, offset antes/depois), para a próxima validação provar se o
/// evento chegou, com que delta e se o offset moveu. Ctrl fica de fora
/// para não roubar atalho de zoom.
/// </summary>
public partial class MainWindow
{
    // Resíduo fracionário da rodinha, por alvo: sem acumular, passos
    // menores que 1 px/item eram truncados e nunca somavam.
    private ScrollViewer? _wheelViewer;
    private double _wheelRemainder;

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0)
            return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            AppLog.InfoOnce("rodinha", "Rodinha ignorada com Ctrl pressionado (delta "
                + e.Delta.ToString(CultureInfo.InvariantCulture) + ").");
            return;
        }

        var tried = new HashSet<ScrollViewer>();
        DependencyObject? node = e.OriginalSource as DependencyObject;
        while (node != null)
        {
            if (node is ScrollViewer viewer && tried.Add(viewer)
                && TryWheelScroll(viewer, e.Delta))
            {
                e.Handled = true;
                return;
            }
            node = ParentOf(node);
        }

        // A cadeia da origem não passou por nenhum alvo que movesse
        // (sobreposição, popup, origem fora da página): tenta o
        // ScrollViewer visível sob o ponteiro, o menor que contém o
        // ponto e ainda pode rolar neste sentido.
        ScrollViewer? under = ViewerUnderPoint(e.GetPosition(this), e.Delta, tried);
        if (under != null && TryWheelScroll(under, e.Delta))
        {
            e.Handled = true;
            return;
        }

        AppLog.InfoOnce("rodinha", "Rodinha sem alvo que movesse: delta "
            + e.Delta.ToString(CultureInfo.InvariantCulture)
            + ", origem " + (e.OriginalSource?.GetType().Name ?? "nula") + ".");
    }

    /// <summary>
    /// Aplica um evento da rodinha neste alvo. Verdadeiro só se o offset
    /// mudou de fato ou se o passo ficou acumulado no resíduo (rodinha
    /// de alta resolução); falso deixa o próximo alvo tentar, em vez de
    /// o evento morrer absorvido sem mover nada.
    /// </summary>
    private bool TryWheelScroll(ScrollViewer viewer, int delta)
    {
        try
        {
            return TryWheelScrollCore(viewer, delta);
        }
        catch (Exception ex) when (ex is OverflowException
            or InvalidOperationException)
        {
            // Um alvo que estoura ao descer não pode abortar a rota do
            // evento (GAB-6: rajadas de OverflowException contidas e
            // nenhuma descida). Registra o diagnóstico uma vez e tenta
            // o passo de linha do próprio ScrollViewer; se nem isso
            // mover, o próximo alvo ancestral assume.
            AppLog.WarnOnce("rodinha",
                "Rodinha estourou no alvo " + ViewerName(viewer)
                + ": delta " + delta.ToString(CultureInfo.InvariantCulture)
                + ", offset " + viewer.VerticalOffset.ToString("0.##", CultureInfo.InvariantCulture)
                + ", rolável " + viewer.ScrollableHeight.ToString("0.##", CultureInfo.InvariantCulture)
                + ", viewport " + viewer.ViewportHeight.ToString("0.##", CultureInfo.InvariantCulture)
                + ", linhas " + SystemParameters.WheelScrollLines.ToString(CultureInfo.InvariantCulture)
                + ". Tentando passo de linha.", ex);
            _wheelRemainder = 0;
            _wheelViewer = null;
            double before = viewer.VerticalOffset;
            try
            {
                if (delta < 0) viewer.LineDown(); else viewer.LineUp();
            }
            catch (Exception fallbackEx) when (fallbackEx is OverflowException
                or InvalidOperationException)
            {
                AppLog.WarnOnce("rodinha",
                    "Passo de linha também estourou no alvo " + ViewerName(viewer) + ".",
                    fallbackEx);
                return false;
            }
            return Math.Abs(viewer.VerticalOffset - before) >= 0.001;
        }
    }

    private static string ViewerName(ScrollViewer viewer) =>
        viewer.Name.Length > 0
            ? viewer.Name
            : viewer.TemplatedParent?.GetType().Name ?? "ScrollViewer";

    private bool TryWheelScrollCore(ScrollViewer viewer, int delta)
    {
        if (!WheelScrollRules.CanScroll(
                viewer.VerticalOffset, viewer.ScrollableHeight, delta))
            return false;

        // Lista/grade rola em itens (rolagem lógica do template);
        // página e caixa de texto rolam em pixels.
        double before = viewer.VerticalOffset;
        double target = WheelScrollRules.NewOffset(
            before, viewer.ScrollableHeight, viewer.ViewportHeight, delta,
            SystemParameters.WheelScrollLines,
            logicalUnits: viewer.TemplatedParent is ItemsControl);
        if (!ReferenceEquals(_wheelViewer, viewer))
        {
            _wheelViewer = viewer;
            _wheelRemainder = 0;
        }
        (double step, double remainder) = WheelScrollRules.AccumulateStep(
            _wheelRemainder, target - before);
        _wheelRemainder = remainder;
        if (step == 0)
        {
            // Passo fracionário guardado: os próximos eventos somam até
            // mover 1 px/item inteiro, nos dois sentidos.
            LogWheelOnce(delta, viewer, before, before);
            return true;
        }

        viewer.ScrollToVerticalOffset(before + step);
        double after = viewer.VerticalOffset;
        if (Math.Abs(after - before) < 0.001)
        {
            // Alvo que dizia poder rolar mas não moveu: não absorve o
            // evento; o resíduo zera e o próximo alvo assume.
            _wheelRemainder = 0;
            _wheelViewer = null;
            return false;
        }
        if (Math.Abs(after - (before + step)) > 0.001)
            _wheelRemainder = 0; // bateu na ponta: resíduo não empurra depois
        LogWheelOnce(delta, viewer, before, after);
        return true;
    }

    private static void LogWheelOnce(
        int delta, ScrollViewer viewer, double before, double after)
    {
        string alvo = ViewerName(viewer);
        AppLog.InfoOnce("rodinha",
            "Rodinha " + (delta < 0 ? "para baixo" : "para cima")
            + ": delta " + delta.ToString(CultureInfo.InvariantCulture)
            + ", alvo " + alvo
            + ", offset " + before.ToString("0.##", CultureInfo.InvariantCulture)
            + " -> " + after.ToString("0.##", CultureInfo.InvariantCulture)
            + " de " + viewer.ScrollableHeight.ToString(
                "0.##", CultureInfo.InvariantCulture) + ".");
    }

    /// <summary>
    /// Menor ScrollViewer visível que contém o ponto e pode rolar neste
    /// sentido, fora os já tentados. Só roda quando a cadeia da origem
    /// não resolveu, então varrer a árvore visível é raro e barato;
    /// páginas recolhidas são podadas pela visibilidade.
    /// </summary>
    private ScrollViewer? ViewerUnderPoint(
        Point point, int delta, HashSet<ScrollViewer> tried)
    {
        ScrollViewer? best = null;
        double bestArea = double.MaxValue;
        void Visit(DependencyObject node)
        {
            if (node is FrameworkElement element
                && element.Visibility != Visibility.Visible)
                return;
            // IsAncestorOf dispensa try/catch: sem ancestral comum
            // (popup), o alvo simplesmente não é da página.
            if (node is ScrollViewer viewer && !tried.Contains(viewer)
                && viewer.IsVisible && IsAncestorOf(viewer)
                && WheelScrollRules.CanScroll(
                    viewer.VerticalOffset, viewer.ScrollableHeight, delta))
            {
                Rect bounds = viewer.TransformToAncestor(this)
                    .TransformBounds(new Rect(viewer.RenderSize));
                double area = bounds.Width * bounds.Height;
                if (bounds.Contains(point) && area < bestArea)
                {
                    best = viewer;
                    bestArea = area;
                }
            }
            int children = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < children; i++)
                Visit(VisualTreeHelper.GetChild(node, i));
        }
        Visit(this);
        return best;
    }

    private static DependencyObject? ParentOf(DependencyObject node)
    {
        // OriginalSource pode ser elemento de texto (Run), que só tem pai
        // lógico; elemento visual sobe pela árvore visual e, se ela
        // terminar (template), continua pela lógica.
        if (node is Visual or Visual3D)
            return VisualTreeHelper.GetParent(node)
                ?? LogicalTreeHelper.GetParent(node);
        return LogicalTreeHelper.GetParent(node);
    }
}
