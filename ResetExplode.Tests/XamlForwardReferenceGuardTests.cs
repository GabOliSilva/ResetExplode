using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ENERGIA-XAML (P0 do rodízio de 2026-12-22): dentro de um mesmo
/// dicionário XAML, um {StaticResource} NÃO pode apontar para uma
/// chave definida DEPOIS no mesmo arquivo. O conteúdo diferido de um
/// DataTemplate só é carregado quando o template é aplicado; a
/// referência para frente não resolve nessa carga e vira
/// XamlParseException (StaticResourceHolder) — foi assim que a
/// página Energia fechou o programa: o CardTemplate (Theme.xaml)
/// consumia StatePillDot/StatePillText definidos ~170 linhas depois
/// dele, e cada cartão repetia a falha até a política do dispatcher
/// escalonar. Referência a chave de OUTRO arquivo é legítima (o
/// dicionário do App já está carregado quando a janela constrói) e
/// não entra na regra: só conta chave definida no próprio arquivo.
///
/// MF-GUARDA-XAML-AMPLA (estudo de código, frente 24): a guarda passa
/// a cobrir TODOS os arquivos XAML do aplicativo, não só Theme.xaml
/// e MainWindow.xaml — MyHomePage.xaml, MyHomeArt.xaml,
/// OverlayWindow.xaml, ToastWindow.xaml e App.xaml entram na lista.
///
/// PONTO CEGO DOCUMENTADO: chaves escritas como {x:Static ...} NÃO
/// são cobertas por esta guarda, por desenho: {x:Static} resolve um
/// membro estático de uma classe (propriedade/campo/constante), não
/// uma chave de dicionário de recursos, portanto não depende da ordem
/// de declaração no arquivo e não sofre a falha de referência para
/// frente. Se um dia um arquivo passar a usar {x:Static} apontando
/// para recurso, esta guarda não o verá — a revisão desse arquivo
/// precisa conferir esse uso à mão.
/// </summary>
public sealed class XamlForwardReferenceGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly Regex Definicao =
        new("x:Key=\"([A-Za-z0-9_]+)\"", RegexOptions.Compiled);
    private static readonly Regex Uso =
        new("\\{StaticResource ([A-Za-z0-9_]+)", RegexOptions.Compiled);

    public static IEnumerable<object[]> ArquivosXaml()
    {
        yield return new object[] { "Theme.xaml" };
        yield return new object[] { "MainWindow.xaml" };
        yield return new object[] { "MyHomePage.xaml" };
        yield return new object[] { "MyHomeArt.xaml" };
        yield return new object[] { "OverlayWindow.xaml" };
        yield return new object[] { "ToastWindow.xaml" };
        yield return new object[] { "App.xaml" };
    }

    /// <summary>
    /// Núcleo puro da guarda, separado da leitura de arquivo para a
    /// prova de mutante rodar sem plantar XAML quebrado no projeto:
    /// devolve uma descrição por uso de {StaticResource} cuja chave
    /// só é definida DEPOIS, no mesmo conjunto de linhas.
    /// </summary>
    internal static List<string> ReferenciasParaFrente(
        string arquivo, IReadOnlyList<string> linhas)
    {
        var definicoes = new Dictionary<string, int>();
        for (int i = 0; i < linhas.Count; i++)
            foreach (Match m in Definicao.Matches(linhas[i]))
                definicoes.TryAdd(m.Groups[1].Value, i + 1);

        var violacoes = new List<string>();
        for (int i = 0; i < linhas.Count; i++)
            foreach (Match m in Uso.Matches(linhas[i]))
            {
                string chave = m.Groups[1].Value;
                if (definicoes.TryGetValue(chave, out int definidaNa)
                    && definidaNa > i + 1)
                    violacoes.Add(
                        $"{arquivo}:{i + 1} usa {{StaticResource {chave}}}, "
                        + $"definida só na linha {definidaNa}");
            }
        return violacoes;
    }

    [Theory]
    [MemberData(nameof(ArquivosXaml))]
    public void SemReferenciaParaFrenteNoMesmoArquivo(string arquivo)
    {
        string[] linhas = File.ReadAllLines(Path.Combine(Raiz, arquivo));
        var violacoes = ReferenciasParaFrente(arquivo, linhas);
        Assert.True(violacoes.Count == 0,
            "Referência(s) para frente em XAML: "
            + string.Join("; ", violacoes));
    }

    [Fact]
    public void MutanteReferenciaParaFrenteEhDetectada()
    {
        string[] linhas =
        {
            "<Border Style=\"{StaticResource CartaoDepois}\"/>",
            "<Style x:Key=\"CartaoDepois\"/>",
        };
        var violacoes = ReferenciasParaFrente("Mutante.xaml", linhas);
        Assert.Single(violacoes);
        Assert.Contains("CartaoDepois", violacoes[0]);
    }

    [Fact]
    public void ReferenciaParaTrasEhLegitima()
    {
        string[] linhas =
        {
            "<Style x:Key=\"CartaoAntes\"/>",
            "<Border Style=\"{StaticResource CartaoAntes}\"/>",
        };
        Assert.Empty(ReferenciasParaFrente("Mutante.xaml", linhas));
    }

    [Fact]
    public void ChaveDeOutroArquivoNaoEhViolacao()
    {
        // A chave não é definida neste arquivo: vem de um dicionário
        // mesclado já carregado (ex.: Theme.xaml via App.xaml).
        string[] linhas =
        {
            "<Border Style=\"{StaticResource CartaoDoTema}\"/>",
        };
        Assert.Empty(ReferenciasParaFrente("Mutante.xaml", linhas));
    }
}
