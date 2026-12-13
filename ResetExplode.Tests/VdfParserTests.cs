using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// O parser VDF lê e reescreve arquivos reais da Steam (libraryfolders.vdf,
/// appmanifest_*.acf): estes testes travam o comportamento de leitura, edição
/// e serialização para uma mudança futura não corromper a biblioteca do usuário.
/// </summary>
public sealed class VdfParserTests
{
    private const string LibraryFolders = """
        "libraryfolders"
        {
            "0"
            {
                "path"		"C:\\Program Files (x86)\\Steam"
                "label"		""
                "contentid"		"123456789"
                "apps"
                {
                    "228980"		"1048576"
                    "730"		"34359738368"
                }
            }
            "1"
            {
                "path"		"D:\\SteamLibrary"
                "apps"
                {
                    "570"		"2147483648"
                }
            }
        }
        """;

    [Fact]
    public void Parse_LibraryFolders_LeEstruturaCompleta()
    {
        var root = Vdf.Parse(LibraryFolders).Child("libraryfolders");
        Assert.NotNull(root);
        var first = root!.Child("0");
        Assert.NotNull(first);
        Assert.Equal(@"C:\Program Files (x86)\Steam", first!.Get("path"));
        Assert.Equal("", first.Get("label"));
        Assert.Equal("123456789", first.Get("contentid"));
        Assert.Equal("34359738368", first.Child("apps")!.Get("730"));
        Assert.Equal(@"D:\SteamLibrary", root.Child("1")!.Get("path"));
        Assert.Equal(new[] { "0", "1" }, root.Children.Select(c => c.Key).ToArray());
    }

    [Fact]
    public void Parse_BuscaIgnoraMaiusculas()
    {
        var node = Vdf.Parse("\"AppState\" { \"Name\" \"Jogo\" \"Installed\" { \"Size\" \"10\" } }");
        var app = node.Child("appstate");
        Assert.NotNull(app);
        Assert.Equal("Jogo", app!.Get("NAME"));
        Assert.NotNull(app.Child("INSTALLED"));
        Assert.Null(app.Get("inexistente"));
        Assert.Null(app.Child("inexistente"));
    }

    [Fact]
    public void Parse_TokensSemAspasEComentarios()
    {
        var node = Vdf.Parse("""
            // comentário inicial
            root
            {
                chave valor // comentário no fim da linha
                outra	123
            }
            """);
        var root = node.Child("root");
        Assert.NotNull(root);
        Assert.Equal("valor", root!.Get("chave"));
        Assert.Equal("123", root.Get("outra"));
    }

    [Fact]
    public void Parse_EscapesEmTextoEntreAspas()
    {
        var node = Vdf.Parse(""" "k" "a\tb\nc\\d\"e" """);
        Assert.Equal("a\tb\nc\\d\"e", node.Get("k"));
    }

    [Fact]
    public void Serialize_IdaEVolta_PreservaValoresEEstrutura()
    {
        var original = Vdf.Parse(LibraryFolders);
        var reparsed = Vdf.Parse(Vdf.Serialize(original));
        var first = reparsed.Child("libraryfolders")!.Child("0")!;
        Assert.Equal(@"C:\Program Files (x86)\Steam", first.Get("path"));
        Assert.Equal("1048576", first.Child("apps")!.Get("228980"));
        Assert.Equal(@"D:\SteamLibrary", reparsed.Child("libraryfolders")!.Child("1")!.Get("path"));
    }

    [Fact]
    public void Serialize_EscapaAspasBarraEControles()
    {
        var node = new VdfNode();
        node.Set("k", "a\"b\\c\td\ne");
        var reparsed = Vdf.Parse(Vdf.Serialize(node));
        Assert.Equal("a\"b\\c\td\ne", reparsed.Get("k"));
    }

    [Fact]
    public void Set_AtualizaExistentePreservandoCaixaDaChave_EAdicionaNova()
    {
        var node = Vdf.Parse("\"Path\" \"C:\\\\Steam\"");
        node.Set("path", @"D:\SteamLibrary");
        Assert.Single(node.Items);
        Assert.Equal("Path", node.Items[0].Key);
        Assert.Equal(@"D:\SteamLibrary", node.Get("path"));

        node.Set("label", "jogos");
        Assert.Equal(2, node.Items.Count);
        Assert.Equal("jogos", node.Get("label"));
    }

    [Fact]
    public void GetOrAddChild_ReusaExistenteECriaAusente()
    {
        var node = Vdf.Parse("\"apps\" { \"730\" \"1\" }");
        var apps = node.GetOrAddChild("APPS");
        Assert.Equal("1", apps.Get("730"));
        Assert.Single(node.Items);

        var novo = node.GetOrAddChild("novo");
        novo.Set("x", "y");
        Assert.Equal("y", node.Child("novo")!.Get("x"));
    }

    [Fact]
    public void Remove_ApagaSoValoresTextoComAChave()
    {
        var node = Vdf.Parse("\"a\" \"1\" \"A\" \"2\" \"a\" { \"b\" \"3\" } \"c\" \"4\"");
        node.Remove("a");
        Assert.Null(node.Get("a"));
        Assert.NotNull(node.Child("a"));
        Assert.Equal("4", node.Get("c"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t ")]
    [InlineData("}")]
    [InlineData("\"chave\"")]
    [InlineData("\"chave\" \"valor sem fechar")]
    [InlineData("\"bloco\" { \"a\" \"1\"")]
    public void Parse_EntradaMalformada_NaoLancaExcecao(string text)
    {
        var node = Vdf.Parse(text);
        Assert.NotNull(node);
    }

    [Fact]
    public void Parse_ChaveSemValor_ViraTextoVazio()
    {
        Assert.Equal("", Vdf.Parse("\"chave\"").Get("chave"));
    }

    [Fact]
    public void Parse_AninhamentoAbsurdoNaoDerrubaNemTrava()
    {
        string fundo = string.Concat(Enumerable.Repeat("\"a\" { ", 10_000))
            + "\"x\" \"1\""
            + string.Concat(Enumerable.Repeat(" }", 10_000));
        VdfNode root = Vdf.Parse("\"raiz\" { \"antes\" \"ok\" " + fundo + " \"depois\" \"fim\" }");
        Assert.Equal("ok", root.Child("raiz")!.Get("antes"));
        Assert.Equal("fim", root.Child("raiz")!.Get("depois"));
        // Serializar a árvore truncada também não recursa sem limite.
        Assert.Contains("antes", Vdf.Serialize(root));
    }

    [Fact]
    public void Parse_NuloViraVazio()
    {
        Assert.Empty(Vdf.Parse(null!).Items);
    }
}
