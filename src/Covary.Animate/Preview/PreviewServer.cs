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

    // before taking the next connection after an error
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(0.05);

    private readonly TcpListener _listener;

    private PreviewServer(TcpListener listener) => _listener = listener;

    /// <summary>Its address and port, such as 127.0.0.1:20123.</summary>
    public string Host => _listener.LocalEndpoint.ToString()!;

    /// <summary>Whether the program finds the same port when it starts again.</summary>
    public bool HasUsualPort { get; private init; }

    /// <summary>
    /// How long a request may take to arrive, and an answer to be read. After that the connection is closed, because
    /// too many that are left open would keep out all others. A page asks far more often.
    /// </summary>
    public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Finds a port that is free. A program has the same one each time it starts, so that a page that is still open
    /// finds it again. If ten in a row are taken it is any other, and then HasUsualPort is false.
    /// </summary>
    /// <param name="program">The folder of the program, or anything else that no other program has.</param>
    public static PreviewServer Listen(string program)
    {
        var hash = BinaryPrimitives.ReadUInt32LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(program)));
        var first = FirstPort + (int)(hash % (Ports - Attempts));

        for (var port = first; port < first + Attempts; port++)
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            try
            {
                listener.Start();

                return new PreviewServer(listener) { HasUsualPort = true };
            }
            catch (SocketException)
            {
                listener.Dispose();
            }
        }

        // Windows can keep a hundred ports in a row for itself. With 0 the system chooses one that is free
        var other = new TcpListener(IPAddress.Loopback, port: 0);
        other.Start();

        return new PreviewServer(other);
    }

    /// <summary>Answers from now on. Each connection has its own turn, so pictures are drawn side by side.</summary>
    public Task Serve(Func<Request, Answer> answer) =>
        AcceptAll(_listener.AcceptTcpClientAsync, connection => _ = Task.Run(() => Serve(connection, answer)));

    public void Dispose() => _listener.Dispose();

    /// <summary>Takes one connection after another. Errors of the network do not end it, and any other does.</summary>
    internal static async Task AcceptAll(Func<Task<TcpClient>> accept, Action<TcpClient> serve)
    {
        while (true)
        {
            try
            {
                serve(await accept());
            }
            catch (SocketException)
            {
                // the browser has given up before anybody took it, or the program has too many files open just now
                await Task.Delay(Pause);
            }
        }
    }

    private async Task Serve(TcpClient connection, Func<Request, Answer> answer)
    {
        using var _ = connection;
        connection.NoDelay = true;
        await using var stream = connection.GetStream();
        using var text = new StreamReader(stream, Encoding.ASCII);

        try
        {
            while (await Read() is { } request)
            {
                var reply = answer(request);
                await Send(reply);

                // what follows may be the rest of the request that was refused
                if (reply.IsRefusal) return;
            }
        }
        catch (InvalidDataException error)
        {
            await Send(Answer.Refuse(431, error.Message));
        }
        catch (Exception error) when (error is IOException or OperationCanceledException)
        {
            // the page was closed before it had everything, or it took too long
        }

        async Task<Request?> Read()
        {
            using var limit = new CancellationTokenSource(Patience);

            return await Request.Read(text, limit.Token);
        }

        async Task Send(Answer reply)
        {
            using var limit = new CancellationTokenSource(Patience);
            await stream.WriteAsync(reply.ToBytes(), limit.Token);
        }
    }
}
