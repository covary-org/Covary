using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Covary.Animate.Preview;

/// <summary>
/// Takes requests from this computer alone, and sends back what it is told to. It is a plain socket, because
/// HttpListener may need the rights of an administrator on Windows.
/// </summary>
[UnsupportedOSPlatform("browser")]
internal sealed class PreviewServer : IDisposable
{
    // below those that systems give to other programs when they connect somewhere, which begin at 32768
    private const int FirstPort = 20000;
    private const int Ports = 10000;

    // the same program may still be running in another window, or a stranger may have the port
    private const int Attempts = 10;

    private readonly TcpListener _listener;

    private PreviewServer(TcpListener listener) => _listener = listener;

    /// <summary>Its address and port, such as 127.0.0.1:20123.</summary>
    public string Host => _listener.LocalEndpoint.ToString()!;

    /// <summary>
    /// Finds a port that is free. A program has the same one each time it starts, so that a page that is still open
    /// finds it again. Throws if ten in a row are taken.
    /// </summary>
    /// <param name="program">The folder of the program, or anything else that no other program has.</param>
    public static PreviewServer Listen(string program)
    {
        var hash = BinaryPrimitives.ReadUInt32LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(program)));
        var first = FirstPort + (int)(hash % (Ports - Attempts));

        for (var port = first; ; port++)
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            try
            {
                listener.Start();

                return new PreviewServer(listener);
            }
            catch (SocketException) when (port < first + Attempts - 1)
            {
                listener.Dispose();
            }
        }
    }

    /// <summary>Answers from now on. Each connection has its own turn, so pictures are drawn side by side.</summary>
    public async Task Serve(Func<Request, Answer> answer)
    {
        while (true)
        {
            try
            {
                var connection = await _listener.AcceptTcpClientAsync();
                _ = Task.Run(() => Serve(connection, answer));
            }
            catch (SocketException error) when (error.SocketErrorCode is SocketError.ConnectionReset)
            {
                // on Windows, the browser can give up a connection before anybody takes it
            }
        }
    }

    public void Dispose() => _listener.Dispose();

    private static async Task Serve(TcpClient connection, Func<Request, Answer> answer)
    {
        using var _ = connection;
        connection.NoDelay = true;
        await using var stream = connection.GetStream();
        using var text = new StreamReader(stream, Encoding.ASCII);

        try
        {
            while (await Request.Read(text) is { } request)
            {
                var reply = answer(request);
                await stream.WriteAsync(reply.ToBytes());

                // what follows may be the rest of the request that was refused
                if (reply.IsRefusal) return;
            }
        }
        catch (IOException)
        {
            // the page was closed before it had everything
        }
    }
}
