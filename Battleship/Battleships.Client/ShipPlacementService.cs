using Battleships.Common;

namespace Battleships.Client;

public static class ShipPlacementService
{
    public static void PlaceShips(int[,] board)
    {
        foreach (var size in GameConfig.Ships)
        {
            while (true)
            {
                Console.Clear();
                BoardRenderer.Draw(board, false, "Rozstaw statki:");

                if (size == 1)
                    Console.Write($"Statek {size}-polowy (np. A5): ");
                else
                    Console.Write($"Statek {size}-polowy (np. A5 h/v): ");

                var input = (Console.ReadLine() ?? "").Trim();

                if (string.IsNullOrWhiteSpace(input))
                {
                    Console.WriteLine(size == 1
                        ? "Błąd: wpisz pole, np. A5"
                        : "Błąd: wpisz dane w formacie: A5 h/v");
                    Console.ReadKey();
                    continue;
                }

                var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                string posPart;
                string? dirPart = null;

                if (size == 1)
                {
                    posPart = parts[0];
                }
                else
                {
                    if (parts.Length < 2)
                    {
                        Console.WriteLine("Błędny format! Użyj: A5 h/v");
                        Console.ReadKey();
                        continue;
                    }

                    posPart = parts[0];
                    dirPart = parts[1];
                }

                if (!TryParsePos(posPart, out int x, out int y))
                {
                    Console.WriteLine($"Błąd: podaj pozycję jak A5 (kolumna A–{(char)('A' + GameConfig.BoardSize - 1)}, wiersz 0–{GameConfig.BoardSize - 1}).");
                    Console.ReadKey();
                    continue;
                }

                bool horizontal = true;

                if (size != 1)
                {
                    var d = (dirPart ?? "").Trim().ToLowerInvariant();
                    if (d == "h")
                        horizontal = true;
                    else if (d == "v")
                        horizontal = false;
                    else
                    {
                        Console.WriteLine("Podaj h (poziomo) lub v (pionowo)!");
                        Console.ReadKey();
                        continue;
                    }
                }

                if (CanPlace(board, x, y, size, horizontal))
                {
                    Place(board, x, y, size, horizontal);
                    break;
                }
                else
                {
                    Console.WriteLine("Nie można tu postawić statku!");
                    Console.ReadKey();
                }
            }
        }

        Console.Clear();
        BoardRenderer.Draw(board, false, "Twoje statki:");
    }

    private static bool TryParsePos(string s, out int x, out int y)
    {
        x = 0;
        y = 0;

        s = s.Replace(" ", "").Trim();
        if (s.Length < 2) return false;

        char colChar = char.ToUpperInvariant(s[0]);
        if (colChar < 'A' || colChar >= 'A' + GameConfig.BoardSize) return false;

        if (!int.TryParse(s.Substring(1), out int row)) return false;
        if (row < 0 || row >= GameConfig.BoardSize) return false;

        x = row;      
        y = colChar - 'A';
        return true;
    }

    private static bool CanPlace(int[,] board, int x, int y, int size, bool horizontal)
    {
        for (int i = 0; i < size; i++)
        {
            int nx = x + (horizontal ? 0 : i);
            int ny = y + (horizontal ? i : 0);

            if (nx < 0 || ny < 0 || nx >= GameConfig.BoardSize || ny >= GameConfig.BoardSize)
                return false;

            if (board[nx, ny] != 0)
                return false;

            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ax = nx + dx;
                    int ay = ny + dy;

                    if (ax < 0 || ay < 0 || ax >= GameConfig.BoardSize || ay >= GameConfig.BoardSize)
                        continue;

                    if (board[ax, ay] == 1)
                        return false;
                }
        }

        return true;
    }

    private static void Place(int[,] board, int x, int y, int size, bool horizontal)
    {
        for (int i = 0; i < size; i++)
        {
            int nx = x + (horizontal ? 0 : i);
            int ny = y + (horizontal ? i : 0);
            board[nx, ny] = 1;
        }
    }
}
