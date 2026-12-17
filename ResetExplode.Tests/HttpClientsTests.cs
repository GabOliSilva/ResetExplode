using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Clientes HTTP compartilhados nascem de uma factory só, com DNS
/// revalidado e redirect desligado onde há credencial em cabeçalho.
/// </summary>
public sealed class HttpClientsTests
{
    [Fact]
    public void Handler_RedirectConfiguravelEDnsRevalidado()
    {
        using var comRedirect = HttpClients.CreateHandler(allowAutoRedirect: true);
        using var semRedirect = HttpClients.CreateHandler(allowAutoRedirect: false);

        Assert.True(comRedirect.AllowAutoRedirect);
        Assert.False(semRedirect.AllowAutoRedirect);
        Assert.Equal(HttpClients.PooledConnectionLifetime,
            comRedirect.PooledConnectionLifetime);
        Assert.Equal(HttpClients.PooledConnectionLifetime,
            semRedirect.PooledConnectionLifetime);
    }

    [Fact]
    public void Create_TimeoutEUserAgentAplicados()
    {
        using var client = HttpClients.Create(
            TimeSpan.FromSeconds(7), "ResetExplode", allowAutoRedirect: false,
            accept: "application/json");

        Assert.Equal(TimeSpan.FromSeconds(7), client.Timeout);
        Assert.Contains("ResetExplode",
            client.DefaultRequestHeaders.UserAgent.ToString());
        Assert.Contains("application/json",
            client.DefaultRequestHeaders.Accept.ToString());
    }

    [Fact]
    public void Fonte_NenhumHttpClientForaDaFactory()
    {
        string root = GuardasContencaoTests.RaizPublica();
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.TopDirectoryOnly))
        {
            if (Path.GetFileName(file) == "HttpClients.cs") continue;
            string source = File.ReadAllText(file);
            Assert.DoesNotContain("new HttpClient", source);
        }

        string fps = File.ReadAllText(Path.Combine(root, "HowManyFpsClient.cs"));
        Assert.Contains("allowAutoRedirect: false", fps);
        string drivers = File.ReadAllText(Path.Combine(root, "DriverManager.cs"));
        Assert.Contains("QueryHttp", drivers);
        Assert.Contains("DownloadHttp", drivers);
    }

    [Fact]
    public async Task ReadStringCapped_RecusaCorpoMaiorQueOTeto()
    {
        using var small = new System.Net.Http.StringContent("ok");
        Assert.Equal("ok", await HttpClients.ReadStringCappedAsync(small, 10));

        using var big = new System.Net.Http.StringContent(new string('x', 100));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => HttpClients.ReadStringCappedAsync(big, 10));
    }

    [Fact]
    public async Task ReadStringCapped_PrazoTotalCortaCorpoGotejando()
    {
        // Corpo que nunca termina (gotejamento): sem prazo total a
        // leitura prenderia a operação; com prazo, é timeout (não
        // cancelamento da pessoa).
        using var drip = new DripContent();
        await Assert.ThrowsAsync<TimeoutException>(
            () => HttpClients.ReadStringCappedAsync(
                drip, 1_000_000, timeout: TimeSpan.FromMilliseconds(150)));
    }

    private sealed class DripContent : System.Net.Http.HttpContent
    {
        protected override Task SerializeToStreamAsync(
            Stream stream, System.Net.TransportContext? context) =>
            Task.CompletedTask;
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
        protected override Task<Stream> CreateContentReadStreamAsync() =>
            Task.FromResult<Stream>(new DripStream());
    }

    private sealed class DripStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }
        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();
        public override void SetLength(long value) =>
            throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }

    [Fact]
    public void Fonte_NenhumaLeituraRemotaSemTeto()
    {
        string root = GuardasContencaoTests.RaizPublica();
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.TopDirectoryOnly))
        {
            string source = File.ReadAllText(file);
            Assert.DoesNotContain("GetStringAsync", source);
            Assert.DoesNotContain("ReadAsStringAsync", source);
            Assert.DoesNotContain("ReadFromJsonAsync", source);
        }
    }

    [Fact]
    public void TranslateCancellation_PrazoInternoViraTimeout()
    {
        var oce = new OperationCanceledException();
        Assert.IsType<TimeoutException>(
            HttpClients.TranslateCancellation(oce, CancellationToken.None));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Same(oce, HttpClients.TranslateCancellation(oce, cts.Token));
        var other = new InvalidOperationException("x");
        Assert.Same(other,
            HttpClients.TranslateCancellation(other, CancellationToken.None));
    }
}
