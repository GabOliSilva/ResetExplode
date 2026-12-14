using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fonte do despertar só por categoria fechada: texto bruto com nome de
/// usuário/dispositivo/tarefa nunca é reproduzido.
/// </summary>
public sealed class WakeSourceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Power Button", "Botao")]
    [InlineData("Timer - \\Microsoft\\Windows\\UpdateOrchestrator\\Reboot de gabriel",
        "Timer")]
    [InlineData("Realtek PCIe GbE Family Controller (rede)", "Rede")]
    [InlineData("USB Root Hub (USB\\VID_1234) teclado do gabriel",
        "Dispositivo")]
    [InlineData("Lid", "Tampa")]
    [InlineData("Unknown", "Desconhecida")]
    [InlineData("", "Desconhecida")]
    [InlineData(null, "Desconhecida")]
    [InlineData("coisa qualquer do gabriel", "Desconhecida")]
    public void Classify_SoCategoriaSemTextoBruto(string? raw, string expected)
    {
        WakeSourceCategory category = WakeSource.Classify(raw);
        Assert.Equal(expected, category.ToString());
        Assert.DoesNotContain("gabriel", WakeSource.Label(category),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LinhaDoTempoEMostraCategoriaSemInventar()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddHours(-3),
                "Microsoft-Windows-Kernel-Power", 42),
            new WindowsEventSample(Now.AddHours(-2),
                "Microsoft-Windows-Kernel-Power", 107),
            new WindowsEventSample(Now.AddHours(-2).AddMinutes(1),
                "Microsoft-Windows-Power-Troubleshooter", 1,
                WakeSource: WakeSourceCategory.Timer),
            new WindowsEventSample(Now.AddHours(-1),
                "Microsoft-Windows-Kernel-Power", 42),
            new WindowsEventSample(Now.AddMinutes(-30),
                "Microsoft-Windows-Power-Troubleshooter", 1),
        };
        var entries = EpisodeTimeline.Build(events,
            Array.Empty<PowerExperimentRun>(), Array.Empty<SessionMarker>(), Now);
        Assert.Contains(entries, e => e.Text.Contains("PC acordou (timer/tarefa agendada)"));
        Assert.Contains(entries, e => e.Text == "PC acordou (sono de 30 min)" ||
                                      e.Text.StartsWith("PC acordou (sono", StringComparison.Ordinal));
        string context = ShutdownContext.Describe(ShutdownContext.Analyze(events, Now));
        Assert.Contains("fonte do despertar: timer/tarefa agendada 1x", context);
    }
}
