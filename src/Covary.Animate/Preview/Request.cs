namespace Covary.Animate.Preview;

/// <summary>What a browser asks for. Of an HTTP request, this is all that matters here.</summary>
/// <param name="Method">GET, if it wants to read something.</param>
/// <param name="Target">The path, such as /film.</param>
/// <param name="Host">The address that the browser thinks it is talking to, as in the address bar.</param>
internal sealed record Request(string Method, string Target, string? Host)
{
    /// <summary>Reads up to the empty line at the end of a request. Null if there is none, or if it is not HTTP.</summary>
    public static async Task<Request?> Read(TextReader text)
    {
        // such as GET /film HTTP/1.1
        if ((await text.ReadLineAsync())?.Split(' ') is not [var method, var target, _]) return null;

        string? host = null;
        while (await text.ReadLineAsync() is { } line)
        {
            if (line == "") return new Request(method, target, host);
            if (line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) host = line["Host:".Length..].Trim();
        }

        return null;
    }
}
