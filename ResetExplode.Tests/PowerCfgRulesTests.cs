using Xunit;

namespace ResetExplode.Tests;

/// <summary>powercfg com falha nunca vira sucesso declarado.</summary>
public sealed class PowerCfgRulesTests
{
    [Fact]
    public void OutputOrThrow_SucessoDevolveSaida() =>
        Assert.Equal("ok", PowerCfgRules.OutputOrThrow(
            new ExternalProcessResult(0, "ok", "", false, false), "ler o plano"));

    [Theory]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    public void OutputOrThrow_FalhaOuTimeoutLanca(int exitCode, bool timedOut) =>
        Assert.Throws<InvalidOperationException>(() =>
            PowerCfgRules.OutputOrThrow(
                new ExternalProcessResult(exitCode, "", "erro", timedOut, false),
                "restaurar o plano"));

    [Fact]
    public void Chamadores_ConferemResultadoDoPowerCfg()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string launcher = File.ReadAllText(Path.Combine(raiz, "GameLauncher.cs"));
        string tweaks = File.ReadAllText(Path.Combine(raiz, "WindowsTweaks.cs"));
        Assert.Contains("PowerCfgRules.OutputOrThrow", launcher);
        Assert.Contains("PowerCfgRules.OutputOrThrow", tweaks);
        // Sem plano anterior conhecido, o jogo não ativa alto desempenho
        // (não haveria o que restaurar) e o ajuste não grava backup nulo.
        Assert.Contains("oldPlan == null", launcher);
        Assert.DoesNotContain("s.TweakBackup[\"power\"] = ActiveScheme();", tweaks);
    }

    // ---- G-E5: extração do nome do powercfg (Bloco E-C) ----
    // Amostras nos formatos reais pt-BR e en-US do /getactivescheme.
    [Theory]
    [InlineData("Esquema de energia: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado)",
        "381b4222-f694-41f0-9685-ff5bb260df2e", "Equilibrado")]
    [InlineData("Power Scheme GUID: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (High performance)",
        "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "High performance")]
    [InlineData("Esquema de energia: A1841308-3541-4FAB-BC81-F71556F20B4A  (Alto desempenho)",
        "a1841308-3541-4fab-bc81-f71556f20b4a", "Alto desempenho")]
    public void ParseActiveScheme_NomeEGuid(string saida, string guid, string nome)
    {
        var r = PowerCfgRules.ParseActiveScheme(saida);
        Assert.NotNull(r);
        Assert.Equal(guid, r.Value.Guid);
        Assert.Equal(nome, r.Value.Name);
        // O GUID nunca volta disfarçado de nome (plantado da spec).
        Assert.NotEqual(r.Value.Guid, r.Value.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Esquema de energia: ")]
    [InlineData("381b4222-f694-41f0-9685-ff5bb260df2e")] // GUID sem nome
    [InlineData("(Equilibrado)")]                        // nome sem GUID
    [InlineData("Esquema de energia: 381b4222-f694-41f0-9685-ff5bb260df2e  ()")]
    public void ParseActiveScheme_FormatoInesperadoDevolveNull(string? saida) =>
        Assert.Null(PowerCfgRules.ParseActiveScheme(saida));

    [Fact]
    public void ParseActiveSchemeFromList_ItemMarcadoComoAtivo()
    {
        const string lista =
            "Esquemas de energia existentes (* = Ativo)\n" +
            "-----------------------------------\n" +
            "GUID do esquema de energia: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado)\n" +
            "GUID do esquema de energia: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto desempenho) *\n";
        var r = PowerCfgRules.ParseActiveSchemeFromList(lista);
        Assert.NotNull(r);
        Assert.Equal("Alto desempenho", r.Value.Name);
        Assert.Equal("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", r.Value.Guid);
        Assert.Null(PowerCfgRules.ParseActiveSchemeFromList(
            "GUID do esquema de energia: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado)\n"));
        Assert.Null(PowerCfgRules.ParseActiveSchemeFromList(null));
    }
}
