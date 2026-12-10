namespace AdventOfCode.Y2026.Day09;

/// <summary>
/// Deduction-only solver for AoC 2026 Day 9 "Peaceful Parlor".
///
/// The repaired board is one single closed loop, so every non-obstructed cell
/// connects in exactly two directions: a tile shape is nothing more than a pair
/// of directions. The solver therefore tracks per cell which of the six shapes
/// are still possible and only ever removes shapes that are provably impossible.
///
/// Three necessary conditions drive the eliminations:
///
///  1. Arc consistency with the neighbours. A shape dies when the neighbour cannot
///     answer the connection, and also when the neighbour *must* answer it (every
///     remaining shape of that neighbour points at us) while this shape points away.
///
///  2. No premature closure. Once the determined cells already form a closed cycle
///     while other cells are still undetermined, no single loop can include them all.
///
///  3. Connectivity. The graph of still-possible edges, spanning every non-obstructed
///     cell, has to stay connected, otherwise the loop can never reach every cell.
///
/// Conditions 2 and 3 only ever drop a shape by pinning that shape on a copy of the
/// domain state and checking whether the result is contradictory. Nothing is guessed
/// and nothing is fixed: a cell is only pinned when a single shape is left for it.
/// </summary>
public class WorkingSolver
{
    private const int AllShapes = 0x3F;

    // Index order is the direction-bit order: 0 = up, 1 = right, 2 = down, 3 = left.
    private static readonly char[] ShapeChars = ['|', '-', 'L', 'F', '7', 'J'];

    // The two directions each shape connects to, as a bitmask of (1 << direction index).
    private static readonly int[] ShapeDirs =
    [
        (1 << 0) | (1 << 2), // |  up + down
        (1 << 3) | (1 << 1), // -  left + right
        (1 << 0) | (1 << 1), // L  up + right
        (1 << 1) | (1 << 2), // F  right + down
        (1 << 2) | (1 << 3), // 7  down + left
        (1 << 3) | (1 << 0), // J  left + up
    ];

    // Per direction: the step taken and the index of the opposite direction.
    private static readonly (int Dx, int Dy, int Opposite)[] Steps =
    [
        (0, -1, 2), // up    -> down
        (1, 0, 3),  // right -> left
        (0, 1, 0),  // down  -> up
        (-1, 0, 1), // left  -> right
    ];

    // ConnectMask[d] = the shapes that link towards direction d.
    private static readonly int[] ConnectMask = BuildConnectMasks();

    private int _width;
    private int _height;
    private bool[,] _blocked = new bool[0, 0];
    private int[,] _domain = new int[0, 0];
    private bool[,] _queued = new bool[0, 0];
    private readonly Queue<(int X, int Y)> _queue = new();
    private int _openCells;
    private (int X, int Y) _firstOpen;

    private static int[] BuildConnectMasks()
    {
        var masks = new int[Steps.Length];
        for (int d = 0; d < Steps.Length; d++)
        {
            for (int s = 0; s < ShapeDirs.Length; s++)
            {
                if ((ShapeDirs[s] & (1 << d)) != 0)
                {
                    masks[d] |= 1 << s;
                }
            }
        }
        return masks;
    }

    /// <summary>
    /// Deduces every trace of the board. Returns the fully repaired grid when the
    /// deduction is conclusive, or null after reporting the cells that were left open.
    /// </summary>
    public char[][] Solve(char[][] inputGrid)
    {
        Initialise(inputGrid);

        if (!PropagateAll())
        {
            ReportStall("the input already contradicts itself");
            return null!;
        }

        while (true)
        {
            if (CountUndetermined() == 0)
            {
                break;
            }

            var doomed = new List<(int X, int Y, int Shape)>();

            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    if (_blocked[x, y])
                    {
                        continue;
                    }

                    int shapes = _domain[x, y];
                    if (BitCount(shapes) <= 1)
                    {
                        continue;
                    }

                    foreach (int shape in SetBits(shapes))
                    {
                        int[,] backup = (int[,])_domain.Clone();
                        _domain[x, y] = 1 << shape;

                        bool viable = PropagateFrom(x, y) && NoPrematureClosure() && AllCellsConnected();

                        _domain = backup;

                        if (!viable)
                        {
                            doomed.Add((x, y, shape));
                        }
                    }
                }
            }

            if (doomed.Count == 0)
            {
                break;
            }

            foreach (var (x, y, shape) in doomed)
            {
                _domain[x, y] &= ~(1 << shape);
            }

            if (!PropagateAll())
            {
                ReportStall("removing the impossible shapes left a cell without options");
                return null!;
            }
        }

        int open = CountUndetermined();
        if (open > 0)
        {
            ReportStall($"stalled: {open} cells are still undetermined");
            return null!;
        }

        if (!IsSingleLoop())
        {
            ReportStall("the deduced board is not one single closed loop");
            return null!;
        }

        return ToGrid();
    }

    private void Initialise(char[][] inputGrid)
    {
        _height = inputGrid.Length;
        _width = inputGrid[0].Length;
        _blocked = new bool[_width, _height];
        _domain = new int[_width, _height];
        _queued = new bool[_width, _height];
        _queue.Clear();
        _openCells = 0;
        _firstOpen = (-1, -1);

        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                char c = inputGrid[y][x];
                if (c == '#')
                {
                    _blocked[x, y] = true;
                    continue;
                }

                int shape = Array.IndexOf(ShapeChars, c);
                _domain[x, y] = shape < 0 ? AllShapes : 1 << shape;

                if (_firstOpen.X < 0)
                {
                    _firstOpen = (x, y);
                }
                _openCells++;
            }
        }
    }

    // ------------------------------------------------------------------
    // Arc consistency
    // ------------------------------------------------------------------

    private bool PropagateAll()
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                Enqueue(x, y);
            }
        }
        return RunQueue();
    }

    private bool PropagateFrom(int x, int y)
    {
        Enqueue(x, y);
        for (int d = 0; d < Steps.Length; d++)
        {
            Enqueue(x + Steps[d].Dx, y + Steps[d].Dy);
        }
        return RunQueue();
    }

    private bool RunQueue()
    {
        while (_queue.Count > 0)
        {
            var (x, y) = _queue.Dequeue();
            _queued[x, y] = false;

            int narrowed = Narrow(x, y, _domain[x, y]);
            if (narrowed == 0)
            {
                _queue.Clear();
                Array.Clear(_queued);
                return false;
            }

            if (narrowed == _domain[x, y])
            {
                continue;
            }

            _domain[x, y] = narrowed;

            for (int d = 0; d < Steps.Length; d++)
            {
                Enqueue(x + Steps[d].Dx, y + Steps[d].Dy);
            }
        }

        return true;
    }

    private void Enqueue(int x, int y)
    {
        if (x < 0 || y < 0 || x >= _width || y >= _height) return;
        if (_blocked[x, y] || _queued[x, y]) return;

        _queued[x, y] = true;
        _queue.Enqueue((x, y));
    }

    /// <summary>
    /// Shrinks the domain of one cell against its four neighbours. Each direction is
    /// handled independently, so a single pass gives the exact result for the current
    /// neighbour domains.
    /// </summary>
    private int Narrow(int x, int y, int domain)
    {
        for (int d = 0; d < Steps.Length; d++)
        {
            if (domain == 0) return 0;

            var (dx, dy, opposite) = Steps[d];
            int nx = x + dx;
            int ny = y + dy;

            int here = ConnectMask[d];

            if (nx < 0 || ny < 0 || nx >= _width || ny >= _height || _blocked[nx, ny])
            {
                domain &= ~here;
                continue;
            }

            int there = ConnectMask[opposite];
            int neighbour = _domain[nx, ny];
            int answers = neighbour & there;
            int refuses = neighbour & ~there & AllShapes;

            if (answers == 0)
            {
                domain &= ~here;
            }
            else if (refuses == 0)
            {
                domain &= here;
            }
        }

        return domain;
    }

    // ------------------------------------------------------------------
    // Global necessary conditions
    // ------------------------------------------------------------------

    /// <summary>
    /// A cycle made only of already determined cells cannot grow any more, so it can
    /// only be the answer if it already covers the whole board.
    /// </summary>
    private bool NoPrematureClosure()
    {
        int determined = 0;
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (!_blocked[x, y] && BitCount(_domain[x, y]) == 1)
                {
                    determined++;
                }
            }
        }

        if (determined == _openCells)
        {
            return true;
        }

        var degree = new int[_width, _height];
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (_blocked[x, y] || BitCount(_domain[x, y]) != 1)
                {
                    continue;
                }

                int dirs = ShapeDirs[ShapeIndex(x, y)];
                for (int d = 0; d < Steps.Length; d++)
                {
                    if ((dirs & (1 << d)) == 0)
                    {
                        continue;
                    }

                    int nx = x + Steps[d].Dx;
                    int ny = y + Steps[d].Dy;
                    if (!IsDetermined(nx, ny))
                    {
                        continue;
                    }

                    if ((ShapeDirs[ShapeIndex(nx, ny)] & (1 << Steps[d].Opposite)) != 0)
                    {
                        degree[x, y]++;
                    }
                }
            }
        }

        var seen = new bool[_width, _height];
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (seen[x, y] || !IsDetermined(x, y) || degree[x, y] == 0)
                {
                    continue;
                }

                bool closed = true;
                var stack = new Stack<(int X, int Y)>();
                stack.Push((x, y));
                seen[x, y] = true;

                while (stack.Count > 0)
                {
                    var (cx, cy) = stack.Pop();
                    if (degree[cx, cy] != 2)
                    {
                        closed = false;
                    }

                    int dirs = ShapeDirs[ShapeIndex(cx, cy)];
                    for (int d = 0; d < Steps.Length; d++)
                    {
                        if ((dirs & (1 << d)) == 0)
                        {
                            continue;
                        }

                        int nx = cx + Steps[d].Dx;
                        int ny = cy + Steps[d].Dy;
                        if (!IsDetermined(nx, ny) || degree[nx, ny] == 0)
                        {
                            continue;
                        }

                        if ((ShapeDirs[ShapeIndex(nx, ny)] & (1 << Steps[d].Opposite)) == 0)
                        {
                            continue;
                        }

                        if (!seen[nx, ny])
                        {
                            seen[nx, ny] = true;
                            stack.Push((nx, ny));
                        }
                    }
                }

                if (closed)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Every cell has to end up on the single loop, so the graph of still-possible
    /// edges must keep every non-obstructed cell connected.
    /// </summary>
    private bool AllCellsConnected()
    {
        var seen = new bool[_width, _height];
        var stack = new Stack<(int X, int Y)>();
        stack.Push(_firstOpen);
        seen[_firstOpen.X, _firstOpen.Y] = true;
        int reached = 1;

        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            int dirs = _domain[x, y];

            for (int d = 0; d < Steps.Length; d++)
            {
                if ((dirs & ConnectMask[d]) == 0)
                {
                    continue;
                }

                int nx = x + Steps[d].Dx;
                int ny = y + Steps[d].Dy;
                if (nx < 0 || ny < 0 || nx >= _width || ny >= _height) continue;
                if (_blocked[nx, ny] || seen[nx, ny]) continue;
                if ((_domain[nx, ny] & ConnectMask[Steps[d].Opposite]) == 0) continue;

                seen[nx, ny] = true;
                reached++;
                stack.Push((nx, ny));
            }
        }

        return reached == _openCells;
    }

    // ------------------------------------------------------------------
    // Results
    // ------------------------------------------------------------------

    /// <summary>
    /// Walks the deduced board and verifies that every cell sits on one single loop.
    /// </summary>
    private bool IsSingleLoop()
    {
        if (_openCells == 0) return false;

        var seen = new bool[_width, _height];
        int startX = _firstOpen.X;
        int startY = _firstOpen.Y;
        int x = startX;
        int y = startY;
        int visited = 0;

        while (true)
        {
            if (x < 0 || y < 0 || x >= _width || y >= _height) return false;
            if (_blocked[x, y] || seen[x, y]) return false;

            seen[x, y] = true;
            visited++;

            int dirs = ShapeDirs[ShapeIndex(x, y)];
            int step = -1;
            for (int d = 0; d < Steps.Length; d++)
            {
                if ((dirs & (1 << d)) == 0) continue;

                int nx = x + Steps[d].Dx;
                int ny = y + Steps[d].Dy;
                if (nx < 0 || ny < 0 || nx >= _width || ny >= _height) continue;
                if (_blocked[nx, ny]) continue;
                if (seen[nx, ny] && (nx != startX || ny != startY)) continue;
                if ((ShapeDirs[ShapeIndex(nx, ny)] & (1 << Steps[d].Opposite)) == 0) continue;

                step = d;
                break;
            }

            if (step < 0) return false;

            x += Steps[step].Dx;
            y += Steps[step].Dy;

            if (x == startX && y == startY)
            {
                return visited == _openCells;
            }
        }
    }

    private char[][] ToGrid()
    {
        var result = new char[_height][];
        for (int y = 0; y < _height; y++)
        {
            result[y] = new char[_width];
            for (int x = 0; x < _width; x++)
            {
                result[y][x] = _blocked[x, y] ? '#' : ShapeChars[ShapeIndex(x, y)];
            }
        }
        return result;
    }

    private void ReportStall(string reason)
    {
        Console.WriteLine(reason);

        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (_blocked[x, y]) continue;

                int shapes = _domain[x, y];
                if (BitCount(shapes) <= 1) continue;

                var names = SetBits(shapes).Select(s => ShapeChars[s]);
                Console.WriteLine($"  ({x},{y}) could still be {string.Join(", ", names)}");
            }
        }

        for (int y = 0; y < _height; y++)
        {
            var row = new char[_width];
            for (int x = 0; x < _width; x++)
            {
                row[x] = _blocked[x, y] ? '#'
                       : BitCount(_domain[x, y]) == 1 ? ShapeChars[ShapeIndex(x, y)]
                       : '.';
            }
            Console.WriteLine(new string(row));
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private bool IsDetermined(int x, int y) =>
        x >= 0 && y >= 0 && x < _width && y < _height
        && !_blocked[x, y]
        && BitCount(_domain[x, y]) == 1;

    private int ShapeIndex(int x, int y)
    {
        int shapes = _domain[x, y];
        for (int s = 0; s < ShapeDirs.Length; s++)
        {
            if ((shapes & (1 << s)) != 0)
            {
                return s;
            }
        }
        return -1;
    }

    private int CountUndetermined()
    {
        int count = 0;
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (!_blocked[x, y] && BitCount(_domain[x, y]) > 1)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static IEnumerable<int> SetBits(int mask)
    {
        for (int s = 0; s < ShapeDirs.Length; s++)
        {
            if ((mask & (1 << s)) != 0)
            {
                yield return s;
            }
        }
    }

    private static int BitCount(int value)
    {
        int count = 0;
        while (value != 0)
        {
            count += value & 1;
            value >>= 1;
        }
        return count;
    }
}
