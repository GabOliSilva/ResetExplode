using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ESTADO-CANCELADO-PADRAO (E1-06, A3): o padrao de tres
/// desfechos nomeados existe como texto puro unico, e os dois
/// cancelamentos de corrida que diziam so "Cancelado."/"Teste
/// cancelado." passam por ele.
/// </summary>
public sealed class OperationOutcomePadraoTests
{
    private static string ReadSource(string name)
    {
        string baseDir = AppContext.BaseDirectory;
        DirectoryInfo? dir = new(baseDir);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ResetExplode.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, name));
    }

    [Fact]
    public void TresDesfechos_TextosDistintosENomeados()
    {
        Assert.Equal("Concluído: teste de rede.",
            OperationOutcomeText.Describe(OperationOutcome.Concluido, "teste de rede"));
        Assert.Equal("Cancelado por você: teste de rede.",
            OperationOutcomeText.Describe(OperationOutcome.Cancelado, "teste de rede"));
        Assert.Equal("Falhou: teste de rede — sem conexão.",
            OperationOutcomeText.Describe(OperationOutcome.Falhou, "teste de rede", "sem conexão"));
    }

    [Fact]
    public void Falhou_SemMotivo_NaoInventaMotivo()
    {
        Assert.Equal("Falhou: operação.",
            OperationOutcomeText.Describe(OperationOutcome.Falhou, null));
        Assert.Equal("Falhou: operação.",
            OperationOutcomeText.Describe(OperationOutcome.Falhou, " ", " "));
    }

    [Fact]
    public void Operacao_ComEspacos_EAparada()
    {
        Assert.Equal("Cancelado por você: varredura.",
            OperationOutcomeText.Describe(OperationOutcome.Cancelado, "  varredura  "));
    }

    [Fact]
    public void FluxosDeCorrida_UsamOPadrao()
    {
        string scan = ReadSource("MainWindow.DiskScan.cs");
        Assert.Contains(
            "OperationOutcomeText.Describe(OperationOutcome.Cancelado, \"verificação de superfície do disco\")",
            scan);
        Assert.DoesNotContain("DiskStatus.Text = \"Cancelado.\"", scan);

        string net = ReadSource("MainWindow.Net.cs");
        Assert.Contains(
            "OperationOutcomeText.Describe(OperationOutcome.Cancelado, \"teste de rede\")",
            net);
        Assert.DoesNotContain("NetStatus.Text = \"Teste cancelado.\"", net);
    }
}
