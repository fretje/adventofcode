using System.Diagnostics;

namespace AdventOfCode.Y2026.Day07;

public record At(Pos Pos);
public record From(string Location, Pos Distance);
public record Between(string Location1, string Location2);

public readonly union Instruction(At, From, Between);

[ProblemName("Lava Flows")]
class Solution : Solver
{
    public object PartOne(string[] lines) => GetLocation("SHOVEL", ParseInput(lines), []);

    private static Dictionary<string, List<Instruction>> ParseInput(string[] lines)
    {
        Dictionary<string, List<Instruction>> input = [];
        foreach (var parts in lines.Select(line => line.Split(' ')))
        {
            var item = parts[0];
            Instruction instruction = parts[2..] switch
            {
                ["at", string pos] => new At(Pos.Parse(pos)),
                [string pos, "from", string loc] => new From(loc, Pos.Parse(pos)),
                ["between", string loc1, "and", string loc2] => new Between(loc1, loc2),
                var x => throw new UnreachableException(string.Join(' ', x))
            };

            if (!input.TryGetValue(item, out var list))
            {
                input[item] = list = [];
            }

            list.Add(instruction);
        }
        return input;
    }

    private static Pos GetLocation(string item, Dictionary<string, List<Instruction>> input, Dictionary<string, Pos> memo)
    {
        if (memo.TryGetValue(item, out var existing))
        {
            return existing;
        }

        foreach (var instr in input.GetValueOrDefault(item, []))
        {
            var location = instr switch
            {
                At at => at.Pos,
                From from => GetLocation(from.Location, input, memo) + from.Distance,
                Between between => GetLocation(between.Location1, input, memo)
                         .Midpoint(GetLocation(between.Location2, input, memo)),
            };
            memo.Add(item, location);
            return location;
        }

        throw new UnreachableException($"No resolvable instruction for {item}");
    }

    public object PartTwo(string[] lines) => FindXCoordinates(ParseInput(lines));

    private static Pos FindXCoordinates(Dictionary<string, List<Instruction>> instructions)
    {
        // Build undirected graph
        Dictionary<string, HashSet<string>> edges = [];

        static void AddEdge(Dictionary<string, HashSet<string>> edges, string from, string to)
        {
            if (!edges.TryGetValue(from, out var value1))
            {
                edges[from] = value1 = [];
            }
            value1.Add(to);
            if (!edges.TryGetValue(to, out var value2))
            {
                edges[to] = value2 = [];
            }
            value2.Add(from);
        }

        foreach (var kv in instructions)
        {
            var key = kv.Key;
            if (!edges.ContainsKey(key))
            {
                edges[key] = [];
            }

            foreach (var instr in kv.Value)
            {
                switch (instr)
                {
                    case From from:
                        AddEdge(edges, key, from.Location);
                        break;
                    case Between between:
                        AddEdge(edges, key, between.Location1);
                        AddEdge(edges, key, between.Location2);
                        break;
                }
            }
        }

        // Ensure all referenced nodes exist
        HashSet<string> allNodes = [.. edges.Keys];
        foreach (var kv in edges)
        {
            foreach (var neighbor in kv.Value)
            {
                allNodes.Add(neighbor);
            }
        }
        foreach (var node in allNodes)
        {
            if (!edges.ContainsKey(node))
            {
                edges[node] = [];
            }
        }

        // BFS from X to find its component
        HashSet<string> visited = [];
        Queue<string> queue = [];
        queue.Enqueue("X");

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (visited.Contains(current))
            {
                continue;
            }
            visited.Add(current);

            foreach (var neighbor in edges[current])
            {
                if (!visited.Contains(neighbor))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        // Map node names to indices (sorted for determinism)
        string[] nodeList = [.. visited.OrderBy(n => n)];
        var nodeIndex = nodeList.Select((n, i) => (Node: n, Index: i)).ToDictionary(x => x.Node, x => x.Index);
        var numNodes = nodeList.Length;

        // Build separate linear systems for column and row variables.
        // Column equations only involve column variables (node indices 0..n-1).
        // Row equations only involve row variables (node indices 0..n-1).
        // The systems are independent, so we can solve them separately for a ~4x speedup.

        // Count total instructions in visited component
        int totalInstr = 0;
        foreach (var kv in instructions.Where(kvp => visited.Contains(kvp.Key)))
        {
            totalInstr += kv.Value.Count;
        }

        // Column system: A_col * x_col = b_col  (numNodes unknowns: node column positions)
        // Row system: A_row * x_row = b_row  (numNodes unknowns: node row positions)
        // Both have one equation per instruction, so totalInstr rows each.
        var A_col = new double[totalInstr, numNodes];
        var b_col = new double[totalInstr];
        var A_row = new double[totalInstr, numNodes];
        var b_row = new double[totalInstr];

        // Row counter: one increment per instruction (same index for both systems)
        var rowIdx = 0;
        foreach (var kv in instructions.Where(kvp => visited.Contains(kvp.Key)))
        {
            if (!nodeIndex.TryGetValue(kv.Key, out var keyIdx))
            {
                rowIdx += kv.Value.Count;
                continue;
            }

            var keyVarIdx = keyIdx; // variable index within the n×n system (0..n-1)

            foreach (var instr in kv.Value)
            {
                // Column equation (involves column variables: i for each node i,
                // mapped to even indices 2*i in the original interleaved system)
                SetupColEquationSplit(A_col, b_col, rowIdx, keyVarIdx, nodeIndex, instr);
                rowIdx++;

                // Row equation (involves row variables: i for each node i,
                // mapped to odd indices 2*i+1 in the original interleaved system)
                SetupRowEquationSplit(A_row, b_row, rowIdx - 1, keyVarIdx, nodeIndex, instr);
            }
        }

        // Solve column system, then row system
        var colResult = SolveLinearSystemSplit(A_col, b_col, numNodes);
        var rowResult = SolveLinearSystemSplit(A_row, b_row, numNodes);

        var x_col = colResult.X;
        var x_row = rowResult.X;

        // Extract X's coordinates
        if (!nodeIndex.TryGetValue("X", out var xIdx))
        {
            throw new InvalidOperationException("X not found in component");
        }

        return new(Convert.ToInt32(x_col[xIdx]), Convert.ToInt32(x_row[xIdx]));
    }

    /// <summary>
    /// Sets up a column equation (x-coordinate) for a given instruction.
    /// Each row in the linear system represents one equation, with variables
    /// for both column and row positions of all nodes in the component.
    /// </summary>
    private static void SetupColEquation(double[,] A, double[] b, int rowIdx, int keyVarIdx,
        Dictionary<string, int> nodeIndex, Instruction instr)
    {
        b[rowIdx] = 0;

        if (instr is At at)
        {
            // key is at (at.Pos.Col, at.Pos.Row) → key.Col = at.Pos.Col
            A[rowIdx, keyVarIdx] = 1;
            b[rowIdx] = at.Pos.Col;
        }
        else if (instr is From from
            && nodeIndex.TryGetValue(from.Location, out var fromIdx))
        {
            // key - from.Location = from.Distance.Col → key.Col - from.Col = from.Distance.Col
            var fromVarIdx = fromIdx * 2; // from's column variable
            A[rowIdx, keyVarIdx] = 1;
            A[rowIdx, fromVarIdx] = -1;
            b[rowIdx] = from.Distance.Col;
        }
        else if (instr is Between between
            && nodeIndex.TryGetValue(between.Location1, out var loc1Idx)
            && nodeIndex.TryGetValue(between.Location2, out var loc2Idx))
        {
            // key = (loc1 + loc2) / 2 → 2·key.Col - loc1.Col - loc2.Col = 0
            var loc1VarIdx = loc1Idx * 2; // loc1's column variable
            var loc2VarIdx = loc2Idx * 2; // loc2's column variable
            A[rowIdx, keyVarIdx] = 2;
            A[rowIdx, loc1VarIdx] = -1;
            A[rowIdx, loc2VarIdx] = -1;
        }
    }

    /// <summary>
    /// Sets up a row equation (y-coordinate) for a given instruction.
    /// Each row in the linear system represents one equation, with variables
    /// for both column and row positions of all nodes in the component.
    /// </summary>
    private static void SetupRowEquation(double[,] A, double[] b, int rowIdx, int keyVarIdx,
        Dictionary<string, int> nodeIndex, Instruction instr)
    {
        b[rowIdx] = 0;

        if (instr is At at)
        {
            // key is at (at.Pos.Col, at.Pos.Row) → key.Row = at.Pos.Row
            // Row variable for this key is at index keyVarIdx + 1
            A[rowIdx, keyVarIdx + 1] = 1;
            b[rowIdx] = at.Pos.Row;
        }
        else if (instr is From from && nodeIndex.TryGetValue(from.Location, out var fromIdx))
        {
            // key - from.Location = from.Distance.Row → key.Row - from.Row = from.Distance.Row
            var fromVarIdx = fromIdx * 2 + 1; // from's row variable
            A[rowIdx, keyVarIdx + 1] = 1;
            A[rowIdx, fromVarIdx] = -1;
            b[rowIdx] = from.Distance.Row;
        }
        else if (instr is Between between
            && nodeIndex.TryGetValue(between.Location1, out var loc1Idx)
            && nodeIndex.TryGetValue(between.Location2, out var loc2Idx))
        {
            // key = (loc1 + loc2) / 2 → 2·key.Row - loc1.Row - loc2.Row = 0
            var loc1VarIdx = loc1Idx * 2 + 1; // loc1's row variable
            var loc2VarIdx = loc2Idx * 2 + 1; // loc2's row variable
            A[rowIdx, keyVarIdx + 1] = 2;
            A[rowIdx, loc1VarIdx] = -1;
            A[rowIdx, loc2VarIdx] = -1;
        }
    }

    private record SolveResult(double[] X, double[] Residuals, int Rank);

    private static SolveResult SolveLinearSystem(double[,] A, double[] b)
    {
        var m = A.GetLength(0); // number of equations
        var n = A.GetLength(1); // number of unknowns

        // Augmented matrix [A | b]
        var aug = new double[m, n + 1];
        for (var i = 0; i < m; i++)
        {
            for (var j = 0; j < n; j++)
            {
                aug[i, j] = A[i, j];
            }
        }

        for (var i = 0; i < m; i++)
        {
            aug[i, n] = b[i];
        }

        // Gaussian elimination with partial pivoting.
        // Track pivot columns: pivotCol[i] = column index of pivot in row i (or -1 if no pivot)
        var pivotCol = new int[m];
        for (var i = 0; i < m; i++)
        {
            pivotCol[i] = -1;
        }

        var rank = 0;
        for (var col = 0; col < n && rank < m; col++)
        {
            // Find pivot row (maximum absolute value in this column below/at current rank)
            var maxRow = rank;
            for (var i = rank + 1; i < m; i++)
            {
                if (Math.Abs(aug[i, col]) > Math.Abs(aug[maxRow, col]))
                {
                    maxRow = i;
                }
            }

            // Swap rows if needed
            if (maxRow != rank)
            {
                for (var j = 0; j <= n; j++)
                {
                    (aug[maxRow, j], aug[rank, j]) = (aug[rank, j], aug[maxRow, j]);
                }
            }

            // If pivot is zero, this column is free; skip it
            if (Math.Abs(aug[rank, col]) < 1e-10)
            {
                continue;
            }

            // Record that row 'rank' has a pivot in column 'col'
            pivotCol[rank] = col;

            // Eliminate below
            for (var i = rank + 1; i < m; i++)
            {
                if (Math.Abs(aug[i, col]) > 1e-10)
                {
                    var factor = aug[i, col] / aug[rank, col];
                    for (var j = col; j <= n; j++)
                    {
                        aug[i, j] -= factor * aug[rank, j];
                    }
                }
            }

            rank++;
        }

        // Determine solution based on system type
        var x = new double[n];

        // Count how many rows have pivots
        var pivotRowCount = 0;
        for (var i = 0; i < m; i++)
        {
            if (pivotCol[i] >= 0)
            {
                pivotRowCount++;
            }
        }

        if (rank == n && rank == m)
        {
            // Unique solution (square, full rank) - back substitution
            // Process rows from bottom to top
            for (var i = rank - 1; i >= 0; i--)
            {
                var pc = pivotCol[i]; // pivot column for this row
                if (pc < 0)
                {
                    x[i] = 0;
                    continue;
                }

                var sum = aug[i, n];
                for (var j = pc + 1; j < n; j++)
                {
                    sum -= aug[i, j] * x[j];
                }

                x[pc] = Math.Abs(aug[i, pc]) > 1e-10 ? sum / aug[i, pc] : 0;
            }
        }
        else if (rank > 0 && rank < n)
        {
            // Underdetermined system (fewer effective equations than unknowns).
            // Set all variables to 0 initially, then solve for pivot variables.
            for (var i = 0; i < n; i++)
            {
                x[i] = 0;
            }

            // Solve for pivot variables using the pivot rows.
            // Process pivot rows in order (row 0 to rank-1 have pivots in columns
            // pivotCol[0] < pivotCol[1] < ... < pivotCol[rank-1])
            for (var i = 0; i < rank; i++)
            {
                var pc = pivotCol[i]; // pivot column for this row
                if (pc < 0)
                {
                    continue;
                }

                var sum = aug[i, n];
                // Subtract contributions from already-solved variables (those with
                // pivot columns to the right of pc). Since pivots are in increasing
                // column order, variables x[j] for j > pc that are pivot variables
                // have already been solved.
                for (var j = pc + 1; j < n; j++)
                {
                    // Check if column j is a pivot column for some row
                    var jIsPivot = false;
                    for (var k = 0; k < rank; k++)
                    {
                        if (pivotCol[k] == j)
                        {
                            jIsPivot = true;
                            break;
                        }
                    }

                    if (jIsPivot)
                    {
                        sum -= aug[i, j] * x[j];
                    }
                }

                x[pc] = Math.Abs(aug[i, pc]) > 1e-10 ? sum / aug[i, pc] : 0;
            }
        }
        // else rank == 0: no equations, x stays zeros (all zeros)

        // Compute residuals
        var residuals = new double[m];
        for (var i = 0; i < m; i++)
        {
            double sum = 0;
            for (var j = 0; j < n; j++)
            {
                sum += aug[i, j] * x[j];
            }

            residuals[i] = Math.Abs(sum - aug[i, n]);
        }

        return new(x, residuals, rank);
    }

    /// <summary>
    /// Sets up a column equation in the split system.
    /// The matrix A_col has numNodes columns where column j represents node j's column position.
    /// </summary>
    private static void SetupColEquationSplit(double[,] A, double[] b, int rowIdx, int keyVarIdx,
        Dictionary<string, int> nodeIndex, Instruction instr)
    {
        b[rowIdx] = 0;

        if (instr is At at)
        {
            // key is at (at.Pos.Col, at.Pos.Row) → key.Col = at.Pos.Col
            A[rowIdx, keyVarIdx] = 1;
            b[rowIdx] = at.Pos.Col;
        }
        else if (instr is From from
            && nodeIndex.TryGetValue(from.Location, out var fromIdx))
        {
            // key - from.Location = from.Distance.Col → key.Col - from.Col = from.Distance.Col
            var fromVarIdx = fromIdx; // from's column variable index in the n×n system
            A[rowIdx, keyVarIdx] = 1;
            A[rowIdx, fromVarIdx] = -1;
            b[rowIdx] = from.Distance.Col;
        }
        else if (instr is Between between
            && nodeIndex.TryGetValue(between.Location1, out var loc1Idx)
            && nodeIndex.TryGetValue(between.Location2, out var loc2Idx))
        {
            // key = (loc1 + loc2) / 2 → 2·key.Col - loc1.Col - loc2.Col = 0
            var loc1VarIdx = loc1Idx; // loc1's column variable index in the n×n system
            var loc2VarIdx = loc2Idx; // loc2's column variable index in the n×n system
            A[rowIdx, keyVarIdx] = 2;
            A[rowIdx, loc1VarIdx] = -1;
            A[rowIdx, loc2VarIdx] = -1;
        }
    }

    /// <summary>
    /// Sets up a row equation in the split system.
    /// The matrix A_row has numNodes columns where column j represents node j's row position.
    /// </summary>
    private static void SetupRowEquationSplit(double[,] A, double[] b, int rowIdx, int keyVarIdx,
        Dictionary<string, int> nodeIndex, Instruction instr)
    {
        b[rowIdx] = 0;

        if (instr is At at)
        {
            // key is at (at.Pos.Col, at.Pos.Row) → key.Row = at.Pos.Row
            A[rowIdx, keyVarIdx] = 1;
            b[rowIdx] = at.Pos.Row;
        }
        else if (instr is From from && nodeIndex.TryGetValue(from.Location, out var fromIdx))
        {
            // key - from.Location = from.Distance.Row → key.Row - from.Row = from.Distance.Row
            var fromVarIdx = fromIdx; // from's row variable index in the n×n system
            A[rowIdx, keyVarIdx] = 1;
            A[rowIdx, fromVarIdx] = -1;
            b[rowIdx] = from.Distance.Row;
        }
        else if (instr is Between between
            && nodeIndex.TryGetValue(between.Location1, out var loc1Idx)
            && nodeIndex.TryGetValue(between.Location2, out var loc2Idx))
        {
            // key = (loc1 + loc2) / 2 → 2·key.Row - loc1.Row - loc2.Row = 0
            var loc1VarIdx = loc1Idx; // loc1's row variable index in the n×n system
            var loc2VarIdx = loc2Idx; // loc2's row variable index in the n×n system
            A[rowIdx, keyVarIdx] = 2;
            A[rowIdx, loc1VarIdx] = -1;
            A[rowIdx, loc2VarIdx] = -1;
        }
    }

    /// <summary>
    /// Solves a linear system using Gaussian elimination with partial pivoting.
    /// The system has n unknowns and m equations, stored as [m, n] A and [m] b.
    /// Returns the solution vector x of length n and the rank of the system.
    /// </summary>
    private static (double[] X, int Rank) SolveLinearSystemSplit(double[,] A, double[] b, int n)
    {
        var m = A.GetLength(0); // number of equations
        var aug = new double[m, n + 1];

        // Build augmented matrix [A | b]
        for (var i = 0; i < m; i++)
        {
            for (var j = 0; j < n; j++)
            {
                aug[i, j] = A[i, j];
            }
            aug[i, n] = b[i];
        }

        // Gaussian elimination with partial pivoting
        var pivotCol = new int[m];
        for (var i = 0; i < m; i++)
        {
            pivotCol[i] = -1;
        }

        var rank = 0;
        for (var col = 0; col < n && rank < m; col++)
        {
            // Find pivot row (maximum absolute value in this column below/at current rank)
            var maxRow = rank;
            for (var i = rank + 1; i < m; i++)
            {
                if (Math.Abs(aug[i, col]) > Math.Abs(aug[maxRow, col]))
                {
                    maxRow = i;
                }
            }

            // Swap rows if needed
            if (maxRow != rank)
            {
                for (var j = 0; j <= n; j++)
                {
                    (aug[maxRow, j], aug[rank, j]) = (aug[rank, j], aug[maxRow, j]);
                }
            }

            // If pivot is zero, this column is free; skip it
            if (Math.Abs(aug[rank, col]) < 1e-10)
            {
                continue;
            }

            // Record that row 'rank' has a pivot in column 'col'
            pivotCol[rank] = col;

            // Eliminate below
            for (var i = rank + 1; i < m; i++)
            {
                if (Math.Abs(aug[i, col]) > 1e-10)
                {
                    var factor = aug[i, col] / aug[rank, col];
                    for (var j = col; j <= n; j++)
                    {
                        aug[i, j] -= factor * aug[rank, j];
                    }
                }
            }

            rank++;
        }

        // Back substitution
        var x = new double[n];
        for (var i = rank - 1; i >= 0; i--)
        {
            var pc = pivotCol[i]; // pivot column for this row
            if (pc < 0)
            {
                x[i] = 0;
                continue;
            }

            var sum = aug[i, n];
            for (var j = pc + 1; j < n; j++)
            {
                sum -= aug[i, j] * x[j];
            }

            x[pc] = Math.Abs(aug[i, pc]) > 1e-10 ? sum / aug[i, pc] : 0;
        }

        // Set remaining variables (free variables) to 0 - already initialized to 0

        return (x, rank);
    }
}
