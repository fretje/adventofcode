using System.Diagnostics;

namespace AdventOfCode.Y2026.Day09;

class Solution : Solver
{
    private HashSet<char> _all = ['|', 'F', '7', 'L', 'J', '-'];
    private HashSet<char> _facingDown = ['|', 'F', '7'];
    private HashSet<char> _facingUp = ['|', 'L', 'J'];
    private HashSet<char> _facingLeft = ['-', '7', 'J'];
    private HashSet<char> _facingRight = ['-', 'L', 'F'];
    private HashSet<char> _blockingFromUp = ['#', '-', 'F', '7'];
    private HashSet<char> _blockingFromDown = ['#', '-', 'L', 'J'];
    private HashSet<char> _blockingFromRight = ['#', '|', '7', 'J'];
    private HashSet<char> _blockingFromLeft = ['#', '|', 'L', 'F'];

    public object PartOne(string[] lines) => CalculatePrintTime(UpdateTraces(lines.ToGrid()));

    public object PartTwo(string[] lines) => CalculatePrintTime(new BoardSolver().Solve(lines.ToGrid()));

    public char[][] UpdateTraces(char[][] grid)
    {
        bool cellsUpdated = true;
        while (cellsUpdated)
        {
            cellsUpdated = false;
            foreach (var (_, pos) in grid.AllCells().Where(c => c.Value == '.'))
            {
                if (GetPossibleTraces(grid, pos) is { Count: 1 } possibleTraces)
                {
                    grid.SetValueAt(pos, possibleTraces.First());
                    cellsUpdated = true;
                }
            }
        }
        return grid;
    }

    public HashSet<char> GetPossibleTraces(char[][] grid, Pos pos)
    {
        var possibleTraces = _all.ToHashSet();
        var upValue = grid.ValueAt(pos + Directions.Up);
        var downValue = grid.ValueAt(pos + Directions.Down);
        var leftValue = grid.ValueAt(pos + Directions.Left);
        var rightValue = grid.ValueAt(pos + Directions.Right);

        if (pos.Col is 0 || _blockingFromRight.Contains(leftValue))
            possibleTraces.ExceptWith(_facingLeft);
        if (pos.Row is 0 || _blockingFromDown.Contains(upValue))
            possibleTraces.ExceptWith(_facingUp);
        if (pos.Col == grid[0].Length - 1 || _blockingFromLeft.Contains(rightValue))
            possibleTraces.ExceptWith(_facingRight);
        if (pos.Row == grid.Length - 1 || _blockingFromUp.Contains(downValue))
            possibleTraces.ExceptWith(_facingDown);

        if (_facingDown.Contains(upValue)) possibleTraces.IntersectWith(_facingUp);
        if (_facingUp.Contains(downValue)) possibleTraces.IntersectWith(_facingDown);
        if (_facingRight.Contains(leftValue)) possibleTraces.IntersectWith(_facingLeft);
        if (_facingLeft.Contains(rightValue)) possibleTraces.IntersectWith(_facingRight);

        return possibleTraces;
    }

    private long CalculatePrintTime(char[][] grid) =>
        grid.AllCells()
            .Where(c => _all.Contains(c.Value))
            .Sum(c => (long)(c.Value switch
            {
                '|' => 2,
                '-' => 3,
                'F' => 5,
                '7' => 7,
                'L' => 11,
                'J' => 13,
                _ => throw new UnreachableException(),
            }) * (1 + c.Pos.Row + c.Pos.Col * 1000));
}
