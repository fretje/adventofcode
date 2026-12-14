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
public class BoardSolver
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
    private static readonly (int DCol, int DRow, int Opposite)[] Steps =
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
    private readonly Queue<(int Col, int Row)> _queue = [];
    private int _openCells;
    private (int Col, int Row) _firstOpen = (-1, -1);

    // Number of non-obstructed cells whose domain holds exactly one shape.
    private int _determined;

    // Every domain change since the current mark, newest last. Narrowing is undone by
    // replaying this backwards, which replaces copying the whole domain per hypothesis.
    private readonly List<(int Col, int Row, int Old)> _trail = [];

    // Cells that became determined since the current mark, newest last; used by
    // NoNewClosedCycle to limit its search to components a hypothesis touched.
    private readonly List<(int Col, int Row)> _newlyDetermined = [];

    // Scratch state that is reused across calls so the hot loop does not allocate.
    private int[,] _cycleMark = new int[0, 0];
    private int _cycleGen;
    private int[,] _connMark = new int[0, 0];
    private int _connGen;
    private readonly Stack<(int Col, int Row)> _walk = [];

    private static int[] BuildConnectMasks()
    {
        var masks = new int[Steps.Length];
        for (int dir = 0; dir < Steps.Length; dir++)
        {
            for (int shape = 0; shape < ShapeDirs.Length; shape++)
            {
                if ((ShapeDirs[shape] & (1 << dir)) != 0)
                {
                    masks[dir] |= 1 << shape;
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
            for (int shape = 0; shape < ShapeDirs.Length; shape++)
            {
                if ((mask & (1 << shape)) != 0)
                {
                    bits.Add(shape);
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

            List<(int Col, int Row, int Shape)> doomed = [];

            for (int row = 0; row < _height; row++)
            {
                for (int col = 0; col < _width; col++)
                {
                    if (_blocked[col, row])
                    {
                        continue;
                    }

                    int shapes = _domain[col, row];
                    if (ShapeCount(shapes) <= 1)
                    {
                        continue;
                    }

                    foreach (int shape in BitsByMask[shapes])
                    {
                        int trailMark = _trail.Count;
                        int newlyMark = _newlyDetermined.Count;

                        Pin(col, row, shape);
                        bool viable = PropagateFrom(col, row)
                            && NoNewClosedCycle(newlyMark)
                            && AllCellsConnected();

                        Rollback(trailMark, newlyMark);
                        if (!viable)
                        {
                            doomed.Add((col, row, shape));
                        }
                    }
                }
            }

            if (doomed.Count == 0)
            {
                break;
            }

            foreach (var (col, row, shape) in doomed)
            {
                RemoveShape(col, row, shape);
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
    private void Pin(int col, int row, int shape)
    {
        int old = _domain[col, row];
        if (old == 1 << shape)
        {
            return;
        }

        _trail.Add((col, row, old));
        _domain[col, row] = 1 << shape;

        if (ShapeCount(old) > 1)
        {
            _determined++;
            _newlyDetermined.Add((col, row));
        }
    }

    /// <summary>Permanently drops one shape from a cell.</summary>
    private void RemoveShape(int col, int row, int shape)
    {
        int old = _domain[col, row];
        int updated = old & ~(1 << shape);
        if (updated == old)
        {
            return;
        }

        _domain[col, row] = updated;
        if (ShapeCount(old) > 1 && ShapeCount(updated) == 1)
        {
            _determined++;
        }
    }

    /// <summary>Replays the trail backwards up to the given marks.</summary>
    private void Rollback(int trailMark, int newlyMark)
    {
        for (int i = _trail.Count - 1; i >= trailMark; i--)
        {
            var (col, row, old) = _trail[i];
            if (ShapeCount(_domain[col, row]) == 1)
            {
                _determined--;
            }
            _domain[col, row] = old;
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

        for (int row = 0; row < _height; row++)
        {
            for (int col = 0; col < _width; col++)
            {
                char c = inputGrid[row][col];
                if (c is '#')
                {
                    _blocked[col, row] = true;
                    continue;
                }

                int shape = Array.IndexOf(ShapeChars, c);
                _domain[col, row] = shape < 0 ? AllShapes : 1 << shape;

                if (_firstOpen.Col < 0)
                {
                    _firstOpen = (col, row);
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
        for (int row = 0; row < _height; row++)
        {
            for (int col = 0; col < _width; col++)
            {
                Enqueue(col, row);
            }
        }

        bool consistent = RunQueue();

        // This runs outside any hypothesis, so its changes are permanent.
        _trail.Clear();
        _newlyDetermined.Clear();

        return consistent;
    }

    private bool PropagateFrom(int col, int row)
    {
        Enqueue(col, row);
        for (int dir = 0; dir < Steps.Length; dir++)
        {
            Enqueue(col + Steps[dir].DCol, row + Steps[dir].DRow);
        }
        return RunQueue();
    }

    private bool RunQueue()
    {
        while (_queue.Count > 0)
        {
            var (col, row) = _queue.Dequeue();
            _queued[col, row] = false;

            int narrowed = Narrow(col, row, _domain[col, row]);
            if (narrowed == 0)
            {
                _queue.Clear();
                Array.Clear(_queued);
                return false;
            }

            if (narrowed == _domain[col, row])
            {
                continue;
            }

            int previous = _domain[col, row];
            _domain[col, row] = narrowed;
            _trail.Add((col, row, previous));

            if (ShapeCount(previous) > 1 && ShapeCount(narrowed) == 1)
            {
                _determined++;
                _newlyDetermined.Add((col, row));
            }

            for (int d = 0; d < Steps.Length; d++)
            {
                Enqueue(col + Steps[d].DCol, row + Steps[d].DRow);
            }
        }

        return true;
    }

    private void Enqueue(int col, int row)
    {
        if (col < 0 || row < 0 || col >= _width || row >= _height) return;
        if (_blocked[col, row] || _queued[col, row]) return;

        _queued[col, row] = true;
        _queue.Enqueue((col, row));
    }

    /// <summary>
    /// Shrinks the domain of one cell against its four neighbours. Each direction is
    /// handled independently, so a single pass gives the exact result for the current
    /// neighbour domains.
    /// </summary>
    private int Narrow(int col, int row, int domain)
    {
        for (int dir = 0; dir < Steps.Length; dir++)
        {
            if (domain == 0) return 0;

            var (dcol, drow, opposite) = Steps[dir];
            int nextCol = col + dcol;
            int nextRow = row + drow;

            int here = ConnectMask[dir];

            if (nextCol < 0 || nextRow < 0 || nextCol >= _width || nextRow >= _height || _blocked[nextCol, nextRow])
            {
                domain &= ~here;
                continue;
            }

            int there = ConnectMask[opposite];
            int neighbour = _domain[nextCol, nextRow];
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
            var (col, row) = _newlyDetermined[i];
            if (_cycleMark[col, row] == gen) continue;
            if (WalkDeterminedComponent(col, row, gen)) return false;
        }

        return true;
    }

    /// <summary>
    /// Floods the component of determined cells connected to (col,row) and returns whether
    /// it forms a closed loop (every cell has exactly two determined neighbours).
    /// </summary>
    private bool WalkDeterminedComponent(int col, int row, int gen)
    {
        _walk.Clear();
        _cycleMark[col, row] = gen;
        _walk.Push((col, row));
        bool closed = true;

        while (_walk.Count > 0)
        {
            var (curCol, curRow) = _walk.Pop();
            int dirs = ShapeDirs[ShapeIndex(curCol, curRow)];
            int determinedNeighbours = 0;

            for (int dir = 0; dir < Steps.Length; dir++)
            {
                if ((dirs & (1 << dir)) == 0) continue;

                int nextCol = curCol + Steps[dir].DCol;
                int nextRow = curRow + Steps[dir].DRow;
                if (!IsDetermined(nextCol, nextRow)) continue;
                if ((ShapeDirs[ShapeIndex(nextCol, nextRow)] & (1 << Steps[dir].Opposite)) == 0) continue;

                determinedNeighbours++;
                if (_cycleMark[nextCol, nextRow] == gen) continue;

                _cycleMark[nextCol, nextRow] = gen;
                _walk.Push((nextCol, nextRow));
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
        _connMark[_firstOpen.Col, _firstOpen.Row] = _connGen;
        int reached = 1;

        while (_walk.Count > 0)
        {
            var (col, row) = _walk.Pop();

            for (int dir = 0; dir < Steps.Length; dir++)
            {
                if ((_domain[col, row] & ConnectMask[dir]) == 0) continue;

                int nextCol = col + Steps[dir].DCol;
                int nextRow = row + Steps[dir].DRow;
                if (nextCol < 0 || nextRow < 0 || nextCol >= _width || nextRow >= _height) continue;
                if (_blocked[nextCol, nextRow] || _connMark[nextCol, nextRow] == _connGen) continue;
                if ((_domain[nextCol, nextRow] & OppConnectMask[dir]) == 0) continue;

                _connMark[nextCol, nextRow] = _connGen;
                reached++;
                _walk.Push((nextCol, nextRow));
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
        int startCol = _firstOpen.Col;
        int startRow = _firstOpen.Row;
        int col = startCol;
        int row = startRow;
        int visited = 0;

        while (true)
        {
            if (col < 0 || row < 0 || col >= _width || row >= _height) return false;
            if (_blocked[col, row] || seen[col, row]) return false;

            seen[col, row] = true;
            visited++;

            int dirs = ShapeDirs[ShapeIndex(col, row)];
            int step = -1;
            for (int dir = 0; dir < Steps.Length; dir++)
            {
                if ((dirs & (1 << dir)) == 0) continue;

                int nextCol = col + Steps[dir].DCol;
                int nextRow = row + Steps[dir].DRow;
                if (nextCol < 0 || nextRow < 0 || nextCol >= _width || nextRow >= _height) continue;
                if (_blocked[nextCol, nextRow]) continue;
                if (seen[nextCol, nextRow] && (nextCol != startCol || nextRow != startRow)) continue;
                if ((ShapeDirs[ShapeIndex(nextCol, nextRow)] & (1 << Steps[dir].Opposite)) == 0) continue;

                step = dir;
                break;
            }

            if (step < 0) return false;

            col += Steps[step].DCol;
            row += Steps[step].DRow;

            if (col == startCol && row == startRow)
            {
                return visited == _openCells;
            }
        }
    }

    private char[][] ToGrid()
    {
        var result = new char[_height][];
        for (int row = 0; row < _height; row++)
        {
            result[row] = new char[_width];
            for (int col = 0; col < _width; col++)
            {
                result[row][col] = _blocked[col, row] ? '#' : ShapeChars[ShapeIndex(col, row)];
            }
        }
        return result;
    }

    private void ReportStall(string reason)
    {
        Console.WriteLine(reason);

        for (int row = 0; row < _height; row++)
        {
            for (int col = 0; col < _width; col++)
            {
                if (_blocked[col, row]) continue;

                int shapes = _domain[col, row];
                if (ShapeCount(shapes) <= 1) continue;

                var names = BitsByMask[shapes].Select(shape => ShapeChars[shape]);
                Console.WriteLine($"  ({col},{row}) could still be {string.Join(", ", names)}");
            }
        }

        for (int row = 0; row < _height; row++)
        {
            var chars = new char[_width];
            for (int col = 0; col < _width; col++)
            {
                chars[col] = _blocked[col, row] ? '#'
                    : ShapeCount(_domain[col, row]) == 1 ? ShapeChars[ShapeIndex(col, row)]
                    : '.';
            }
            Console.WriteLine(new string(chars));
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private bool IsDetermined(int col, int row) =>
        col >= 0 && row >= 0 && col < _width && row < _height
        && !_blocked[col, row]
        && ShapeCount(_domain[col, row]) == 1;

    private int ShapeIndex(int col, int row)
    {
        int shapes = _domain[col, row];
        for (int shape = 0; shape < ShapeDirs.Length; shape++)
        {
            if ((shapes & (1 << shape)) != 0)
            {
                return shape;
            }
        }
        return -1;
    }

    private static int ShapeCount(int value) => 
        BitOperations.PopCount((uint)value);
}
