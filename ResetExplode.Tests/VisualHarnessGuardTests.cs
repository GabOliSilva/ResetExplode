using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Arnês de captura visual no CI (decisão de 2026-12-21): o Muse
/// precisa ENXERGAR as páginas do app sem depender do PC de Gabriel a
/// cada frente. Desenho vigente (2ª rota, após a prova contrária da
/// 1ª): a captura roda DENTRO do processo do app, pelo modo headless
/// --capturar-paginas (mesma família de --versao/--resumo-historico),
/// porque recurso pack://application resolve contra o assembly de
/// entrada e, num projeto de teste separado, a entrada é o testhost
/// e a MainWindow nem constrói (IOException de Assets/logo.png,
/// dispatches de 2026-12-21). Estas guardas travam: (1) o workflow
/// visual-qa.yml manual, sem gatilho automático, em windows-latest,
/// chamando o modo headless e publicando os PNGs; (2) o parse fechado
/// e a fiação no App; (3) a captura com RenderTargetBitmap sobre
/// NavigationRules.Pages, página visível e guarda anti-branco;
/// (4) a rota morta do projeto separado NÃO volta.
/// </summary>
public sealed class VisualHarnessGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Ler(params string[] partes)
    {
        string caminho = Path.Combine(new[] { Raiz }.Concat(partes).ToArray());
        Assert.True(File.Exists(caminho), $"Arquivo do arnês visual ausente: {caminho}");
        return File.ReadAllText(caminho);
    }

    [Fact]
    public void WorkflowVisualQa_ManualWindowsLatestChamaModoHeadless()
    {
        string yml = Ler(".github", "workflows", "visual-qa.yml");
        Assert.Contains("workflow_dispatch", yml);
        Assert.Contains("windows-latest", yml);
        Assert.Contains("--capturar-paginas", yml);
        Assert.Contains("upload-artifact", yml);
        Assert.Contains("capturas", yml);
        Assert.Contains("if: always()", yml);
        // Manual de verdade: nenhum gatilho automático pode aparecer.
        Assert.DoesNotContain("push:", yml);
        Assert.DoesNotContain("pull_request", yml);
        Assert.DoesNotContain("schedule:", yml);
        // Permissão mínima e credencial não persistida, como no ci.yml.
        Assert.Contains("contents: read", yml);
        Assert.Contains("persist-credentials: false", yml);
    }

    [Fact]
    public void ModoHeadless_ParseFechadoEFiadoNoApp()
    {
        string args = Ler("StartupArgs.cs");
        Assert.Contains("--capturar-paginas", args);
        Assert.Contains("TryParseVisualCapture", args);
        string app = Ler("App.xaml.cs");
        Assert.Contains("TryParseVisualCapture", app);
        Assert.Contains("CapturarPaginas", app);
    }

    [Fact]
    public void Captura_UsaRenderTargetBitmapComGuardaAntiBranco()
    {
        string fonte = Ler("MainWindow.VisualCapture.cs");
        // Trechos de CÓDIGO (não de comentário): construção do bitmap,
        // render do elemento, lista vinda da navegação (sem cópia),
        // página visível e o limiar com a falha associada.
        Assert.Contains("new RenderTargetBitmap(", fonte);
        Assert.Contains("bitmap.Render(alvo)", fonte);
        Assert.Contains("new PngBitmapEncoder()", fonte);
        Assert.Contains("NavigationRules.Pages", fonte);
        Assert.Contains("elemento.Visibility != Visibility.Visible", fonte);
        Assert.Contains("alvo.Visibility != Visibility.Visible", fonte);
        Assert.Contains("MinimoCoresDistintas = 24", fonte);
        Assert.Contains("distintas < MinimoCoresDistintas", fonte);
        // Contenção de escrita (veto 1001 D1/D2): anti-branco conta
        // ANTES de gravar, e a gravação é CreateNew + recusa de link,
        // nunca File.Create truncando.
        Assert.Contains("FileMode.CreateNew", fonte);
        Assert.Contains("AppSettings.EnsureNotLinkFile", fonte);
        Assert.Contains("FileAttributes.ReparsePoint", fonte);
        Assert.DoesNotContain("File.Create(", fonte);
        int conta = fonte.IndexOf("CoresDistintas(bitmap)", StringComparison.Ordinal);
        int grava = fonte.IndexOf("GravarPng(bitmap", StringComparison.Ordinal);
        Assert.True(conta >= 0 && grava > conta,
            "A contagem anti-branco precisa vir antes da gravação do PNG.");
    }

    [Fact]
    public void ModoHeadless_SaidasDistintasParaFalhaEsperadaEBug()
    {
        string app = Ler("App.xaml.cs");
        // Falha esperada do modo sai 2; bug nosso é registrado no log
        // e sai 3 — ninguém confunde os dois (veto 1001 D5).
        Assert.Contains("AppLog.Error(\"captura-visual\"", app);
        Assert.Contains("Shutdown(3)", app);
        // O manifesto DECLARA o que o PNG é (veto 1001 D6): conteúdo
        // interno da página, sem a casca da janela — quem baixar o
        // artefato não precisa ler o código para saber.
        Assert.Contains("conteúdo interno da página, sem a casca da janela", app);
    }

    [Fact]
    public void RotaDoProjetoSeparado_NaoVolta()
    {
        // A rota do projeto de teste separado morreu provada: o
        // testhost não tem os recursos pack do app. Se a pasta voltar
        // (com qualquer nome de projeto dentro dela) ou o csproj
        // principal voltar a referenciá-la, alguém está reabrindo a
        // rota errada.
        string pasta = Path.Combine(Raiz, "ResetExplode.VisualTests");
        Assert.False(Directory.Exists(pasta),
            "ResetExplode.VisualTests voltou: a captura é dentro do app (modo --capturar-paginas).");
        string csproj = Ler("ResetExplode.csproj");
        Assert.DoesNotContain("VisualTests", csproj);
    }
}
