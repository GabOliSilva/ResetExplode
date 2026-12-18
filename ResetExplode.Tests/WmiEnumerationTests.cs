using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// C-40: o laço que descarta cada objeto WMI não tinha teste — a classe de
/// defeito (vazar wrapper COM ou descartar em dobro) só aparecia em guarda
/// de texto. Aqui o comportamento é provado com itens falsos: enumeração
/// completa, saída antecipada, abandono do enumerador e exceção da fonte.
/// </summary>
public sealed class WmiEnumerationTests
{
    [Fact]
    public void EnumeracaoCompleta_DescartaCadaItemUmaVezNaOrdem()
    {
        var descartados = new List<int>();
        var vistos = new List<int>();
        foreach (int item in WmiEnumeration.WithDisposal(new[] { 1, 2, 3 }, descartados.Add))
            vistos.Add(item);
        Assert.Equal(new[] { 1, 2, 3 }, vistos);
        Assert.Equal(new[] { 1, 2, 3 }, descartados);
    }

    [Fact]
    public void BreakAposPrimeiro_DescartaSoOAtualENaoPuxaOResto()
    {
        var descartados = new List<int>();
        var puxados = new List<int>();
        IEnumerable<int> Fonte()
        {
            for (int i = 1; i <= 3; i++) { puxados.Add(i); yield return i; }
        }
        foreach (int item in WmiEnumeration.WithDisposal(Fonte(), descartados.Add))
        {
            Assert.Equal(1, item);
            break;
        }
        Assert.Equal(new[] { 1 }, descartados);
        Assert.Equal(new[] { 1 }, puxados); // o resto nem foi puxado da fonte
    }

    [Fact]
    public void AbandonarEnumeradorNoMeio_DescartaOAtual()
    {
        var descartados = new List<int>();
        using (var e = WmiEnumeration.WithDisposal(new[] { 1, 2, 3 }, descartados.Add).GetEnumerator())
        {
            Assert.True(e.MoveNext());
            Assert.True(e.MoveNext()); // o 1 já foi descartado ao avançar
            Assert.Equal(new[] { 1 }, descartados);
        } // Dispose do enumerador = abandono: o item corrente (2) é descartado
        Assert.Equal(new[] { 1, 2 }, descartados);
    }

    [Fact]
    public void ExcecaoDaFonte_PropagaEDescartaEntreguesSemDuplicar()
    {
        var descartados = new List<int>();
        IEnumerable<int> FonteComFalha()
        {
            yield return 1;
            yield return 2;
            throw new InvalidOperationException("fonte falhou");
        }
        Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (int _ in WmiEnumeration.WithDisposal(FonteComFalha(), descartados.Add)) { }
        });
        Assert.Equal(new[] { 1, 2 }, descartados); // cada um exatamente uma vez
    }

    [Fact]
    public void FonteVazia_NadaDescartado()
    {
        var descartados = new List<int>();
        foreach (int _ in WmiEnumeration.WithDisposal(Array.Empty<int>(), descartados.Add)) { }
        Assert.Empty(descartados);
    }

    [Fact]
    public void ArgumentosNulos_LancamNaHora()
    {
        Assert.Throws<ArgumentNullException>(() =>
            WmiEnumeration.WithDisposal<int>(null!, static _ => { }));
        Assert.Throws<ArgumentNullException>(() =>
            WmiEnumeration.WithDisposal(new[] { 1 }, null!));
    }
}
