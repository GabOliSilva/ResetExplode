using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Argumentos extras de lançamento: o casamento é por sequência de
/// tokens, não por trecho de texto (casos do cabeçalho da classe).
/// </summary>
public sealed class LaunchExtraArgsTests
{
    [Theory]
    [InlineData(null, "-novid", false)]
    [InlineData("", "-novid", false)]
    [InlineData("   ", "-novid", false)]
    [InlineData("-novid", "-novid", true)]
    [InlineData("-NOVID", "-novid", true)] // caixa não importa
    [InlineData("-novid2", "-novid", false)] // trecho não bloqueia token
    [InlineData("-novid -windowed", "-novid", true)]
    [InlineData("-windowed -novid", "-windowed -novid", true)]
    [InlineData("+fps_max", "+fps_max 0", false)] // token sozinho não bloqueia o par
    [InlineData("+fps_max 0", "+fps_max 0", true)]
    [InlineData("+fps_max 60", "+fps_max 0", false)]
    [InlineData("-novid", null, true)] // preset vazio: nada a acrescentar
    [InlineData("-novid", "", true)]
    [InlineData(null, null, true)]
    public void ContainsToken_SequenciaDeTokens(string? current, string? token, bool expected) =>
        Assert.Equal(expected, LaunchExtraArgs.ContainsToken(current, token));

    [Theory]
    [InlineData(null, "-novid", "-novid")]
    [InlineData("", "-novid", "-novid")]
    [InlineData("-windowed", "-novid", "-windowed -novid")]
    [InlineData("-novid", "-novid", "-novid")] // já presente: texto intacto
    [InlineData("  -novid  ", "-novid", "  -novid  ")] // presente: byte a byte como estava
    [InlineData("-novid2", "-novid", "-novid2 -novid")]
    [InlineData("+fps_max", "+fps_max 0", "+fps_max +fps_max 0")]
    [InlineData("abc", null, "abc")]
    [InlineData(null, null, "")]
    [InlineData(null, "   ", "")]
    public void AppendToken_AcrescentaSemDuplicar(string? current, string? token, string expected) =>
        Assert.Equal(expected, LaunchExtraArgs.AppendToken(current, token));
}
