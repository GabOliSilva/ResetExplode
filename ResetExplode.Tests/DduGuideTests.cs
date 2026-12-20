using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Assistente DDU guiado (GAB-8): sem embutir/baixar/redistribuir o DDU;
/// só página oficial, checklist de preparo e validação do executável
/// que o usuário baixou e extraiu.
/// </summary>
public sealed class DduGuideTests
{
    [Fact]
    public void PaginasOficiais_SaoHttpsDaWagnardsoft()
    {
        foreach (string url in new[] { DduGuide.OfficialPage, DduGuide.OfficialGuide })
        {
            Assert.True(OfficialUrl.IsAllowed(url), url);
            Assert.Equal("www.wagnardsoft.com", new Uri(url).Host);
        }
    }

    [Fact]
    public void Checklist_ExigeTodosOsItens()
    {
        var todos = Enumerable.Repeat(true, DduGuide.Checklist.Length).ToArray();
        Assert.True(DduGuide.Ready(todos));
        for (int i = 0; i < todos.Length; i++)
        {
            var faltando = (bool[])todos.Clone();
            faltando[i] = false;
            Assert.False(DduGuide.Ready(faltando), $"item {i + 1}");
        }
        Assert.False(DduGuide.Ready(Array.Empty<bool>()));
        Assert.False(DduGuide.Ready(null!));
    }

    [Fact]
    public void Checklist_CobrePreparoEssencial()
    {
        string tudo = string.Join(" ", DduGuide.Checklist);
        Assert.Contains("driver novo", tudo, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ponto de restauração", tudo, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("BitLocker", tudo, StringComparison.Ordinal);
        Assert.Contains("desconectar a internet", tudo, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("modo de segurança", tudo, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Clean and restart", tudo, StringComparison.Ordinal);
    }

    [Fact]
    public void Falta_DizOQueFaltaSemInventar()
    {
        var nenhum = new bool[DduGuide.Checklist.Length];
        string falta = DduGuide.MissingText(nenhum, located: false);
        Assert.Contains("Faltam 5 itens do preparo", falta, StringComparison.Ordinal);
        Assert.Contains("localizar o DDU baixado", falta, StringComparison.Ordinal);

        var todos = Enumerable.Repeat(true, DduGuide.Checklist.Length).ToArray();
        Assert.StartsWith("Preparo completo", DduGuide.MissingText(todos, located: true),
            StringComparison.Ordinal);
        Assert.Contains("localizar o DDU baixado",
            DduGuide.MissingText(todos, located: false), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\Users\Alguem\Desktop\DDU\Display Driver Uninstaller.exe", true)]
    [InlineData(@"D:\Ferramentas\display driver uninstaller.EXE", true)]
    [InlineData(@"\\servidor\pasta\Display Driver Uninstaller.exe", false)]
    [InlineData(@"DDU\Display Driver Uninstaller.exe", false)]
    [InlineData(@"C:\Downloads\DDU v18.exe", false)]
    [InlineData(@"C:\Downloads\Display Driver Uninstaller.lnk", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Caminho_SoNomeExatoEmDiscoLocal(string? path, bool esperado)
    {
        Assert.Equal(esperado, DduGuide.IsCandidatePath(path, out string erro));
        Assert.Equal(esperado, erro.Length == 0);
    }

    [Fact]
    public void PastasDeBusca_SemVaziasNemEspacos()
    {
        string[] pastas = DduGuide.SearchFolders(
            @" C:\Desktop ", "", "  ", @"C:\Users\Alguem").ToArray();
        Assert.Equal(new[] { @"C:\Desktop", @"C:\Users\Alguem" }, pastas);
    }

    [Fact]
    public void Confirmacao_LembraTerceiroEMarca()
    {
        string texto = DduGuide.OpenConfirm("CN=Wagnardsoft");
        Assert.Contains("Wagnardsoft", texto, StringComparison.Ordinal);
        Assert.Contains("terceiros", texto, StringComparison.Ordinal);
        Assert.Contains("modo de segurança", texto, StringComparison.Ordinal);
        Assert.Contains("assinatura digital válida",
            DduGuide.OpenConfirm(""), StringComparison.Ordinal);
    }

    [Fact]
    public void Confirmacao_ElevadoAvisaHerancaSemUac()
    {
        string elevado = DduGuide.OpenConfirm("CN=Wagnardsoft", isElevated: true);
        Assert.Contains("como administrador", elevado, StringComparison.Ordinal);
        Assert.Contains("UAC", elevado, StringComparison.Ordinal);
        Assert.Contains("sem administrador", elevado, StringComparison.Ordinal);
        // Sem elevação, nenhum aviso de herança: o UAC mostra o publicador.
        string comum = DduGuide.OpenConfirm("CN=Wagnardsoft", isElevated: false);
        Assert.DoesNotContain("UAC", comum, StringComparison.Ordinal);
        Assert.Equal(comum, DduGuide.OpenConfirm("CN=Wagnardsoft"));
    }

    [Fact]
    public void Lancamento_ReconfereAntesDeLancar()
    {
        var ordem = new List<string>();
        string? erro = DduGuide.RecheckThenLaunch(
            () => { ordem.Add("reconferir"); return null; },
            () => ordem.Add("lançar"));
        Assert.Null(erro);
        Assert.Equal(new[] { "reconferir", "lançar" }, ordem);

        // Reconferência reprovada: lançador nunca é chamado.
        bool lancou = false;
        string? erro2 = DduGuide.RecheckThenLaunch(
            () => "arquivo mudou",
            () => lancou = true);
        Assert.Equal("arquivo mudou", erro2);
        Assert.False(lancou);
    }

    [Fact]
    public void Historico_SemCaminhoPessoal()
    {
        foreach (bool opened in new[] { true, false })
        {
            string resumo = DduGuide.HistorySummary(opened);
            Assert.DoesNotContain(@":\", resumo, StringComparison.Ordinal);
            Assert.DoesNotContain("Users", resumo, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UrlOficial_ExataNaoQualquerHttps()
    {
        Assert.True(DduGuide.IsOfficialUrl(DduGuide.OfficialPage));
        Assert.True(DduGuide.IsOfficialUrl(DduGuide.OfficialGuide));
        Assert.False(DduGuide.IsOfficialUrl("https://www.wagnardsoft.com/outra"));
        Assert.False(DduGuide.IsOfficialUrl("https://exemplo.com/display-driver-uninstaller-ddu"));
        Assert.False(DduGuide.IsOfficialUrl(null));
    }

    [Fact]
    public void AssinanteExibido_SoCnOSemControle()
    {
        Assert.Equal("CN=Wagnardsoft, O=Wagnardsoft",
            DduGuide.SignerDisplay("CN=Wagnardsoft, O=Wagnardsoft, L=Cidade, OU=Teste"));
        Assert.Equal("", DduGuide.SignerDisplay("L=Cidade"));
        Assert.DoesNotContain("\u202E",
            DduGuide.SignerDisplay("CN=Teste\u202Eevil"), StringComparison.Ordinal);
        // Vírgula dentro de valor entre aspas não parte o campo nem
        // deixa aspas pendurada na exibição.
        Assert.Equal("CN=Exemplo, Inc., O=Exemplo",
            DduGuide.SignerDisplay("CN=\"Exemplo, Inc.\", O=Exemplo, L=Cidade"));
    }

    [Fact]
    public void Fabricantes_ListaFechada()
    {
        Assert.Contains("Wagnardsoft", DduGuide.Publishers);
        Assert.DoesNotContain("", DduGuide.Publishers);
    }

    [Fact]
    public void Textos_DizemQueNaoVemEmbutidoNemBaixa()
    {
        Assert.Contains("não vem", DduGuide.NotOurs, StringComparison.Ordinal);
        Assert.Contains("não baixa o DDU", DduGuide.NotOurs, StringComparison.Ordinal);
        // Crédito completo ao autor na tela: empresa e pessoa.
        Assert.Contains("Ghislain Harvey", DduGuide.NotOurs, StringComparison.Ordinal);
        Assert.Contains("Wagnardsoft", DduGuide.NotOurs, StringComparison.Ordinal);
        Assert.Contains("atualização comum", DduGuide.WhenToUse, StringComparison.Ordinal);
    }

    [Fact]
    public void TakeCapped_TetoBordasESemEnumerarAlem()
    {
        Assert.Equal(new[] { "a", "b" },
            DduGuide.TakeCapped(new[] { "a", "b" }, 2, out bool exato));
        Assert.False(exato);
        Assert.Equal(new[] { "a", "b" },
            DduGuide.TakeCapped(new[] { "a", "b", "c" }, 2, out bool acima));
        Assert.True(acima);
        Assert.Empty(DduGuide.TakeCapped(new[] { "a" }, 0, out bool zero));
        Assert.True(zero);
        Assert.Empty(DduGuide.TakeCapped(new[] { "a" }, -1, out bool negativo));
        Assert.True(negativo);
        Assert.Empty(DduGuide.TakeCapped(
            Array.Empty<string>(), 5, out bool vazio));
        Assert.False(vazio);

        static IEnumerable<string> ExplodeAlem()
        {
            yield return "a";
            yield return "b";
            yield return "c"; // excedente: detectado sem enumerar além
            throw new InvalidOperationException("enumerou além do teto");
        }
        Assert.Equal(new[] { "a", "b" },
            DduGuide.TakeCapped(ExplodeAlem(), 2, out bool truncado));
        Assert.True(truncado);
    }
}
