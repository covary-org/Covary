using System.Text;

namespace Covary.Animate.Preview;

/// <summary>What a browser asks for. Of an HTTP request, this is all that matters here.</summary>
/// <param name="Method">GET, if it wants to read something.</param>
/// <param name="Target">The path, such as /film.</param>
/// <param name="Host">The address that the browser thinks it is talking to, as in the address bar.</param>
internal sealed record Request(string Method, string Target, string? Host)
{
    // what most servers allow. A browser also sends the cookies of anything else that was ever at 127.0.0.1
    private const int MostCharacters = 16 * 1024;

    /// <summary>
    /// Reads up to the empty line that ends a request. Null if there is none, or if it is not HTTP. Throws an
    /// InvalidDataException if it is too long, as one without an end would fill the memory.
    /// </summary>
    public static async Task<Request?> Read(TextReader text, CancellationToken cancellation)
    {
        var left = MostCharacters;
        var next = new char[1];

        // such as GET /film HTTP/1.1
        if ((await ReadLine())?.Split(' ') is not [var method, var target, _]) return null;

        string? host = null;
        while (await ReadLine() is { } line)
        {
            if (line == "") return new Request(method, target, host);
            if (line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) host = line["Host:".Length..].Trim();
        }

        return null;

        async Task<string?> ReadLine()
        {
            var line = new StringBuilder();
            while (await text.ReadAsync(next, cancellation) > 0)
            {
                if (left-- == 0)
                    throw new InvalidDataException($"A request can have {MostCharacters} characters, and no more");
                if (next[0] == '\n') return line.ToString().TrimEnd('\r');
                line.Append(next[0]);
            }

            return null;
        }
    }
}
