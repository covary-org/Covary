using System.Text;

namespace Covary.Animate.Preview;

/// <summary>What a browser gets back.</summary>
/// <param name="Status">The number that HTTP has for it: 200 if all is well.</param>
/// <param name="ContentType">What the text is, such as text/html.</param>
/// <param name="Text">What was asked for or, if there is none, why.</param>
internal sealed record Answer(int Status, string ContentType, string Text)
{
    // the page may use what is in it and ask this server, and nothing else. No other page may have any of this in it
    private const string Rules =
        "Cache-Control: no-store\r\n"
        + "X-Content-Type-Options: nosniff\r\n"
        + "Cross-Origin-Resource-Policy: same-origin\r\n"
        + "Content-Security-Policy: default-src 'none'; connect-src 'self'; script-src 'unsafe-inline'; "
        + "style-src 'unsafe-inline'; img-src data:; worker-src blob:; frame-ancestors 'none'\r\n";

    /// <summary>Which part of the scene a picture shows: the middle, and how many units fit across.</summary>
    public (Point Center, double Width)? Camera { get; init; }

    public bool IsRefusal => Status != 200;

    public static Answer Refuse(int status, string reason) => new(status, "text/plain", reason);

    /// <summary>The whole answer as it is sent. After a refusal the connection is closed.</summary>
    public byte[] ToBytes()
    {
        var body = Encoding.UTF8.GetBytes(Text);
        var camera = Camera is var (center, width) ? FormattableString.Invariant(
            $"Camera: {center.X} {center.Y} {width}\r\n") : "";
        var head = $"HTTP/1.1 {Status} \r\nContent-Type: {ContentType}; charset=utf-8\r\n"
            + $"Content-Length: {body.Length}\r\n{camera}{(IsRefusal ? "Connection: close\r\n" : "")}{Rules}\r\n";

        return [.. Encoding.ASCII.GetBytes(head), .. body];
    }
}
