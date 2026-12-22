using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Ícone real da Inicialização (#31 da S11): o extrator nunca lança —
/// caminho vazio/ausente devolve nulo (a tela cai no monograma) e um
/// executável de verdade devolve a imagem congelada, pronta para
/// atravessar da varredura em fundo para a janela.
/// </summary>
public sealed class StartupIconTests
{
    [Fact]
    public void Load_CaminhoVazioOuAusente_DevolveNulo()
    {
        Assert.Null(StartupIcon.Load(null));
        Assert.Null(StartupIcon.Load(""));
        Assert.Null(StartupIcon.Load(@"C:\pasta-que-nao-existe-xyz\app.exe"));
    }

    [Fact]
    public void Load_ExecutavelDoSistema_DevolveImagemCongelada()
    {
        string exe = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var icon = StartupIcon.Load(exe);
        Assert.NotNull(icon);
        Assert.True(icon!.IsFrozen);
        Assert.True(icon.Width > 0 && icon.Height > 0);
    }

    [Fact]
    public void Entrada_SemIcone_MonogramaNasceDoNomeAmigavel()
    {
        var entry = new StartupEntry { Name = "meuapp", FriendlyName = "Meu App" };
        Assert.Null(entry.Icon);
        Assert.Equal("MA", entry.Initials);
        Assert.NotNull(entry.MonogramBrush);
    }
}
