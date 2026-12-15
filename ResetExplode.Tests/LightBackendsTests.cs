using System.Text;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Pontes de iluminação: protocolo binário do OpenRGB e regras do Razer
/// Chroma, sem servidor nem Synapse.
/// </summary>
public sealed class LightBackendsTests
{
    [Fact]
    public void LightDevice_ToleraNulos()
    {
        var d = new LightDevice { Id = "x", LedX = null! };
        Assert.Equal(0, d.LedCount);
        Assert.Equal("|x", d.Key);
    }

    [Fact]
    public void Header_IdaEVoltaEValidacao()
    {
        byte[] h = OpenRgbBackend.BuildHeader(2, 1050, 14);
        Assert.Equal(16, h.Length);
        Assert.True(OpenRgbBackend.TryParseHeader(h, out uint dev, out uint type, out int size));
        Assert.Equal((2u, 1050u, 14), (dev, type, size));
        h[0] = (byte)'X';
        Assert.False(OpenRgbBackend.TryParseHeader(h, out _, out _, out _));
        Assert.False(OpenRgbBackend.TryParseHeader(new byte[8], out _, out _, out _));
        byte[] huge = OpenRgbBackend.BuildHeader(0, 1, int.MaxValue);
        Assert.False(OpenRgbBackend.TryParseHeader(huge, out _, out _, out _));
    }

    [Fact]
    public void OpenRgb_ConexaoRecusadaViraServidorDesligado()
    {
        // Porta livre recém-fechada em loopback: recusa imediata, sem
        // AggregateException nem tarefa pendente sem observação.
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var backend = new OpenRgbBackend();
        var (devices, status) = backend.Connect("127.0.0.1", port);
        Assert.Empty(devices);
        // Recusa imediata ou prazo esgotado, conforme a plataforma:
        // o que importa é status honesto sem exceção escapando.
        Assert.True(status.Contains("servidor SDK ligado") ||
                    status.Contains("não respondeu"), status);
    }

    [Fact]
    public void Payloads_LedsEModo()
    {
        var colors = new (byte, byte, byte)[] { (1, 2, 3), (4, 5, 6), (7, 8, 9) };
        byte[] p = OpenRgbBackend.BuildLedPayload(colors, ledCount: 2);
        Assert.Equal(14, p.Length);
        Assert.Equal(14u, BitConverter.ToUInt32(p, 0));
        Assert.Equal((ushort)2, BitConverter.ToUInt16(p, 4));
        Assert.Equal(new byte[] { 1, 2, 3, 0, 4, 5, 6, 0 }, p[6..]);
        Assert.Equal(6, OpenRgbBackend.BuildLedPayload(colors, 0).Length);

        byte[] mode = OpenRgbBackend.BuildModePayload(3, new byte[] { 9, 9 });
        Assert.Equal(10u, BitConverter.ToUInt32(mode, 0));
        Assert.Equal(3u, BitConverter.ToUInt32(mode, 4));
        Assert.Equal(new byte[] { 9, 9 }, mode[8..]);
    }

    [Fact]
    public void PosicoesENegociacao()
    {
        Assert.Equal(new[] { 0.0 }, OpenRgbBackend.LedPositions(1));
        Assert.Equal(new[] { 0.0, 0.5, 1.0 }, OpenRgbBackend.LedPositions(3));
        Assert.Empty(OpenRgbBackend.LedPositions(0));
        Assert.Equal(3, OpenRgbBackend.NegotiateProtocol(5));
        Assert.Equal(2, OpenRgbBackend.NegotiateProtocol(2));
        Assert.True(OpenRgbBackend.TryReadUInt32(BitConverter.GetBytes(7u), out uint v));
        Assert.Equal(7u, v);
        Assert.False(OpenRgbBackend.TryReadUInt32(new byte[2], out _));
        Assert.False(OpenRgbBackend.TryReadUInt32(null, out _));
    }

    private static byte[] ControllerData()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        void Str(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s + "\0");
            w.Write((ushort)b.Length);
            w.Write(b);
        }
        w.Write(0u);          // tamanho (ignorado)
        w.Write(5);           // tipo
        Str("Placa RGB"); Str("Fabricante"); Str("desc"); Str("1.0"); Str("serial"); Str("local");
        w.Write((ushort)1);   // modos
        w.Write(0);           // ativo
        Str("Direct"); w.Write(0); w.Write(0u);
        w.Write(0u); w.Write(0u);           // velocidade mín/máx
        w.Write(0u); w.Write(100u);         // brilho mín/máx (proto 3)
        w.Write(0u); w.Write(0u);           // cores mín/máx
        w.Write(0u);                        // velocidade
        w.Write(50u);                       // brilho (proto 3)
        w.Write(0u); w.Write(0u);           // direção, modo de cor
        w.Write((ushort)0);                 // cores do modo
        w.Write((ushort)1);                 // zonas
        Str("Zona"); w.Write(0); w.Write(0u); w.Write(0u); w.Write(0u);
        w.Write((ushort)0);                 // matriz
        w.Write((ushort)12);                // LEDs
        w.Flush();
        return ms.ToArray();
    }

    [Fact]
    public void ParseControllerData_Sintetico()
    {
        var (name, vendor, leds, active, modeBytes) =
            OpenRgbBackend.ParseControllerData(ControllerData(), proto: 3);
        Assert.Equal("Placa RGB", name);
        Assert.Equal("Fabricante", vendor);
        Assert.Equal(12, leds);
        Assert.Equal(0, active);
        Assert.NotNull(modeBytes);
        Assert.ThrowsAny<Exception>(() =>
            OpenRgbBackend.ParseControllerData(ControllerData()[..10], proto: 3));
    }

    [Fact]
    public void Razer_RegrasPuras()
    {
        Assert.Equal(0x332211, RazerChromaBackend.ToBgr(0x11, 0x22, 0x33));
        Assert.Equal("{\"effect\":\"CHROMA_STATIC\",\"param\":{\"color\":255}}",
            RazerChromaBackend.StaticEffectJson(255));
        Assert.Equal("http://localhost:1234", RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://localhost:1234\"}"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":42}"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("[]"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("lixo"));
        Assert.Null(RazerChromaBackend.ParseSessionUri(null));
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://example.com:54236/x\"}"));
        Assert.Contains("demorou", RazerChromaBackend.ConnectFailureText(true));
        Assert.Contains("não encontrado", RazerChromaBackend.ConnectFailureText(false));
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "LightBackends.cs"));
        string endSession = fonte[fonte.LastIndexOf("public void EndSession", StringComparison.Ordinal)..];
        Assert.DoesNotContain(".Wait(", endSession);
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":\"https://localhost:54236/x\"}"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://user@localhost:54236/x\"}"));
        Assert.Equal("http://127.0.0.1:54236/razer/chromasdk/1",
            RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://127.0.0.1:54236/razer/chromasdk/1/\"}"));
        Assert.False(RazerChromaBackend.HeartbeatDue(8000, 0));
        Assert.True(RazerChromaBackend.HeartbeatDue(8001, 0));
        Assert.False(RazerChromaBackend.HeartbeatDue(0, 1000));
    }
}
