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
    }

    [Theory]
    [MemberData(nameof(ArquivosXaml))]
    public void SemReferenciaParaFrenteNoMesmoArquivo(string arquivo)
    {
        string[] linhas = File.ReadAllLines(Path.Combine(Raiz, arquivo));
        var definicoes = new Dictionary<string, int>();
        for (int i = 0; i < linhas.Length; i++)
            foreach (Match m in Definicao.Matches(linhas[i]))
                definicoes.TryAdd(m.Groups[1].Value, i + 1);

        var violacoes = new List<string>();
        for (int i = 0; i < linhas.Length; i++)
            foreach (Match m in Uso.Matches(linhas[i]))
            {
                string chave = m.Groups[1].Value;
                if (definicoes.TryGetValue(chave, out int definidaNa)
                    && definidaNa > i + 1)
                    violacoes.Add(
                        $"{arquivo}:{i + 1} usa {{StaticResource {chave}}}, "
                        + $"definida só na linha {definidaNa}");
            }
        Assert.True(violacoes.Count == 0,
            "Referência(s) para frente em XAML: "
            + string.Join("; ", violacoes));
    }
}
