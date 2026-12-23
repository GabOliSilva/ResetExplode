using Xunit;

namespace ResetExplode.Tests;

/// <summary>MF-RESTAURAR-ORIGINAIS-PREVIA: a confirmação do Restaurar
/// originais lista os ajustes com valor original guardado (título e
/// estado atual), em vez da pergunta genérica no escuro.</summary>
public sealed class RestoreOriginalsPreviewTests
{
    [Fact]
    public void SemAjustes_NaoInventaLista()
    {
        Assert.Equal("Nenhum ajuste foi alterado pelo RESET EXPLODE ainda.",
            OptimizePresentation.RestoreOriginalsConfirmText(null));
        Assert.Equal("Nenhum ajuste foi alterado pelo RESET EXPLODE ainda.",
            OptimizePresentation.RestoreOriginalsConfirmText(
                Array.Empty<(string, bool)>()));
        Assert.Equal("Nenhum ajuste foi alterado pelo RESET EXPLODE ainda.",
            OptimizePresentation.RestoreOriginalsConfirmText(
                new[] { ("", true), ("   ", false) }));
    }

    [Fact]
    public void ListaTituloEEstadoAtualDeCadaAjuste()
    {
        string text = OptimizePresentation.RestoreOriginalsConfirmText(new[]
        {
            ("Modo de Jogo", true),
            ("Plano de energia: Alto desempenho", false),
        });
        Assert.Contains("Voltar os 2 ajustes abaixo", text);
        Assert.Contains("  • Modo de Jogo (hoje: ligado)", text);
        Assert.Contains("  • Plano de energia: Alto desempenho (hoje: desligado)", text);
        Assert.Contains("como estavam antes do RESET EXPLODE alterá-los", text);
        Assert.Contains("Continuar?", text);
    }

    [Fact]
    public void UmAjuste_UsaSingular()
    {
        string text = OptimizePresentation.RestoreOriginalsConfirmText(new[]
        {
            ("Modo de Jogo", true),
        });
        Assert.Contains("Voltar o ajuste abaixo", text);
    }

    [Fact]
    public void ListaLonga_MostraOitoEResumeOResto()
    {
        var items = Enumerable.Range(1, 11)
            .Select(i => ($"Ajuste {i}", i % 2 == 0)).ToArray();
        string text = OptimizePresentation.RestoreOriginalsConfirmText(items);
        Assert.Contains("Voltar os 11 ajustes abaixo", text);
        Assert.Contains("  • Ajuste 8", text);
        Assert.DoesNotContain("  • Ajuste 9", text);
        Assert.Contains("  • e mais 3 ajustes", text);
    }

    [Fact]
    public void TitulosRepetidos_NaoDuplicamNaPrevia()
    {
        string text = OptimizePresentation.RestoreOriginalsConfirmText(new[]
        {
            ("Modo de Jogo", true),
            ("Modo de Jogo", true),
        });
        Assert.Contains("Voltar o ajuste abaixo", text);
        Assert.Equal(1, text.Split("Modo de Jogo").Length - 1);
    }
}
