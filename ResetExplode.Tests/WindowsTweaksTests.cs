using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Ajustes do Windows: catálogo íntegro, selos, quando restaurar exige
/// administrador e a restauração em lote com ajustes falsos.
/// Não lê nem grava o registro (All() só monta a lista).
/// </summary>
public sealed class WindowsTweaksTests
{
    [Fact]
    public void All_IdsUnicosETextosPresentes()
    {
        var all = WindowsTweaks.All();
        Assert.NotEmpty(all);
        Assert.Equal(all.Count, all.Select(t => t.Id).Distinct().Count());
        Assert.All(all, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Id));
            Assert.False(string.IsNullOrWhiteSpace(t.Title));
            Assert.False(string.IsNullOrWhiteSpace(t.Description));
            Assert.False(string.IsNullOrWhiteSpace(t.Effect));
        });
    }

    [Fact]
    public void All_HagsExigeAdminEReiniciar()
    {
        var hags = WindowsTweaks.All().Single(t => t.Id == "hags");
        Assert.True(hags.NeedsAdmin);
        Assert.True(hags.NeedsRestart);
        Assert.Equal("REQUER ADMINISTRADOR · REQUER REINICIAR", hags.Badge);
    }

    [Theory]
    [InlineData(false, false, "")]
    [InlineData(true, false, "REQUER ADMINISTRADOR")]
    [InlineData(false, true, "REQUER REINICIAR")]
    [InlineData(true, true, "REQUER ADMINISTRADOR · REQUER REINICIAR")]
    public void Badge_CombinaSelos(bool admin, bool restart, string expected) =>
        Assert.Equal(expected, new Tweak { NeedsAdmin = admin, NeedsRestart = restart }.Badge);

    [Fact]
    public void RestoreNeedsAdmin_SoSeAjusteAdminFoiAlterado()
    {
        var tweaks = new[]
        {
            new Tweak { Id = "hags", NeedsAdmin = true },
            new Tweak { Id = "gamemode" },
        };
        var settings = new AppSettings();
        Assert.False(WindowsTweaks.RestoreNeedsAdmin(tweaks, settings));

        settings.TweakBackup["gamemode"] = "1";
        Assert.False(WindowsTweaks.RestoreNeedsAdmin(tweaks, settings));

        settings.TweakBackup["hags"] = "1";
        Assert.True(WindowsTweaks.RestoreNeedsAdmin(tweaks, settings));
    }

    [Fact]
    public void RestoreAll_SucessoLimpaBackupESalva()
    {
        var settings = new AppSettings();
        settings.TweakBackup["a"] = "1";
        var restored = new List<string>();
        var tweaks = new[]
        {
            new Tweak { Id = "a", Title = "A", Restore = _ => restored.Add("a") },
            new Tweak { Id = "b", Title = "B", Restore = _ => restored.Add("b") },
        };
        bool saved = false;
        var result = WindowsTweaks.RestoreAll(tweaks, settings, _ => saved = true);

        Assert.True(result.FullSuccess);
        // "b" nunca foi alterado (sem backup): não é restaurado nem contado.
        Assert.Equal(new[] { "a" }, result.Restored);
        Assert.Equal(new[] { "a" }, restored);
        Assert.Empty(settings.TweakBackup);
        Assert.True(saved);
    }

    [Fact]
    public void RestoreAll_BackupComSufixoContaComoAlterado()
    {
        var settings = new AppSettings();
        settings.TweakBackup["gamedvr.a"] = "1";
        settings.TweakBackup["gamedvr.b"] = "0";
        var tweaks = new[]
        {
            new Tweak { Id = "gamedvr", Title = "Game DVR", Restore = _ => { } },
        };
        var result = WindowsTweaks.RestoreAll(tweaks, settings, _ => { });
        Assert.True(result.FullSuccess);
        Assert.Equal(new[] { "gamedvr" }, result.Restored);
    }

    [Fact]
    public void RestoreAll_FalhaParcialPreservaBackup()
    {
        var settings = new AppSettings();
        settings.TweakBackup["a"] = "1";
        settings.TweakBackup["b"] = "1";
        var tweaks = new[]
        {
            new Tweak { Id = "a", Title = "Ajuste A", Restore = _ => { } },
            new Tweak { Id = "b", Title = "Ajuste B", Restore = _ => throw new InvalidOperationException("sem permissão") },
        };
        var result = WindowsTweaks.RestoreAll(tweaks, settings, _ => { });

        Assert.False(result.FullSuccess);
        Assert.Equal(new[] { "a" }, result.Restored);
        Assert.Equal(new[] { "Ajuste B: sem permissão" }, result.Failed);
        Assert.Equal("1", settings.TweakBackup["a"]);
    }

    [Fact]
    public void Tweak_RefreshUsaLeituraENotifica()
    {
        var tweak = new Tweak { Read = () => true };
        var notified = new List<string?>();
        tweak.PropertyChanged += (_, e) => notified.Add(e.PropertyName);
        tweak.Refresh();
        Assert.True(tweak.IsOn);
        Assert.Contains(nameof(Tweak.IsOn), notified);

        // Leitura conhecida falsa continua desligado, sem exceção.
        var off = new Tweak { Read = () => false, IsOn = true };
        off.Refresh();
        Assert.False(off.IsOn);
    }

    [Fact]
    public void MouseValues_Ligado_SempreZero()
    {
        Assert.Equal(new[] { "0", "0", "0" },
            WindowsTweaks.MouseValues(true, new string?[] { "1", "3", "7" }));
        Assert.Equal(new[] { "0", "0", "0" },
            WindowsTweaks.MouseValues(true, Array.Empty<string?>()));
    }

    [Fact]
    public void MouseValues_Desligado_ReaplicaLimiaresDoUsuario()
    {
        // C-12: quem tinha limiares próprios não os perde para o padrão
        // do Windows (1/6/10) ao religar a aceleração pelo interruptor.
        Assert.Equal(new[] { "1", "3", "7" },
            WindowsTweaks.MouseValues(false, new string?[] { "1", "3", "7" }));
        Assert.Equal(new[] { "2", "4", "9" },
            WindowsTweaks.MouseValues(false, new string?[] { "2", "4", "9" }));
    }

    [Fact]
    public void MouseValues_Desligado_SemBackup_UsaPadraoDoWindows()
    {
        Assert.Equal(new[] { "1", "6", "10" },
            WindowsTweaks.MouseValues(false, Array.Empty<string?>()));
        Assert.Equal(new[] { "1", "6", "10" },
            WindowsTweaks.MouseValues(false, new string?[] { null, null, null }));
        // Backup parcial: o padrão só preenche o que falta.
        Assert.Equal(new[] { "1", "3", "10" },
            WindowsTweaks.MouseValues(false, new string?[] { null, "3", null }));
    }

    [Fact]
    public void MouseValues_Desligado_VelocidadeZeroGuardada_NaoMantemDesligado()
    {
        // Backup gravado com a aceleração já desligada (MouseSpeed 0):
        // religar precisa de velocidade diferente de zero, mantendo os
        // limiares guardados do usuário.
        Assert.Equal(new[] { "1", "3", "7" },
            WindowsTweaks.MouseValues(false, new string?[] { "0", "3", "7" }));
    }

    [Fact]
    public void Mouse_WriteUsaValoresDoBackupAnterior()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "WindowsTweaks.cs"));
        Assert.Contains("ApplyMouse(MouseValues(on, anteriores))", fonte);
        Assert.DoesNotContain("var v = on ? MouseOff : MouseOn;", fonte);
    }

    [Fact]
    public void Tweak_LeituraDesconhecida_LancaEPreservaEstado()
    {
        // P-25: null significa "não sei", não "desligado" — lançar faz a
        // tela mostrar "Não foi possível ler" em vez de um desligado
        // silencioso, e o estado anterior não é sobrescrito.
        var unknown = new Tweak { Read = () => null, IsOn = true };
        Assert.Throws<InvalidOperationException>(() => unknown.Refresh());
        Assert.True(unknown.IsOn);
        Assert.Throws<InvalidOperationException>(() => unknown.ReadState());
    }
}
