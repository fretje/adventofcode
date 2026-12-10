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
            foreach (var cell in grid.AllCells().Where(c => c.Value == '.'))
            {
                var possibleValues = _all.ToHashSet();
                var upValue = grid.ValueAt(cell.Pos + Directions.Up);
                var downValue = grid.ValueAt(cell.Pos + Directions.Down);
                var leftValue = grid.ValueAt(cell.Pos + Directions.Left);
                var rightValue = grid.ValueAt(cell.Pos + Directions.Right);

                if (cell.Col is 0 || _blockingFromRight.Contains(leftValue))
                {
                    possibleValues = [.. possibleValues.Except(_facingLeft)];
                }
                if (cell.Row is 0 || _blockingFromDown.Contains(upValue))
                {
                    possibleValues = [.. possibleValues.Except(_facingUp)];
                }
                if (cell.Col == grid[0].Length - 1 || _blockingFromLeft.Contains(rightValue))
                {
                    possibleValues = [.. possibleValues.Except(_facingRight)];
                }
                if (cell.Row == grid.Length - 1 || _blockingFromUp.Contains(downValue))
                {
                    possibleValues = [.. possibleValues.Except(_facingDown)];
                }
                if (_facingDown.Contains(upValue))
                {
                    possibleValues = [.. possibleValues.Intersect(_facingUp)];
                }
                if (_facingUp.Contains(downValue))
                {
                    possibleValues = [.. possibleValues.Intersect(_facingDown)];
                }
                if (_facingRight.Contains(leftValue))
                {
                    possibleValues = [.. possibleValues.Intersect(_facingLeft)];
                }
                if (_facingLeft.Contains(rightValue))
                {
                    possibleValues = [.. possibleValues.Intersect(_facingRight)];
                }

                if (possibleValues.Count is 1)
                {
                    grid.SetValueAt(cell.Pos, possibleValues.First());
                    cellsUpdated = true;
                }
            }
        }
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

        Pos[] unknowns = [.. grid.AllCells().Where(c => c.Value is '.').Select(p => p.Pos)];
        int originalKnownCount = grid.AllCells().Count(c => _all.Contains(c.Value));

        bool Solve(int index = 0)
        {
            if (index == 0)
            {
                Console.WriteLine($"originalKnownCount={originalKnownCount}");
                Console.WriteLine($"unknowns.Length={unknowns.Length}");
                Console.WriteLine($"grid pipe count={grid.AllCells().Count(c => _all.Contains(c.Value))}");
                Console.WriteLine($"expected at idx=0={originalKnownCount + 0}");
            }

            if (index >= unknowns.Length)
            {
                return IsSingleClosedLoop(grid);
            }

            var pos = unknowns[index];

            foreach (var trace in _all)
            {
                if (!IsValidTrace(grid, pos, trace))
                {
                    continue;
                }

                grid.SetValueAt(pos, trace);

                if (index > 1 && !CanStillFormLoop(grid, index, unknowns, originalKnownCount))
                {
                    grid.SetValueAt(pos, '.'); // reset and skip
                    Console.WriteLine($"DEBUG skip idx={index} pos={pos} reason=canstillformloop");
                    continue;
                }

                if (Solve(index + 1))
                {
                    return true;
                }
            }

            grid.SetValueAt(pos, '.'); // backtrack
            return false;
        }

        if (!Solve())
        {
            throw new UnreachableException();
        }

        return CalculatePrintTime(grid);
    }

    bool CanStillFormLoop(char[][] grid, int idx, Pos[] unknowns, int originalKnownCount)
    {
        // 1. Count consistency: placed pipes must match expected
        int unknownsSolved = idx + 1;  // pipes placed including current
        int expectedTotal = originalKnownCount + unknownsSolved;
        int actualPipeCount = grid.AllCells().Count(c => _all.Contains(c.Value));
        if (actualPipeCount != expectedTotal)
        {
            Console.WriteLine($"DEBUG CanStillFormLoop countfail idx={idx} actual={actualPipeCount} expected={expectedTotal}");
            return false;
        }

        // 2. Connectivity: all pipe cells in ONE connected component (BFS)
        // Find first pipe cell
        var start = unknowns[idx];
        Console.WriteLine($"DEBUG CanStillFormLoop startCell=({start.Row},{start.Col})");
        
        HashSet<Pos> vis = [start];
        Queue<Pos> q = [];
        q.Enqueue(start);

        while (q.Count > 0)
        {
            var p = q.Dequeue();
            foreach (var n in PipeNeighbors(grid, p))
            {
                if (vis.Add(n)) 
                { 
                    q.Enqueue(n); 
                }
            }
        }
        int totalPipeCells = grid.AllCells().Count(c => _all.Contains(c.Value));
        if (vis.Count != totalPipeCells)
        {
            Console.WriteLine($"DEBUG CanStillFormLoop connectivityfail idx={idx} vis={vis.Count} total={totalPipeCells}");
            return false;
        }

        // 3. No dangling ends: every end reaches another end
        foreach (var p in grid.AllCells().Where(c => _all.Contains(c.Value)).Select(c => c.Pos))
        {
            foreach (var end in PipeEnds(grid, p))
            {
                // BFS from this end through pipe cells only
                HashSet<Pos> reachable = [];
                Queue<Pos> bq = [];
                bq.Enqueue(end);
                while (bq.Count > 0)
                {
                    var c = bq.Dequeue();
                    reachable.Add(c);
                    foreach (var nc in PipeNeighbors(grid, c))
                    {
                        if (!reachable.Contains(nc))
                        {
                            bq.Enqueue(nc);
                        }
                    }
                }
                if (!reachable.Any(x => grid.AllCells().Any(cc => cc.Pos.Equals(x) && _all.Contains(cc.Value))))
                {
                    Console.WriteLine($"DEBUG CanStillFormLoop danglingfail idx={idx}");
                    return false;
                }
            }
        }
        return true;
    }

    IEnumerable<Pos> PipeNeighbors(char[][] grid, Pos p)
    {
        int r = p.Row, c = p.Col, R = grid.Length, C = grid[0].Length;
        char pipe = grid[r][c];
        List<Pos> result = [];

        foreach (var dir in GetDirections(pipe))
        {
            var nr = r + dir.Row;  // or however Directions are structured
            var nc = c + dir.Col;
            if (nr >= 0 && nr < R && nc >= 0 && nc < C)
            {
                if (_all.Contains(grid[nr][nc]))  // neighbor is a pipe
                {
                    result.Add(new Pos(nr, nc));
                }
            }
        }
        return result;
    }

    IEnumerable<Pos> PipeEnds(char[][] grid, Pos p)
    {
        int r = p.Row, c = p.Col, R = grid.Length, C = grid[0].Length;
        return new[]
        {
            new(r - 1, c), new Pos(r + 1, c),
            new Pos(r, c - 1), new Pos(r, c + 1)
        }.Where(x => x.Row >= 0 && x.Row < R && x.Col >= 0 && x.Col < C && !_all.Contains(grid[x.Row][x.Col]));
    }

    private bool IsSingleClosedLoop(char[][] grid)
    {
        var start = grid.AllCells().Where(c => _all.Contains(c.Value)).First().Pos;
        var pipeCellCount = grid.AllCells().Count(c => _all.Contains(c.Value));

        // Find first valid exit from start - a neighbor that's a pipe cell
        var startDirections = GetDirections(grid[start.Row][start.Col]);
        Pos? firstMove = null;
        foreach (var direction in startDirections)
        {
            var next = start + direction;
            if (next.Row >= 0 && next.Row < grid.Length && next.Col >= 0 && next.Col < grid[0].Length)
            {
                if (_all.Contains(grid[next.Row][next.Col]))
                {
                    firstMove = next;
                    break;
                }
            }
        }

        if (firstMove == null)
        {
            return false;
        }

        // Walk the loop: always move to pipe neighbor that's NOT the previous position
        Pos current = firstMove.Value;
        Pos prev = start; // Start with start as "previous" so first step has something to not-go-back to
        var visited = new HashSet<Pos> { start, current };
        int steps = 2; // We've visited start and firstMove

        while (steps < pipeCellCount)
        {
            var trace = grid[current.Row][current.Col];
            Pos? next = null;

            foreach (var direction in GetDirections(trace))
            {
                var candidate = current + direction;
                if (candidate.Row >= 0 && candidate.Row < grid.Length &&
                    candidate.Col >= 0 && candidate.Col < grid[0].Length &&
                    _all.Contains(grid[candidate.Row][candidate.Col]) &&
                        !(candidate.Row == prev.Row && candidate.Col == prev.Col))
                {
                    next = candidate;
                    break;
                }
            }

            if (next == null)
            {
                return false;
            }

            // If we've visited this cell before and it's not the start, we have a smaller loop
            if (visited.Contains(next.Value) && !(next.Value.Row == start.Row && next.Value.Col == start.Col))
            {
                return false;
            }

            prev = current;
            current = next.Value;
            visited.Add(current);
            steps++;
        }

        // Must end at start after visiting all pipe cells
        return current.Row == start.Row && current.Col == start.Col;
    }

    static bool IsValidTrace(char[][] grid, Pos pos, char trace)
    {
        var traceDirections = GetDirections(trace);
            int knownNeighborCount = 0;
            int validKnownNeighborCount = 0;

        foreach (var direction in Directions.Orthogonal)
        {
            var neighbor = pos + direction;
            if (!grid.Contains(neighbor) || grid.ValueAt(neighbor) is '#')
            {
                if (traceDirections.Contains(direction))
                {
                    return false;
                }
            }
            else if (grid.ValueAt(neighbor) != '.')
            {
                // Known neighbor pipe - must have matching connection
                    knownNeighborCount++;
                if (!GetDirections(trace).Contains(direction) ||
                    !GetDirections(grid.ValueAt(neighbor)).Contains(Directions.Opposite(direction)))
                {
                    return false;
                }
                    else
                    {
                        validKnownNeighborCount++;
                    }
            }
            // else neighbor is '.' - allow backtracking (no validation needed)
        }

            // If the current cell is adjacent to known pipes, the placed pipe must
            // connect to at least one of them to integrate with the existing network
            if (knownNeighborCount > 0 && validKnownNeighborCount == 0)
            {
                return false;
            }

        return true;
    }

    static Pos[] GetDirections(char trace) =>
        trace switch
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


