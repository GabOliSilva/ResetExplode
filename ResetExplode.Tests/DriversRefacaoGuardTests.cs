using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação de Drivers (spec executável §2 do batedor de
/// Inicialização/Drivers/Integração): a barra de progresso nasce
/// escondida e a visibilidade dela é chaveada SÓ por DrvBusy — a âncora
/// única dos 5 fluxos (verificar, instalar, WU buscar, WU instalar e
/// backup), nunca por DrvSet/frac (há DrvSet fora de fluxo, em
/// BtnDrvStop_Click e OpenUrl, que ressuscitaria a barra em repouso).
/// O interruptor Driver Studio nasce escondido e só aparece quando há
/// GPU NVIDIA (a spec manda ESCONDER, não desabilitar), definido logo
/// após a leitura das GPUs e antes do consumo do valor. O texto do que
/// falta no preparo do DDU separa os itens do preparo de localizar o
/// DDU, e os passos do DDU ganham respiro (LineHeight 20, fonte 14 já
/// pousada pela frente transversal).
/// </summary>
public sealed class DriversRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageDriver");
    }

    private static XElement Nomeado(string nome) =>
        Pagina().Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Segmento(string fonte, string inicio, string fim)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, inicio);
        int f = fonte.IndexOf(fim, i + inicio.Length, StringComparison.Ordinal);
        Assert.True(f > i, fim);
        return fonte[i..f];
    }

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int profundidade = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') profundidade++;
            else if (fonte[j] == '}' && --profundidade == 0)
                return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    // ---------- G-DRV-1: Studio nasce escondido no XAML ----------

    [Fact]
    public void Xaml_StudioNasceEscondido()
    {
        var studio = Nomeado("DrvStudio");
        Assert.Equal("Collapsed", (string?)studio.Attribute("Visibility"));
        Assert.Equal("Driver Studio (criação) em vez de Game Ready",
            (string?)studio.Attribute("Content"));
    }

    // ---------- G-DRV-2: Studio definido na janela certa ----------

    [Fact]
    public void Studio_VisibilidadeAposLerGpusEAntesDoConsumo()
    {
        string fonte = Fonte("MainWindow.Driver.cs");
        int leitura = fonte.IndexOf(
            "_drvGpus = await Task.Run(DriverManager.ReadGpus", StringComparison.Ordinal);
        int definicao = fonte.IndexOf("DrvStudio.Visibility", StringComparison.Ordinal);
        int consumo = fonte.IndexOf(
            "bool studio = DrvStudio.IsChecked", StringComparison.Ordinal);
        Assert.True(leitura >= 0 && definicao > leitura && consumo > definicao,
            "a visibilidade do Studio tem de nascer da leitura das GPUs, antes de ler o IsChecked");
        string janela = fonte[leitura..consumo];
        Assert.Contains("DriverPresentation.CheckFor(", janela);
        Assert.Contains("VendorCheck.Nvidia", janela);
        Assert.Contains("Visibility.Visible", janela);
        Assert.Contains("Visibility.Collapsed", janela);
    }

    // ---------- G-DRV-3: barra chaveada só por DrvBusy ----------

    [Fact]
    public void Xaml_BarraNasceEscondida()
    {
        var barra = Nomeado("DrvProgress");
        Assert.Equal("Collapsed", (string?)barra.Attribute("Visibility"));
    }

    [Fact]
    public void Barra_VisibilidadeSoEmDrvBusy()
    {
        string fonte = Fonte("MainWindow.Driver.cs");
        string ocupado = Corpo(fonte, "private void DrvBusy(bool busy)");
        Assert.Contains("DrvProgress.Visibility = busy", ocupado);
        Assert.Contains("Visibility.Visible", ocupado);
        Assert.Contains("Visibility.Collapsed", ocupado);
        // DrvSet é o funil de status, NÃO a âncora da barra: chavear por
        // ele (ou por frac) ressuscita a barra fora de fluxo.
        Assert.DoesNotContain("DrvProgress.Visibility",
            Corpo(fonte, "private void DrvSet(string text, double? frac = null)"));
        Assert.DoesNotContain("DrvProgress.Visibility",
            Corpo(fonte, "private void BtnDrvStop_Click(object sender, RoutedEventArgs e)"));
        Assert.DoesNotContain("DrvProgress.Visibility",
            Segmento(fonte, "private void OpenUrl(string url)", "private void BtnDrvGpuPage_Click"));
        // No arquivo inteiro, DrvBusy é o único lugar que mostra/esconde a barra.
        Assert.Equal(1, fonte.Split("DrvProgress.Visibility").Length - 1);
    }

    // ---------- G-DRV-4: os 5 fluxos passam pela âncora ----------

    [Theory]
    [InlineData("private async void BtnDrvScan_Click", "private void ShowBoard()")]
    [InlineData("private async void BtnDrvInstall_Click", "private async void BtnDrvWuSearch_Click")]
    [InlineData("private async void BtnDrvWuSearch_Click", "private async void BtnDrvWuInstall_Click")]
    [InlineData("private async void BtnDrvWuInstall_Click", "private async void BtnDrvBackup_Click")]
    [InlineData("private async void BtnDrvBackup_Click", "// ---- Assistente DDU guiado")]
    public void Fluxo_PassaPorDrvBusyComFinally(string handler, string proximo)
    {
        string fonte = Fonte("MainWindow.Driver.cs");
        string fluxo = Segmento(fonte, handler, proximo);
        Assert.Contains("DrvBusy(true)", fluxo);
        Assert.Contains("finally", fluxo);
        Assert.Contains("DrvBusy(false)", fluxo);
    }

    // ---------- G-DRV-5: MissingText separa as duas faltas ----------

    [Fact]
    public void MissingText_ContaSoItensDoPreparo()
    {
        // 2 itens desmarcados + DDU não localizado: o DDU NÃO entra na conta.
        var dois = Enumerable.Repeat(true, DduGuide.Checklist.Length).ToArray();
        dois[1] = false;
        dois[3] = false;
        string texto = DduGuide.MissingText(dois, located: false);
        Assert.Contains("Faltam 2 itens do preparo", texto, StringComparison.Ordinal);
        Assert.Contains("localizar o DDU baixado", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Faltam 3 itens", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("item 1 do preparo", texto, StringComparison.Ordinal);

        // 1 item desmarcado, DDU localizado: singular, sem menção ao DDU.
        var um = Enumerable.Repeat(true, DduGuide.Checklist.Length).ToArray();
        um[0] = false;
        string umTexto = DduGuide.MissingText(um, located: true);
        Assert.Contains("1 item do preparo", umTexto, StringComparison.Ordinal);
        Assert.DoesNotContain("localizar o DDU", umTexto, StringComparison.Ordinal);

        // Tudo marcado + localizado: preparo completo, como sempre.
        var todos = Enumerable.Repeat(true, DduGuide.Checklist.Length).ToArray();
        Assert.StartsWith("Preparo completo",
            DduGuide.MissingText(todos, located: true), StringComparison.Ordinal);

        // Tudo marcado + não localizado: sem "Faltam itens", só o DDU.
        string soDdu = DduGuide.MissingText(todos, located: false);
        Assert.Contains("localizar o DDU baixado", soDdu, StringComparison.Ordinal);
        Assert.DoesNotContain("itens do preparo", soDdu, StringComparison.Ordinal);
    }

    // ---------- DDU legível: respiro sem mudar o conteúdo ----------

    [Fact]
    public void Xaml_PassosDduComRespiroEFonte14()
    {
        var passos = Nomeado("DduSteps");
        Assert.Equal("20", (string?)passos.Attribute("LineHeight"));
        Assert.Equal("14", (string?)passos.Attribute("FontSize"));
    }

    [Fact]
    public void PassosDdu_ConteudoIntacto()
    {
        Assert.Equal(5, DduGuide.Steps.Length);
        Assert.StartsWith("1.", DduGuide.Steps[0], StringComparison.Ordinal);
        Assert.StartsWith("5.", DduGuide.Steps[4], StringComparison.Ordinal);
    }
}
