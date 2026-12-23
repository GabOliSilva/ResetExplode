using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-STRINGS-PERCENTUAL (E3-06/I1+I4 da Etapa 3): o percentual de tela
/// tem UMA forma na casa — valor colado no simbolo ("62%"), a forma da
/// maioria dos produtores e a que o HistoryPresentation ja usava. A
/// forma com espaco ("62 %") convivia em 27 sitios de 13 arquivos e
/// aparecia no mesmo app, as vezes na mesma tela. Esta guarda varre os
/// literais de string dos .cs/.xaml da raiz do app procurando " %"
/// (espaco antes do simbolo) DENTRO de literal, com os furos de
/// interpolacao trocados por marcador antes (o "%" de modulo dentro
/// de { } nao e unidade, e o espaco antes do VALOR nao e o defeito —
/// o defeito e o espaco entre o valor e o simbolo). Qualquer
/// ocorrencia fora da excecao nomeada reprova.
/// Os produtores via formato "P0" (SimView, DriveMap.UsedPercent,
/// DashOverlayRules.PercentText, OptimizePresentation) nao sao
/// literais: em pt-BR a cultura ja entrega sem espaco — fora desta
/// varredura de proposito.
/// Excecao nomeada (prosa, nao valor+unidade): BottleneckPresentation
/// usa "% do tempo" como texto corrido da distribuicao da sessao.
/// </summary>
public sealed class StringsPercentualGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly Regex Literal =
                new(@"""(?:[^""\\]|\\.)*""", RegexOptions.Compiled);

    private static readonly Regex Furo =
        new(@"\{[^{}]*\}", RegexOptions.Compiled);

    [Fact]
    public void PercentualDeTela_SemEspaco_NosLiteraisDoApp()
    {
        var ofensas = new List<string>();
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.cs")
                     .Concat(Directory.EnumerateFiles(Raiz, "*.xaml")))
        {
            string nome = Path.GetFileName(arquivo);
            string[] linhas = File.ReadAllLines(arquivo);
            for (int i = 0; i < linhas.Length; i++)
            {
                foreach (Match m in Literal.Matches(linhas[i]))
                {
                    // Furo vira marcador: "valor %" (marcador colado no
                    // simbolo) e a forma certa; " %" solto no texto do
                    // literal e a forma reprovada.
                    string limpo = Furo.Replace(Furo.Replace(m.Value, "\u0001"), "\u0001");
                    if (!limpo.Contains(" %", StringComparison.Ordinal))
                        continue;
                    if (nome == "BottleneckPresentation.cs"
                        && limpo.Contains("% do tempo"))
                        continue; // excecao nomeada: prosa
                    ofensas.Add(nome + ":" + (i + 1) + ": " + m.Value);
                }
            }
        }
        Assert.True(ofensas.Count == 0,
            "percentual com espaco antes do simbolo (forma unica da casa: \"62%\"): "
            + string.Join(" | ", ofensas));
    }
}
