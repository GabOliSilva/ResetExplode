using Xunit;

namespace ResetExplode.Tests;

/// <summary>Gravação de sessão de sensores: limites, saneamento, resumo e CSV.</summary>
public sealed class SensorSessionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 1, 0, 0, TimeSpan.FromHours(-3));

    private static SensorSample Sample(int seconds, double? cpuTemp = 60) => new(
        T0.AddSeconds(seconds), cpuTemp, 55, 40, 70, 65, 120);

    [Fact]
    public void Gravar_ResumoComMinimoMediaMaximo()
    {
        var recorder = new SensorSessionRecorder();
        Assert.False(recorder.Add(Sample(0))); // fora de gravação
        recorder.Start(T0);
        Assert.True(recorder.Add(Sample(0, 50)));
        Assert.True(recorder.Add(Sample(1, 70)));
        Assert.True(recorder.Add(Sample(2, null)));
        Assert.True(recorder.Mark("começou a travar", T0.AddSeconds(1)));
        SessionSummary summary = recorder.Stop(T0.AddSeconds(3));

        Assert.False(recorder.IsRecording);
        Assert.Equal(3, summary.SampleCount);
        Assert.Equal(1, summary.MarkerCount);
        Assert.Equal(TimeSpan.FromSeconds(2), summary.Duration);
        Assert.NotNull(summary.CpuTemperature);
        Assert.Equal(50, summary.CpuTemperature!.Min);
        Assert.Equal(60, summary.CpuTemperature.Average);
        Assert.Equal(70, summary.CpuTemperature.Max);
        Assert.Equal(2, summary.CpuTemperature.Count);
        Assert.Contains("3 amostras", SensorSessionRecorder.Describe(summary));
    }

    [Fact]
    public void Describe_SemTemperaturaCpuExplicaAusencia()
    {
        // Validação real: 146 amostras sem temp/consumo/clock de CPU
        // (notebook Intel sem elevação) e resumo mudo sobre a ausência.
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(new SensorSample(T0, null, 51, 41, 0, null, 1.7));
        string text = SensorSessionRecorder.Describe(recorder.Stop(T0));
        Assert.Contains("Temperatura da CPU sem leitura", text);
        Assert.Contains("não zero", text);
        Assert.Contains("GPU até 51 °C", text);
    }

    [Fact]
    public void ValorImplausivel_ViraAusencia()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(new SensorSample(T0, 999, -5, 150, double.NaN, 5000, -1));
        SessionSummary summary = recorder.Stop(T0);
        Assert.Null(summary.CpuTemperature);
        Assert.Null(summary.GpuTemperature);
        Assert.Null(summary.CpuLoad);
        Assert.Null(summary.GpuLoad);
        Assert.Null(summary.CpuPower);
        Assert.Null(summary.GpuPower);
    }

    [Fact]
    public void LimiteDeAmostras_ParaSemApagarComeco()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        for (int i = 0; i < SensorSessionRecorder.MaxSamples; i++)
            Assert.True(recorder.Add(Sample(i)));
        Assert.True(recorder.IsFull);
        Assert.False(recorder.Add(Sample(SensorSessionRecorder.MaxSamples)));
        Assert.Equal(T0, recorder.Samples[0].At);
    }

    [Fact]
    public void Marcador_RotuloSaneadoELimite()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        Assert.True(recorder.Mark("  travou; aqui\nagora  ", T0));
        Assert.Equal("travou  aqui agora", recorder.Markers[0].Label);
        Assert.True(recorder.Mark("", T0));
        Assert.Equal("Marcador", recorder.Markers[1].Label);
        Assert.True(recorder.Mark(new string('a', 200), T0));
        Assert.Equal(SensorSessionRecorder.MaxLabelChars, recorder.Markers[2].Label.Length);
        for (int i = recorder.Markers.Count; i < SensorSessionRecorder.MaxMarkers; i++)
            Assert.True(recorder.Mark("m", T0));
        Assert.False(recorder.Mark("extra", T0));
    }

    [Fact]
    public void Csv_OrdemDeTempoECulturaInvariante()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(Sample(0, 60.5));
        recorder.Mark("pico", T0.AddSeconds(1));
        recorder.Add(Sample(2, 61));
        string csv = recorder.ToCsv();
        string[] lines = csv.TrimEnd('\n').Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.StartsWith("instante;cpu_temp_c", lines[0]);
        Assert.Contains("60.5", lines[1]);
        Assert.EndsWith(";pico", lines[2]);
        Assert.Contains("61.0", lines[3]);
        Assert.DoesNotContain("60,5", csv);
    }

    [Fact]
    public void Reiniciar_LimpaSessaoAnterior()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(Sample(0));
        recorder.Mark("x", T0);
        recorder.Stop(T0.AddSeconds(1));
        recorder.Start(T0.AddMinutes(5));
        Assert.Empty(recorder.Samples);
        Assert.Empty(recorder.Markers);
        Assert.True(recorder.IsRecording);
    }

    [Fact]
    public void Restaurar_SaneiaAmostraEMarcadorComoNaGravacao()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Restore(
            new[]
            {
                new SensorSample(T0, double.NaN, 9999, -1, 150,
                    double.PositiveInfinity, 120),
            },
            new[] { new SessionMarker(T0, "x\n=1+1;y") },
            T0);
        SessionSummary summary = recorder.Summarize(T0);
        Assert.Null(summary.CpuTemperature);
        Assert.Null(summary.GpuTemperature);
        Assert.Null(summary.CpuLoad);
        Assert.Null(summary.GpuLoad);
        Assert.Null(summary.CpuPower);
        Assert.NotNull(summary.GpuPower);
        string csv = recorder.ToCsv();
        Assert.DoesNotContain("NaN", csv);
        Assert.DoesNotContain("9999", csv);
        // Uma linha por amostra/marcador: o rótulo não injeta linha nova.
        Assert.Equal(3, csv.TrimEnd('\n').Split('\n').Length);
    }

    [Fact]
    public void SanitizeLabel_EmojiNaFronteiraNaoParteSurrogate()
    {
        // 79 letras + emoji (par de surrogates) cruzando o corte de 80:
        // o corte antigo deixava meio emoji (Unicode inválido no CSV).
        string label = new string('a', 79) + "\U0001F600" + "fim";
        string clean = SensorSessionRecorder.SanitizeLabel(label);
        Assert.False(char.IsHighSurrogate(clean[^1]));
        Assert.Equal(79, clean.Length);
    }
}
