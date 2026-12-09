namespace AdventOfCode.Y2026.Day08;

[ProblemName("Word Pass")]
class Solution : Solver 
{            
    public object PartOne(string[] lines) 
    {
        var (seed, pStart, pLength) = ParseInput(lines);

        var pString = seed;
        var n = 0;
        while (pString.Length < pStart + pLength)
        {
            pString += new string([.. pString[n..(n + n + 1)].Reverse()]);
            n++;
        }

        return pString[(pStart - 1)..(pStart + pLength - 1)];
    }

    public object PartTwo(string[] lines) 
    {
        var (seed, pStart, pLength) = ParseInput(lines);
        long actualStart = pStart + 100_000_000_000_000;

        char[] password = new char[pLength];
        for (int letter = 0; letter < pLength; letter++)
        {
            var pos = actualStart - 1 + letter; 
            while (pos >= seed.Length)
            {
                var t = pos - seed.Length + 1;
                var n = InverseTriangular(t);
                if (Triangular(n) < t) n++;
                var offset = t - Triangular(n - 1) - 1;
                pos = 2 * n - 2 - offset;
            }
            password[letter] = seed[(int)pos];
        }

        return new string(password);
    }

    private static (string Seed, int PasswordStart, int PasswordLength) ParseInput(string[] lines) =>
        (lines[0].Split(' ')[^1], int.Parse(lines[1].Split(' ')[^1]), int.Parse(lines[2].Split(' ')[^1]));

    private static long Triangular(long n) => n * (n + 1) / 2;
    private static long InverseTriangular(long t) => (long)(Math.Sqrt(8.0 * t + 1) - 1) / 2;
}
