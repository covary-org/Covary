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

        Assert.Equal(new Request("GET", "/film", "127.0.0.1:20123"), await Request.Read(text));

        // the next one on the same connection
        Assert.Equal(new Request("GET", "/", Host: null), await Request.Read(text));
        Assert.Null(await Request.Read(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    [InlineData("hello\r\n\r\n")]
    [InlineData("GET /film HTTP/1.1\r\nHost: 127.0.0.1:20123\r\n")]
    public async Task Read_WhenItIsNotARequestOrStopsHalfWay_GivesNull(string text)
    {
        using var reader = new StringReader(text);

        Assert.Null(await Request.Read(reader));
    }
}
