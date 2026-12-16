using Xunit;

namespace ResetExplode.Tests;

public sealed class StartupArgsTests
{
    [Fact]
    public void Versao_SoTokenExatoEUnico()
    {
        Assert.True(StartupArgs.IsVersionRequest(new[] { "--versao" }));
        Assert.False(StartupArgs.IsVersionRequest(Array.Empty<string>()));
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--versao", "extra" }));
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--VERSAO" }));
        Assert.False(StartupArgs.IsVersionRequest(new[] { "--outro" }));
    }

    [Fact]
    public void ResumoHistorico_SoParExatoComCaminhoValido()
    {
        Assert.True(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", @"C:\temp\resumo.txt" }, out string path));
        Assert.Equal(@"C:\temp\resumo.txt", path);
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", "a.txt", "extra" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", "  " }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", "*.txt" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", "--versao" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--RESUMO-HISTORICO", "a.txt" }, out _));
        // Extensão fechada: resumo nunca aponta para executável,
        // configuração ou arquivo sem extensão.
        Assert.True(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", @"C:\temp\RESUMO.TXT" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", @"C:\temp\programa.exe" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", @"C:\temp\config.json" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", @"C:\temp\resumo" }, out _));
        Assert.False(StartupArgs.TryParseHeadlessReport(
            new[] { "--resumo-historico", ".txt" }, out _));
    }

    [Fact]
    public void Atualizacao_TokensEmListaFechada()
    {
        Assert.True(StartupArgs.IsUpdateHelperRequest(
            new[] { "--aplicar-atualizacao" }));
        Assert.False(StartupArgs.IsUpdateHelperRequest(
            new[] { "--aplicar-atualizacao", @"C:\temp\x.exe" }));
        Assert.False(StartupArgs.IsUpdateHelperRequest(
            new[] { "--APLICAR-ATUALIZACAO" }));

        string nonce = new string('a', 32);
        Assert.True(StartupArgs.TryParseUpdatedNotice(
            new[] { "--apos-atualizacao=0.18.0:" + nonce },
            out string version, out string parsedNonce));
        Assert.Equal("0.18.0", version);
        Assert.Equal(nonce, parsedNonce);
        Assert.False(StartupArgs.TryParseUpdatedNotice(
            new[] { "--apos-atualizacao=0.18:" + nonce }, out _, out _));
        Assert.False(StartupArgs.TryParseUpdatedNotice(
            new[] { "--apos-atualizacao=0.18.0:curto" }, out _, out _));
        Assert.False(StartupArgs.TryParseUpdatedNotice(
            new[] { "--apos-atualizacao=0.18.0:" + new string('A', 32) },
            out _, out _));
        Assert.False(StartupArgs.TryParseUpdatedNotice(
            new[] { "--apos-atualizacao=0.18.0:" + nonce, "extra" },
            out _, out _));

        Assert.True(StartupArgs.TryParseRevertedNotice(
            new[] { "--apos-reversao=0.18.0" }, out string reverted));
        Assert.Equal("0.18.0", reverted);
        Assert.False(StartupArgs.TryParseRevertedNotice(
            new[] { "--apos-reversao=latest" }, out _));
    }

    [Fact]
    public void VersionText_FormataTresPartes()
    {
        Assert.Equal("RESET EXPLODE 0.17.0",
            StartupArgs.VersionText(new Version(0, 17, 0, 0)));
        Assert.Equal("RESET EXPLODE", StartupArgs.VersionText(null));
    }
}
