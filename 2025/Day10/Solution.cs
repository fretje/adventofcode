namespace AdventOfCode.Y2025.Day10;

[ProblemName("Factory")]
class Solution : Solver 
{
    public object PartOne(string[] lines) =>
        lines.Select(ParseMachines).Sum(machine => GetMinPresses(machine.Diagram, machine.Buttons));

    public object PartTwo(string[] lines)
    {
        long total = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            var (_, buttons, levels) = ParseMachines(lines[i]);
            int result = GetMinPressesPartTwo(levels, buttons);
            Console.WriteLine($"Line {i + 1}: {result}");
            total += result;
        }
        return total;
    }

    private static (int[] Diagram, int[][] Buttons, int[] Levels) ParseMachines(string line)
    {
        var pos1 = line.IndexOf(']');
        var pos2 = line.IndexOf('{');
        int[] diagram = [.. line[1..pos1].Select(x => x == '#' ? 1 : 0)];
        int[][] buttons = [.. line[(pos1 + 3)..(pos2 - 2)].Split(") (").Select(x => x.Split(',').Select(int.Parse).ToArray())];
        int[] levels = [.. line[(pos2 + 1)..^1].Split(',').Select(int.Parse)];
        return (diagram, buttons, levels);
    }

    public static int GetMinPresses(int[] diagram, int[][] buttons)
    {
        for (int presses = 1; presses <= buttons.Length; presses++)
        {
            foreach (var buttonPresses in buttons.GetCombinations(presses))
            {
                int[] machine = new int[diagram.Length];
                foreach (var button in buttonPresses)
                {
                    for (int i = 0; i < button.Length; i++)
                    {
                        machine[button[i]] = 1 - machine[button[i]];
                    }
                }

                if (machine.SequenceEqual(diagram))
                {
                    return presses;
                }
            }
        }

        throw new InvalidOperationException();
    }

    public static int GetMinPressesPartTwo(int[] levels, int[][] buttons)
    {
        // Process level by level, exploring ALL valid integer partitions
        var queue = new Queue<(int[] buttonPresses, int levelIdx)>();
        queue.Enqueue((new int[buttons.Length], 0));
        
        int? bestSum = null;
        var seen = new HashSet<string>();
        
        while (queue.Count > 0)
        {
            var (presses, levelIdx) = queue.Dequeue();
            
            // Prune if already worse than best
            int currentSum = presses.Sum();
            if (bestSum.HasValue && currentSum >= bestSum.Value)
            {
                continue;
            }
            
            // Check if we've processed all levels
            if (levelIdx >= levels.Length)
            {
                bestSum = bestSum.HasValue ? Math.Min(bestSum.Value, currentSum) : currentSum;
                continue;
            }
            
            // Deduplicate states
            string stateKey = string.Join(",", presses) + "|" + levelIdx;
            if (seen.Contains(stateKey))
            {
                continue;
            }
            seen.Add(stateKey);
            
            // Calculate current contribution to this level
            int current = 0;
            var affectingButtons = new List<int>();
            for (int b = 0; b < buttons.Length; b++)
            {
                if (buttons[b].Contains(levelIdx))
                {
                    current += presses[b];
                    affectingButtons.Add(b);
                }
            }
            
            int needed = levels[levelIdx] - current;
            
            if (needed < 0)
            {
                continue; // Over-satisfied, invalid
            }
            
            if (needed == 0)
            {
                // Level satisfied, move to next
                queue.Enqueue((presses, levelIdx + 1));
                continue;
            }
            
            // Need to add 'needed' presses using affecting buttons that haven't been assigned
            var unassignedButtons = affectingButtons.Where(b => presses[b] == 0).ToList();
            
            if (unassignedButtons.Count == 0)
            {
                continue; // Cannot satisfy this level
            }
            
            // Generate ALL integer partitions of 'needed' using 'unassignedButtons'
            var partitions = new List<Dictionary<int, int>>();
            GenerateAllPartitions(needed, unassignedButtons, 0, [], partitions);
            
            // Enqueue all resulting states
            foreach (var partition in partitions)
            {
                int[] newPresses = (int[])presses.Clone();
                foreach (var (btn, count) in partition)
                {
                    newPresses[btn] = count;
                }
                queue.Enqueue((newPresses, levelIdx + 1));
            }
        }
        
        return bestSum ?? throw new InvalidOperationException("No solution found");
    }
    
    private static void GenerateAllPartitions(int remaining, List<int> buttons, int btnIdx, 
                                             Dictionary<int, int> current, List<Dictionary<int, int>> result)
    {
        if (remaining == 0)
        {
            result.Add(new Dictionary<int, int>(current));
            return;
        }
        
        if (btnIdx >= buttons.Count)
        {
            return;
        }
        
        int button = buttons[btnIdx];
        
        for (int presses = 0; presses <= remaining; presses++)
        {
            if (presses > 0)
            {
                current[button] = presses;
            }
            
            GenerateAllPartitions(remaining - presses, buttons, btnIdx + 1, current, result);
            
            if (presses > 0)
            {
                current.Remove(button);
            }
        }
    }
}
