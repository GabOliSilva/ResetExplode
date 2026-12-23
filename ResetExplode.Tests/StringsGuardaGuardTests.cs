using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-STRINGS-GUARDA (E3-06 §3, guardas 2 e 3 da Etapa 3): trava em
/// teste duas classes historicas de texto de tela nos XAML do app.
/// 1) Ingles de parada: palavras inglesas de interface (Failed,
///    Unknown, Warning, Loading, None solto) como palavra inteira em
///    atributo de exibicao — a classe do "False" sem traducao. Termos
///    consagrados pelo guia de voz (driver, notebook, FPS) NAO entram:
///    a lista e curta e fechada de proposito.
/// 2) Caixa alta longa: atributo de exibicao todo em maiusculas com
///    mais de 3 palavras com letra — a regra do guia e "caixa alta so
///    para rotulo curto; frase nunca". Os cabecalhos de grupo da pele
///    Mac sao a gramatica aprovada e vivem na linha de base nomeada
///    abaixo (medida na main adc4ca4: 23 strings); cabecalho novo
///    longo em caixa alta entra na lista conscientemente ou usa
///    caixa de frase.
/// Atributos de exibicao varridos: Text, Content, Header, Title,
/// ToolTip, AutomationProperties.Name e AutomationProperties.HelpText
/// dos *.xaml da raiz do app. Valor com "{" e extensao de marcacao
/// (binding/recurso), nao literal — fora da varredura.
/// Provas guarda-primeiro e mutante: PR so com esta guarda mais
/// mutantes plantados no ToastWindow.xaml derruba os dois testes;
/// sem mutante, a guarda nasce verde (a passada do E3-06 mediu as
/// duas classes vazias fora da linha de base nomeada).
/// </summary>
public sealed class StringsGuardaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly Regex AtributoDeExibicao = new(
        @"(?:Text|Content|Header|Title|ToolTip|AutomationProperties\.Name"
        + @"|AutomationProperties\.HelpText)\s*=\s*""([^""]*)""",
        RegexOptions.Compiled);

    private static readonly Regex InglesDeParada = new(
        @"\b(?:Failed|Unknown|Warning|Loading|None)\b",
        RegexOptions.Compiled);

    // Linha de base nomeada (main adc4ca4): cabecalhos de grupo da
    // pele em caixa alta com mais de 3 palavras. Entrar aqui e uma
    // decisao consciente de texto, nao um acidente de digitacao.
    private static readonly HashSet<string> CabecalhosAprovados = new(
        StringComparer.Ordinal)
    {
        "COMPARAÇÃO COM OUTRO PC",
        "TUDO DE UMA VEZ",
        "EXPORTAR UM POR UM",
        "MEDIDO NOS TESTES DO RESET",
        "RECOMENDAR A UM AMIGO",
        "ONDE PROCURAR O MESMO MODELO",
        "LIMPEZA PROFUNDA COM DDU (GUIADO)",
        "WINDOWS UPDATE (DRIVERS CERTIFICADOS)",
        "VELOCIDADE (RESPIRAÇÃO E ARCO-ÍRIS)",
        "GRÁFICOS (ARGUMENTOS DE INICIALIZAÇÃO)",
        "QUEM LIMITOU O TEMPO",
        "VALE · CENA DE JOGO",
        "CIDADE DE OBJETOS · RAY TRACING POR HARDWARE",
        "COMO COMPARAR COM CONFIANÇA",
        "DESEMPENHO · LIMPEZA DE MEMÓRIA",
        "SÓ LEITURA · NADA É ALTERADO",
        "FECHADOS PELO RESET OTIMIZA",
        "APLICAM NA HORA · ORIGINAL GUARDADO",
        "USB E PORTAS COM",
        "DRIVERS INSTALADOS NO WINDOWS",
        "DIAGNÓSTICO GUIADO · DESLIGANDO OU TRAVANDO",
        "GUIA: OVERCLOCK NA BIOS",
        "USO DA RAM LIVRE",
    };

    private static IEnumerable<(string Arquivo, int Linha, string Valor)>
        ValoresDeExibicao()
    {
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.xaml"))
        {
            string nome = Path.GetFileName(arquivo);
            string[] linhas = File.ReadAllLines(arquivo);
            for (int i = 0; i < linhas.Length; i++)
            {
                foreach (Match m in AtributoDeExibicao.Matches(linhas[i]))
                {
                    string valor = m.Groups[1].Value;
                    if (valor.Contains('{'))
                        continue; // extensao de marcacao, nao literal
                    yield return (nome, i + 1, valor);
                }
            }
        }
    }

    [Fact]
    public void Xaml_SemInglesDeParada_NosAtributosDeExibicao()
    {
        var ofensas = new List<string>();
        foreach ((string arquivo, int linha, string valor) in ValoresDeExibicao())
        {
            Match m = InglesDeParada.Match(valor);
            if (m.Success)
                ofensas.Add(arquivo + ":" + linha + ": \"" + valor
                    + "\" contem \"" + m.Value + "\"");
        }
        Assert.True(ofensas.Count == 0,
            "ingles de parada em texto de tela (a casa fala pt-BR): "
            + string.Join(" | ", ofensas));
    }

    [Fact]
    public void Xaml_CaixaAlta_SoRotuloCurto_OuCabecalhoNomeado()
    {
        var ofensas = new List<string>();
        foreach ((string arquivo, int linha, string valor) in ValoresDeExibicao())
        {
            if (CabecalhosAprovados.Contains(valor))
                continue;
            int palavrasComLetra = valor.Split(
                    new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Count(t => t.Any(char.IsLetter));
            bool temLetra = valor.Any(char.IsLetter);
            bool tudoMaiuscula = temLetra
                && valor.Where(char.IsLetter).All(char.IsUpper);
            if (palavrasComLetra > 3 && tudoMaiuscula)
                ofensas.Add(arquivo + ":" + linha + ": \"" + valor + "\"");
        }
        Assert.True(ofensas.Count == 0,
            "caixa alta com mais de 3 palavras fora da linha de base "
            + "nomeada (regra: rotulo curto ou caixa de frase): "
            + string.Join(" | ", ofensas));
    }
}
