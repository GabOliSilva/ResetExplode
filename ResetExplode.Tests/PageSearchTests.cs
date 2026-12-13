using Xunit;

namespace ResetExplode.Tests;

public sealed class PageSearchTests
{
    [Fact]
    public void Filter_IgnoraAcentoECaixa()
    {
        Assert.Equal("PageHistory", PageSearch.Filter("HISTORICO")[0].PageTag);
        Assert.Equal("PageOptimize", PageSearch.Filter("otimizacao")[0].PageTag);
        Assert.Equal("PageGpu", PageSearch.Filter("placa de video")[0].PageTag);
    }

    [Fact]
    public void Filter_PalavraChaveETermos()
    {
        Assert.Contains(PageSearch.Filter("ping"), e => e.PageTag == "PageNet");
        Assert.Contains(PageSearch.Filter("driver gpu"), e => e.PageTag == "PageDriver");
        Assert.Empty(PageSearch.Filter("inexistente"));
    }

    [Fact]
    public void Catalogo_CobrePaginasSemDuplicar()
    {
        Assert.Equal(22, PageSearch.Catalog.Count);
        Assert.Equal(22, PageSearch.Catalog.Select(e => e.PageTag).Distinct().Count());
        Assert.Equal(22, PageSearch.Catalog.Select(e => e.NavName).Distinct().Count());
        Assert.All(PageSearch.Catalog, e =>
        {
            Assert.StartsWith("Page", e.PageTag);
            Assert.StartsWith("Nav", e.NavName);
        });
    }
}
