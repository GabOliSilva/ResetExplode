using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da frente S5 (Onda Excelência Visual, ficha-drivers.md
/// remedida na especificação S5 sobre a main fa49803) — página
/// Drivers (PageDriver) em MainWindow.xaml, medida contra a pele
/// Mac congelada e a fundação da Frente 0: respiro 1280 centrado,
/// respiro 24 entre cartões, primário único (Verificar tudo), botões
/// em caixa de frase, estado em pílula tingida por função pura,
/// barra de 6px do estilo, títulos de cartão CardTitle, versões da
/// GPU com valores em Mono, notas por fabricante condicionais,
/// DDU com checkbox quadrado e filetes, estados desenhados e lista
/// com filete, célula e Mono.
///
/// Fora desta frente, nomeado (não é PASSA): a borda GlassLine
/// ≈0,08 × referência 0,05 do item 4 é débito global de fundação,
/// idêntico nas páginas já fechadas (S1–S4). Efeito visual
/// aguardando captura no PC de Gabriel (rodízio final).
/// </summary>
public sealed class DriversPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Pagina()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("x:Name=\"PageDriver\"", StringComparison.Ordinal);
        int fim = xaml.IndexOf("x:Name=\"PageInteg\"", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "fatia da página Drivers localizada");
        return xaml[ini..fim];
    }

    private static string DriverCs() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.Driver.cs"));

    private static int Conta(string texto, string trecho) =>
        texto.Split(trecho).Length - 1;

    [Fact]
    public void Respiro_PadraoDaCasa1280()
    {
        string pg = Pagina();
        Assert.Contains("Margin=\"32,24,32,40\"", pg, StringComparison.Ordinal);
        Assert.Contains("MaxWidth=\"1280\"", pg, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment=\"Center\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"36,30,36,30\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Cartoes_Respiro24()
    {
        string pg = Pagina();
        Assert.Equal(5, Conta(pg, "Margin=\"0,0,0,24\""));
        Assert.DoesNotContain("Margin=\"0,0,0,14\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Primario_UnicoEhVerificarTudo()
    {
        string pg = Pagina();
        Assert.Equal(1, Conta(pg, "Style=\"{StaticResource PrimaryButton}\""));
        Assert.Contains("x:Name=\"BtnDrvScan\" Style=\"{StaticResource PrimaryButton}\"",
            pg, StringComparison.Ordinal);
        foreach (string nome in new[] { "BtnDrvInstall", "BtnDduOpen", "BtnDrvWuInstall" })
            Assert.Contains($"x:Name=\"{nome}\" Style=\"{{StaticResource OutlineButton}}\"",
                pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Botoes_CaixaDeFrase()
    {
        string pg = Pagina();
        foreach (string caixaAlta in new[]
        {
            "VERIFICAR TUDO", "BAIXAR E INSTALAR", "ABRIR DDU", "INSTALAR TODOS",
            "ABRIR PÁGINA OFICIAL", "ABRIR SUPORTE DO FABRICANTE", "FAZER BACKUP",
            "CONFERIR DRIVER AGORA", "LOCALIZAR DDU BAIXADO", "GUIA OFICIAL",
            "Content=\"PARAR\"", "Content=\"PROCURAR\"",
        })
            Assert.DoesNotContain(caixaAlta, pg, StringComparison.Ordinal);
        foreach (string frase in new[]
        {
            "Verificar tudo", "Baixar e instalar", "Abrir DDU", "Instalar todos",
            "Abrir página oficial", "Abrir suporte do fabricante", "Fazer backup",
            "Conferir driver agora", "Localizar DDU baixado", "Guia oficial",
            "Content=\"Parar\"", "Content=\"Procurar\"",
        })
            Assert.Contains(frase, pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Estado_PilulaComPontoETexto()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"DrvStatus\" Style=\"{StaticResource StatePillNeutral}\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DrvStatusDot\" Style=\"{StaticResource StatePillDotNeutral}\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DrvStatusText\" Style=\"{StaticResource StatePillText}\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("Text=\"Clique em Verificar tudo.\"", pg, StringComparison.Ordinal);
        string cs = DriverCs();
        Assert.Contains("DrvStatusText.Text = text;", cs, StringComparison.Ordinal);
        Assert.Contains("DriverStatusPresentation.ToneFor(text)", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("DrvStatus.Text", cs, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Pronto às 21:28:10.", DriverStatusTone.Ok)]
    [InlineData("Falhou: sem acesso", DriverStatusTone.Error)]
    [InlineData("Cancelado.", DriverStatusTone.Warn)]
    [InlineData("Busca cancelada.", DriverStatusTone.Warn)]
    [InlineData("Cancelado antes de instalar: nada foi instalado nesta rodada.", DriverStatusTone.Warn)]
    [InlineData("Cancelando…", DriverStatusTone.Neutral)]
    [InlineData("PARAR registrado: a busca atual termina", DriverStatusTone.Warn)]
    [InlineData("Lendo drivers instalados…", DriverStatusTone.Neutral)]
    [InlineData("", DriverStatusTone.Neutral)]
    [InlineData(null, DriverStatusTone.Neutral)]
    public void Pilula_TomNasceDoTexto(string? texto, DriverStatusTone esperado) =>
        Assert.Equal(esperado, DriverStatusPresentation.ToneFor(texto));

    [Fact]
    public void Barra_SemAlturaLocal_UsaOs6pxDoEstilo()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"DrvProgress\" Style=\"{StaticResource ThinProgress}\"",
            pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Height=\"3\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Cartoes_TituloCardTitleNosSeis()
    {
        string pg = Pagina();
        Assert.Equal(6, Conta(pg, "Style=\"{StaticResource CardTitle}\""));
        foreach (string titulo in new[]
        {
            "Placa de vídeo", "Limpeza profunda com DDU (guiado)",
            "Placa-mãe e fabricante", "Windows Update — drivers certificados",
            "Backup dos drivers", "Drivers instalados",
        })
            Assert.Contains($"Text=\"{titulo}\" Style=\"{{StaticResource CardTitle}}\"",
                pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Gpu_VersoesComRotulo12EValorMono()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"DrvGpuVersions\" Foreground=\"{DynamicResource Muted}\" FontSize=\"12\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("{Binding Installed, Mode=OneWay}\" FontFamily=\"{StaticResource Mono}\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("{Binding Latest, Mode=OneWay}\" FontFamily=\"{StaticResource Mono}\"",
            pg, StringComparison.Ordinal);
    }

    [Fact]
    public void NotasPorFabricante_NomeadasESubtítuloNeutro()
    {
        string pg = Pagina();
        foreach (string nome in new[] { "DrvNoteNvidia", "DrvNoteAmd", "DrvNoteIntel" })
        {
            Assert.Contains($"x:Name=\"{nome}\"", pg, StringComparison.Ordinal);
            Assert.Contains($"x:Name=\"{nome}\" Foreground=\"{{DynamicResource Faint}}\" FontSize=\"12\" TextWrapping=\"Wrap\" Visibility=\"Collapsed\"",
                pg, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("NVIDIA e AMD automáticos", pg, StringComparison.Ordinal);
        string cs = DriverCs();
        Assert.Contains("DriverPresentation.VendorNotes(", cs, StringComparison.Ordinal);
        foreach (string nota in new[] { "DrvNoteNvidia", "DrvNoteAmd", "DrvNoteIntel" })
        {
            string campo = nota.Replace("DrvNote", "");
            string ancora = $"{nota}.Visibility = drvNotes.{campo}";
            int i = cs.IndexOf(ancora, StringComparison.Ordinal);
            Assert.True(i >= 0, ancora);
            string trecho = cs[i..cs.IndexOf(';', i)];
            Assert.Contains("? Visibility.Visible : Visibility.Collapsed", trecho,
                StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(new[] { "AMD" }, false, true, false)]
    [InlineData(new[] { "NVIDIA" }, true, false, false)]
    [InlineData(new[] { "NVIDIA", "Intel" }, true, false, true)]
    [InlineData(new string[0], true, true, true)]
    [InlineData(null, true, true, true)]
    public void Notas_VisibilidadePorFabricante(
        string[]? vendors, bool nvidia, bool amd, bool intel)
    {
        var notas = DriverPresentation.VendorNotes(vendors);
        Assert.Equal((nvidia, amd, intel), notas);
    }

    [Fact]
    public void Ddu_CheckboxQuadradoNosCincoPassosEmMuted()
    {
        string pg = Pagina();
        Assert.Equal(5, Conta(pg, "Style=\"{StaticResource SquareCheckBox}\""));
        Assert.Contains("x:Name=\"DduSteps\"", pg, StringComparison.Ordinal);
        Assert.Contains("Foreground=\"{DynamicResource Muted}\" FontSize=\"14\" LineHeight=\"20\"",
            pg, StringComparison.Ordinal);
        Assert.Equal(2, Conta(pg,
            "<Border Height=\"1\" Background=\"{DynamicResource GlassLine}\""));
    }

    [Fact]
    public void PlacaMae_Backup_WindowsUpdate_DegrausEEstado()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"DrvBoardNote\" Foreground=\"{DynamicResource Faint}\" FontSize=\"12\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DrvBackupDesc\" Margin=\"0,10,0,0\" TextWrapping=\"Wrap\" Foreground=\"{DynamicResource Muted}\" FontSize=\"13\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DrvWuList\" FontSize=\"13\"", pg, StringComparison.Ordinal);
        Assert.Contains("Text=\"Ainda não pesquisado.\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Lista_FileteCelulaTipografiaEVazioDesenhado()
    {
        string pg = Pagina();
        Assert.Contains("BorderBrush=\"{DynamicResource GlassLine}\" BorderThickness=\"0,0,0,1\" Padding=\"24,16\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Device}\" FontWeight=\"SemiBold\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DrvRowSub\" Foreground=\"{DynamicResource Muted}\" FontSize=\"12\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("FontFamily=\"{StaticResource Mono}\" TextAlignment=\"Right\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DrvListEmpty\" Background=\"{DynamicResource PillNeutralSoft}\"",
            pg, StringComparison.Ordinal);
        Assert.Contains("<TextBlock FontSize=\"13\" TextWrapping=\"Wrap\" Text=\"Nenhum driver de terceiros encontrado neste PC.\"/>",
            pg, StringComparison.Ordinal);
    }
}
