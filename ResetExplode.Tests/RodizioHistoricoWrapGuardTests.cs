using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 11 (históricos do Benchmark,
/// capturas do Gabriel): os resumos dos testes cortavam no meio
/// do dado — "504/419 MB/s · 4…" (disco) e "106 ns · 31 GB/s ·
/// ma…" (memória). Os resumos são completos na fonte
/// (DiskPresentation.BenchSummary, BenchResultPresentation.
/// MemSummary); o corte era da exibição: o modelo compartilhado
/// Meter (DataTemplate em MainWindow.xaml) mostrava o valor num
/// TextBlock de linha única com TextTrimming="CharacterEllipsis"
/// na coluna estrela ao lado do rótulo de data — quando o resumo
/// não cabia, a elipse cortava número e unidade.
/// Correção: o valor do modelo Meter quebra de linha
/// (TextWrapping="Wrap") em vez de aparar — o dado inteiro
/// aparece; valores curtos seguem à direita, sem mudança.
/// </summary>
public sealed class RodizioHistoricoWrapGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string BlocoMeter()
    {
        string fonte = Fonte("MainWindow.xaml");
        int i = fonte.IndexOf("<DataTemplate x:Key=\"Meter\">", StringComparison.Ordinal);
        Assert.True(i >= 0, "DataTemplate Meter");
        int fim = fonte.IndexOf("</DataTemplate>", i, StringComparison.Ordinal);
        Assert.True(fim > i, "DataTemplate Meter");
        return fonte[i..(fim + "</DataTemplate>".Length)];
    }

    private static string BlocoValor(string bloco)
    {
        int i = bloco.IndexOf("Text=\"{Binding Value}\"", StringComparison.Ordinal);
        Assert.True(i >= 0, "TextBlock do valor do Meter");
        int fim = bloco.IndexOf("/>", i, StringComparison.Ordinal);
        Assert.True(fim > i, "TextBlock do valor do Meter");
        return bloco[i..(fim + 2)];
    }

    [Fact]
    public void ValorDoMeter_QuebraDeLinha()
    {
        Assert.Contains("TextWrapping=\"Wrap\"", BlocoValor(BlocoMeter()));
    }

    [Fact]
    public void ValorDoMeter_SemElipse()
    {
        // Elipse no valor é o corte do defeito: some do modelo
        // inteiro (rótulo e barra nunca tiveram).
        Assert.DoesNotContain("TextTrimming", BlocoMeter());
    }

    [Fact]
    public void Meter_RotuloEBarraIntactos()
    {
        // Vigia anti-regressão: data à esquerda e barra de
        // comparação continuam no modelo.
        string bloco = BlocoMeter();
        Assert.Contains("Text=\"{Binding Label}\"", bloco);
        Assert.Contains("ScaleX=\"{Binding Fraction}\"", bloco);
    }
}
