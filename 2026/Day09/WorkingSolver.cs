using System.Numerics;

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
///  2. No premature closure. Once determined cells form a closed cycle while other
///     cells are still undetermined, those cells can never join the single loop.
///     This is implied by connectivity, but it is a much cheaper check and rejects
///     those hypotheses before paying for a whole-board BFS.
///
///  3. Connectivity. The graph of still-possible edges must keep every non-obstructed
///     cell reachable from the first open cell, otherwise the loop can never reach it.
///
/// A shape is eliminated either directly by arc consistency during propagation, or
/// by temporarily pinning that candidate shape on an undetermined cell, propagating,
/// and testing conditions 2 and 3 on the resulting board. The pinned changes are
/// then rolled back via the trail. Nothing is guessed and nothing is permanently
/// fixed: a cell is only determined when a single shape is left for it, and a failed
/// test only drops the tested shape.
/// </summary>
public class WorkingSolver
{
    private const int AllShapes = 0x3F;

    // Shape index s is the bit position in a cell's domain mask (1 << s).
    // ShapeChars and ShapeDirs share this index, so their order must match.
    private static readonly char[] ShapeChars = ['|', '-', 'L', 'F', '7', 'J'];

    // The two directions each shape connects to, as a bitmask of (1 << direction index).
    // Direction indices follow Steps: 0 = up, 1 = right, 2 = down, 3 = left.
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

    // OppConnectMask[d] = the shapes a neighbour needs to answer a connection from direction d.
    private static readonly int[] OppConnectMask = [ConnectMask[2], ConnectMask[3], ConnectMask[0], ConnectMask[1]];

    // BitsByMask[m] = the shape indices contained in the domain mask m.
    private static readonly int[][] BitsByMask = BuildBitsByMask();

    private int _width;
    private int _height;
    private bool[,] _blocked = new bool[0, 0];
    private int[,] _domain = new int[0, 0];
    private bool[,] _queued = new bool[0, 0];
    private readonly Queue<(int X, int Y)> _queue = [];
    private int _openCells;
    private (int X, int Y) _firstOpen;

    // Number of non-obstructed cells whose domain holds exactly one shape.
    private int _determined;

    // Every domain change since the current mark, newest last. Narrowing is undone by
    // replaying this backwards, which replaces copying the whole domain per hypothesis.
    private readonly List<(int X, int Y, int Old)> _trail = [];

    // Cells that became determined since the current mark, newest last; used by
    // NoNewClosedCycle to limit its search to components a hypothesis touched.
    private readonly List<(int X, int Y)> _newlyDetermined = [];

    // Scratch state that is reused across calls so the hot loop does not allocate.
    private int[,] _cycleMark = new int[0, 0];
    private int _cycleGen;
    private int[,] _connMark = new int[0, 0];
    private int _connGen;
    private readonly Stack<(int X, int Y)> _walk = [];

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

    private static int[][] BuildBitsByMask()
    {
        var result = new int[AllShapes + 1][];
        for (int mask = 0; mask <= AllShapes; mask++)
        {
            List<int> bits = [];
            for (int s = 0; s < ShapeDirs.Length; s++)
            {
                if ((mask & (1 << s)) != 0)
                {
                    bits.Add(s);
                }
            }
            result[mask] = [.. bits];
        }
        return result;
    }

    /// <summary>
    /// Deduces every trace of the board. Returns the fully repaired grid when the
    /// deduction is conclusive, or null after reporting the reason it stalled.
    /// </summary>
    public char[][] Solve(char[][] inputGrid)
    {
        Initialise(inputGrid);

        if (!PropagateAll())
        {
            ReportStall("the input contradicts itself");
            return null!;
        }

        while (true)
        {
            if (_determined == _openCells)
            {
                break;
            }

            List<(int X, int Y, int Shape)> doomed = [];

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

                    foreach (int shape in BitsByMask[shapes])
                    {
                        int trailMark = _trail.Count;
                        int newlyMark = _newlyDetermined.Count;

                        Pin(x, y, shape);
                        bool viable = PropagateFrom(x, y)
                                   && NoNewClosedCycle(newlyMark)
                                   && AllCellsConnected();

                        Rollback(trailMark, newlyMark);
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

            foreach (var (dx, dy, shape) in doomed)
            {
                RemoveShape(dx, dy, shape);
            }

            if (!PropagateAll())
            {
                ReportStall("removing the impossible shapes left a cell without options");
                return null!;
            }
        }

        int open = _openCells - _determined;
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

    /// <summary>Temporarily forces one shape on a cell, remembering the change on the trail.</summary>
    private void Pin(int x, int y, int shape)
    {
        int old = _domain[x, y];
        if (old == 1 << shape)
        {
            return;
        }

        _trail.Add((x, y, old));
        _domain[x, y] = 1 << shape;

        if (BitCount(old) > 1)
        {
            _determined++;
            _newlyDetermined.Add((x, y));
        }
    }

    /// <summary>Permanently drops one shape from a cell.</summary>
    private void RemoveShape(int x, int y, int shape)
    {
        int old = _domain[x, y];
        int updated = old & ~(1 << shape);
        if (updated == old)
        {
            return;
        }

        _domain[x, y] = updated;
        if (BitCount(old) > 1 && BitCount(updated) == 1)
        {
            _determined++;
        }
    }

    /// <summary>Replays the trail backwards up to the given marks.</summary>
    private void Rollback(int trailMark, int newlyMark)
    {
        for (int i = _trail.Count - 1; i >= trailMark; i--)
        {
            var (x, y, old) = _trail[i];
            if (BitCount(_domain[x, y]) == 1)
            {
                _determined--;
            }
            _domain[x, y] = old;
        }

        _trail.RemoveRange(trailMark, _trail.Count - trailMark);
        _newlyDetermined.RemoveRange(newlyMark, _newlyDetermined.Count - newlyMark);
    }

    private void Initialise(char[][] inputGrid)
    {
        _height = inputGrid.Length;
        _width = inputGrid[0].Length;
        _blocked = new bool[_width, _height];
        _domain = new int[_width, _height];
        _queued = new bool[_width, _height];
        _cycleMark = new int[_width, _height];
        _connMark = new int[_width, _height];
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
                if (shape >= 0)
                {
                    _determined++;
                }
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

        bool consistent = RunQueue();

        // This runs outside any hypothesis, so its changes are permanent.
        _trail.Clear();
        _newlyDetermined.Clear();

        return consistent;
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

            int previous = _domain[x, y];
            _domain[x, y] = narrowed;
            _trail.Add((x, y, previous));

            if (BitCount(previous) > 1 && BitCount(narrowed) == 1)
            {
                _determined++;
                _newlyDetermined.Add((x, y));
            }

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
    /// Rejects a board where already determined cells close a loop while other cells
    /// are still open: such a loop can never grow, so those cells would be stranded.
    /// Assuming the board held no closed determined component before the hypothesis,
    /// only new determinations can have closed one, so this re-examines just the
    /// components touched since the mark.
    /// </summary>
    private bool NoNewClosedCycle(int newlyMark)
    {
        if (_determined == _openCells) return true;

        _cycleGen++;
        int gen = _cycleGen;

        for (int i = newlyMark; i < _newlyDetermined.Count; i++)
        {
            var (x, y) = _newlyDetermined[i];
            if (_cycleMark[x, y] == gen) continue;
            if (WalkDeterminedComponent(x, y, gen)) return false;
        }

        return true;
    }

    /// <summary>
    /// Floods the component of determined cells connected to (x,y) and returns whether
    /// it forms a closed loop (every cell has exactly two determined neighbours).
    /// </summary>
    private bool WalkDeterminedComponent(int x, int y, int gen)
    {
        _walk.Clear();
        _cycleMark[x, y] = gen;
        _walk.Push((x, y));
        bool closed = true;

        while (_walk.Count > 0)
        {
            var (cx, cy) = _walk.Pop();
            int dirs = ShapeDirs[ShapeIndex(cx, cy)];
            int determinedNeighbours = 0;

            for (int d = 0; d < Steps.Length; d++)
            {
                if ((dirs & (1 << d)) == 0) continue;

                int nx = cx + Steps[d].Dx;
                int ny = cy + Steps[d].Dy;
                if (!IsDetermined(nx, ny)) continue;
                if ((ShapeDirs[ShapeIndex(nx, ny)] & (1 << Steps[d].Opposite)) == 0) continue;

                determinedNeighbours++;
                if (_cycleMark[nx, ny] == gen) continue;

                _cycleMark[nx, ny] = gen;
                _walk.Push((nx, ny));
            }

            if (determinedNeighbours != 2)
            {
                closed = false;
            }
        }

        return closed;
    }

    /// <summary>
    /// Every cell has to end up on the single loop, so the graph of still-possible
    /// edges must keep every non-obstructed cell reachable from the first open cell,
    /// otherwise the loop can never reach it.
    /// </summary>
    private bool AllCellsConnected()
    {
        _connGen++;
        _walk.Clear();
        _walk.Push(_firstOpen);
        _connMark[_firstOpen.X, _firstOpen.Y] = _connGen;
        int reached = 1;

        while (_walk.Count > 0)
        {
            var (x, y) = _walk.Pop();

            for (int d = 0; d < Steps.Length; d++)
            {
                if ((_domain[x, y] & ConnectMask[d]) == 0) continue;

                int nx = x + Steps[d].Dx;
                int ny = y + Steps[d].Dy;
                if (nx < 0 || ny < 0 || nx >= _width || ny >= _height) continue;
                if (_blocked[nx, ny] || _connMark[nx, ny] == _connGen) continue;
                if ((_domain[nx, ny] & OppConnectMask[d]) == 0) continue;

                _connMark[nx, ny] = _connGen;
                reached++;
                _walk.Push((nx, ny));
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

                var names = BitsByMask[shapes].Select(s => ShapeChars[s]);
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

    private static int BitCount(int value) => 
        BitOperations.PopCount((uint)value);
}
