namespace AdventOfCode;

internal static class NetworkX
{
    public static IEnumerable<HashSet<T>> GetCliques<T>(this Dictionary<T, HashSet<T>> graph)
        where T : notnull =>
        graph.BronKerbosch([], [.. graph.Keys], []);

    public static HashSet<T> GetMaxClique<T>(this Dictionary<T, HashSet<T>> graph) 
        where T: notnull =>
        graph.GetCliques().OrderByDescending(c => c.Count).First();

    private static HashSet<HashSet<T>> BronKerbosch<T>(this Dictionary<T, HashSet<T>> graph, HashSet<T> R, HashSet<T> P, HashSet<T> X)
        where T : notnull
    {
        HashSet<HashSet<T>> cliques = [];
        if (P.Count == 0 && X.Count == 0)
        {
            cliques.Add(R);
        }
        while (P.Count != 0)
        {
            var v = P.First();
            HashSet<T> newR = [.. R, v];
            HashSet<T> newP = [.. P.Where(x => graph[v].Contains(x))];
            HashSet<T> newX = [.. X.Where(x => graph[v].Contains(x))];
            cliques.UnionWith(BronKerbosch(graph, newR, newP, newX));
            P.Remove(v);
            X.Add(v);
        }
        return cliques;
    }

    public static Dictionary<T, int> GetAllDistances<T>(this Dictionary<T, HashSet<T>> graph, T start)
        where T : notnull
    {
        Dictionary<T, int> distances = new() { [start] = 0 };
        Queue<T> queue = [];
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var currentDist = distances[current];

            foreach (var neighbor in graph[current])
            {
                if (!distances.ContainsKey(neighbor))
                {
                    distances[neighbor] = currentDist + 1;
                    queue.Enqueue(neighbor);
                }
            }
        }

        return distances;
    }

    public static int GetDistance<T>(this Dictionary<T, HashSet<T>> graph, T start, T end)
        where T : notnull
    {
        Dictionary<T, int> distances = new() { [start] = 0 };
        Queue<T> queue = [];
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var currentDist = distances[current];

            if (current.Equals(end))
            {
                return currentDist;
            }

            foreach (var neighbor in graph[current])
            {
                if (!distances.ContainsKey(neighbor))
                {
                    distances[neighbor] = currentDist + 1;
                    queue.Enqueue(neighbor);
                }
            }
        }

        return -1;
    }
}
