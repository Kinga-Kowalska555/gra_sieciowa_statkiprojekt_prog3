using Battleships.Common;
using System.Net.Sockets;

namespace Battleships.Client;

public class GameClient
{
    private readonly string _host;
    private readonly int _port;
    private MessageHandler _handler = null!;
    private readonly int[,] _myBoard = new int[GameConfig.BoardSize, GameConfig.BoardSize];
    private readonly int[,] _enemyBoard = new int[GameConfig.BoardSize, GameConfig.BoardSize];

    public GameClient(string host, int port)
    {
        _host = host;
        _port = port;
    }

    public async Task StartAsync()
    {
        var client = new TcpClient();
        await client.ConnectAsync(_host, _port);
        _handler = new MessageHandler(client.GetStream());

        Console.Write("Podaj nick: ");
        var name = Console.ReadLine();

        await _handler.SendAsync(new GameMessageDTO
        {
            Type = MessageType.JoinGame,
            PlayerName = name
        });

        while (true)
        {
            await WaitForGameStart();

            ClearBoards();

            Console.Clear();
            Console.WriteLine("Rozstaw swoje statki:");
            BoardRenderer.Draw(_myBoard, false);

            ShipPlacementService.PlaceShips(_myBoard);

            await _handler.SendAsync(new GameMessageDTO
            {
                Type = MessageType.PlaceShips,
                Board = ConvertToJagged(_myBoard)
            });

            await GameLoop();
        }
    }

    private async Task WaitForGameStart()
    {
        while (true)
        {
            GameMessageDTO? msg;
            try { msg = await _handler.ReceiveAsync(); }
            catch { msg = null; }

            if (msg == null)
            {
                Console.WriteLine("Połączenie z serwerem zostało zamknięte.");
                Console.WriteLine("Naciśnij Enter, aby wyjść...");
                Console.ReadLine();
                Environment.Exit(0);
            }

            if (msg.Type == MessageType.GameStart)
            {
                Console.WriteLine("Gra rozpoczęta!");
                return;
            }

            if (msg.Type == MessageType.Lobby)
            {
                Console.Clear();
                Console.WriteLine(msg.Text ?? "Czekasz w lobby na przeciwnika...");
                Console.WriteLine("Wpisz /quit i ENTER aby wyjść. Albo po prostu czekaj na parowanie...");

                while (true)
                {
                    if (Console.KeyAvailable)
                    {
                        var input = (Console.ReadLine() ?? "").Trim();
                        if (string.Equals(input, "/quit", StringComparison.OrdinalIgnoreCase))
                        {
                            await QuitGracefullyAsync();
                            return;
                        }

                        Console.WriteLine("W lobby możesz wpisać tylko /quit (albo czekać).");
                    }

                    GameMessageDTO? next;
                    try
                    {
                        var receiveTask = _handler.ReceiveAsync();
                        var done = await Task.WhenAny(receiveTask, Task.Delay(150));

                        if (done == receiveTask)
                            next = receiveTask.Result;
                        else
                            next = null;
                    }
                    catch
                    {
                        next = null;
                    }

                    if (next == null)
                    {
                        continue;
                    }

                    if (next.Type == MessageType.GameStart)
                    {
                        Console.WriteLine("Gra rozpoczęta!");
                        return;
                    }

                    if (next.Type == MessageType.Lobby)
                    {
                        Console.Clear();
                        Console.WriteLine(next.Text ?? "Czekasz w lobby na przeciwnika...");
                        Console.WriteLine("Wpisz /quit i ENTER aby wyjść. Albo po prostu czekaj na parowanie...");
                        continue;
                    }

                }
            }

        }
    }

    private async Task GameLoop()
    {
        while (true)
        {
            GameMessageDTO? msg;
            try { msg = await _handler.ReceiveAsync(); }
            catch { msg = null; }

            if (msg == null)
            {
                Console.WriteLine("Połączenie z serwerem zostało zamknięte.");
                Console.WriteLine("Naciśnij Enter, aby wyjść...");
                Console.ReadLine();
                Environment.Exit(0);
            }

            switch (msg.Type)
            {
                case MessageType.YourTurn:
                    {
                        Redraw("Twoja tura. Strzał: A0..J9 | /surrender | /quit");

                        var outMsg = ReadShotOrCommandFromUser();
                        await _handler.SendAsync(outMsg);

                        if (outMsg.Type == MessageType.Command &&
                            string.Equals(outMsg.Command, "Quit", StringComparison.OrdinalIgnoreCase))
                        {
                            await QuitGracefullyAsync();
                            return;
                        }

                        break;
                    }

                case MessageType.AttackResult:
                    {
                        if (msg.Updates != null)
                        {
                            foreach (var u in msg.Updates)
                                _enemyBoard[u.X, u.Y] = u.Value;
                        }
                        else
                        {
                            _enemyBoard[msg.X, msg.Y] = msg.Hit ? 2 : 3;
                        }

                        Redraw(msg.IsSunk ? "Zatopiony!" : (msg.Hit ? "Trafiony!" : "Pudło!"));
                        break;
                    }

                case MessageType.EnemyAttack:
                    {
                        if (msg.Updates != null)
                        {
                            foreach (var u in msg.Updates)
                                _myBoard[u.X, u.Y] = u.Value;
                        }
                        else
                        {
                            _myBoard[msg.X, msg.Y] = msg.Hit ? 2 : 3;
                        }

                        Redraw($"Przeciwnik strzelił w {msg.X} {msg.Y} → {(msg.Hit ? "TRAFIŁ" : "PUDŁO")}" +
                               (msg.IsSunk ? " (ZATOPIONY!)" : ""));
                        break;
                    }

                case MessageType.Error:
                    {
                        Redraw("Błąd: " + (msg.Text ?? "Nieznany błąd") + "\nSpróbuj ponownie, gdy masz turę.");
                        break;
                    }

                case MessageType.GameOver:
                    {
                        Redraw(msg.Text ?? (msg.IsWin ? "ZWYCIĘSTWO!" : "PORAŻKA!"));

                        Console.WriteLine();
                        Console.WriteLine(msg.IsWin ? "Wygrałaś!" : "Przegrałaś!");
                        Console.WriteLine("Naciśnij ENTER, aby zagrać z kimś innym.");
                        Console.WriteLine("Albo wpisz /quit i ENTER, aby wyjść z serwera.");

                        var input = (Console.ReadLine() ?? "").Trim();

                        if (string.Equals(input, "/quit", StringComparison.OrdinalIgnoreCase))
                        {
                            await QuitGracefullyAsync();
                            return;
                        }

                        await _handler.SendAsync(new GameMessageDTO { Type = MessageType.PlayAgain });

                        return;
                    }


                case MessageType.Lobby:
                    {
                        Console.Clear();
                        Console.WriteLine(msg.Text ?? "Czekasz na przeciwnika...");
                        Console.WriteLine("Możesz wpisać /quit i Enter aby wyjść z serwera.");

                        var input = (Console.ReadLine() ?? "").Trim();
                        if (string.Equals(input, "/quit", StringComparison.OrdinalIgnoreCase))
                        {
                            await QuitGracefullyAsync();
                            return;
                        }

                        break;
                    }
            }
        }
    }

    private async Task QuitGracefullyAsync()
    {
        try
        {
            await _handler.SendAsync(new GameMessageDTO
            {
                Type = MessageType.Command,
                Command = "Quit"
            });
        }
        catch { }

        Console.WriteLine("Wysłałam /quit. Czekam aż serwer zamknie połączenie...");

        try
        {
            while (true)
            {
                var m = await _handler.ReceiveAsync();
                if (m == null) break;
            }
        }
        catch { }

        Console.WriteLine("Rozłączono. Naciśnij Enter, aby wyjść...");
        Console.ReadLine();
        Environment.Exit(0);
    }

    private GameMessageDTO ReadShotOrCommandFromUser()
    {
        while (true)
        {
            Console.Write("Strzał (np. A5) lub /surrender lub /quit: ");
            var input = (Console.ReadLine() ?? "").Trim();

            if (string.Equals(input, "/surrender", StringComparison.OrdinalIgnoreCase))
            {
                return new GameMessageDTO { Type = MessageType.Command, Command = "Surrender" };
            }

            if (string.Equals(input, "/quit", StringComparison.OrdinalIgnoreCase))
            {
                return new GameMessageDTO { Type = MessageType.Command, Command = "Quit" };
            }

            if (string.IsNullOrWhiteSpace(input))
            {
                Console.WriteLine($"Błąd: podaj np. A5 (kolumna A–{(char)('A' + GameConfig.BoardSize - 1)}, wiersz 0–{GameConfig.BoardSize - 1}).");
                continue;
            }

            input = input.Replace(" ", "");

            if (input.Length < 2)
            {
                Console.WriteLine("Błąd: zły format. Przykład: A5 lub J9.");
                continue;
            }

            char colChar = char.ToUpperInvariant(input[0]);
            if (colChar < 'A' || colChar >= 'A' + GameConfig.BoardSize)
            {
                Console.WriteLine($"Błąd: kolumna musi być A–{(char)('A' + GameConfig.BoardSize - 1)}.");
                continue;
            }

            if (!int.TryParse(input.Substring(1), out int row))
            {
                Console.WriteLine("Błąd: wiersz musi być liczbą, np. A5.");
                continue;
            }

            if (row < 0 || row >= GameConfig.BoardSize)
            {
                Console.WriteLine($"Błąd: wiersz musi być w zakresie 0–{GameConfig.BoardSize - 1}.");
                continue;
            }

            int x = row;            
            int y = colChar - 'A';  

            if (_enemyBoard[x, y] != 0)
            {
                Console.WriteLine("Błąd: w to pole już strzelałaś. Wybierz inne.");
                continue;
            }

            return new GameMessageDTO
            {
                Type = MessageType.Attack,
                X = x,
                Y = y
            };
        }
    }


    private int[][] ConvertToJagged(int[,] board)
    {
        int size = board.GetLength(0);
        var jagged = new int[size][];

        for (int i = 0; i < size; i++)
        {
            jagged[i] = new int[size];
            for (int j = 0; j < size; j++)
                jagged[i][j] = board[i, j];
        }

        return jagged;
    }

    private void Redraw(string? info = null)
    {
        Console.Clear();
        BoardRenderer.DrawSideBySide(_myBoard, _enemyBoard, hideRightShips: true);

        if (!string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine();
            Console.WriteLine(info);
        }

        Console.WriteLine();
    }

    private void ClearBoards()
    {
        Array.Clear(_myBoard, 0, _myBoard.Length);
        Array.Clear(_enemyBoard, 0, _enemyBoard.Length);
    }
}
