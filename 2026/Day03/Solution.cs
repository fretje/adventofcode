namespace AdventOfCode.Y2026.Day03;

[ProblemName("Foggy Forest")]
class Solution : Solver 
{
    public object PartOne(string[] lines) => CountSquares(lines);
    public object PartTwo(string[] lines) => CountSquares(lines, rotated: true);

    private static int CountSquares(string[] lines, bool rotated = false)
    {
        var count = 0;
        var grid = lines.ToGrid();

        foreach (var topLeftCell in grid.AllCells().Where(c => c.Value is '#'))
        {
            for (int bottomLeftRow = topLeftCell.Row + 1; bottomLeftRow < grid.Length; bottomLeftRow++)
            {
                for (int bottomLeftCol = topLeftCell.Col;
                    rotated ? bottomLeftCol >= 0 : bottomLeftCol == topLeftCell.Col; 
                    bottomLeftCol--)
                {
                    if (grid.ValueAt(new(bottomLeftCol, bottomLeftRow)) is not '#')
                    {
                        continue;
                    }

                    var leftDistance = topLeftCell.Col - bottomLeftCol;
                    var downDistance = bottomLeftRow - topLeftCell.Pos.Row;

                    var topRightCol = topLeftCell.Col + downDistance;
                    var topRightRow = topLeftCell.Row + leftDistance;

                    if (grid.ValueAt(new(topRightCol, topRightRow)) is not '#')
                    {
                        continue;
                    }

                    var bottomRightCol = topRightCol - leftDistance;
                    var bottomRightRow = bottomLeftRow + leftDistance;

                    if (grid.ValueAt(new(bottomRightCol, bottomRightRow)) is '#')
                    {
                        count++;
                    }
                }
            }
        }

        return count;
    }
}
