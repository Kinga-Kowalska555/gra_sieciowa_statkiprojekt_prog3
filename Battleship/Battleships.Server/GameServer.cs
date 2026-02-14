using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace Battleships.Server;

public class GameServer
{
    private readonly int _port;
    private TcpListener _listener = null!;

    private readonly Channel<PlayerConnection> _waiting =
        Channel.CreateUnbounded<PlayerConnection>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    public GameServer(int port) => _port = port;

    public async Task StartAsync()
    {
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        Console.WriteLine($"Serwer uruchomiony na porcie {_port}...");

        _ = AcceptLoopAsync(); 
        await MatchmakingLoopAsync();
    }

    private async Task AcceptLoopAsync()
    {
        while (true)
        {
            var client = await _listener.AcceptTcpClientAsync();
            _ = Task.Run(async () =>
            {
                var player = new PlayerConnection(client);
                try
                {
                    var msg = await player.Handler.ReceiveAsync();
                    if (msg == null || msg.Type != Battleships.Common.MessageType.JoinGame)
                    {
                        client.Close();
                        return;
                    }

                    player.Name = msg.PlayerName ?? "Player";
                    Console.WriteLine($"Dołączył: {player.Name}");

                    await _waiting.Writer.WriteAsync(player);

                    await player.Handler.SendAsync(new Battleships.Common.GameMessageDTO
                    {
                        Type = Battleships.Common.MessageType.Error,
                        Text = "Połączono. Czekasz na przeciwnika..."
                    });
                }
                catch
                {
                    try { client.Close(); } catch { }
                }
            });
        }
    }

    private async Task MatchmakingLoopAsync()
    {
        while (true)
        {
            var p1 = await _waiting.Reader.ReadAsync();
            var p2 = await _waiting.Reader.ReadAsync();

            Console.WriteLine($"Paruję: {p1.Name} vs {p2.Name}");

            _ = Task.Run(async () =>
            {
                var session = new GameSession(p1, p2, EnqueueAsync);
                await session.RunAsync();
            });

        }
    }

    private Task EnqueueAsync(PlayerConnection p) => _waiting.Writer.WriteAsync(p).AsTask();

}
