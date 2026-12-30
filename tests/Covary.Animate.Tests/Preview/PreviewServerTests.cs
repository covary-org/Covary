using System.Net;
using System.Net.Sockets;
using System.Text;
using Covary.Animate.Preview;

namespace Covary.Animate.Tests.Preview;

/// <summary>The part of the preview with the socket, asked by a real client.</summary>
public sealed class PreviewServerTests : IDisposable
{
    // a name of its own, so that tests that run at the same time do not take the port of each other
    private readonly string _program = Guid.NewGuid().ToString();
    private readonly PreviewServer _server;
    private readonly HttpClient _client = new();

    public PreviewServerTests() => _server = PreviewServer.Listen(_program);

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
    }

    [Fact]
    public async Task Serve_WhenAskedOverAndOver_GivesTheAnswersToEachRequest()
    {
        _ = _server.Serve(request => request.Method == "GET"
            ? new Answer(200, "text/plain", $"{request.Host}{request.Target} \u00d7") { Camera = ((1, 2), 3) }
            : Answer.Refuse(405, "no"));

        // more at once than there are connections, and more than one on each
        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(k => Get($"/{k}")));
        Assert.Equal(Enumerable.Range(0, 20).Select(k => $"{_server.Host}/{k} \u00d7"), answers);

        using var picture = await _client.GetAsync($"http://{_server.Host}/", TestContext.Current.CancellationToken);
        Assert.Equal("1 2 3", Assert.Single(picture.Headers.GetValues("Camera")));

        using var refusal = await _client.PostAsync(
            $"http://{_server.Host}/", new StringContent("GET / HTTP/1.1"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, refusal.StatusCode);
        Assert.Equal($"{_server.Host}/after \u00d7", await Get("/after"));
    }

    [Fact]
    public async Task Serve_WhenAClientSendsNonsenseOrLeaves_GoesOn()
    {
        _ = _server.Serve(_ => new Answer(200, "text/plain", new string('a', 1_000_000)));
        var address = IPEndPoint.Parse(_server.Host);

        foreach (var text in new[] { "", "nonsense\r\n\r\n", "GET / HTTP/1.1\r\n\r\n" })
        {
            using var client = new TcpClient();
            await client.ConnectAsync(address, TestContext.Current.CancellationToken);
            await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(text), TestContext.Current.CancellationToken);
        }

        Assert.Equal(1_000_000, (await Get("/")).Length);
    }

    [Fact(Timeout = 5000)]
    public async Task Serve_WhenARequestIsRefused_DoesNotTakeTheRestOfItForAnother()
    {
        _ = _server.Serve(request => Answer.Refuse(405, $"no {request.Method}."));
        using var client = new TcpClient();
        await client.ConnectAsync(IPEndPoint.Parse(_server.Host), TestContext.Current.CancellationToken);
        await using var stream = client.GetStream();

        await stream.WriteAsync(
            "POST / HTTP/1.1\r\nContent-Length: 18\r\n\r\nGET / HTTP/1.1\r\n\r\n"u8.ToArray(),
            TestContext.Current.CancellationToken);
        using var text = new StreamReader(stream);
        var answer = await text.ReadToEndAsync(TestContext.Current.CancellationToken);

        Assert.EndsWith("no POST.", answer);
        Assert.DoesNotContain("no GET.", answer);
    }

    [Fact(Timeout = 5000)]
    public async Task Serve_WhenARequestIsTooLong_RefusesIt()
    {
        _ = _server.Serve(_ => new Answer(200, "text/plain", "yes"));
        using var client = new TcpClient();
        await client.ConnectAsync(IPEndPoint.Parse(_server.Host), TestContext.Current.CancellationToken);
        await using var stream = client.GetStream();

        // one more than it takes, so that nothing is left over that would close the connection early
        await stream.WriteAsync(Encoding.ASCII.GetBytes(new string('a', 16385)), TestContext.Current.CancellationToken);

        using var text = new StreamReader(stream);
        var answer = await text.ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.StartsWith("HTTP/1.1 431 ", answer);
        Assert.Equal("yes", await Get("/"));
    }

    [Theory(Timeout = 5000)]
    [InlineData("")]
    [InlineData("GET / HTTP/1.1\r\n")]
    [InlineData("GET / HTTP/1.1\r\n\r\n")]
    public async Task Serve_WhenTheRestOfARequestDoesNotCome_ClosesTheConnection(string text)
    {
        // a request in full may take its time to get here, and only what comes after it is waited for in vain
        var isWhole = text.EndsWith("\r\n\r\n");
        if (!isWhole) BeImpatient();
        _ = _server.Serve(_ =>
        {
            BeImpatient();
            return new Answer(200, "text/plain", "yes");
        });
        using var client = new TcpClient();
        await client.ConnectAsync(IPEndPoint.Parse(_server.Host), TestContext.Current.CancellationToken);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(text), TestContext.Current.CancellationToken);

        // this ends when the other side closes, and what has been asked in full is answered before that
        using var reader = new StreamReader(stream);
        var answer = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        Assert.Equal(isWhole, answer.EndsWith("yes"));
        _server.Patience = TimeSpan.FromSeconds(10);
        Assert.Equal("yes", await Get("/"));

        void BeImpatient() => _server.Patience = TimeSpan.FromSeconds(0.1);
    }

    [Fact]
    public async Task AcceptAll_AfterAnErrorOfTheNetwork_GoesOnUntilItIsClosed()
    {
        using var client = new TcpClient();
        var served = new List<TcpClient>();
        Queue<Func<TcpClient>> results = new(
        [
            () => throw new SocketException((int)SocketError.TooManyOpenSockets),
            () => throw new SocketException((int)SocketError.ConnectionReset),
            () => client,
            () => throw new ObjectDisposedException("listener"),
        ]);

        await Assert.ThrowsAsync<ObjectDisposedException>(() => PreviewServer.AcceptAll(
            () => Task.FromResult(results.Dequeue()()), served.Add));

        Assert.Equal([client], served);
    }

    [Fact]
    public void Listen_ForAProgram_GoesByItsNameAndNotByChance()
    {
        // the first four bytes of the SHA-256 of the name, worked out in Python. Another run of the tests may have it
        using var server = PreviewServer.Listen("/films/circle/");

        var address = IPEndPoint.Parse(server.Host);
        Assert.Equal(IPAddress.Loopback, address.Address);
        Assert.InRange(address.Port, 20466, 20466 + 9);
    }

    [Fact]
    public void Listen_WhenAProgramStartsAgain_HasTheSamePort()
    {
        var first = _server.Host;

        // while the first one is still running, there has to be another
        using (var second = PreviewServer.Listen(_program)) Assert.NotEqual(first, second.Host);

        _server.Dispose();
        using var again = PreviewServer.Listen(_program);
        Assert.Equal(first, again.Host);
    }

    [Fact]
    public void Listen_WhenAllOfItsPortsAreTaken_FindsAnotherAndSaysSo()
    {
        Assert.True(_server.HasUsualPort);
        var servers = Enumerable.Range(0, 10).Select(_ => PreviewServer.Listen(_program)).ToArray();

        // one of the ten had been taken by the server of this class, so the last of them had to go elsewhere
        Assert.False(servers[^1].HasUsualPort);
        Assert.Equal(11, servers.Append(_server).Select(server => server.Host).Distinct().Count());

        foreach (var server in servers) server.Dispose();
    }

    private Task<string> Get(string path) =>
        _client.GetStringAsync($"http://{_server.Host}{path}", TestContext.Current.CancellationToken);
}
