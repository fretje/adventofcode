namespace AdventOfCode.Y2026.Day02;

[ProblemName("Fulminating Farmland")]
class Solution : Solver 
{            
    public object PartOne(string[] lines) 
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
        foreach (char x in lines[0])
        {
            totalDistance += distances[(currentColor, x)];
            currentColor = x;
        }

        return totalDistance;
    }

    public object PartTwo(string[] lines) =>
        PartOne([(string.Concat(
            new string('r', lines[0].Count(x => x == 'r')),
            new string('v', lines[0].Count(x => x == 'v')),
            new string('b', lines[0].Count(x => x == 'b')),
            new string('g', lines[0].Count(x => x == 'g')),
            new string('y', lines[0].Count(x => x == 'y')),
            new string('o', lines[0].Count(x => x == 'o'))))]);
}
