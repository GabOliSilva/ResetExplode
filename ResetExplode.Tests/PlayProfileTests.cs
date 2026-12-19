using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Perfil "Antes de jogar": subconjunto seguro (sem administrador e sem
/// reiniciar), retrato pré-perfil íntegro e textos honestos (programa
/// fechado não reabre sozinho). Só lógica pura; nada de registro aqui.
/// </summary>
public sealed class PlayProfileTests
{
    [Fact]
    public void TweakIds_SemHags_SemAdminNemReiniciar()
    {
        // O subconjunto do perfil é conferido contra o catálogo real:
        // nenhum ajuste do perfil pode exigir administrador ou reiniciar.
        var catalogo = WindowsTweaks.All().ToDictionary(t => t.Id);
        Assert.Equal(5, PlayProfile.TweakIds.Length);
        Assert.DoesNotContain("hags", PlayProfile.TweakIds);
        foreach (string id in PlayProfile.TweakIds)
        {
            Assert.True(catalogo.ContainsKey(id), id);
            Assert.False(catalogo[id].NeedsAdmin, id);
            Assert.False(catalogo[id].NeedsRestart, id);
        }
    }

    [Fact]
    public void Sanitize_SoIdsDoPerfilNaOrdemDoPerfil()
    {
        var sujo = new Dictionary<string, bool>
        {
            ["mouse"] = true,
            ["hags"] = true,          // fora do perfil: cai fora
            ["desconhecido"] = false, // id estranho: cai fora
            ["power"] = false,
        };
        var limpo = PlayProfile.Sanitize(sujo);
        Assert.Equal(new[] { "power", "mouse" }, limpo.Keys.ToArray());
        Assert.False(limpo["power"]);
        Assert.True(limpo["mouse"]);
    }

    [Fact]
    public void Sanitize_NuloOuVazio_ViraVazioENaoAtivo()
    {
        Assert.Empty(PlayProfile.Sanitize(null));
        Assert.False(PlayProfile.IsActive(null));
        Assert.False(PlayProfile.IsActive(new Dictionary<string, bool>()));
        Assert.False(PlayProfile.IsActive(
            new Dictionary<string, bool> { ["hags"] = true }));
        Assert.True(PlayProfile.IsActive(
            new Dictionary<string, bool> { ["power"] = false }));
    }

    [Fact]
    public void BuildSnapshot_SoEstadosLidosDoPerfil()
    {
        var estados = new Dictionary<string, bool>
        {
            ["power"] = false,
            ["gamemode"] = true,
            ["hags"] = true, // lido, mas não é do perfil
        };
        var retrato = PlayProfile.BuildSnapshot(estados);
        Assert.Equal(2, retrato.Count);
        Assert.False(retrato["power"]);
        Assert.True(retrato["gamemode"]);
    }

    [Fact]
    public void ToTurnOn_SoDesligadosNaOrdemDoPerfil()
    {
        var estados = new Dictionary<string, bool>
        {
            ["mouse"] = false,
            ["power"] = true,
            ["gamemode"] = false,
            ["gamedvr"] = true,
            // windowed sem leitura: não entra
        };
        Assert.Equal(new[] { "gamemode", "mouse" },
            PlayProfile.ToTurnOn(estados).ToArray());
    }

    [Fact]
    public void ConfirmText_DeclaraQueFechadoNaoReabre()
    {
        string texto = PlayProfile.ConfirmText(
            new[] { "Plano de energia: Alto desempenho" },
            new[] { "OneDrive" });
        Assert.Contains("Plano de energia: Alto desempenho", texto);
        Assert.Contains("OneDrive", texto);
        Assert.Contains("NÃO reabrem sozinhos", texto);
        Assert.Contains("RESTAURAR PERFIL", texto);
    }

    [Fact]
    public void ConfirmText_SemNadaParaLigarNemFechar_NaoInventaLista()
    {
        string texto = PlayProfile.ConfirmText(null, null);
        Assert.Contains("todos já estão ligados", texto);
        Assert.Contains("nenhum para fechar", texto);
    }

    [Fact]
    public void ApplyTweakText_SeparaLigadosJaLigadosEFalhas()
    {
        string texto = PlayProfile.ApplyTweakText(
            new[] { "Modo de Jogo" }, new[] { "Mouse" }, new[] { "Game DVR" });
        Assert.Contains("ajustes ligados: Modo de Jogo", texto);
        Assert.Contains("já estavam ligados: Mouse", texto);
        Assert.Contains("não ligaram", texto);
        Assert.Contains("Game DVR", texto);
    }

    [Fact]
    public void RestoreText_DeclaraQueFechadoNaoReabre()
    {
        string texto = PlayProfile.RestoreText(new[] { "Modo de Jogo" }, Array.Empty<string>());
        Assert.Contains("devolvidos ao estado anterior: Modo de Jogo", texto);
        Assert.Contains("não reabrem sozinhos", texto);
    }

    [Fact]
    public void StatusText_AtivoEVazioSaoDiferentes()
    {
        string ativo = PlayProfile.StatusText(
            new Dictionary<string, bool> { ["power"] = false });
        string livre = PlayProfile.StatusText(null);
        Assert.Contains("ativo", ativo);
        Assert.Contains("Um clique", livre);
        Assert.NotEqual(ativo, livre);
    }
}
