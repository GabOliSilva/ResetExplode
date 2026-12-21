using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Arnês de captura visual no CI (decisão de 2026-12-21, pesquisa
/// wpf-visual-qa): o Muse precisa ENXERGAR as páginas do app sem
/// depender do PC de Gabriel a cada frente. A rota provada é GitHub
/// Actions windows-latest + RenderTargetBitmap fora de tela (STA, sem
/// janela), com os PNGs publicados como artefato do workflow. Estas
/// guardas travam a EXISTÊNCIA e a forma desse arnês, para ele não
/// sumir nem virar enfeite: (1) o workflow visual-qa.yml existe, é
/// manual (workflow_dispatch — não entra no CI obrigatório), roda em
/// windows-latest, executa o projeto de captura e publica os PNGs com
/// upload-artifact mesmo em falha; (2) o projeto ResetExplode.VisualTests
/// existe, é net8.0-windows e referencia o projeto principal; (3) a
/// captura usa RenderTargetBitmap + PngBitmapEncoder numa thread STA e
/// tem a guarda anti-branco (página renderizada em branco/cor única é
/// falha, não captura). Guarda-primeiro: sem os arquivos do arnês, as
/// três guardas falham por asserção/arquivo ausente.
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
    public void WorkflowVisualQa_ManualWindowsLatestPublicaPngs()
    {
        string yml = Ler(".github", "workflows", "visual-qa.yml");
        Assert.Contains("workflow_dispatch", yml);
        Assert.Contains("windows-latest", yml);
        Assert.Contains("ResetExplode.VisualTests", yml);
        Assert.Contains("upload-artifact", yml);
        Assert.Contains("capturas", yml);
        Assert.Contains("if: always()", yml);
    }

    [Fact]
    public void ProjetoVisualTests_ExisteEReferenciaOPrincipal()
    {
        string csproj = Ler("ResetExplode.VisualTests", "ResetExplode.VisualTests.csproj");
        Assert.Contains("net8.0-windows", csproj);
        Assert.Contains("UseWPF", csproj);
        Assert.Contains("ResetExplode.csproj", csproj);
        Assert.Contains("Microsoft.NET.Test.Sdk", csproj);
    }

    [Fact]
    public void Captura_UsaRenderTargetBitmapStaComGuardaAntiBranco()
    {
        string fonte = Ler("ResetExplode.VisualTests", "CapturaVisualTests.cs");
        // Trechos de CÓDIGO (não de comentário): construção do bitmap,
        // render do elemento, STA e o limiar com a falha associada.
        Assert.Contains("new RenderTargetBitmap(", fonte);
        Assert.Contains("bitmap.Render(grade)", fonte);
        Assert.Contains("new PngBitmapEncoder()", fonte);
        Assert.Contains("fio.SetApartmentState(ApartmentState.STA)", fonte);
        Assert.Contains("MinimoCoresDistintas = 24", fonte);
        Assert.Contains("distintas < MinimoCoresDistintas", fonte);
        Assert.Contains("ShowPage", fonte);
        // D1 do Fiscal 1001: a página precisa estar visível de verdade.
        Assert.Contains("elemento.Visibility != Visibility.Visible", fonte);
        // A captura é fora de tela por desenho: abrir a janela de
        // verdade dispararia Loaded/hotkey/update — proibido aqui.
        Assert.DoesNotContain(".Show(", fonte);
        Assert.DoesNotContain(".Run(", fonte);
        // Recursos pack://application resolvem contra o assembly de
        // entrada (no teste, o testhost): sem apontar o
        // ResourceAssembly para o app, a janela nem constrói
        // (IOException de recurso no 2º dispatch real, 2026-12-21).
        Assert.Contains("Application.ResourceAssembly", fonte);
    }

    [Fact]
    public void WorkflowVisualQa_SemGatilhoAutomaticoEPermissaoMinima()
    {
        string yml = Ler(".github", "workflows", "visual-qa.yml");
        // O workflow é manual: nenhum gatilho automático pode aparecer.
        Assert.DoesNotContain("push:", yml);
        Assert.DoesNotContain("pull_request", yml);
        Assert.DoesNotContain("schedule:", yml);
        // Permissão mínima e credencial não persistida, como no ci.yml.
        Assert.Contains("contents: read", yml);
        Assert.Contains("persist-credentials: false", yml);
    }

    [Fact]
    public void ProjetoVisualTests_XmlValido()
    {
        // Regressão do primeiro dispatch real do visual-qa (run
        // 50864776999, 2026-12-21): o restore quebrou com MSB4025
        // porque o COMENTÁRIO do csproj continha "--" (de um nome de
        // parâmetro citado no texto), sequência proibida dentro de
        // comentário XML — o projeto nem carregava. A suíte principal
        // nunca restaura este projeto, então o defeito só apareceu no
        // workflow manual. Esta guarda lê o csproj como XML de
        // verdade: comentário inválido volta a quebrar no CI comum.
        string caminho = Path.Combine(Raiz, "ResetExplode.VisualTests", "ResetExplode.VisualTests.csproj");
        Assert.True(File.Exists(caminho), $"csproj do arnês ausente: {caminho}");
        var doc = XDocument.Load(caminho);
        Assert.Equal("Project", doc.Root?.Name.LocalName);
    }

    [Fact]
    public void Captura_ListaDePaginasIgualANavegacao()
    {
        string fonte = Ler("ResetExplode.VisualTests", "CapturaVisualTests.cs");
        int inicio = fonte.IndexOf("Paginas =", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "Lista Paginas não encontrada na captura.");
        int fim = fonte.IndexOf("];", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "Fim da lista Paginas não encontrado.");
        string bloco = fonte.Substring(inicio, fim - inicio);
        var listadas = System.Text.RegularExpressions.Regex
            .Matches(bloco, "\"(Page\\w+)\"")
            .Select(m => m.Groups[1].Value)
            .ToHashSet();
        var navegacao = NavigationRules.Pages.ToHashSet();
        Assert.Equal(navegacao, listadas);
    }
}
