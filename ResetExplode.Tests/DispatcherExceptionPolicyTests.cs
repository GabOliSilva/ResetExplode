using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DISPATCHER: comportamento da política de escalonamento de
/// exceções da interface — conter o acidente isolado (comportamento
/// histórico: o programa nunca fecha por falha inesperada) e
/// escalonar a falha crítica ou repetida em laço, que a contenção
/// incondicional escondia.
/// </summary>
public sealed class DispatcherExceptionPolicyTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 22, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FalhaIsolada_EContida()
    {
        var policy = new DispatcherExceptionPolicy();
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("x"), T0));
    }

    [Fact]
    public void MesmaFalhaTerceiraVezNaJanela_Escalona()
    {
        var policy = new DispatcherExceptionPolicy();
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("x"), T0));
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("x"), T0.AddSeconds(10)));
        Assert.Equal(DispatcherExceptionDecision.Escalate,
            policy.Register(new InvalidOperationException("x"), T0.AddSeconds(20)));
    }

    [Fact]
    public void FalhasDiferentes_NaoSomamRepeticao()
    {
        var policy = new DispatcherExceptionPolicy();
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("x"), T0));
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("y"), T0.AddSeconds(1)));
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("x"), T0.AddSeconds(2)));
    }

    [Fact]
    public void RepeticaoForaDaJanela_RecomecaAContagem()
    {
        var policy = new DispatcherExceptionPolicy();
        policy.Register(new InvalidOperationException("x"), T0);
        policy.Register(new InvalidOperationException("x"), T0.AddSeconds(10));
        Assert.Equal(DispatcherExceptionDecision.Contain,
            policy.Register(new InvalidOperationException("x"),
                T0 + DispatcherExceptionPolicy.RepetitionWindow + TimeSpan.FromSeconds(1)));
    }

    // CA2201 suprimido só neste fato: a exceção reservada é o DADO de
    // entrada da política (simular a falha real que o WPF entregaria),
    // nunca lançada pelo teste.
#pragma warning disable CA2201
    [Fact]
    public void SemMemoria_EscalonaNaPrimeiraOcorrencia()
    {
        var policy = new DispatcherExceptionPolicy();
        Assert.Equal(DispatcherExceptionDecision.Escalate,
            policy.Register(new OutOfMemoryException(), T0));
        Assert.Equal(DispatcherExceptionDecision.Escalate,
            policy.Register(new InvalidOperationException("embrulho",
                new OutOfMemoryException()), T0));
    }
#pragma warning restore CA2201

    // P0 MF-ENERGIA-XAML: falha de construção de XAML é defeito
    // determinístico e localizado (template/página), não laço do
    // processo: repetir não escalona nunca — o programa segue aberto.
    [Fact]
    public void XamlParseRepetida_NuncaEscalona()
    {
        var policy = new DispatcherExceptionPolicy();
        for (int i = 0; i < 10; i++)
            Assert.Equal(DispatcherExceptionDecision.Contain,
                policy.Register(
                    new System.Windows.Markup.XamlParseException("recurso"),
                    T0.AddSeconds(i)));
    }

    [Fact]
    public void XamlParseAninhada_NuncaEscalona()
    {
        var policy = new DispatcherExceptionPolicy();
        var embrulho = new InvalidOperationException("interface",
            new System.Windows.Markup.XamlParseException("recurso"));
        for (int i = 0; i < 3; i++)
            Assert.Equal(DispatcherExceptionDecision.Contain,
                policy.Register(embrulho, T0.AddSeconds(i)));
    }

    // CA2201 suprimido só neste fato: as exceções reservadas são o
    // DADO de entrada da política, nunca lançadas pelo teste.
#pragma warning disable CA2201
    [Fact]
    public void XamlParseComSemMemoriaInterna_EscalonaNaPrimeira()
    {
        var policy = new DispatcherExceptionPolicy();
        Assert.Equal(DispatcherExceptionDecision.Escalate,
            policy.Register(
                new System.Windows.Markup.XamlParseException("embrulho",
                    new OutOfMemoryException()), T0));
    }
#pragma warning restore CA2201
}
