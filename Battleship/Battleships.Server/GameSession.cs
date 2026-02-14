using Battleships.Common;

namespace Battleships.Server;

public class GameSession
{
    private readonly PlayerConnection _p1;
    private readonly PlayerConnection _p2;
    private readonly Func<PlayerConnection, Task> _enqueue;

    public GameSession(PlayerConnection p1, PlayerConnection p2, Func<PlayerConnection, Task> enqueue)
    {
        _p1 = p1;
        _p2 = p2;
        _enqueue = enqueue;
    }

    public async Task RunAsync()
    {
        try
        {
            await SafeSendAsync(_p1, new GameMessageDTO { Type = MessageType.GameStart, Text = $"Przeciwnik: {_p2.Name}" });
            await SafeSendAsync(_p2, new GameMessageDTO { Type = MessageType.GameStart, Text = $"Przeciwnik: {_p1.Name}" });

            var ok = await ReceiveBoardsAsyncWithCommands();
            if (!ok) return;

            int turn = 0;

            while (true)
            {
                var attacker = (turn == 0) ? _p1 : _p2;
                var defender = (turn == 0) ? _p2 : _p1;

                if (!attacker.IsActive || !defender.IsActive)
                {
                    await CleanupToLobbyAsync();
                    return;
                }

                await SafeSendAsync(attacker, new GameMessageDTO { Type = MessageType.YourTurn });

                var attackMsg = await WaitForAttackOrCommandAsync(attacker, defender);
                if (attackMsg == null) return;

                int x = attackMsg.X;
                int y = attackMsg.Y;

                bool hit = defender.Board[x, y] == 1;
                defender.Board[x, y] = hit ? 2 : 3;

                var updates = new List<CellUpdateDTO>
                {
                    new CellUpdateDTO { X = x, Y = y, Value = hit ? 2 : 3 }
                };

                bool sunk = false;
                if (hit)
                {
                    var ship = FindShipContaining(defender.Ships, x, y);
                    if (ship != null && ship.All(c => defender.Board[c.X, c.Y] == 2))
                    {
                        sunk = true;
                        var halo = MarkHaloAsMiss(defender.Board, ship);
                        updates.AddRange(halo.Select(c => new CellUpdateDTO { X = c.X, Y = c.Y, Value = 3 }));
                    }
                }

                bool win = !defender.Board.Cast<int>().Any(c => c == 1);

                await SafeSendAsync(attacker, new GameMessageDTO
                {
                    Type = MessageType.AttackResult,
                    X = x,
                    Y = y,
                    Hit = hit,
                    IsSunk = sunk,
                    IsWin = win,
                    Updates = updates
                });

                await SafeSendAsync(defender, new GameMessageDTO
                {
                    Type = MessageType.EnemyAttack,
                    X = x,
                    Y = y,
                    Hit = hit,
                    IsSunk = sunk,
                    Updates = updates
                });

                if (win)
                {
                    await EndMatchWaitEnterThenLobbyAsync(
                        winner: attacker,
                        loser: defender,
                        winnerText: "Wygrałeś!",
                        loserText: "Przegrałeś.");
                    return;
                }

                turn = 1 - turn;
            }
        }
        catch
        {
            await CleanupToLobbyAsync();
        }
    }


    private async Task<bool> ReceiveBoardsAsyncWithCommands()
    {
        var b1 = await WaitForPlaceShipsOrCommandAsync(_p1, _p2);
        if (b1 == null) return false;
        _p1.Board = ConvertTo2D(b1);
        _p1.Ships = ExtractShips(_p1.Board);

        var b2 = await WaitForPlaceShipsOrCommandAsync(_p2, _p1);
        if (b2 == null) return false;
        _p2.Board = ConvertTo2D(b2);
        _p2.Ships = ExtractShips(_p2.Board);

        return true;
    }

    private async Task<int[][]?> WaitForPlaceShipsOrCommandAsync(PlayerConnection player, PlayerConnection other)
    {
        while (true)
        {
            var msg = await SafeReceiveAsync(player);
            if (msg == null)
            {
                await EndMatchWaitEnterThenLobbyAsync(
                    winner: other,
                    loser: player,
                    winnerText: "Przeciwnik rozłączył się podczas rozstawiania. Wygrywasz walkowerem!",
                    loserText: "Rozłączono.");
                return null;
            }

            if (msg.Type == MessageType.Command)
            {
                var cmd = (msg.Command ?? "").Trim();

                if (cmd.Equals("Quit", StringComparison.OrdinalIgnoreCase))
                {
                    await HandleQuitAsync(quitter: player, other: other, otherText: "Przeciwnik wyszedł. Wracasz do lobby.");
                    return null;
                }

                if (cmd.Equals("Surrender", StringComparison.OrdinalIgnoreCase))
                {
                    await EndMatchWaitEnterThenLobbyAsync(
                        winner: other,
                        loser: player,
                        winnerText: "Przeciwnik się poddał. Wygrywasz!",
                        loserText: "Poddałeś się.");
                    return null;
                }

                await SafeSendAsync(player, new GameMessageDTO { Type = MessageType.Error, Text = "Nieznana komenda." });
                continue;
            }

            if (msg.Type == MessageType.PlaceShips && msg.Board != null)
                return msg.Board;

            await SafeSendAsync(player, new GameMessageDTO
            {
                Type = MessageType.Error,
                Text = "Oczekuję PlaceShips z planszą (albo /quit /surrender)."
            });
        }
    }


    private async Task<GameMessageDTO?> WaitForAttackOrCommandAsync(PlayerConnection attacker, PlayerConnection defender)
    {
        while (true)
        {
            var msg = await SafeReceiveAsync(attacker);

            if (msg == null)
            {
                await EndMatchWaitEnterThenLobbyAsync(
                    winner: defender,
                    loser: attacker,
                    winnerText: "Przeciwnik rozłączył się. Wygrywasz walkowerem!",
                    loserText: "Rozłączono.");
                return null;
            }

            if (msg.Type == MessageType.Command)
            {
                var cmd = (msg.Command ?? "").Trim();

                if (cmd.Equals("Quit", StringComparison.OrdinalIgnoreCase))
                {
                    await HandleQuitAsync(quitter: attacker, other: defender, otherText: "Przeciwnik wyszedł. Wracasz do lobby.");
                    return null;
                }

                if (cmd.Equals("Surrender", StringComparison.OrdinalIgnoreCase))
                {
                    await EndMatchWaitEnterThenLobbyAsync(
                        winner: defender,
                        loser: attacker,
                        winnerText: "Przeciwnik się poddał. Wygrywasz!",
                        loserText: "Poddałeś się.");
                    return null;
                }

                await SafeSendAsync(attacker, new GameMessageDTO { Type = MessageType.Error, Text = "Nieznana komenda." });
                continue;
            }

            if (msg.Type != MessageType.Attack)
            {
                await SafeSendAsync(attacker, new GameMessageDTO { Type = MessageType.Error, Text = "Serwer oczekuje Attack." });
                continue;
            }

            if (!IsValidShot(defender.Board, msg.X, msg.Y))
            {
                await SafeSendAsync(attacker, new GameMessageDTO { Type = MessageType.Error, Text = "Niepoprawny strzał." });
                continue;
            }

            return msg;
        }
    }


    private async Task HandleQuitAsync(PlayerConnection quitter, PlayerConnection other, string otherText)
    {
        await SafeSendAsync(quitter, new GameMessageDTO
        {
            Type = MessageType.GameOver,
            IsWin = false,
            Text = "Wychodzisz z serwera. Rozłączam..."
        });

        quitter.IsActive = false;
        quitter.InLobby = false;
        try { quitter.Client.Close(); } catch { }

        await SafeSendAsync(other, new GameMessageDTO
        {
            Type = MessageType.GameOver,
            IsWin = true,
            Text = otherText
        });

        await WaitEnterThenEnqueueAsync(other);
    }

    private async Task EndMatchWaitEnterThenLobbyAsync(PlayerConnection winner, PlayerConnection loser, string winnerText, string loserText)
    {
        await SafeSendAsync(winner, new GameMessageDTO { Type = MessageType.GameOver, IsWin = true, Text = winnerText });
        await SafeSendAsync(loser, new GameMessageDTO { Type = MessageType.GameOver, IsWin = false, Text = loserText });

        await WaitEnterThenEnqueueAsync(winner);
        await WaitEnterThenEnqueueAsync(loser);
    }

    private async Task WaitEnterThenEnqueueAsync(PlayerConnection p)
    {
        if (!p.IsActive) return;

        var ok = await WaitForPlayAgainOrQuitAsync(p);
        if (!ok)
        {
            p.IsActive = false;
            p.InLobby = false;
            try { p.Client.Close(); } catch { }
            return;
        }

        ResetPlayerForLobby(p);
        await SafeEnqueueAsync(p);
    }

    private async Task<bool> WaitForPlayAgainOrQuitAsync(PlayerConnection p)
    {
        while (true)
        {
            var msg = await SafeReceiveAsync(p);
            if (msg == null) return false;

            if (msg.Type == MessageType.PlayAgain)
                return true;

            if (msg.Type == MessageType.Command &&
                string.Equals(msg.Command, "Quit", StringComparison.OrdinalIgnoreCase))
                return false;

        }
    }


    private async Task CleanupToLobbyAsync()
    {
        if (_p1.IsActive)
        {
            await SafeSendAsync(_p1, new GameMessageDTO { Type = MessageType.GameOver, IsWin = false, Text = "Sesja zakończona (błąd/rozłączenie)." });
            await WaitEnterThenEnqueueAsync(_p1);
        }
        if (_p2.IsActive)
        {
            await SafeSendAsync(_p2, new GameMessageDTO { Type = MessageType.GameOver, IsWin = false, Text = "Sesja zakończona (błąd/rozłączenie)." });
            await WaitEnterThenEnqueueAsync(_p2);
        }
    }

    private void ResetPlayerForLobby(PlayerConnection p)
    {
        p.Ready = false;
        p.Board = new int[GameConfig.BoardSize, GameConfig.BoardSize];
        p.Ships = new List<List<(int X, int Y)>>();
        p.InLobby = true;
    }

    private async Task SafeEnqueueAsync(PlayerConnection p)
    {
        try
        {
            if (p.IsActive)
                await _enqueue(p);
        }
        catch
        {
            p.IsActive = false;
            try { p.Client.Close(); } catch { }
        }
    }


    private static async Task<GameMessageDTO?> SafeReceiveAsync(PlayerConnection p)
    {
        try
        {
            return await p.Handler.ReceiveAsync();
        }
        catch
        {
            p.IsActive = false;
            try { p.Client.Close(); } catch { }
            return null;
        }
    }

    private static async Task SafeSendAsync(PlayerConnection p, GameMessageDTO msg)
    {
        if (!p.IsActive) return;

        try
        {
            await p.Handler.SendAsync(msg);
        }
        catch
        {
            p.IsActive = false;
            try { p.Client.Close(); } catch { }
        }
    }


    private static bool IsValidShot(int[,] board, int x, int y)
    {
        if (x < 0 || y < 0 || x >= GameConfig.BoardSize || y >= GameConfig.BoardSize)
            return false;

        return board[x, y] == 0 || board[x, y] == 1;
    }

    private static int[,] ConvertTo2D(int[][] jagged)
    {
        int size = jagged.Length;
        var board = new int[size, size];
        for (int i = 0; i < size; i++)
            for (int j = 0; j < size; j++)
                board[i, j] = jagged[i][j];
        return board;
    }


    private static List<List<(int X, int Y)>> ExtractShips(int[,] board)
    {
        int n = GameConfig.BoardSize;
        var visited = new bool[n, n];
        var ships = new List<List<(int X, int Y)>>();

        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (board[i, j] != 1 || visited[i, j]) continue;

                var ship = new List<(int X, int Y)>();
                var q = new Queue<(int X, int Y)>();
                q.Enqueue((i, j));
                visited[i, j] = true;

                while (q.Count > 0)
                {
                    var (x, y) = q.Dequeue();
                    ship.Add((x, y));

                    var dirs = new (int dx, int dy)[] { (-1, 0), (1, 0), (0, -1), (0, 1) };
                    foreach (var (dx, dy) in dirs)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= n || ny >= n) continue;
                        if (visited[nx, ny]) continue;
                        if (board[nx, ny] == 1)
                        {
                            visited[nx, ny] = true;
                            q.Enqueue((nx, ny));
                        }
                    }
                }

                ships.Add(ship);
            }

        return ships;
    }

    private static List<(int X, int Y)>? FindShipContaining(List<List<(int X, int Y)>> ships, int x, int y)
    {
        foreach (var ship in ships)
            if (ship.Any(c => c.X == x && c.Y == y))
                return ship;

        return null;
    }

    private static List<(int X, int Y)> MarkHaloAsMiss(int[,] board, List<(int X, int Y)> ship)
    {
        int n = GameConfig.BoardSize;
        var haloCells = new List<(int X, int Y)>();
        var seen = new HashSet<(int X, int Y)>();

        foreach (var (sx, sy) in ship)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = sx + dx, y = sy + dy;
                    if (x < 0 || y < 0 || x >= n || y >= n) continue;

                    if (ship.Any(c => c.X == x && c.Y == y)) continue;

                    if (board[x, y] == 0 && seen.Add((x, y)))
                    {
                        board[x, y] = 3;
                        haloCells.Add((x, y));
                    }
                }
        }

        return haloCells;
    }
}
