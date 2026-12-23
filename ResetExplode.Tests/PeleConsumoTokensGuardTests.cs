using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PELE-CONSUMO-TOKENS (reanalise fina de 2026-12-23, item 11):
/// a MF-PELE-TOKENS-DECLARADOS declarou a escala RadiusPeca1..9 nos
/// dois espelhos, mas o consumo como recurso era ZERO — toda peca
/// seguia com o raio literal e a conformidade era so a guarda sobre
/// o literal (PeleTokensGuardTests). Esta frente consome a escala:
/// todo CornerRadius literal de valor da escala pequena (1/2/3/4/6/7/8/9),
/// em atributo de elemento ou em Setter, vira
/// {StaticResource RadiusPecaN} com o MESMO valor — o recurso e um
/// CornerRadius uniforme com o numero identico, entao nenhum pixel
/// muda; o que muda e a fonte: o valor passa a morar num lugar so.
/// Fora da escala pequena, nada foi tocado: 0 (canto reto), 10/12/14/
/// 20/24/999 (raios oficiais, consumo proprio de outra familia) e 16
/// (excecao nomeada do trilho) seguem como estavam.
/// A guarda trava o consumo:
/// 1) nenhum CornerRadius literal da escala pequena resta em nenhum
///    *.xaml da raiz, nem como atributo nem como Value de Setter;
/// 2) cada RadiusPeca da escala tem ao menos um consumo como recurso
///    em algum *.xaml da raiz — token declarado sem consumo reprova.
/// Os respiros Space* (sys:Double) NAO entram nesta fatia: Margin e
/// Padding sao Thickness e recurso Double nao converte para
/// Thickness em XAML — consumo deles pede recurso Thickness proprio,
/// decisao registrada no checkpoint, nao improviso nesta frente.
/// </summary>
public sealed class PeleConsumoTokensGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly int[] EscalaPequena = { 1, 2, 3, 4, 6, 7, 8, 9 };

    private static readonly Regex AtributoRaioLiteral = new(
        @"\bCornerRadius\s*=\s*""(\d+)""", RegexOptions.Compiled);

    private static readonly Regex SetterRaioLiteral = new(
        @"Property\s*=\s*""CornerRadius""\s+Value\s*=\s*""(\d+)""",
        RegexOptions.Compiled);

    private static IEnumerable<string> TextosXaml()
    {
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.xaml"))
            yield return File.ReadAllText(arquivo);
    }

    [Fact]
    public void NenhumRaioPequenoLiteralResta_NemAtributoNemSetter()
    {
        var ofensas = new List<string>();
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.xaml"))
        {
            string nome = Path.GetFileName(arquivo);
            string texto = File.ReadAllText(arquivo);
            foreach (Match m in AtributoRaioLiteral.Matches(texto))
            {
                if (EscalaPequena.Contains(int.Parse(m.Groups[1].Value)))
                    ofensas.Add(nome + ": atributo " + m.Value);
            }
            foreach (Match m in SetterRaioLiteral.Matches(texto))
            {
                if (EscalaPequena.Contains(int.Parse(m.Groups[1].Value)))
                    ofensas.Add(nome + ": setter " + m.Value);
            }
        }
        Assert.True(ofensas.Count == 0,
            "raio pequeno literal fora do recurso RadiusPeca: "
            + string.Join(" | ", ofensas.Take(20)));
    }

    [Fact]
    public void CadaRadiusPeca_TemConsumoComoRecurso()
    {
        string tudo = string.Join("\n", TextosXaml());
        foreach (int n in EscalaPequena)
        {
            Assert.Contains(
                "{StaticResource RadiusPeca" + n + "}", tudo);
        }
    }
}
