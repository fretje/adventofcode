namespace AdventOfCode.Y2026.Day04;

[ProblemName("Perilous Pier")]
class Solution : Solver 
{
    public object PartOne(string[] lines) => lines.Sum(BetterCountInstructions);
    public object PartTwo(string[] lines) => BetterCountInstructions(string.Concat(lines));

    private long BetterCountInstructions(string barcode)
    {
        if (barcode.Length == 0) return 0;

        for (int instructionsCount = 1; instructionsCount <= barcode.Length; instructionsCount++)
        {
            if (IsValidPatternLength(barcode, instructionsCount))
            {
                return instructionsCount;
            }
        }

        return barcode.Length;
    }

    private static bool IsValidPatternLength(string barcode, int length)
    {
        char[] bucketColor = new char[length];
        for (int i = 0; i < barcode.Length; i++)
        {
            char c = barcode[i];
            if (c == '?') continue;

            int bucket = i % length;
            char current = bucketColor[bucket];
            if (current != '\0' && current != c)
            {
                return false;
            }
            bucketColor[bucket] = c;
        }

        return true;
    }

    private long NaiveCountInstructions(string[] barcodes)
    {
        var totalInstructionsCount = 0;

        foreach (var barcode in barcodes)
        {
            char[] colorsInLine = [.. barcode.Where(c => c != '?').Distinct()];
            if (colorsInLine.Length is 0 or 1)
            {
                totalInstructionsCount++;
                continue;
            }

            for (int instructionsCount = colorsInLine.Length; instructionsCount <= barcode.Length; instructionsCount++)
            {
                if (IsValidPattern(barcode[..instructionsCount], barcode, colorsInLine))
                {
                    totalInstructionsCount += instructionsCount;
                    break;
                }
            }
        }

        return totalInstructionsCount;
    }

    private static bool IsValidPattern(string pattern, string barcode, char[] colorsInLine)
    {
        foreach (var instructions in InstructionsGenerator(pattern, colorsInLine))
        {
            if (IsValidInstructions(instructions, barcode))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> InstructionsGenerator(string pattern, char[] colorsInLine)
    {
        var chars = pattern.ToCharArray();
        int[] positions = [.. Enumerable.Range(0, chars.Length).Where(i => chars[i] == '?')];
        var indices = new int[positions.Length];

        while (true)
        {
            for (var i = 0; i < positions.Length; i++)
            {
                chars[positions[i]] = colorsInLine[indices[i]];
            }

            yield return new string(chars);

            var position = 0;
            while (position < indices.Length && ++indices[position] == colorsInLine.Length)
            {
                indices[position] = 0;
                position++;
            }

            if (position == indices.Length)
            {
                yield break;
            }
        }
    }

    private static bool IsValidInstructions(string instructions, string barcode)
    { 
        var printed = instructions;
        while (printed.Length < barcode.Length)
        {
            printed += instructions;
        }

        printed = printed[..barcode.Length];

        return barcode.Index().All(c => c.Item == '?' || c.Item == printed[c.Index]);
    }
}
