using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PELE-TOKENS-DECLARADOS (E3-02/D1+D2 da Etapa 3): a pele real
/// tinha dois respiros de pagina (14 e 18) e uma escala de raios
/// pequenos (1–9) que as paginas usavam sem os tokens existirem —
/// fora da pele por omissao do sistema, nao por desvio das paginas.
/// Esta frente DECLARA os dois nos dois espelhos (DesignTokens e
/// Theme.xaml), sem mudar um pixel, e esta guarda trava o acordo:
/// 1) os tokens novos existem com os valores medidos nos dois
///    espelhos;
/// 2) todo componente de Margin/Padding dos *.xaml da raiz esta na
///    escala declarada, numa excecao nomeada abaixo ou e dimensao
///    (componente maior que 48: largura/posicao de painel, nao
///    respiro — o E3-02 excluiu os grandes da suspeita);
/// 3) todo CornerRadius usado esta nos raios declarados (oficiais +
///    escala pequena) ou numa excecao nomeada.
/// Excecoes nomeadas de respiro (linha de base medida na main
/// da6a9c4, contagem em Margin/Padding de todos os *.xaml da raiz):
/// ajustes finos e opticos -4/-2/1/2/3/7/11 (filetes e compensacoes
/// de 1 px, a familia pequena do Theme citada no E3-02); ritmo
/// intermediario consolidado 6/9/10/20/22/28/40 (recorrente nas
/// mesmas pecas — 10 so de padding interno de campo/botao tem 173
/// ocorrencias); raros do D5 ainda sem classificacao de captura
/// 5/13/26/30/36 (a classificacao e da MF-AUDITORIA-VISUAL-CAPTURAS;
/// classificado, o valor entra na escala ou sai da lista).
/// Excecao nomeada de raio: 16 = trilho do interruptor (51x31, a
/// metade da altura arredondada, x2 no Theme). O orfao 17 do D3
/// (circulo 34x34 dos Eventos recentes da Visao geral) foi decidido
/// pela MF-PELE-RAIO-ORFAO: a familia da peca e a pilula total —
/// o selo usa {StaticResource RadiusPill} (999), como as demais
/// pilulas/circulos da casa; o WPF limita o raio a metade do lado
/// menor (17), entao o circulo renderizado nao muda um pixel.
/// Valor novo fora de tudo isso reprova: ou vira token, ou ganha
/// nome aqui com o motivo.
/// </summary>
public sealed class PeleTokensGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static readonly Regex AtributoEspaco = new(
        @"\b(?:Margin|Padding)\s*=\s*""([^""]*)""", RegexOptions.Compiled);

    private static readonly Regex AtributoRaio = new(
        @"\bCornerRadius\s*=\s*""([^""]*)""", RegexOptions.Compiled);

    private static readonly Regex RaioChaveado = new(
        @"<CornerRadius[^>]*>([^<]*)</CornerRadius>", RegexOptions.Compiled);

    private static readonly double[] RespiroDeclarado =
        { 0, 4, 8, 12, 14, 16, 18, 24, 32 };

    private static readonly double[] RespiroExcecao =
        { -4, -2, 1, 2, 3, 5, 6, 7, 9, 10, 11, 13, 20, 22, 26, 28, 30, 36, 40 };

    // 18 entrou no rodízio de 2026-12-23 (defeito 1): é o token
    // RadiusSegTrack, metade da altura do trilho segmentado,
    // declarado nos dois espelhos (Theme.xaml e DesignTokens).
    // 11 entrou no mesmo rodízio (defeito 6b): é o token
    // RadiusStatePill, metade da altura da pílula de estado,
    // declarado nos dois espelhos.
    private static readonly double[] RaioDeclarado =
        { 0, 1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12, 14, 18, 20, 24, 999 };

    private static readonly double[] RaioExcecao = { 16 };

    [Fact]
    public void RespirosDePagina_DeclaradosNosDoisEspelhos()
    {
        Assert.Equal(14, DesignTokens.SpaceCard);
        Assert.Equal(18, DesignTokens.SpaceRow);
        string tema = Tema();
        Assert.Contains("<sys:Double x:Key=\"SpaceCard\">14</sys:Double>", tema);
        Assert.Contains("<sys:Double x:Key=\"SpaceRow\">18</sys:Double>", tema);
    }

    [Fact]
    public void EscalaPequenaDeRaios_DeclaradaNosDoisEspelhos()
    {
        Assert.Equal(1, DesignTokens.RadiusPeca1);
        Assert.Equal(2, DesignTokens.RadiusPeca2);
        Assert.Equal(3, DesignTokens.RadiusPeca3);
        Assert.Equal(4, DesignTokens.RadiusPeca4);
        Assert.Equal(6, DesignTokens.RadiusPeca6);
        Assert.Equal(7, DesignTokens.RadiusPeca7);
        Assert.Equal(8, DesignTokens.RadiusPeca8);
        Assert.Equal(9, DesignTokens.RadiusPeca9);
        string tema = Tema();
        foreach ((string nome, string valor) in new[]
                 {
                     ("RadiusPeca1", "1"), ("RadiusPeca2", "2"),
                     ("RadiusPeca3", "3"), ("RadiusPeca4", "4"),
                     ("RadiusPeca6", "6"), ("RadiusPeca7", "7"),
                     ("RadiusPeca8", "8"), ("RadiusPeca9", "9"),
                 })
        {
            Assert.Contains(
                "<CornerRadius x:Key=\"" + nome + "\">" + valor
                + "</CornerRadius>", tema);
        }
    }

    private static IEnumerable<(string Arquivo, string Atributo, double Valor)>
        Componentes(Regex atributo)
    {
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.xaml"))
        {
            string nome = Path.GetFileName(arquivo);
            string texto = File.ReadAllText(arquivo);
            foreach (Match m in atributo.Matches(texto))
            {
                string bruto = m.Groups[1].Value;
                if (bruto.Contains('{'))
                    continue; // binding/recurso, nao literal
                foreach (string parte in bruto.Split(
                             new[] { ',', ' ' },
                             StringSplitOptions.RemoveEmptyEntries))
                {
                    if (double.TryParse(parte,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture, out double v))
                        yield return (nome, m.Value, v);
                }
            }
            if (atributo == AtributoRaio)
            {
                foreach (Match m in RaioChaveado.Matches(texto))
                {
                    if (double.TryParse(m.Groups[1].Value.Trim(),
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture, out double v))
                        yield return (nome, m.Value, v);
                }
            }
        }
    }

    [Fact]
    public void RespirosUsados_DeclaradosOuExcecaoNomeada()
    {
        var ofensas = new List<string>();
        foreach ((string arquivo, string atributo, double v) in
                 Componentes(AtributoEspaco))
        {
            if (v > 48)
                continue; // dimensao/posicao de painel, nao respiro
            if (RespiroDeclarado.Contains(v) || RespiroExcecao.Contains(v))
                continue;
            ofensas.Add(arquivo + ": " + v.ToString(CultureInfo.InvariantCulture)
                + " em " + atributo);
        }
        Assert.True(ofensas.Count == 0,
            "respiro fora da escala declarada e das excecoes nomeadas: "
            + string.Join(" | ", ofensas.Take(20)));
    }

    [Fact]
    public void SeloDosEventosRecentes_UsaRadiusPill_SemOrfao17()
    {
        string janela = File.ReadAllText(
            Path.Combine(Raiz, "MainWindow.xaml"));
        Assert.Contains(
            "Width=\"34\" Height=\"34\" CornerRadius=\"{StaticResource RadiusPill}\"",
            janela);
        Assert.DoesNotContain("CornerRadius=\"17\"", janela);
    }

    [Fact]
    public void RaiosUsados_DeclaradosOuExcecaoNomeada()
    {
        var ofensas = new List<string>();
        foreach ((string arquivo, string atributo, double v) in
                 Componentes(AtributoRaio))
        {
            if (RaioDeclarado.Contains(v) || RaioExcecao.Contains(v))
                continue;
            ofensas.Add(arquivo + ": " + v.ToString(CultureInfo.InvariantCulture)
                + " em " + atributo);
        }
        Assert.True(ofensas.Count == 0,
            "raio fora dos declarados e das excecoes nomeadas: "
            + string.Join(" | ", ofensas.Take(20)));
    }
}
