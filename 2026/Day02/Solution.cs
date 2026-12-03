namespace AdventOfCode.Y2026.Day02;

[ProblemName("Fulminating Farmland")]
class Solution : Solver 
{
    public object PartOne(string[] lines) => GetTotalDistance(lines[0]);
    public object PartTwo(string[] lines) => GetTotalDistance(RearrangeProgram(lines[0]));

    private static long GetTotalDistance(string program)
    {
        char[] colors = ['r', 'o', 'y', 'g', 'b', 'v'];
        Dictionary<(char, char), int> distances = [];
        foreach ((int ix, char x) in colors.Index())
        {
            foreach ((int iy, char y) in colors.Index())
            {
                var distance = iy - ix;
                if (distance <= 0) distance += 6;
                distances[(x, y)] = distance;
            }
        }

        char currentColor = 'r';
        long totalDistance = 0;
        foreach (char color in program)
        {
            totalDistance += distances[(currentColor, color)];
            currentColor = color;
        }

        return totalDistance;
    }

    private static string RearrangeProgram(string program) => 
        string.Concat("rvbgyo".Select(color => new string(color, program.Count(c => c == color))));
}
