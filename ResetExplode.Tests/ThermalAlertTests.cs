using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Alerta térmico sustentado: 30 s acima do limiar, um por episódio com
/// histerese de 5 °C e cooldown de 15 min por componente.
/// </summary>
public sealed class ThermalAlertTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PicoCurto_NaoAlerta_SustentadoAlertaUmaVez()
    {
        var tracker = new ThermalAlertTracker();
        Assert.Empty(tracker.Evaluate(97, 60, T0));
        Assert.Empty(tracker.Evaluate(97, 60, T0.AddSeconds(29)));
        ThermalAlert alert = Assert.Single(tracker.Evaluate(98, 60, T0.AddSeconds(30)));
        Assert.Equal("CPU", alert.Component);
        Assert.Equal(95, alert.Threshold);
        // Continua quente: não repete no mesmo episódio.
        Assert.Empty(tracker.Evaluate(99, 60, T0.AddMinutes(2)));
    }

    [Fact]
    public void HistereseERearme_ComCooldown()
    {
        var tracker = new ThermalAlertTracker();
        tracker.Evaluate(96, null, T0);
        Assert.Single(tracker.Evaluate(96, null, T0.AddSeconds(31)));
        // Cai para 92 (abaixo do limiar, acima do rearme 90): episódio segue.
        Assert.Empty(tracker.Evaluate(92, null, T0.AddMinutes(1)));
        Assert.Empty(tracker.Evaluate(97, null, T0.AddMinutes(2)));
        Assert.Empty(tracker.Evaluate(97, null, T0.AddMinutes(3)));
        // Esfria de verdade (rearma), mas o cooldown de 15 min segura.
        Assert.Empty(tracker.Evaluate(80, null, T0.AddMinutes(4)));
        Assert.Empty(tracker.Evaluate(97, null, T0.AddMinutes(5)));
        Assert.Empty(tracker.Evaluate(97, null, T0.AddMinutes(6)));
        // Passado o cooldown e sustentado de novo, alerta outra vez.
        Assert.Single(tracker.Evaluate(97, null, T0.AddMinutes(17)));
    }

    [Fact]
    public void GpuTemLimiarProprioEComponentesSaoIndependentes()
    {
        var tracker = new ThermalAlertTracker();
        Assert.Empty(tracker.Evaluate(70, 90, T0));
        ThermalAlert alert = Assert.Single(tracker.Evaluate(70, 91, T0.AddSeconds(30)));
        Assert.Equal("GPU", alert.Component);
        Assert.Equal(88, alert.Threshold);
    }

    [Fact]
    public void LeituraAusenteOuImplausivel_ZeraContagem()
    {
        var tracker = new ThermalAlertTracker();
        tracker.Evaluate(97, null, T0);
        Assert.Empty(tracker.Evaluate(null, null, T0.AddSeconds(20)));
        Assert.Empty(tracker.Evaluate(97, null, T0.AddSeconds(40)));
        Assert.Single(tracker.Evaluate(97, null, T0.AddSeconds(71)));

        var outro = new ThermalAlertTracker();
        outro.Evaluate(double.NaN, 500, T0);
        Assert.Empty(outro.Evaluate(double.NaN, 500, T0.AddMinutes(2)));
    }

    [Fact]
    public void Reset_ZeraEpisodioSemApagarCooldown()
    {
        var tracker = new ThermalAlertTracker();
        tracker.Evaluate(97, null, T0);
        tracker.Reset();
        Assert.Empty(tracker.Evaluate(97, null, T0.AddSeconds(31)));
        Assert.Single(tracker.Evaluate(97, null, T0.AddSeconds(62)));
    }

    [Fact]
    public void Configuracao_AlertasLigadosPorPadrao()
    {
        Assert.True(new AppSettings().ThermalAlertsEnabled);
        string text = ThermalAlertTracker.Describe(new ThermalAlert("CPU", 97.4, 95));
        Assert.Contains("CPU a 97 °C", text);
        Assert.Contains("limiar 95 °C", text);
        // MF-ANCORA-ROTULO-GENERICO: o limiar se apresenta como
        // faixa de referencia geral, nunca como limite do modelo.
        Assert.Contains("faixa de referência geral", text);
        Assert.Contains("não o limite oficial do seu modelo", text);
    }
}
