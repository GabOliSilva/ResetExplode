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
/// 2. UM DEGRAU DE INTENSIDADE (o da spec, e nenhum outro):
///      AuroraAzul  alfa 0x59 → 0x7A (#7A0A84FF)
///      AuroraRoxo  alfa 0x40 → 0x59 (#59BF5AF2)
///      AuroraVerde alfa 0x33 → 0x4D (#4D30D158)
///      GlowColor   alfa 0x0F → 0x1A (#1A5EA8FF, recurso E ramo escuro
///        do espelho; o ramo claro do espelho já tinha alfa 0x1A —
///        #1A005FCC — e não muda)
///    As cores-base não mudam.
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
        ("GlowColor", "#1A5EA8FF"),
        ("GlowColorSoft", "#145EA8FF"),
        ("AuroraAzul", "#7A0A84FF"),
        ("AuroraRoxo", "#59BF5AF2"),
        ("AuroraVerde", "#4D30D158"),
    };

    /// <summary>Os quatro literais antigos da casca: nenhum pode voltar
    /// ao MainWindow.xaml (o #145EA8FF vive agora como valor do recurso
    /// GlowColorSoft no Theme.xaml — é lá que ele é vigiado).</summary>
    private static readonly string[] LiteraisAntigos =
    {
        "#590A84FF", "#40BF5AF2", "#3330D158", "#145EA8FF",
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

    /// <summary>Nenhum literal antigo na casca, e cada stop da aurora e
    /// o stop 0,55 do brilho referenciam o recurso nomeado.</summary>
    private static bool JanelaConfere(string janelaXaml)
    {
        foreach (string literal in LiteraisAntigos)
            if (janelaXaml.Contains(literal, StringComparison.OrdinalIgnoreCase))
                return false;
        foreach ((string chave, _) in Recursos)
        {
            if (chave == "GlowColor") continue; // o stop 0 já o referenciava
            if (!janelaXaml.Contains(
                    $"Color=\"{{DynamicResource {chave}}}\""))
                return false;
        }
        return true;
    }

    /// <summary>O ThemeManager.Apply espelha cada recurso pelo mecanismo
    /// do GlowColor: atribuição res["Chave"], o valor exato e o sumiço
    /// no alto contraste; o GlowColor espelha o degrau no ramo escuro e
    /// preserva o ramo claro (#1A005FCC, alfa já em 0x1A).</summary>
    private static bool EspelhosConfere(string gerente)
    {
        foreach ((string chave, string valor) in Recursos)
        {
            if (!gerente.Contains($"res[\"{chave}\"]")) return false;
            if (!gerente.Contains($"\"{valor}\"")) return false;
        }
        if (!gerente.Contains("\"#1A005FCC\"")) return false;
        if (gerente.Contains("\"#0F5EA8FF\"")) return false;
        return true;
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
            "Color=\"#1A5EA8FF\"");
        Assert.False(TudoConfere(tema, janelaSemRef, gerente));

        // Alfa da aurora baixado de volta no recurso.
        string temaAlfaBaixo = tema.Replace("#7A0A84FF", "#590A84FF");
        Assert.False(TudoConfere(temaAlfaBaixo, janela, gerente));

        // Alfa do GlowColor baixado no recurso.
        string temaGlowBaixo = tema.Replace("#1A5EA8FF", "#0F5EA8FF");
        Assert.False(TudoConfere(temaGlowBaixo, janela, gerente));

        // Espelho do ThemeManager com o alfa antigo do GlowColor.
        string gerenteVelho = gerente.Replace("#1A5EA8FF", "#0F5EA8FF");
        Assert.False(TudoConfere(tema, janela, gerenteVelho));

        // Espelho de uma cor da aurora removido.
        string gerenteSemAurora = gerente.Replace("res[\"AuroraVerde\"]", "res[\"AuroraRemovida\"]");
        Assert.False(TudoConfere(tema, janela, gerenteSemAurora));
    }
}
