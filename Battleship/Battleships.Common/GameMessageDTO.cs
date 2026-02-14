namespace Battleships.Common;

public class GameMessageDTO
{
    public MessageType Type { get; set; }
    public string? PlayerName { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public bool Hit { get; set; }
    public bool IsWin { get; set; }
    public int[][]? Board { get; set; }
    public string? Text { get; set; }
    public bool IsSunk { get; set; }
    public List<CellUpdateDTO>? Updates { get; set; }
    public string? Command { get; set; }

}
