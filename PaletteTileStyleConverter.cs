using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ResetExplode;

/// <summary>
/// Ponte da paleta Ctrl+K: a entrada da busca declara a CHAVE do
/// estilo do seu ladrilho (PageSearchEntry.TileStyleKey, os NavTile…
/// da lateral) e este conversor resolve a chave para o Style vivo do
/// tema. Sem ele, o item teria de duplicar os degradês da casca — e
/// cor duplicada diverge em silêncio. Chave desconhecida cai no
/// ladrilho base (NavTile), nunca num item sem fundo.
/// </summary>
public sealed class PaletteTileStyleConverter : IValueConverter
{
    public object? Convert(
        object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var app = Application.Current;
        if (app is null) return null;
        if (value is string key && key.Length > 0 &&
            app.TryFindResource(key) is Style style)
            return style;
        return app.TryFindResource("NavTile") as Style;
    }

    public object ConvertBack(
        object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
