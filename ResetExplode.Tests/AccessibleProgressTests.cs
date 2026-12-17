using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Progresso acessível: fração interna para percentual consultável.</summary>
public sealed class AccessibleProgressTests
{
    [Theory]
    [InlineData(0, 2, 0)]   // removido o primeiro: foco no que ocupou o lugar
    [InlineData(1, 2, 1)]
    [InlineData(2, 2, 1)]   // removido o último: foco no novo último
    [InlineData(0, 0, -1)]  // sem restantes: ação vizinha
    [InlineData(-1, 3, 0)]  // índice inválido não quebra
    [InlineData(5, 0, -1)]
    public void TerminalFocusIndex_DestinoAposRemover(
        int removed, int remaining, int expected) =>
        Assert.Equal(expected,
            AccessibleProgress.TerminalFocusIndex(removed, remaining));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.25, 25)]
    [InlineData(0.5, 50)]
    [InlineData(1, 100)]
    [InlineData(-0.5, 0)]
    [InlineData(1.5, 100)]
    public void Percentual_ConverteELimita(double fraction, double expected) =>
        Assert.Equal(expected, AccessibleProgress.Percent(fraction));

    [Fact]
    public void Percentual_ValoresNaoFinitosSaoSeguros()
    {
        Assert.Equal(0, AccessibleProgress.Percent(double.NaN));
        Assert.Equal(100, AccessibleProgress.Percent(double.PositiveInfinity));
        Assert.Equal(0, AccessibleProgress.Percent(double.NegativeInfinity));
    }

    [Fact]
    public void NomeDaAcao_AcompanhaOEstado()
    {
        Assert.Equal("INICIAR benchmark de CPU",
            AccessibleProgress.ActionName("INICIAR benchmark de CPU", "PARAR benchmark de CPU", false));
        Assert.Equal("PARAR benchmark de CPU",
            AccessibleProgress.ActionName("INICIAR benchmark de CPU", "PARAR benchmark de CPU", true));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.24, 0)]
    [InlineData(0.25, 25)]
    [InlineData(0.74, 50)]
    [InlineData(0.99, 75)]
    [InlineData(1, 100)]
    [InlineData(double.NaN, 0)]
    public void Marco_Quartos(double fraction, int expected) =>
        Assert.Equal(expected, AccessibleProgress.Milestone(fraction));

    [Theory]
    [InlineData("disco-benchmark", "Progresso do benchmark de disco")]
    [InlineData("disco-superficie", "Progresso da verificação de superfície do disco")]
    [InlineData("drivers-verificar", "Progresso da verificação de drivers")]
    [InlineData("drivers-instalar", "Progresso do download e instalação do driver")]
    [InlineData("drivers-wu-buscar", "Progresso da busca de drivers no Windows Update")]
    [InlineData("drivers-wu-instalar", "Progresso da instalação de drivers do Windows Update")]
    [InlineData("drivers-backup", "Progresso do backup de drivers")]
    [InlineData("desconhecida", "Progresso da tarefa")]
    [InlineData("", "Progresso da tarefa")]
    public void NomeDoProgresso_SegueATarefa(string task, string expected) =>
        Assert.Equal(expected, AccessibleProgress.ProgressName(task));

    [Fact]
    public void NomeRestaurarRemovidos_IncluiContagem()
    {
        Assert.Equal("RESTAURAR REMOVIDOS da inicialização",
            StartupPresentation.RestoreAccessibleName(0));
        Assert.Equal("RESTAURAR REMOVIDOS da inicialização (3)",
            StartupPresentation.RestoreAccessibleName(3));
    }

    [Theory]
    [InlineData("Cancelado.", "Cancelado.", true)]
    [InlineData("Cancelado.", "Concluído.", false)]
    [InlineData("", "Cancelado.", false)]
    [InlineData(null, "Cancelado.", false)]
    [InlineData("Cancelado.", "", false)]
    [InlineData("Cancelado.", null, false)]
    public void TerminalRepetido_PrecisaLimparParaSerRelido(string? previous, string? next, bool expected) =>
        Assert.Equal(expected, AccessibleProgress.NeedsClear(previous, next));

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void Foco_SoVoltaParaQuemTinhaAoDesabilitar(bool wasFocused, bool nowEnabled, bool expected) =>
        Assert.Equal(expected, AccessibleProgress.ShouldRestoreFocus(wasFocused, nowEnabled));

    [Fact]
    public void Anuncio_SoEmMarcoNovoSemSpam()
    {
        Assert.False(AccessibleProgress.ShouldAnnounce(0, 0.10));
        Assert.True(AccessibleProgress.ShouldAnnounce(0, 0.30));
        Assert.False(AccessibleProgress.ShouldAnnounce(25, 0.30));
        Assert.False(AccessibleProgress.ShouldAnnounce(25, 0.10)); // regressão não anuncia
        Assert.False(AccessibleProgress.ShouldAnnounce(75, 1.0));  // fim é texto terminal
        Assert.Equal("Instalação de aplicativos: 50% concluído.",
            AccessibleProgress.AnnouncementText("Instalação de aplicativos", 0.62));
    }

    [Fact]
    public void Foco_PararSoRecebeSeFocoEstavaNoConjuntoDesabilitado()
    {
        Assert.True(AccessibleProgress.ShouldFocusStop(true));
        Assert.False(AccessibleProgress.ShouldFocusStop(false));
        // Guarda: EnableRestoringFocus no PARAR era no-op (ele nunca foi
        // desabilitado com foco); o foco vai direto e condicional.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach ((string arquivo, string parar) in new[]
                 {
                     ("MainWindow.Driver.cs", "BtnDrvStop"),
                     ("MainWindow.Maker.cs", "BtnMakerStop"),
                 })
        {
            string fonte = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.DoesNotContain($"EnableRestoringFocus({parar})", fonte);
            Assert.Contains($"{parar}.Focus();", fonte);
        }
    }

    [Fact]
    public void Foco_NaoRoubaDeQuemJaSeMoveu()
    {
        Assert.True(AccessibleProgress.ShouldRestoreFocus(true, true, focusLost: true));
        Assert.False(AccessibleProgress.ShouldRestoreFocus(true, true, focusLost: false));
    }
}
