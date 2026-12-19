using Xunit;

namespace ResetExplode.Tests;

/// <summary>F01: código de erro do ConfigManager no notebook —
/// leitura falha nunca vira código 0 (saudável) inventado.</summary>
public sealed class NotebookCollectorCodeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(22)]
    [InlineData(45)]
    public void CodigoNumericoLido_ViraCodigo(int code)
    {
        Assert.Equal(code, NotebookCollector.ConfigErrorCode(code));
        Assert.Equal(code, NotebookCollector.ConfigErrorCode((uint)code));
    }

    [Fact]
    public void CodigoAusenteOuIlegivel_ViraAusenciaNuncaZero()
    {
        Assert.Null(NotebookCollector.ConfigErrorCode(null));
        Assert.Null(NotebookCollector.ConfigErrorCode(DBNull.Value));
        // Texto não é número de verdade: "45" não pode virar
        // fantasma nem "0" pode virar saudável por conversão.
        Assert.Null(NotebookCollector.ConfigErrorCode("45"));
        Assert.Null(NotebookCollector.ConfigErrorCode("0"));
        // Sentinela uint32 estoura int: ausência, nunca negativo.
        Assert.Null(NotebookCollector.ConfigErrorCode(4294967295u));
    }

    [Fact]
    public void Video_ErroConhecidoDescarta_DesconhecidoNaoProvaErro()
    {
        Assert.False(NotebookCollector.VideoHasKnownError(0));
        Assert.True(NotebookCollector.VideoHasKnownError(22));
        Assert.True(NotebookCollector.VideoHasKnownError(45));
        Assert.False(NotebookCollector.VideoHasKnownError(null));
    }

    [Fact]
    public void Video_TelaSoComSaudeConfirmada()
    {
        // Regressão do F01: sem a correção, SafeInt(null) == 0
        // deixava a resolução de placa ilegível disputar a tela.
        Assert.True(NotebookCollector.VideoScreenTrusted(0));
        Assert.False(NotebookCollector.VideoScreenTrusted(22));
        Assert.False(NotebookCollector.VideoScreenTrusted(null));
    }

    [Fact]
    public void Fantasma_SoCom45Lido()
    {
        Assert.True(NotebookCollector.IsNotPresentCode(45));
        Assert.False(NotebookCollector.IsNotPresentCode(0));
        Assert.False(NotebookCollector.IsNotPresentCode(22));
        Assert.False(NotebookCollector.IsNotPresentCode(null));
    }
}
