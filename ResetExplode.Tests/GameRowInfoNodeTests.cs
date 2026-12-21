using System.ComponentModel;
using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Cartão de jogo (faixas de FPS, barra, notificações) e nó da árvore de
/// informações do sistema. Cultura fixada pelo separador decimal.
/// </summary>
public sealed class GameRowTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public GameRowTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static GameRow Row() => new(new GameInfo("Jogo X", "FPS", 100, 100));

    [Theory]
    [InlineData(0, "")]
    [InlineData(-10, "")]
    [InlineData(29, "INJOGÁVEL")]
    [InlineData(30, "FRACO")]
    [InlineData(59, "FRACO")]
    [InlineData(60, "JOGÁVEL")]
    [InlineData(89, "JOGÁVEL")]
    [InlineData(90, "ÓTIMO")]
    [InlineData(143, "ÓTIMO")]
    [InlineData(144, "EXCELENTE")]
    [InlineData(500, "EXCELENTE")]
    public void Rating_FaixasDeFps(double fps, string expected)
    {
        GameRow row = Row();
        row.Set(fps, 0, "Estimativa", "");
        Assert.Equal(expected, row.Rating);
    }

    [Fact]
    public void TextosEBarra_SemEMedicao()
    {
        GameRow row = Row();
        Assert.Equal("Jogo X", row.Name);
        Assert.Equal("FPS", row.Genre);
        Assert.Equal("—", row.FpsText);
        Assert.Equal("", row.LowText);
        Assert.Equal(0, row.Bar);

        row.Set(119.6, 88.4, "HowManyFPS", "Limitado pela GPU");
        Assert.Equal(119.6, row.Fps);
        Assert.Equal("120", row.FpsText);
        Assert.Equal("mínimos 88", row.LowText);
        Assert.Equal("HowManyFPS", row.Source);
        Assert.Equal("Limitado pela GPU", row.Detail);
        Assert.Equal(119.6 / 240.0, row.Bar, precision: 10);

        row.Set(480, 0, "Estimativa", "");
        Assert.Equal(1, row.Bar);   // barra satura em 240 FPS
    }

    [Theory]
    [InlineData(59.6, "60", "JOGÁVEL")]
    [InlineData(29.6, "30", "FRACO")]
    [InlineData(143.6, "144", "EXCELENTE")]
    [InlineData(59.4, "59", "FRACO")]
    public void Rating_SegueOFpsExibido(double fps, string shown, string rating)
    {
        GameRow row = Row();
        row.Set(fps, 0, "HowManyFPS", "");
        Assert.Equal(shown, row.FpsText);
        Assert.Equal(rating, row.Rating);
    }

    [Fact]
    public void Set_ValorNaoFinitoViraSemMedicao()
    {
        GameRow row = Row();
        row.Set(double.NaN, double.PositiveInfinity, null, null);
        Assert.Equal(0, row.Fps);
        Assert.Equal("—", row.FpsText);
        Assert.Equal("", row.LowText);
        Assert.Equal("", row.Rating);
        Assert.Equal(0, row.Bar);
        Assert.Equal("", row.Source);
        Assert.Equal("", row.Detail);
    }

    [Fact]
    public void Set_NotificaTodasAsPropriedadesDaTela()
    {
        GameRow row = Row();
        var notified = new List<string?>();
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);
        row.Set(60, 45, "Estimativa", "detalhe");
        Assert.Equal(
            new[] { "FpsText", "LowText", "Source", "Detail", "IsErrorDetail", "Rating", "Bar" },
            notified.ToArray());
    }
}

public sealed class InfoNodeTests
{
    [Fact]
    public void Display_ComESemValor()
    {
        Assert.Equal("CPU", new InfoNode { Header = "CPU" }.Display);
        Assert.Equal("CPU: Ryzen 7", new InfoNode { Header = "CPU", Value = "Ryzen 7" }.Display);
    }

    [Fact]
    public void Add_CriaFilhoERetornaParaAninhar()
    {
        var root = new InfoNode { Header = "Sistema" };
        Assert.False(root.IsGroup);
        InfoNode cpu = root.Add("CPU", "Ryzen 7");
        cpu.Add("Núcleos", "8");
        root.Add("Memória", "32 GB");

        Assert.True(root.IsGroup);
        Assert.True(cpu.IsGroup);
        Assert.Equal(2, root.Children.Count);
        Assert.Equal("Núcleos: 8", cpu.Children[0].Display);
        Assert.False(root.Children[1].IsGroup);
    }

    [Fact]
    public void Add_NuloViraTextoVazio()
    {
        var root = new InfoNode();
        InfoNode child = root.Add(null, null);
        Assert.Equal("", child.Header);
        Assert.Equal("", child.Display);
    }
}

