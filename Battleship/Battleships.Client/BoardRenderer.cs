using Battleships.Common;
using System.Text;

namespace Battleships.Client;

public static class BoardRenderer
{
    private static string[] RenderLines(int[,] board, bool hideShips, string title)
    {
        int size = GameConfig.BoardSize;
        var lines = new List<string>();

        lines.Add(title);

        var header = new StringBuilder();
        header.Append("   ");
        for (int c = 0; c < size; c++)
            header.Append((char)('A' + c)).Append(' ');
        lines.Add(header.ToString().TrimEnd());

        for (int r = 0; r < size; r++)
        {
            var row = new StringBuilder();
            row.Append(r.ToString().PadLeft(2)).Append(' ');

            for (int c = 0; c < size; c++)
            {
                char ch = board[r, c] switch
                {
                    0 => '.',
                    1 => hideShips ? '.' : 'S',
                    2 => 'X',
                    3 => 'o',
                    _ => '?'
                };

                row.Append(ch).Append(' ');
            }

            lines.Add(row.ToString().TrimEnd());
        }

        return lines.ToArray();
    }

    public static void DrawSideBySide(int[,] leftBoard, int[,] rightBoard, bool hideRightShips,
                                      string leftTitle = "Twoja plansza:", string rightTitle = "Plansza przeciwnika:")
    {
        var left = RenderLines(leftBoard, hideShips: false, title: leftTitle);
        var right = RenderLines(rightBoard, hideShips: hideRightShips, title: rightTitle);

        int lines = Math.Max(left.Length, right.Length);
        int leftWidth = left.Max(s => s.Length) + 6;

        for (int i = 0; i < lines; i++)
        {
            string l = i < left.Length ? left[i] : "";
            string r = i < right.Length ? right[i] : "";

            Console.Write(l.PadRight(leftWidth));
            Console.WriteLine(r);
        }
    }

    public static void Draw(int[,] board, bool hideShips, string title = "")
    {
        if (!string.IsNullOrWhiteSpace(title))
            Console.WriteLine(title);

        int size = GameConfig.BoardSize;

        Console.Write("   ");
        for (int c = 0; c < size; c++)
            Console.Write($"{(char)('A' + c)} ");
        Console.WriteLine();

        for (int r = 0; r < size; r++)
        {
            Console.Write(r.ToString().PadLeft(2) + " ");
            for (int c = 0; c < size; c++)
            {
                char ch = board[r, c] switch
                {
                    0 => '.',
                    1 => hideShips ? '.' : 'S',
                    2 => 'X',
                    3 => 'o',
                    _ => '?'
                };
                Console.Write(ch + " ");
            }
            Console.WriteLine();
        }
    }
}
