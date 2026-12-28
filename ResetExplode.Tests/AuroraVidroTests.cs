using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T9 (auditoria visual 2026-12-20): vidro
/// e aurora perceptíveis, sem quebrar o contraste.
///
/// O defeito: a aurora atrás da lateral e o brilho global eram literais
/// soltos no XAML da casca — nenhum recurso nomeado, nenhuma guarda — e
/// as intensidades eram baixas demais para a aurora aparecer onde ela
/// deve aparecer: atrás/ao redor da lateral, cujo vidro é translúcido.
/// O conteúdo segue opaco e quieto (gramática aprovada: vidro é a
/// camada que flutua); nenhum cartão de conteúdo vira translúcido.
///
/// A frente, em duas partes:
/// 1. NOMEAÇÃO — as cores viram recursos Color em Theme.xaml (o tipo
///    que os GradientStop consomem; precedente: o próprio GlowColor),
///    com espelho no ThemeManager.Apply pelo mecanismo especial do
///    GlowColor (a Palette injeta pincéis; estes recursos são Color):
///      AuroraAzul, AuroraRoxo, AuroraVerde — os três stops da aurora;
///      GlowColorSoft — o stop intermediário (0,55) do brilho global,
///        literal #145EA8FF que a spec não citava e a conferência
///        confere-t8-t9.md achou: mesma cor-base do GlowColor
///        (#5EA8FF), degrau mais suave de alfa — daí o sufixo Soft,
///        no padrão de AccentSoft/WarnSoft. Ele é só nomeado: o
///        degrau de intensidade não o inclui e o valor não muda.
///    No alto contraste os espelhos somem (Colors.Transparent, como o
///    GlowColor): brilho decorativo não compete com o sistema.
///    GlowColorSoft e a aurora valem o mesmo nos dois modos normais —
///    nasceram literais no XAML, iguais com ou sem modo claro.
/// 2. UM DEGRAU DE INTENSIDADE (o da spec, e nenhum outro).
///    ATUALIZAÇÃO D3b (2026-12-20, Pesquisa C §4.6 — régua nova
///    aprovada sobre a T9): a aurora é recalibrada para os alfas
///    medidos nos mockups — azul .55 (#8C0A84FF), roxo .30
///    (#4DBF5AF2), verde .22 (#3830D158) — e ganha a 4ª mancha,
///    ciano .20 (#3364D2FF). Esta guarda passa a afirmar os
///    valores NOVOS; os plantados seguem provando a troca.
///      AuroraAzul  alfa 0x59 → 0x7A (#7A0A84FF)
///      AuroraRoxo  alfa 0x40 → 0x59 (#59BF5AF2)
///      AuroraVerde alfa 0x33 → 0x4D (#4D30D158)
///      GlowColor   alfa 0x0F → 0x1A (#1A5EA8FF, recurso E ramo escuro
///        do espelho; o ramo claro do espelho já tinha alfa 0x1A —
///        #1A005FCC — e não muda)
///    As cores-base não mudam.
/// ATUALIZAÇÃO Onda 0 Direção A (2026-12-28): a cor-base do
/// brilho segue o acento novo — GlowColor #1A4F8CFF e
/// GlowColorSoft #144F8CFF (alfas do degrau intactos); a aurora
/// mantém as quatro manchas e alfas da D3b.
///
/// TRAVA DE CONTRASTE: é conferência visual posterior (print comparado
/// no rodízio de Gabriel) — nenhum código mede a legibilidade da
/// lateral sobre a aurora. Se o degrau reprovar no print, a frente
/// fecha só com a nomeação. Esta guarda vigia o que é código: os
/// recursos nomeados com os valores/alfas acima, os literais antigos
/// fora da casca, os stops referenciando os recursos e os espelhos
/// presentes — devolver um literal ou baixar um alfa nasce vermelho.
/// </summary>
public sealed class AuroraVidroTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>Recursos Color da frente e o valor exato de cada um
    /// (recurso já com o degrau aplicado; GlowColorSoft só nomeado).</summary>
    private static readonly (string Chave, string Valor)[] Recursos =
    {
        ("GlowColor", "#1A4F8CFF"),
        ("GlowColorSoft", "#144F8CFF"),
        ("AuroraAzul", "#8C0A84FF"),
        ("AuroraRoxo", "#4DBF5AF2"),
        ("AuroraVerde", "#3830D158"),
        ("AuroraCiano", "#3364D2FF"),
    };

    /// <summary>Os quatro literais antigos da casca: nenhum pode voltar
    /// ao MainWindow.xaml (o #145EA8FF vive agora como valor do recurso
    /// GlowColorSoft no Theme.xaml — é lá que ele é vigiado).</summary>
    private static readonly string[] LiteraisAntigos =
    {
        "#590A84FF", "#40BF5AF2", "#3330D158", "#144F8CFF",
    };

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string Janela() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Gerente() =>
        File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));

    // ---------- Predicados (arquivo real e plantados usam os mesmos) ----------

    /// <summary>Todo recurso da frente existe como elemento Color, com
    /// a chave e o valor exatos (alfa do degrau incluído).</summary>
    private static bool RecursosConfere(string temaXaml)
    {
        var tema = XDocument.Parse(temaXaml);
        foreach ((string chave, string valor) in Recursos)
        {
            var cores = tema.Descendants(XamlNs + "Color").Where(e =>
                e.Attribute(XNs + "Key")?.Value == chave).ToList();
            if (cores.Count != 1) return false;
            if (!string.Equals(cores[0].Value.Trim(), valor,
                    StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    /// <summary>Os stops nomeados na casca, na ordem em que aparecem
    /// no MainWindow.xaml e com o Offset de cada um: primeiro o brilho
    /// global (GlowColor → GlowColorSoft), depois a aurora da lateral
    /// de cima para baixo (Azul → Roxo → Verde). É a amarração
    /// chave↔posição que o Contains de presença não tinha: trocar
    /// dois stops de lugar muda a sequência e nasce vermelho.</summary>
    private static readonly (string Chave, string Offset)[] StopsEsperados =
    {
        ("GlowColor", "0"),
        ("GlowColorSoft", "0.55"),
        ("AuroraAzul", "0"),
        ("AuroraRoxo", "0"),
        ("AuroraVerde", "0"),
        ("AuroraCiano", "0"),
    };

    /// <summary>Nenhum literal antigo na casca, e os stops nomeados
    /// são exatamente os esperados, na ordem e com os offsets. O
    /// parse XML (não Contains) é de propósito: referência plantada
    /// em comentário XAML não é elemento e não conta.</summary>
    private static bool JanelaConfere(string janelaXaml)
    {
        foreach (string literal in LiteraisAntigos)
            if (janelaXaml.Contains(literal, StringComparison.OrdinalIgnoreCase))
                return false;

        var janela = XDocument.Parse(janelaXaml);
        var chaves = Recursos.Select(r => r.Chave).ToHashSet();
        var stops = new List<(string Chave, string Offset)>();
        foreach (var stop in janela.Descendants(XamlNs + "GradientStop"))
        {
            var cor = stop.Attribute("Color")?.Value ?? "";
            var m = Regex.Match(cor, @"^\{DynamicResource (\w+)\}$");
            if (!m.Success) continue;
            if (!chaves.Contains(m.Groups[1].Value)) continue;
            stops.Add((m.Groups[1].Value, stop.Attribute("Offset")?.Value ?? ""));
        }
        return stops.SequenceEqual(StopsEsperados);
    }

    /// <summary>Regex da atribuição de UM espelho simples: a chave, o
    /// ternário de alto contraste com Colors.Transparent e o valor
    /// exato no ramo normal, tudo na mesma atribuição — chave e valor
    /// não podem mais viver em cantos diferentes do arquivo.</summary>
    private static string PadraoEspelho(string chave, string valor) =>
        $"res\\[\"{chave}\"\\]\\s*=\\s*IsHighContrast\\s*\\?\\s*Colors\\.Transparent\\s*:\\s*\\(Color\\)ColorConverter\\.ConvertFromString\\(\"{valor}\"\\)";

    /// <summary>O GlowColor tem regex próprio: o ramo normal dele é
    /// o único com ternário de modo (claro #1A005FCC preservado,
    /// escuro com o degrau #1A5EA8FF).</summary>
    private static readonly string PadraoEspelhoGlow =
        "res\\[\"GlowColor\"\\]\\s*=\\s*IsHighContrast\\s*\\?\\s*Colors\\.Transparent\\s*:\\s*\\(Color\\)ColorConverter\\.ConvertFromString\\(light \\? \"#1A005FCC\" : \"#1A4F8CFF\"\\)";

    /// <summary>O ThemeManager.Apply espelha cada recurso pelo
    /// mecanismo do GlowColor, com chave↔valor amarrados na mesma
    /// atribuição e o sumiço em alto contraste (Colors.Transparent)
    /// afirmado — não só a presença do valor em algum lugar do
    /// arquivo. Exatamente um casamento por chave: atribuição
    /// duplicada (ou plantada em outro método) também reprova.</summary>
    private static bool EspelhosConfere(string gerente)
    {
        foreach ((string chave, string valor) in Recursos)
        {
            var padrao = chave == "GlowColor"
                ? PadraoEspelhoGlow
                : PadraoEspelho(chave, valor);
            if (Regex.Matches(gerente, padrao).Count != 1) return false;
        }
        if (gerente.Contains("\"#0F4F8CFF\"")) return false;
        return true;
    }

    /// <summary>Troca só o Colors.Transparent do ramo de alto
    /// contraste do espelho nomeado (a primeira ocorrência depois da
    /// atribuição daquela chave). Ajudante dos plantados: dispensa
    /// depender de quebra de linha do arquivo.</summary>
    private static string TrocaRamoDeAltoContraste(string gerente, string chave, string substituto)
    {
        var atribuicao = gerente.IndexOf($"res[\"{chave}\"]", StringComparison.Ordinal);
        Assert.True(atribuicao >= 0, $"espelho de {chave} não encontrado para o plantado");
        var ramo = gerente.IndexOf("Colors.Transparent", atribuicao, StringComparison.Ordinal);
        Assert.True(ramo > atribuicao, $"ramo de alto contraste de {chave} não encontrado para o plantado");
        return gerente[..ramo] + substituto + gerente[(ramo + "Colors.Transparent".Length)..];
    }

    // ---------- Plantados da revisão T9 (M1/M2/M4): nascem vermelhos ----------

    [Fact]
    public void Guarda_ReprovaPlantadosDaRevisaoT9()
    {
        string tema = Tema(), janela = Janela(), gerente = Gerente();
        Assert.True(TudoConfere(tema, janela, gerente));

        // A-P1 (M1 na casca): stops AuroraAzul ↔ AuroraVerde trocados
        // de lugar. Todas as referências continuam presentes — a
        // guarda antiga passava verde; a sequência exata reprova.
        string janelaTrocada = janela
            .Replace("{DynamicResource AuroraAzul}", "__ParTemporario__")
            .Replace("{DynamicResource AuroraVerde}", "{DynamicResource AuroraAzul}")
            .Replace("__ParTemporario__", "{DynamicResource AuroraVerde}");
        Assert.False(TudoConfere(tema, janelaTrocada, gerente));

        // A-P2 (M1 nos espelhos): valores AuroraAzul ↔ AuroraVerde
        // trocados entre as atribuições do ThemeManager. Chaves e
        // valores seguem todos presentes no arquivo — só o regex de
        // atribuição por chave enxerga a troca.
        string gerenteTrocado = gerente
            .Replace("#7A0A84FF", "__ParTemporario__")
            .Replace("#3830D158", "#8C0A84FF")
            .Replace("__ParTemporario__", "#3830D158");
        Assert.False(TudoConfere(tema, janela, gerenteTrocado));

        // A-P3 (M2): alto contraste da AuroraVerde vira Colors.Red —
        // o brilho decorativo deixaria de sumir no alto contraste.
        string gerenteContrasteVermelho =
            TrocaRamoDeAltoContraste(gerente, "AuroraVerde", "Colors.Red");
        Assert.False(TudoConfere(tema, janela, gerenteContrasteVermelho));

        // A-P4 (M2): alto contraste do GlowColorSoft removido — o
        // ramo passa a devolver a cor normal nos dois casos.
        string gerenteSemContrasteSuave = TrocaRamoDeAltoContraste(
            gerente, "GlowColorSoft",
            "(Color)ColorConverter.ConvertFromString(\"#145EA8FF\")");
        Assert.False(TudoConfere(tema, janela, gerenteSemContrasteSuave));

        // A-P5 (M4): divergência só-no-claro plantada no espelho da
        // AuroraAzul (some só no claro, valor certo no escuro). O
        // regex exige o valor direto no ConvertFromString e reprova.
        string gerenteSoNoClaro = gerente.Replace(
            "ConvertFromString(\"#8C0A84FF\")",
            "ConvertFromString(light ? \"#00000000\" : \"#7A0A84FF\")");
        Assert.False(TudoConfere(tema, janela, gerenteSoNoClaro));

        // A-P6: ramo claro do GlowColor trocado pelo valor do escuro
        // (o claro preservado #1A005FCC é parte do desenho da T9).
        string gerenteClaroTrocado = gerente.Replace("#1A005FCC", "#1A5EA8FF");
        Assert.False(TudoConfere(tema, janela, gerenteClaroTrocado));

        // A-P7 (M2 no GlowColor): alto contraste do próprio GlowColor
        // alterado — ele também é afirmado pelo regex, não herdado
        // por confiança do mecanismo.
        string gerenteGlowContraste =
            TrocaRamoDeAltoContraste(gerente, "GlowColor", "Colors.Red");
        Assert.False(TudoConfere(tema, janela, gerenteGlowContraste));
    }

    private static bool TudoConfere(string tema, string janela, string gerente) =>
        RecursosConfere(tema) && JanelaConfere(janela) && EspelhosConfere(gerente);

    // ---------- Guarda sobre os arquivos reais ----------

    [Fact]
    public void RecursosNomeados_ExistemComoColorComOsValoresDoDegrau() =>
        Assert.True(RecursosConfere(Tema()));

    [Fact]
    public void Casca_SemLiteraisAntigosEStopsReferenciamOsRecursos() =>
        Assert.True(JanelaConfere(Janela()));

    [Fact]
    public void ThemeManager_ContemOsEspelhosDosRecursos() =>
        Assert.True(EspelhosConfere(Gerente()));

    // ---------- Plantados: a guarda nasce vermelha na regressão ----------

    [Fact]
    public void Guarda_ReprovaPlantado()
    {
        string tema = Tema(), janela = Janela(), gerente = Gerente();
        Assert.True(TudoConfere(tema, janela, gerente));

        // Literal antigo devolvido à casca (o stop azul volta a ser hex).
        string janelaLiteral = janela.Replace(
            "Color=\"{DynamicResource AuroraAzul}\"",
            "Color=\"#590A84FF\"");
        Assert.False(TudoConfere(tema, janelaLiteral, gerente));

        // Stop nomeado mas com literal novo fora do recurso: a referência
        // some e a guarda reprova mesmo sem literal antigo.
        string janelaSemRef = janela.Replace(
            "Color=\"{DynamicResource GlowColorSoft}\"",
            "Color=\"#1A4F8CFF\"");
        Assert.False(TudoConfere(tema, janelaSemRef, gerente));

        // Alfa da aurora baixado de volta no recurso.
        string temaAlfaBaixo = tema.Replace("#8C0A84FF", "#590A84FF");
        Assert.False(TudoConfere(temaAlfaBaixo, janela, gerente));

        // Alfa do GlowColor baixado no recurso.
        string temaGlowBaixo = tema.Replace("#1A4F8CFF", "#0F4F8CFF");
        Assert.False(TudoConfere(temaGlowBaixo, janela, gerente));

        // Espelho do ThemeManager com o alfa antigo do GlowColor.
        string gerenteVelho = gerente.Replace("#1A4F8CFF", "#0F4F8CFF");
        Assert.False(TudoConfere(tema, janela, gerenteVelho));

        // Espelho de uma cor da aurora removido.
        string gerenteSemAurora = gerente.Replace("res[\"AuroraVerde\"]", "res[\"AuroraRemovida\"]");
        Assert.False(TudoConfere(tema, janela, gerenteSemAurora));
    }
}
