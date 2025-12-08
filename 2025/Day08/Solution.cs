using adventofcode.Utils;

namespace AdventOfCode.Y2025.Day08;

[ProblemName("Playground")]
class Solution : Solver 
{            
    public object PartOne(string[] lines)
    {
        var (circuits, distances) = ParseInput(lines);

        foreach (var (posA, posB, _) in distances.OrderBy(kv => kv.Distance).Take(1000))
        {
            if (circuits.FindSet(posA) != circuits.FindSet(posB))
            {
                circuits.Union(posA, posB);
            }
        }

        return circuits
            .SetSizes()
            .OrderDescending()
            .Take(3)
            .Aggregate(1, (prod, setSize) => prod * setSize);
    }

    public object PartTwo(string[] lines) 
    {
        var (circuits, distances) = ParseInput(lines);

        foreach (var (posA, posB, _) in distances.OrderBy(kv => kv.Distance))
        {
            if (circuits.FindSet(posA) != circuits.FindSet(posB))
            {
                circuits.Union(posA, posB);
            }
            if (circuits.SetCount is 1)
            {
                return (long)posA.X * posB.X;
            }
        }

        throw new InvalidOperationException();
    }

    private static (DisjointSet<Pos3D> Circuits, List<(Pos3D PosA, Pos3D PosB, double Distance)> Distances) ParseInput(string[] lines)
    {
        DisjointSet<Pos3D> circuits = new();
        List<(Pos3D, Pos3D, double)>  distances = [];
        Pos3D[] nodes = [.. lines
            .Select(line => line.Split(','))
            .Select(parts => new Pos3D(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2])))];
        for (int a = 0; ; a++)
        {
            var nodeA = nodes[a];
            circuits.MakeSet(nodeA);
            if (a == nodes.Length - 1)
            {
                break;
            }
            for (int b = a + 1; b < nodes.Length; b++)
            {
                var nodeB = nodes[b];
                distances.Add((nodeA, nodeB, nodeA.DistanceTo(nodeB)));
            }
        }
        return (circuits, distances);
    }
}
