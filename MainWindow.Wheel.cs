using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ResetExplode;

/// <summary>
/// Rodinha do mouse explícita (GAB-6): em validação real a rodinha para
/// baixo não descia nenhuma página, embora para cima, arrastar a barra e
/// Page Down funcionassem. Em vez de depender do MouseWheel padrão do
/// ScrollViewer, a janela intercepta o PreviewMouseWheel, acha o
/// ScrollViewer mais interno sob o ponteiro que ainda pode rolar naquele
/// sentido (lista, grade e caixa de texto interna primeiro; a página
/// assume quando o interno chega ao fim) e aplica o deslocamento de
/// WheelScrollRules. Ctrl fica de fora para não roubar atalho de zoom.
/// </summary>
public partial class MainWindow
{
    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0 || Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            return;
        DependencyObject? node = e.OriginalSource as DependencyObject;
        while (node != null)
        {
            if (node is ScrollViewer viewer
                && WheelScrollRules.CanScroll(
                    viewer.VerticalOffset, viewer.ScrollableHeight, e.Delta))
            {
                // Lista/grade rola em itens (rolagem lógica do template);
                // página e caixa de texto rolam em pixels.
                viewer.ScrollToVerticalOffset(WheelScrollRules.NewOffset(
                    viewer.VerticalOffset, viewer.ScrollableHeight,
                    viewer.ViewportHeight, e.Delta,
                    SystemParameters.WheelScrollLines,
                    logicalUnits: viewer.TemplatedParent is ItemsControl));
                e.Handled = true;
                return;
            }
            node = ParentOf(node);
        }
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
