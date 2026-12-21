using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação da Otimização contra o mockup aprovado por Gabriel em
/// 2026-12-20 14:23 (mockup-otimizacao.html): herói único de memória
/// com a única ação primária e o resultado em três blocos separados,
/// Antes de jogar com pílula de estado, checagens em linhas com
/// pílula, diagnóstico lado a lado com atalho para a Inicialização e
/// programas/ajustes em cartões largos — fechando as divergências
/// (2)–(6) da PR #1216 cabíveis nesta página. Guardas estruturais do
/// XAML + testes puros das apresentações novas.
/// </summary>
public sealed class OtimizacaoRefacaoGuardTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageOptimize");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static List<XElement> Ordem(XElement pagina, params string[] nomes) =>
        pagina.Descendants()
            .Where(e => nomes.Contains(e.Attribute(X + "Name")?.Value ?? ""))
            .ToList();

    // ---------- apresentações puras ----------

    [Fact]
    public void ResultBlocks_TresBlocosSeparadosSemPlacarUnico()
    {
        var blocks = OptimizePresentation.ResultBlocks(
            new CleanupResult(412L * 1048576, 9, true, null, 3),
            new CloseResult(new() { "Navegador", "Launcher" }, new() { "Editor" }),
            Inv, 900L * 1048576);
        Assert.Equal(3, blocks.Count);
        Assert.Equal("Liberado", blocks[0].Label);
        Assert.Equal("+412 MB", blocks[0].Value);
        Assert.Contains("efeito temporário", blocks[0].Detail);
        Assert.Contains("Memória em espera limpa", blocks[0].Detail);
        Assert.Equal("Fechados e enxugados", blocks[1].Label);
        Assert.Equal("2 fechados · 9 enxugados", blocks[1].Value);
        Assert.Contains("Navegador", blocks[1].Detail);
        Assert.Contains("volta quando reabrirem", blocks[1].Detail);
        Assert.Equal("Merece atenção", blocks[2].Label);
        Assert.Contains("3 pulados", blocks[2].Value);
        Assert.Contains("1 não fechou", blocks[2].Value);
        Assert.Contains("Editor", blocks[2].Detail);
    }

    [Fact]
    public void ResultBlocks_SemNadaPendente_DizNadaPendente()
    {
        var blocks = OptimizePresentation.ResultBlocks(
            new CleanupResult(0, 0, false, "sem privilégio"),
            new CloseResult(new(), new()), Inv);
        Assert.Equal("Nada pendente", blocks[2].Value);
        Assert.Contains("Memória em espera não limpa (sem privilégio)", blocks[0].Detail);
        Assert.Contains("Nenhum programa marcado foi fechado", blocks[1].Detail);
    }

    [Fact]
    public void RamHeadline_UsoEmFraseUnica()
    {
        long gb = 1073741824L;
        Assert.Equal("Memória em 35 % de uso.",
            OptimizePresentation.RamHeadline(16 * gb, 16 * gb - (long)(5.6 * gb), Inv));
        Assert.Null(OptimizePresentation.RamHeadline(0, 0, Inv));
    }

    [Fact]
    public void CheckRows_SeparaTituloDetalheEPalavraDoEstado()
    {
        var rows = ReadOnlyChecks.CheckRows(new[]
        {
            ReadOnlyChecks.Monitor(60, 144),
            ReadOnlyChecks.RamProfile(2400, 2400),
            ReadOnlyChecks.RamChannels(0, null),
        });
        Assert.Equal(3, rows.Count);
        // Frente P (ficha D4 #28): o nome exibido da checagem do
        // monitor é o do mockup aprovado, "Taxa do monitor".
        Assert.Equal("Taxa do monitor", rows[0].Title);
        Assert.Contains("60 Hz", rows[0].Detail);
        Assert.DoesNotContain("Monitor:", rows[0].Detail);
        Assert.Equal("Atenção", rows[0].StateText);
        Assert.Equal("OK", rows[1].StateText);
        Assert.Equal("Sem leitura", rows[2].StateText);
    }

    [Fact]
    public void HeavyRows_CpuComMemoriaEDiscoPorUltimo()
    {
        var rows = HeavyUse.Rows(new[]
        {
            new HeavyUse.Row("chrome", 400, 12L * 1048576, 800L * 1048576),
            new HeavyUse.Row("idle", 0, 0, 0),
        }, cores: 8, Inv);
        Assert.Equal(2, rows.Count);
        // Frente P (ficha D4 #31): a lista de diagnóstico exibe o
        // nome amigável do programa, não o nome cru do processo.
        Assert.Equal("Google Chrome", rows[0].Name);
        Assert.Equal("CPU 50% · 800 MB", rows[0].Value);
        Assert.Equal("Disco — maior leitura agora", rows[1].Name);
        Assert.Equal("12.0 MB/s", rows[1].Value);
        Assert.Empty(HeavyUse.Rows(Array.Empty<HeavyUse.Row>(), 8, Inv));
        Assert.Contains("não deu para medir", HeavyUse.Note(Array.Empty<HeavyUse.Row>(), 8, Inv));
    }

    [Fact]
    public void PillText_RefleteORetratoDoPerfil()
    {
        Assert.Equal("Perfil não aplicado", PlayProfile.PillText(null));
        Assert.Equal("Perfil não aplicado", PlayProfile.PillText(new Dictionary<string, bool>()));
        Assert.Equal("Perfil aplicado", PlayProfile.PillText(
            new Dictionary<string, bool> { ["power"] = true }));
    }

    // ---------- guardas estruturais do mockup ----------

    [Fact]
    public void OrdemDaPagina_EhADoMockup()
    {
        var pagina = Pagina();
        var ordem = Ordem(pagina, "OptHeroCard", "OptProfileCard", "OptChecksCard",
            "OptHeavyCard", "OptStartupCard", "OptAppsCard", "OptTweaksCard")
            .Select(e => e.Attribute(X + "Name")!.Value).ToList();
        Assert.Equal(new[] { "OptHeroCard", "OptProfileCard", "OptChecksCard",
            "OptHeavyCard", "OptStartupCard", "OptAppsCard", "OptTweaksCard" }, ordem);
    }

    [Fact]
    public void Heroi_TemPilulaHeadlineBlocosEAAncora()
    {
        var pagina = Pagina();
        var heroi = PorNome(pagina, "OptHeroCard").ToString();
        Assert.Contains("Pronto para otimizar", heroi);
        Assert.Contains("OptRamHeadline", heroi);
        Assert.Contains("OptResultBlocks", heroi);
        Assert.Contains("Binding Label", heroi);
        Assert.Contains("Binding Value", heroi);
        Assert.Contains("Binding Detail", heroi);
        var ancora = PorNome(pagina, "BtnOptSeeApps");
        Assert.Equal("BtnOptSeeApps_Click", ancora.Attribute("Click")?.Value);
        Assert.Contains("OutlineButton", ancora.Attribute("Style")?.Value ?? "");
    }

    [Fact]
    public void Pagina_SegueComUmUnicoPrimario_OtIMIZA()
    {
        var pagina = Pagina();
        var primarios = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style")?.Value.Contains("PrimaryButton") ?? false)
            .ToList();
        Assert.Single(primarios);
        Assert.Equal("BtnOptimize", primarios[0].Attribute(X + "Name")?.Value);
        Assert.Equal("RESET OTIMIZA", primarios[0].Attribute("Content")?.Value);
    }

    [Fact]
    public void Checagens_EmLinhasComPilulaDeEstado()
    {
        var pagina = Pagina();
        var lista = PorNome(pagina, "OptChecksList").ToString();
        Assert.Contains("Binding Title", lista);
        Assert.Contains("Binding Detail", lista);
        Assert.Contains("Binding StateText", lista);
        Assert.Contains("RadiusPill", lista);
    }

    [Fact]
    public void Perfil_TemPilulaDeEstadoEInicializacaoTemAtalho()
    {
        var pagina = Pagina();
        Assert.Contains("OptProfilePill", PorNome(pagina, "OptProfileCard").ToString());
        var atalho = PorNome(pagina, "BtnOptOpenStartup");
        Assert.Equal("BtnOptOpenStartup_Click", atalho.Attribute("Click")?.Value);
        Assert.Equal("Abrir Inicialização", atalho.Attribute("Content")?.Value);
        Assert.Contains(atalho.Ancestors(),
            a => a.Attribute(X + "Name")?.Value == "OptStartupCard");
    }

    [Fact]
    public void BotoesDaPagina_EmCaixaSentenca_MenosOPrimario()
    {
        var pagina = Pagina();
        Assert.Equal("Antes de jogar", PorNome(pagina, "BtnProfileGame").Attribute("Content")?.Value);
        Assert.Equal("Restaurar perfil", PorNome(pagina, "BtnProfileRestore").Attribute("Content")?.Value);
        var atualizar = pagina.Descendants(Xaml + "Button")
            .Single(e => e.Attribute("Click")?.Value == "BtnRefreshApps_Click");
        Assert.Equal("Atualizar", atualizar.Attribute("Content")?.Value);
        var restaurar = pagina.Descendants(Xaml + "Button")
            .Single(e => e.Attribute("Click")?.Value == "BtnRestoreTweaks_Click");
        Assert.Equal("Restaurar originais", restaurar.Attribute("Content")?.Value);
        // O primário mantém o rótulo em caixa alta do contrato de
        // acessibilidade (AccessibilityTests exige o par duplicado
        // "RESET OTIMIZA" com nomes distintos) — decisão (6) do mockup.
        Assert.DoesNotContain(pagina.Descendants(Xaml + "Button"),
            e => e.Attribute("Content")?.Value == "RESTAURAR ORIGINAIS");
    }
}
