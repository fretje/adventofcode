namespace AdventOfCode.Y2026.Day01;

[ProblemName("Dusty Shed")]
class Solution : Solver 
{
    public object PartOne(string[] lines) =>
        GetCounts(lines)
            .OrderByDescending(x => x.Value)
            .Take(3)
            .Aggregate(1L, (x, y) => x * y.Key);

    public object PartTwo(string[] lines) =>
        GetCounts(lines)
            .OrderBy(x => x.Value)
            .Take(3)
            .Aggregate(1L, (x, y) => x * y.Key);

    private static Dictionary<long, long> GetCounts(string[] lines)
    {
        Dictionary<long, long> counts = [];
        foreach (var id in lines.Select(long.Parse))
        {
            counts[id] = counts.TryGetValue(id, out long count)
                ? count + 1
                : 1;
        }

        return counts;
    }
}
