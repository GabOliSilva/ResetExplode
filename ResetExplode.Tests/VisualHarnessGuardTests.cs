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
        Assert.Contains("RenderTargetBitmap", fonte);
        Assert.Contains("PngBitmapEncoder", fonte);
        Assert.Contains("ApartmentState.STA", fonte);
        Assert.Contains("CoresDistintas", fonte);
        Assert.Contains("ShowPage", fonte);
    }
}
