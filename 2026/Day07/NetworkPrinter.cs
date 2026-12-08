namespace AdventOfCode.Y2026.Day07;

/// <summary>
/// Network analysis tools for Day 7 - finds connected components and prints graph structure
/// </summary>
public static class NetworkPrinter
{
    /// <summary>
    /// Finds connected components in the network graph built from instructions.
    /// </summary>
    /// <param name="instructions">Parsed instructions from input - dictionary maps node name to list of instructions</param>
    /// <returns>List of connected components, each is a set of node names</returns>
    public static List<HashSet<string>> FindConnectedComponents(Dictionary<string, List<Instruction>> instructions)
    {
        // Build undirected graph
        Dictionary<string, HashSet<string>> edges = [];

        foreach (var kv in instructions)
        {
            var key = kv.Key;
            if (!edges.ContainsKey(key)) edges[key] = [];

            foreach (var instr in kv.Value)
            {
                switch (instr)
                {
                    case From from:
                        // "A is +x,+y from B" creates edge A-B
                        if (!string.IsNullOrEmpty(from.Location))
                        {
                            AddEdge(edges, key, from.Location);
                        }
                        break;
                    case Between between:
                        // "A is between B and C" creates edges A-B and A-C
                        if (!string.IsNullOrEmpty(between.Location1))
                            AddEdge(edges, key, between.Location1);
                        if (!string.IsNullOrEmpty(between.Location2))
                            AddEdge(edges, key, between.Location2);
                        break;
                    case At:
                        // "A is at x,y" - no edges, just a position marker
                        break;
                }
            }
        }

        // Also ensure all referenced nodes exist in the graph
        HashSet<string> allNodes = [.. edges.Keys];
        foreach (var kv in edges)
        {
            foreach (var neighbor in kv.Value)
            {
                allNodes.Add(neighbor);
            }
        }

        // Ensure all nodes have entries
        foreach (var node in allNodes)
        {
            if (!edges.ContainsKey(node))
                edges[node] = [];
        }

        // Find connected components using BFS
        HashSet<string> visited = [];
        List<HashSet<string>> components = [];

        foreach (var node in allNodes)
        {
            if (visited.Contains(node)) continue;

            HashSet<string> component = [];
            Queue<string> queue = [];
            queue.Enqueue(node);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (visited.Contains(current)) continue;
                visited.Add(current);
                component.Add(current);

                foreach (var neighbor in edges[current])
                {
                    if (!visited.Contains(neighbor))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }

            if (component.Count > 0)
                components.Add(component);
        }

        return components;
    }

    /// <summary>
    /// Prints the full network graph analysis showing the 2 components
    /// </summary>
    /// <param name="instructions">Parsed instructions from input</param>
    /// <param name="console">Output console (writes to Console.Out)</param>
    public static void PrintNetworkAnalysis(Dictionary<string, List<Instruction>> instructions, Action<string> console)
    {
        var components = FindConnectedComponents(instructions);

        console?.Invoke("=".PadLeft(70, '='));
        console?.Invoke("FULL NETWORK GRAPH ANALYSIS");
        console?.Invoke("=".PadLeft(70, '='));

        for (int i = 0; i < components.Count; i++)
        {
            var comp = components[i];
            bool hasShovel = comp.Contains("SHOVEL");
            bool hasX = comp.Contains("X");
            bool hasRKBB = comp.Contains("RKBB");

            console?.Invoke("\nComponent " + (i + 1) + ":");
            console?.Invoke("  Size: " + comp.Count + " nodes");
            console?.Invoke("  Has SHOVEL: " + hasShovel);
            console?.Invoke("  Has X: " + hasX);
            console?.Invoke("  Has RKBB: " + hasRKBB);

            // Print all nodes (no truncation)
            var markers = comp.OrderBy(n => n).ToList();
            console?.Invoke("  Nodes (" + markers.Count + "):");
            for (int j = 0; j < markers.Count; j++)
            {
                var node = markers[j];
                // Get the first instruction for this node, or null if none
                var nodeInstrs = instructions.TryGetValue(node, out var instrs) ? instrs : null;
                string kindInfo;
                if (nodeInstrs != null && nodeInstrs.Count > 0)
                {
                    // Add context about SHOVEL/X if this node is in their component
                    kindInfo = components[i].Contains("SHOVEL") || components[i].Contains("X")
                        ? GetNodeDescriptionWithContext(nodeInstrs[0], instructions, node)
                        : GetNodeDescription(nodeInstrs[0]);
                }
                else
                {
                    kindInfo = "no instructions";
                }
                console?.Invoke("    - " + node + ": " + kindInfo);
            }
        }

        // Find SHOVEL and X component locations
        int shoVelComponent = -1, xComponent = -1;
        for (int i = 0; i < components.Count; i++)
        {
            if (components[i].Contains("SHOVEL")) shoVelComponent = i;
            if (components[i].Contains("X")) xComponent = i;
        }

        console?.Invoke("\n\"SHOVEL\" found in component " + (shoVelComponent + 1) + " (" + components[shoVelComponent].Count + " nodes)");
        console?.Invoke("\n\"X\" found in component " + (xComponent + 1) + " (" + components[xComponent].Count + " nodes)");

        if (shoVelComponent != xComponent && shoVelComponent >= 0 && xComponent >= 0)
        {
            console?.Invoke("\nSHOVEL and X are in DIFFERENT components - need to connect them!");

            // Look for "from" references that cross component boundaries
            console?.Invoke("\n'from' references crossing component boundaries:");
            foreach (var kv in instructions)
            {
                foreach (var instr in kv.Value)
                {
                    if (instr is From from)
                    {
                        int keyComp = -1, fromComp = -1;
                        for (int i = 0; i < components.Count; i++)
                        {
                            if (components[i].Contains(kv.Key)) keyComp = i;
                            if (components[i].Contains(from.Location)) fromComp = i;
                        }
                        if (keyComp >= 0 && fromComp >= 0 && keyComp != fromComp)
                        {
                            console?.Invoke("  " + kv.Key + " --from--> " + from.Location + " (crosses components " + (keyComp + 1) + " -> " + (fromComp + 1) + ")");
                        }
                    }
                }
            }

            // Try to find a connecting node
            console?.Invoke("\nLooking for connecting node between components:");
            if (FindConnectingNode(instructions, components) is { } connectingNode)
            {
                console?.Invoke("  Potential connecting node: " + connectingNode);
            }
            else
            {
                console?.Invoke("  No direct connecting node found in the data");
            }
        }
        else
        {
            console?.Invoke("\nSHOVEL and X are in the SAME component");
        }

        // Note: Component summaries above already show key nodes;
        // detailed per-node listing moved to component summaries above
    }

    private static string GetNodeDescription(Instruction instr) =>
        instr switch
        {
            At at => "at " + at.Pos.ToString(),
            From from => from.Location != null ? "from " + from.Location + " (+" + from.Distance.Col + ",+" + from.Distance.Row + ")" : "from unknown",
            Between between => between.Location1 != null && between.Location2 != null ? "between " + between.Location1 + " and " + between.Location2 : "between unknown",
            _ => "unknown"
        };

    // Enhanced description with coordinate context
    private static string GetNodeDescriptionWithContext(Instruction instr, Dictionary<string, List<Instruction>>? instructions, string nodeName)
    {
        var desc = GetNodeDescription(instr);

        // Add SHOVEL/X context if present in this node's instructions
        if (instructions != null && nodeName != null)
        {
            var nodeInstrs = instructions.GetValueOrDefault(nodeName, []); ;
            foreach (var innerInstr in nodeInstrs)
            {
                if (innerInstr is At && nodeName == "SHOVEL" && !desc.Contains("← SHOVEL"))
                    desc += " ← SHOVEL";
                if (innerInstr is At && nodeName == "X" && !desc.Contains("← X"))
                    desc += " ← X";
            }
        }

        return desc;
    }

    private static string? FindConnectingNode(Dictionary<string, List<Instruction>> instructions, List<HashSet<string>> components)
    {
        // Look for nodes that reference across components
        for (int i = 0; i < components.Count; i++)
        {
            for (int j = i + 1; j < components.Count; j++)
            {
                foreach (var node in components[i])
                {
                    if (instructions.TryGetValue(node, out var instrs))
                    {
                        foreach (var instr in instrs)
                        {
                            if (instr is From from && components[j].Contains(from.Location))
                            {
                                return node + " -> " + from.Location + " (connects component " + (i + 1) + " to " + (j + 1) + ")";
                            }
                            if (instr is Between between)
                            {
                                if (components[j].Contains(between.Location1) || components[j].Contains(between.Location2))
                                {
                                    return node + " -> between " + between.Location1 + "/" + between.Location2 + " (connects component " + (i + 1) + " to " + (j + 1) + ")";
                                }
                            }
                        }
                    }
                }
            }
        }
        return null;
    }

    private static void AddEdge(Dictionary<string, HashSet<string>> edges, string from, string to)
    {
        if (!edges.ContainsKey(from)) edges[from] = [];
        edges[from].Add(to);
        if (!edges.ContainsKey(to)) edges[to] = [];
        edges[to].Add(from);
    }
}
