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

    public object PartOne(string[] lines)
    {
        var grid = lines.ToGrid();
        UpdateTraces(grid);

        return CalculatePrintTime(grid);
    }

    public void UpdateTraces(char[][] grid)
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

    public object PartTwo(string[] lines)
    {
        var grid = lines.ToGrid();
        UpdateTraces(grid);

        // Current solver: deduction-only constraint solver (see WorkingSolver).
        // Original pure recursive solver commented out for reference:
        // Pos[] unknowns = [.. grid.AllCells().Where(c => c.Value is '.').Select(p => p.Pos)];
        // 
        // bool Solve(int index = 0)
        // {
        //     if (index >= unknowns.Length)
        //         return IsSingleClosedLoop(grid);
        //
        //     var pos = unknowns[index];
        //     foreach (var trace in _all)
        //     {
        //         if (!IsValidTrace(grid, pos, trace)) continue;
        //
        //         grid.SetValueAt(pos, trace);
        //         if (Solve(index + 1)) return true;
        //         grid.SetValueAt(pos, '.');
        //     }
        //     return false;
        // }
        //
        // if (!Solve()) throw new UnreachableException();
        // return CalculatePrintTime(grid);

        //SolveLikeAGame(grid);
        //grid.PrintToConsole();
        //return CalculatePrintTime(grid);

        var solver = new WorkingSolver();
        var solvedGrid = solver.Solve(grid);

        if (solvedGrid == null) throw new UnreachableException();

        // Calculate print time for the solved grid
        return CalculatePrintTime(solvedGrid);
    }

    private void SolveLikeAGame(char[][] grid)
    {
        var unknowns = grid.AllCells().Where(c => c.Value is '.')
            .ToDictionary(c => c.Pos, c => GetPossibleTraces(grid, c.Pos));
        Dictionary<Pos, HashSet<char>> unknownRemovals = [];

        while (unknowns.Count > 0)
        {
            var updated = false;
outer:      foreach (var (pos, possibleTraces) in unknowns)
            {
                foreach (var trace in possibleTraces)
                {
                    if (unknownRemovals.TryGetValue(pos, out var r) && r.Contains(trace))
                    {
                        continue;
                    }

                    if (CanEliminate(pos, trace, grid))
                    {
                        if (!unknownRemovals.TryGetValue(pos, out var removals))
                        {
                            unknownRemovals[pos] = removals = [];
                        }
                        removals.Add(trace);
                        updated = true;

                        if (possibleTraces.Except(removals).ToArray() is { Length: 1 } singleOneLeft)
                        {
                            grid.SetValueAt(pos, singleOneLeft[0]);
                            break outer;
                        }
                    }
                }
            }

            if (!updated)
            {
                throw new InvalidOperationException("No more eliminations while the grid is not filled!!");
            }

            UpdateTraces(grid);

            unknowns = grid.AllCells().Where(c => c.Value is '.')
                .ToDictionary(c => c.Pos, c => GetPossibleTraces(grid, c.Pos));
        }
    }

    private bool CanEliminate(Pos pos, char trace, char[][] grid)
    {
        var clone = grid.DeepClone();
        clone.PrintToConsole();
        clone.SetValueAt(pos, trace);
        UpdateTraces(clone);
        clone.PrintToConsole();
        return HasPrematureLoop(clone) || HasDeadEnds(clone);
    }

    private bool HasPrematureLoop(char[][] grid)
    {
        HashSet<Pos> visited = [];
        var pipes = grid.AllCells().Where(c => _all.Contains(c.Value)).ToList();
        foreach (var (_, pos) in pipes)
        {
            if (visited.Contains(pos)) continue;

            if (IsOnLoop(grid, pos, visited))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOnLoop(char[][] grid, Pos pos, HashSet<Pos> visited)
    {
        var start = pos;
        var current = start;
        visited.Add(current);
        Pos prev = new(-1, -1);

        while (true)
        {
            var directions = GetDirections(grid.ValueAt(current));
            Pos next = new();
            bool found = false;
            foreach (var dir in directions)
            {
                var target = current + dir;
                if (target != prev && grid.Contains(target) && _all.Contains(grid.ValueAt(target)))
                {
                    next = target;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }

            prev = current;
            current = next;

            if (current == start)
            {
                return true;
            }

            if (!visited.Add(current))
            {
                return false;
            }
        } 
    }

    private bool HasDeadEnds(char[][] grid) =>
        grid.AllCells().Where(c => c.Value is '.').Any(c => GetPossibleTraces(grid, c.Pos).Count is 0);

    private bool IsSingleClosedLoop(char[][] grid)
    {
        var pipes = grid.AllCells().Where(c => _all.Contains(c.Value)).ToList();
        if (pipes.Count == 0) return false;

        var start = pipes[0].Pos;
        var current = start;
        var prev = new Pos(-1, -1);
        int visitedCount = 0;

        do
        {
            var directions = GetDirections(grid[current.Row][current.Col]);
            Pos next = new Pos(-1, -1);
            bool found = false;
            foreach (var dir in directions)
            {
                var target = current + dir;
                if (target != prev && grid.Contains(target) && _all.Contains(grid.ValueAt(target)))
                {
                    next = target;
                    found = true;
                    break;
                }
            }

            if (!found) return false;
            prev = current;
            current = next;
            visitedCount++;
        } while (current != start && visitedCount <= pipes.Count);

        return visitedCount == pipes.Count;
    }

    private static bool IsValidTrace(char[][] grid, Pos pos, char trace)
    {
        var directions = GetDirections(trace);
        foreach (var dir in Directions.Orthogonal)
        {
            var neighborPos = pos + dir;
            if (!grid.Contains(neighborPos))
            {
                if (directions.Contains(dir)) return false;
                continue;
            }

            var neighborTrace = grid.ValueAt(neighborPos);
            if (neighborTrace == '.') continue;
            if (neighborTrace == '#')
            {
                if (directions.Contains(dir)) return false;
                continue;
            }

            bool connectsToNeighbor = directions.Contains(dir);
            bool neighborConnectsToMe = GetDirections(neighborTrace).Contains(Directions.Opposite(dir));

            if (connectsToNeighbor != neighborConnectsToMe) return false;
        }
        return true;
    }

    private static Pos[] GetDirections(char trace) => trace switch
    {
        '|' => [Directions.Up, Directions.Down],
        '-' => [Directions.Left, Directions.Right],
        'F' => [Directions.Right, Directions.Down],
        '7' => [Directions.Left, Directions.Down],
        'L' => [Directions.Up, Directions.Right],
        'J' => [Directions.Up, Directions.Left],
        _ => [],
    };
}
