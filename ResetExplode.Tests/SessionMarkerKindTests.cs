using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Marcadores tipados da sessão: tipo em lista fechada, gravado como
/// prefixo no rótulo do CSV/diário, com arquivo antigo legível.
/// </summary>
public sealed class SessionMarkerKindTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 4, 0, 0, TimeSpan.FromHours(-3));

    [Theory]
    [InlineData(SessionMarkerKind.InicioCarga, "inicio-carga")]
    [InlineData(SessionMarkerKind.Travamento, "travamento")]
    [InlineData(SessionMarkerKind.TelaApagou, "tela-apagou")]
    [InlineData(SessionMarkerKind.CliqueBarulho, "clique-barulho")]
    public void Tipo_IdaEVoltaPeloRotuloGravado(
        SessionMarkerKind kind, string token)
    {
        var marker = new SessionMarker(T0, "aconteceu aqui", kind);
        string stored = SessionMarkerKinds.Encode(marker);
        Assert.Equal($"[{token}] aconteceu aqui", stored);
        (SessionMarkerKind decodedKind, string label) =
            SessionMarkerKinds.Decode(stored);
        Assert.Equal(kind, decodedKind);
        Assert.Equal("aconteceu aqui", label);
    }

    [Fact]
    public void RotuloAntigoSemPrefixo_ViraMarcadorGeral()
    {
        (SessionMarkerKind kind, string label) =
            SessionMarkerKinds.Decode("começou a travar");
        Assert.Equal(SessionMarkerKind.Geral, kind);
        Assert.Equal("começou a travar", label);
        Assert.Equal("começou a travar", SessionMarkerKinds.Encode(
            new SessionMarker(T0, "começou a travar")));
    }

    [Fact]
    public void TokenDesconhecido_NaoInventaTipo()
    {
        (SessionMarkerKind kind, string label) =
            SessionMarkerKinds.Decode("[explosao] barulho forte");
        Assert.Equal(SessionMarkerKind.Geral, kind);
        Assert.Equal("[explosao] barulho forte", label);
    }

    [Fact]
    public void PrefixoSemTexto_UsaNomeDoTipo()
    {
        (SessionMarkerKind kind, string label) =
            SessionMarkerKinds.Decode("[TELA-APAGOU]");
        Assert.Equal(SessionMarkerKind.TelaApagou, kind);
        Assert.Equal("Tela apagou", label);
    }

    [Fact]
    public void Gravar_TipoSemRotuloUsaNomeDoTipoETipoInvalidoViraGeral()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        Assert.True(recorder.Mark("", T0, SessionMarkerKind.Travamento));
        Assert.Equal(SessionMarkerKind.Travamento, recorder.Markers[0].Kind);
        Assert.Equal("Travamento", recorder.Markers[0].Label);
        Assert.True(recorder.Mark("x", T0, (SessionMarkerKind)99));
        Assert.Equal(SessionMarkerKind.Geral, recorder.Markers[1].Kind);
    }

    [Fact]
    public void CsvEImportacao_PreservamTipo()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(new SensorSample(T0, 60, 55, 40, 90, 65, 150));
        recorder.Mark("clique da fonte", T0.AddSeconds(1),
            SessionMarkerKind.CliqueBarulho);
        recorder.Add(new SensorSample(T0.AddSeconds(2), 61, 56, 41, 91, 66, 151));
        string csv = recorder.ToCsv();
        Assert.Contains("[clique-barulho] clique da fonte", csv);

        ImportedSession? imported = SessionCsvImport.Parse(csv);
        Assert.NotNull(imported);
        Assert.Single(imported!.Markers);
        Assert.Equal(SessionMarkerKind.CliqueBarulho, imported.Markers[0].Kind);
        Assert.Equal("clique da fonte", imported.Markers[0].Label);
    }

    [Fact]
    public void Diario_PreservaTipoERecuperaAntigoComoGeral()
    {
        string[] lines =
        {
            SessionJournal.StartLine("sessao-teste", T0),
            SessionJournal.MarkerLine(new SessionMarker(
                T0.AddSeconds(5), "abri o jogo", SessionMarkerKind.InicioCarga)),
            // Linha no formato antigo, sem prefixo de tipo.
            $"marcador;{T0.AddSeconds(9):yyyy-MM-ddTHH:mm:ss.fffzzz};marcador antigo",
            SessionJournal.StopLine(T0.AddSeconds(10)),
        };
        RecoveredSession? recovered = SessionJournal.Recover(lines);
        Assert.NotNull(recovered);
        Assert.Equal(2, recovered!.Markers.Count);
        Assert.Equal(SessionMarkerKind.InicioCarga, recovered.Markers[0].Kind);
        Assert.Equal("abri o jogo", recovered.Markers[0].Label);
        Assert.Equal(SessionMarkerKind.Geral, recovered.Markers[1].Kind);
        Assert.Equal("marcador antigo", recovered.Markers[1].Label);
    }

    [Fact]
    public void Restaurar_SaneiaRotuloETipoInvalido()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Restore(
            Array.Empty<SensorSample>(),
            new[] { new SessionMarker(T0, "  a;b  ", (SessionMarkerKind)42) },
            T0);
        Assert.Equal(SessionMarkerKind.Geral, recorder.Markers[0].Kind);
        Assert.Equal("a b", recorder.Markers[0].Label);
    }
}
