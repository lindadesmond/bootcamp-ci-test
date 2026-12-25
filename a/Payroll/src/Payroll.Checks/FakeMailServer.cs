using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Payroll.Checks;

// Week 13: a tiny mail server for the checks. It speaks just enough SMTP to
// take a message, keeps what it is given, and delivers nothing. Any address
// that starts with "refused" is turned away, as a real server would do.
public sealed class FakeMailServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<string> _messages = [];

    public FakeMailServer()
    {
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public List<string> Messages
    {
        get
        {
            lock (_messages)
            {
                return [.. _messages];
            }
        }
    }

    public void Dispose() => _listener.Dispose();

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                _ = TalkAsync(await _listener.AcceptTcpClientAsync());
            }
        }
        catch (Exception ex) when (ex is SocketException
            or ObjectDisposedException)
        {
            // Disposed: the checks are done
        }
    }

    private async Task TalkAsync(TcpClient client)
    {
        using (client)
        await using (NetworkStream stream = client.GetStream())
        {
            using StreamReader reader = new(stream, Encoding.Latin1);
            await using StreamWriter writer = new(stream, Encoding.ASCII)
            {
                AutoFlush = true,
                NewLine = "\r\n",
            };
            await writer.WriteLineAsync("220 fake mail server");
            while (await reader.ReadLineAsync() is string line)
            {
                string command = line.Split(' ', ':')[0].ToUpperInvariant();
                if (command == "DATA")
                {
                    await writer.WriteLineAsync("354 go on");
                    StringBuilder text = new();
                    while (await reader.ReadLineAsync() is string part
                        && part != ".")
                    {
                        text.AppendLine(part.StartsWith("..")
                            ? part[1..] : part);
                    }
                    lock (_messages)
                    {
                        _messages.Add(text.ToString());
                    }
                }
                bool refused = command == "RCPT" && line.Contains("<refused");
                await writer.WriteLineAsync(command == "QUIT" ? "221 bye"
                    : refused ? "550 no such mailbox" : "250 ok");
                if (command == "QUIT")
                {
                    return;
                }
            }
        }
    }
}
