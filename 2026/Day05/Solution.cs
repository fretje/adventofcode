namespace AdventOfCode.Y2026.Day05;

[ProblemName("Rhythmic Factory")]
class Solution : Solver 
{
    public object PartOne(string[] lines) => SumReachableNumbers(lines[0].Split(' '), maxDepth: 3);
    public object PartTwo(string[] lines) => SumReachableNumbers(lines[0].Split(' '));

    private static int SumReachableNumbers(string[] buttons, int? maxDepth = null)
    {
        HashSet<int> visited = [0];
        Queue<(int, int)> queue = new([(0, 0)]);

        while (queue.TryDequeue(out (int Value, int Depth) current))
        {
            if (current.Depth == maxDepth)
            {
                continue;
            }

            foreach (var button in buttons)
            {
                var next = ApplyButton(current.Value, button);
                if (next is >= 0 and <= 9999 && visited.Add(next))
                {
                    queue.Enqueue((next, current.Depth + 1));
                }
            }
        }

        return visited.Sum();
    }

    private static int BruteForceSumReachableNumbers(string[] buttons) =>
        Enumerable.Range(1, 3)
            .SelectMany(i => buttons.GetPermutations(i))
            .Select(buttonPresses => buttonPresses.Aggregate(0, ApplyButton))
            .Distinct()
            .Sum();

    private static int ApplyButton(int currentDisplay, string buttonPress)
    {
        var newDisplay = currentDisplay.ToString();

        if (Regex.Match(buttonPress, @"\[(\d+)\]") is { Success: true } addMatch)
        {
            if (currentDisplay is 0)
            {
                newDisplay = addMatch.Groups[1].Value;
            }
            else
            {
                newDisplay += addMatch.Groups[1].Value;
            }
        }
        else if (Regex.Match(buttonPress, @"\[\*(\d+)\]") is { Success: true } multiplyMatch)
        {
            if (currentDisplay > 0)
            {
                newDisplay = $"{currentDisplay * long.Parse(multiplyMatch.Groups[1].Value)}";
            }
        }
        else if (Regex.Match(buttonPress, @"\[/(\d+)\]") is { Success: true } divideMatch)
        {
            if (currentDisplay > 0)
            {
                newDisplay = $"{currentDisplay / int.Parse(divideMatch.Groups[1].Value)}";
            }
        }
        else if (Regex.Match(buttonPress, @"\[(\d+)->(\d+)\]") is { Success: true } replaceMatch)
        {
            newDisplay = newDisplay.Replace(replaceMatch.Groups[1].Value, replaceMatch.Groups[2].Value);
        }
        else if (buttonPress == "[oct]")
        {
            newDisplay = Convert.ToString(currentDisplay, 8);
        }
        else if (buttonPress == "[bksp]")
        {
            newDisplay = newDisplay.Length == 1 ? "0" : newDisplay[..^1];
        }

        return newDisplay.Length <= 4 ? int.Parse(newDisplay) : currentDisplay;
    }
}
