namespace adventofcode.Utils;

class Node<T> where T : notnull
{
    public T Data { get; set; }
    public Node<T> Parent { get; set; }

    public Node(T data)
    {
        Data = data;
        Parent = this;
    }
}

public class DisjointSet<T> where T : notnull
{
    private readonly Dictionary<T, Node<T>> nodes = [];

    public int Count => nodes.Count;
    public int SetCount { get; private set; }

    public bool MakeSet(T data)
    {
        if (nodes.ContainsKey(data))
        {
            return false;
        }

        nodes.Add(data, new(data));
        SetCount++;
        return true;
    }

    public bool Union(T dataA, T dataB)
    {
        var nodeA = nodes[dataA];
        var nodeB = nodes[dataB];

        if (nodeA.Parent == nodeB.Parent)
        {
            return false;
        }

        nodeB.Parent.Parent = nodeA.Parent;
        SetCount--;
        return true;
    }

    public T FindSet(T data) => DisjointSet<T>.FindSet(nodes[data]).Data;

    private static Node<T> FindSet(Node<T> node)
    {
        if (node.Parent == node)
        {
            return node;
        }

        node.Parent = DisjointSet<T>.FindSet(node.Parent);
        return node.Parent;
    }

    public ICollection<int> SetSizes()
    {
        Dictionary<T, int> sizes = [];
        foreach (var node in nodes.Values)
        {
            var root = FindSet(node.Data);
            if (sizes.TryGetValue(root, out var value))
            {
                sizes[root] = value + 1;
            }
            else
            {
                sizes[root] = 1;
            }
        }
        return sizes.Values;
    }
}
