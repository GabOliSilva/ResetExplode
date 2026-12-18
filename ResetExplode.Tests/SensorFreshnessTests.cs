using System.Diagnostics;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Frescor de sensor: visita velha e grupo congelado contam
/// como ausência; temperatura idêntica com grupo mudando não aborta.</summary>
public sealed class SensorFreshnessTests
{
    private static long Sec(double s) => (long)(s * Stopwatch.Frequency);

    [Fact]
    public void IsFresh_FronteirasENuncaVisitada()
    {
        long now = Sec(100);
        Assert.True(SensorFreshness.IsFresh(now - Sec(3), now));
        Assert.False(SensorFreshness.IsFresh(now - Sec(3.1), now));
        Assert.False(SensorFreshness.IsFresh(0, now));
        Assert.False(SensorFreshness.IsFresh(now + Sec(1), now));
    }

    [Fact]
    public void Effective_VelhaOuGrupoCongeladoViraAusencia()
    {
        long now = Sec(1000);
        // Fresca e grupo mudando: viva.
        Assert.Equal(70f, SensorFreshness.Effective(70f, now, now - Sec(1), 10, now));
        // Visita velha (sumiu da enumeração): ausência.
        Assert.Null(SensorFreshness.Effective(70f, now - Sec(10), now, 10, now));
        // Visitada mas grupo inteiro parado há 31 s sob carga: congelado.
        Assert.Null(SensorFreshness.Effective(70f, now, now - Sec(31), 10, now));
        // Grupo pequeno não congela (um sensor pode ficar idêntico).
        Assert.Equal(70f, SensorFreshness.Effective(70f, now, now - Sec(31), 2, now));
        // Sem carimbo de grupo: só a visita decide.
        Assert.Equal(70f, SensorFreshness.Effective(70f, now, null, 10, now));
        Assert.Null(SensorFreshness.Effective(null, now, now, 10, now));
    }

    [Fact]
    public void IsFresh_GrupoLentoUsaJanelaDaCadencia()
    {
        long now = Sec(100);
        // Disco/rede: frescos dentro da cadência de 5 s + folga.
        Assert.True(SensorFreshness.IsFresh(now - Sec(5), now, HardwareType.Storage));
        Assert.True(SensorFreshness.IsFresh(now - Sec(7), now, HardwareType.Network));
        Assert.False(SensorFreshness.IsFresh(now - Sec(7.1), now, HardwareType.Storage));
        // Grupo rápido NÃO ganha folga: 5 s segue velho (supervisão da CPU intacta).
        Assert.False(SensorFreshness.IsFresh(now - Sec(5), now, HardwareType.Cpu));
        Assert.True(SensorFreshness.IsFresh(now - Sec(3), now, HardwareType.Cpu));
        Assert.False(SensorFreshness.IsFresh(0, now, HardwareType.Storage));
    }

    [Fact]
    public void LinhaDeDisco_SegueFrescaEntreCadencias()
    {
        long now = Stopwatch.GetTimestamp();
        var disk = new SensorRow { HardwareType = HardwareType.Storage, Type = SensorType.Temperature, Name = "Drive Temperature" };
        disk.Update(40f, null, null, now - Sec(5));
        Assert.True(disk.IsFresh(now));
        disk.Update(40f, null, null, now - Sec(8));
        Assert.False(disk.IsFresh(now));
    }

    [Fact]
    public void Cadencia_GrupoLentoACadaCincoRapidoSempre()
    {
        for (long t = 0; t < 12; t++)
            Assert.True(SensorMonitor.ShouldUpdateOnTick(HardwareType.Cpu, t));
        Assert.True(SensorMonitor.ShouldUpdateOnTick(HardwareType.Storage, 0));
        Assert.False(SensorMonitor.ShouldUpdateOnTick(HardwareType.Storage, 1));
        Assert.False(SensorMonitor.ShouldUpdateOnTick(HardwareType.Network, 4));
        Assert.True(SensorMonitor.ShouldUpdateOnTick(HardwareType.Network, 5));
        Assert.True(SensorMonitor.ShouldUpdateOnTick(HardwareType.Storage, 10));
    }

    [Fact]
    public void Fingerprint_MudaComQualquerValor()
    {
        long a = SensorFreshness.Fingerprint(new float?[] { 70f, 50f, null });
        Assert.Equal(a, SensorFreshness.Fingerprint(new float?[] { 70f, 50f, null }));
        Assert.NotEqual(a, SensorFreshness.Fingerprint(new float?[] { 70f, 51f, null }));
        Assert.NotEqual(a, SensorFreshness.Fingerprint(new float?[] { 70f, 50f, 1f }));
        // Não-finito já vira null no SensorRow: mesma marca de ausência.
        Assert.Equal(a, SensorFreshness.Fingerprint(new float?[] { 70f, 50f, float.NaN }));
    }

    [Fact]
    public void CpuTemperature_PrincipalVelhaCaiParaNucleoFresco()
    {
        long now = Stopwatch.GetTimestamp();
        var package = new SensorRow { HardwareType = HardwareType.Cpu, Type = SensorType.Temperature, Name = "CPU Package" };
        package.Update(50f, null, null, now - Sec(30));
        var core = new SensorRow { HardwareType = HardwareType.Cpu, Type = SensorType.Temperature, Name = "CPU Core #1" };
        core.Update(85f, null, null, now);
        Assert.Equal(85f, SensorMonitor.SelectCpuTemperature(new[] { package, core }, now));
        core.Update(85f, null, null, now - Sec(30));
        Assert.Null(SensorMonitor.SelectCpuTemperature(new[] { package, core }, now));
    }

    [Fact]
    public void GpuTemp_CoreVelhaCaiParaOutraFresca()
    {
        long now = Stopwatch.GetTimestamp();
        var core = new SensorRow { Hardware = "RX", Type = SensorType.Temperature, Name = "GPU Core" };
        core.Update(40f, null, null, now - Sec(30));
        var hot = new SensorRow { Hardware = "RX", Type = SensorType.Temperature, Name = "GPU Hot Spot" };
        hot.Update(80f, null, null, now);
        Assert.Equal(80f, MainGpuSensorRules.Temp(new[] { core, hot }, "RX", now));
    }
}

