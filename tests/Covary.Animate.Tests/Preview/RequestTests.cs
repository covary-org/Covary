using Covary.Animate.Preview;

namespace Covary.Animate.Tests.Preview;

public class RequestTests
{
    [Fact]
    public async Task Read_WhenABrowserAsks_FindsTheMethodThePathAndTheHost()
    {
        using var text = new StringReader(
            "GET /film HTTP/1.1\r\nAccept: */*\r\nhost:  127.0.0.1:20123 \r\nX-Host: other\r\n\r\n"
            + "GET / HTTP/1.1\r\n\r\n");

        Assert.Equal(new Request("GET", "/film", "127.0.0.1:20123"), await Read(text));

        // the next one on the same connection
        Assert.Equal(new Request("GET", "/", Host: null), await Read(text));
        Assert.Null(await Read(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    [InlineData("hello\r\n\r\n")]
    [InlineData("GET /film HTTP/1.1\r\nHost: 127.0.0.1:20123\r\n")]
    public async Task Read_WhenItIsNotARequestOrStopsHalfWay_GivesNull(string text)
    {
        using var reader = new StringReader(text);

        Assert.Null(await Read(reader));
    }

    [Fact]
    public async Task Read_WhenItIsTooLong_ThrowsAndUpToThereDoesNot()
    {
        const string Start = "GET / HTTP/1.1\r\nCookie: ";
        const string End = "\r\n\r\n";
        var most = new string('a', 16 * 1024 - Start.Length - End.Length);

        using var longest = new StringReader(Start + most + End);
        Assert.Equal(new Request("GET", "/", Host: null), await Read(longest));

        // each request has the whole room, and both one long line and many short ones are too much
        foreach (var text in new[] { Start + most + "a" + End, string.Concat(Enumerable.Repeat("a b c\r\n", 3000)) })
        {
            using var reader = new StringReader(text);
            var error = await Assert.ThrowsAsync<InvalidDataException>(() => Read(reader));
            Assert.Contains("A request can have 16384 characters", error.Message);
        }
    }

    private static Task<Request?> Read(TextReader text) => Request.Read(text, TestContext.Current.CancellationToken);
}
