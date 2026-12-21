using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação da Inicialização (spec executável §1 do batedor de
/// Inicialização/Drivers/Integração): título da linha é o nome amigável
/// do executável (FileDescription → ProductName → nome do exe
/// capitalizado → nome cru), o nome cru vira detalhe secundário só
/// quando difere, e o comando quebra em vez de cortar com elipse.
/// Name segue a chave interna de ativar/desativar/remover e dos nomes
/// de acessibilidade — decisão registrada na spec (§1.5).
/// </summary>
public sealed class InicializacaoRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageStartup");
    }

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    // ---------- G-INI-1: régua completa do FriendlyName ----------

    [Fact]
    public void FriendlyNameFor_ReguaCompletaNaOrdem()
    {
        // 1) FileDescription vence tudo.
        Assert.Equal("Microsoft Edge",
            StartupManager.FriendlyNameFor("Microsoft Edge", "Edge Produto", @"C:\Apps\msedge.exe", "MicrosoftEdgeAutoLaunch_123"));
        // 2) Sem descrição, ProductName.
        Assert.Equal("CurseForge",
            StartupManager.FriendlyNameFor(null, "CurseForge", @"C:\Apps\curseforge.exe", "com.overwolf.curseforge"));
        Assert.Equal("CurseForge",
            StartupManager.FriendlyNameFor("   ", "CurseForge", @"C:\Apps\curseforge.exe", "com.overwolf.curseforge"));
        // 3) Sem metadados, nome do exe sem extensão, primeira letra maiúscula.
        Assert.Equal("Msedge",
            StartupManager.FriendlyNameFor(null, null, @"C:\Apps\msedge.exe", "MicrosoftEdgeAutoLaunch_123"));
        // 4) Sem exe (valor ilegível / sem caminho), nome cru.
        Assert.Equal("com.overwolf.curseforge",
            StartupManager.FriendlyNameFor(null, null, null, "com.overwolf.curseforge"));
    }

    [Fact]
    public void FriendlyNameFor_NuncaVazioNemExcecao()
    {
        Assert.False(string.IsNullOrWhiteSpace(
            StartupManager.FriendlyNameFor(null, null, null, null)));
        Assert.False(string.IsNullOrWhiteSpace(
            StartupManager.FriendlyNameFor("", " ", "", " ")));
        Assert.False(string.IsNullOrWhiteSpace(
            StartupManager.FriendlyNameFor(null, null, "   ", null)));
    }

    // ---------- G-INI-2: chave interna intacta ----------

    [Fact]
    public void ChaveInterna_UsaNameENuncaFriendlyName()
    {
        string fonte = Fonte("StartupManager.cs");
        // ApprovedName segue exatamente sobre Name / nome do arquivo.
        Assert.Contains(
            "private static string ApprovedName(StartupEntry e) => e.Kind == \"Folder\" ? Path.GetFileName(e.FilePath!) : e.Name;",
            fonte);
        // Remove apaga o valor pelo Name cru.
        Assert.Contains("key.DeleteValue(e.Name);", fonte);
        // FriendlyName só nasce nos dois Add e na régua/apresentação.
        Assert.Equal(2, fonte.Split("FriendlyName = info.Item2").Length - 1);
        Assert.DoesNotContain("DeleteValue(e.FriendlyName", fonte);
        Assert.DoesNotContain("ApprovedName(e) => e.FriendlyName", fonte);
    }

    [Fact]
    public void FriendlyName_NaoMudaIdentidadeDaEntrada()
    {
        var e = new StartupEntry
        {
            Name = "com.overwolf.curseforge",
            FriendlyName = "CurseForge",
        };
        Assert.Equal("com.overwolf.curseforge", e.Name);
        Assert.Equal("CurseForge", e.FriendlyName);
    }

    // ---------- fallback seguro da propriedade ----------

    [Fact]
    public void FriendlyName_SemNomeAmigavel_CaiParaONomeCru()
    {
        var e = new StartupEntry { Name = "OneDrive" };
        Assert.Equal("OneDrive", e.FriendlyName);
        var vazio = new StartupEntry { Name = "OneDrive", FriendlyName = "  " };
        Assert.Equal("OneDrive", vazio.FriendlyName);
    }

    // ---------- G-INI-4: linha secundária sem duplicação ----------

    [Fact]
    public void SecondaryName_VaziaQuandoIgualAoTitulo()
    {
        var igual = new StartupEntry { Name = "OneDrive", FriendlyName = "OneDrive" };
        Assert.Equal("", igual.SecondaryName);
        var diferente = new StartupEntry
        {
            Name = "MicrosoftEdgeAutoLaunch_123", FriendlyName = "Microsoft Edge",
        };
        Assert.Equal("MicrosoftEdgeAutoLaunch_123", diferente.SecondaryName);
    }

    // ---------- G-INI-3: XAML da página ----------

    [Fact]
    public void Xaml_TituloEhFriendlyNameEComandoQuebra()
    {
        var pagina = Pagina();
        var blocos = pagina.Descendants(Xaml + "TextBlock").ToList();
        var titulo = blocos.Single(b => (string?)b.Attribute("Text") == "{Binding FriendlyName}");
        Assert.Equal("SemiBold", (string?)titulo.Attribute("FontWeight"));
        // Name não é mais título de nenhum TextBlock da página.
        Assert.DoesNotContain(blocos,
            b => (string?)b.Attribute("Text") == "{Binding Name}");
        // Linha secundária pronta ligada.
        Assert.Contains(blocos,
            b => (string?)b.Attribute("Text") == "{Binding SecondaryName}");
        // Comando quebra (Wrap) e não corta com elipse.
        var comando = blocos.Single(b => (string?)b.Attribute("Text") == "{Binding Command}");
        Assert.Equal("Wrap", (string?)comando.Attribute("TextWrapping"));
        Assert.Null(comando.Attribute("TextTrimming"));
    }

    [Fact]
    public void Xaml_NomesDeAcessibilidadeSeguemComNomeCru()
    {
        var pagina = Pagina();
        string texto = pagina.ToString();
        Assert.Contains("{Binding Name, StringFormat={}{0} na inicialização do Windows}", texto);
        Assert.Contains("{Binding Name, StringFormat=Remover {0} da inicialização}", texto);
    }

    [Fact]
    public void Xaml_ParRestaurarRemovidosEmCaixaSentenca()
    {
        // Dívida cruzada Portas x Inicialização PAGA na frente S11:
        // os dois botões "Restaurar removidos" mudaram juntos para a
        // caixa-sentença; o par segue travado por AccessibilityTests
        // (nomes distintos por contexto).
        var pagina = Pagina();
        var botao = pagina.Descendants(Xaml + "Button")
            .Single(b => (string?)b.Attribute(X + "Name") == "BtnStartupRestore");
        Assert.Equal("Restaurar removidos", (string?)botao.Attribute("Content"));
        Assert.Contains("AutomationProperties.Name=\"Restaurar removidos da inicialização\"",
            pagina.ToString());
    }
}
