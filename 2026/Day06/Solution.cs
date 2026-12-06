using System.Diagnostics;

namespace AdventOfCode.Y2026.Day06;

[ProblemName("Obscured Airfield")]
class Solution : Solver
{
    public object PartOne(string[] lines)
    {
        var graph = GetGraph(lines);
        return graph
            .Keys
            .ToDictionary(k => k, k => graph.GetAllDistances(k).Values.Sum())
            .MinBy(k => k.Value)
            .Key;
    }

    public object PartTwo(string[] lines)
    {
        var graph = GetGraph(lines);
        Pos display1 = new(47, 30);
        Pos display2 = new(29, 59);
        Pos display3 = new(56, 35);

        var gridCoords = GetCoordinates(graph);

        // Get anchor grid coords:
        var grid1 = gridCoords[1];
        var grid2 = gridCoords[2];
        var grid3 = gridCoords[3];
        var grid2026 = gridCoords[2026];

        // Try 8 symmetries to find transform mapping (a1,a2,a3) → display coords
        (int a, int b, int c, int d)[] transforms =
        [
            // Rotations
            ( 1,  0,  0,  1),  // rot0
            ( 0, -1,  1,  0),  // rot90
            (-1,  0,  0, -1),  // rot180
            ( 0,  1, -1,  0),  // rot270
            // Flip (reflect across y-axis) + rotations
            (-1,  0,  0,  1),  // flip+rot0
            ( 0,  1,  1,  0),  // flip+rot90
            ( 1,  0,  0, -1),  // flip+rot180
            ( 0, -1, -1,  0),  // flip+rot270
        ];

        foreach (var (a, b, c, d) in transforms)
        {
            // Solve for translation using anchor 1
            int tCol = display1.Col - (a * grid1.Col + b * grid1.Row);
            int tRow = display1.Row - (c * grid1.Col + d * grid1.Row);

            // Check anchors 2 & 3
            if (new Pos(a * grid2.Col + b * grid2.Row + tCol, c * grid2.Col + d * grid2.Row + tRow) == display2
             && new Pos(a * grid3.Col + b * grid3.Row + tCol, c * grid3.Col + d * grid3.Row + tRow) == display3)
            {
                // When found, apply to grid node 2026
                return $"{a * grid2026.Col + b * grid2026.Row + tCol},{c * grid2026.Col + d * grid2026.Row + tRow}";
            }
        }

        throw new UnreachableException();
    }

    private static Dictionary<int, HashSet<int>> GetGraph(string[] lines)
    {
        Dictionary<int, HashSet<int>> graph = [];
        foreach (var line in lines)
        {
            var parts = line.Split('-');
            int node = int.Parse(parts[0]);
            HashSet<int> connections = [.. parts[1].Split(',').Select(int.Parse)];
            if (graph.TryGetValue(node, out var nodes))
            {
                foreach (var c in connections)
                {
                    nodes.Add(c);
                }
            }
            else
            {
                graph.Add(node, connections);
            }

            foreach (var c in connections)
            {
                if (graph.TryGetValue(c, out var nodes2))
                {
                    nodes2.Add(node);
                }
                else
                {
                    graph.Add(c, [node]);
                }
            }
        }
        return graph;
    }

    private static Dictionary<int, Pos> GetCoordinates(Dictionary<int, HashSet<int>> graph)
    {
        // Find a corner (degree 2)
        var corner = graph.First(kvp => kvp.Value.Count == 2).Key;

        // Pick arbitrary directions for its two neighbors
        List<int> neighbors = [.. graph[corner]];
        Dictionary<int, Pos> coords = [];
        Queue<int> queue = [];

        coords[corner] = new(0, 0);
        coords[neighbors[0]] = new(1, 0);  // "right"
        coords[neighbors[1]] = new(0, 1);  // "up"
        queue.Enqueue(corner);
        queue.Enqueue(neighbors[0]);
        queue.Enqueue(neighbors[1]);

        // Track all occupied grid positions
        HashSet<Pos> assigned = [];
        foreach (var kvp in coords) assigned.Add(kvp.Value);

        // BFS - assign coords to unassigned neighbors
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var currentPos = coords[current];

            foreach (var n in graph[current])
            {
                if (coords.ContainsKey(n)) continue;

                // Find ALL already-placed neighbors of n
                Pos[] placedNeighbors = [.. graph[n].Where(coords.ContainsKey).Select(coords.GetValueOrDefault)];

                foreach (var cand in Directions.Orthogonal.Select(dir => currentPos + dir))
                {
                    if (assigned.Contains(cand)) continue;

                    // Check if cand is adjacent to ALL placed neighbors of n
                    if (placedNeighbors.All(pn => (cand - pn).DistanceTo(new(0, 0)) == 1))
                    {
                        coords[n] = cand;
                        assigned.Add(cand);
                        queue.Enqueue(n);
                        break;
                    }
                }
            }
        }

        return coords;
    }
}
