using Battleships.Common;
using System.Net.Sockets;

namespace Battleships.Server;

public class PlayerConnection
{
    public TcpClient Client { get; }
    public MessageHandler Handler { get; }
    public string Name { get; set; } = "";

    public int[,] Board { get; set; } = new int[GameConfig.BoardSize, GameConfig.BoardSize];
    public bool Ready { get; set; }
    public List<List<(int X, int Y)>> Ships { get; set; } = new();

    public volatile bool IsActive = true;
    public volatile bool InLobby = false;

    public PlayerConnection(TcpClient client)
    {
        Client = client;
        Handler = new MessageHandler(client.GetStream());
    }
}
