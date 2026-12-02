namespace AdventOfCode.Y2025.Day09;

[ProblemName("Movie Theater")]
class Solution : Solver 
{            
    public object PartOne(string[] lines) 
    {
       var coords = lines.Select(line => line.Split(','))
            .Select(parts => (long.Parse(parts[0]), long.Parse(parts[1])))
            .ToArray();

        var largestArea = 0L;
        for (int i = 0; i < coords.Length - 1; i++)
        {
            var (x1, y1) = coords[i];
            for (int j = i + 1; j < coords.Length; j++)
            {
                var (x2, y2) = coords[j];
                var squared = (Math.Abs(x2 - x1) + 1) * (Math.Abs(y2 - y1) + 1);
                largestArea = Math.Max(largestArea, squared);
            }
        }

        return largestArea;
    }

    public object PartTwo(string[] lines) 
    {
        Pos[] polygon = [.. lines
            .Select(line => line.Split(','))
            .Select(parts => new Pos(int.Parse(parts[0]), int.Parse(parts[1])))];
        
        List<(Pos A, Pos B, long Area)> candidates = [];
        for (int a = 0; a < polygon.Length - 1; a++)
        {
            var posA = polygon[a];
            for (int b = a + 1; b < polygon.Length; b++)
            {
                var posB = polygon[b];
                var area = (long)(Math.Abs(posB.Row - posA.Row) + 1) * (Math.Abs(posB.Col - posA.Col) + 1);
                candidates.Add((posA, posB, area));
            }
        }
        
        Dictionary<Pos, bool> pointInPolygonCache = [];
        return candidates.OrderByDescending(c => c.Area).First(x => IsSquareInPolygon(x.A, x.B, polygon, pointInPolygonCache)).Area;
    }

    public static bool IsSquareInPolygon(Pos a, Pos b, Pos[] polygon, Dictionary<Pos, bool> pointMemo)
    {
        var minCol = Math.Min(a.Col, b.Col);
        var maxCol = Math.Max(a.Col, b.Col);
        var minRow = Math.Min(a.Row, b.Row);
        var maxRow = Math.Max(a.Row, b.Row);

        // First ensure all 4 corners are inside
        if (!IsPointInPolygon(new(minCol, minRow), polygon, pointMemo) ||
            !IsPointInPolygon(new(maxCol, minRow), polygon, pointMemo) ||
            !IsPointInPolygon(new(minCol, maxRow), polygon, pointMemo) ||
            !IsPointInPolygon(new(maxCol, maxRow), polygon, pointMemo))
        {
            return false;
        }

        int width = maxCol - minCol;
        int height = maxRow - minRow;
        int perimeter = 2 * (width + height);
        
        // For small rectangles, check every point. For large ones, use sampling.
        int step = perimeter > 1000 ? Math.Max(1, Math.Min(width, height) / 50) : 1;
        
        // Top and bottom edges
        for (int x = minCol; x <= maxCol; x += step)
        {
            if (!IsPointInPolygon(new(x, minRow), polygon, pointMemo))
            {
                return false;
            }
            if (!IsPointInPolygon(new(x, maxRow), polygon, pointMemo))
            {
                return false;
            }
        }
        // Always check the last point if we skipped it with stepping
        if (step > 1 && (maxCol - minCol) % step != 0)
        {
            if (!IsPointInPolygon(new(maxCol, minRow), polygon, pointMemo) ||
                !IsPointInPolygon(new(maxCol, maxRow), polygon, pointMemo))
            {
                return false;
            }
        }
        
        // Left and right edges (skip corners already checked)
        for (int y = minRow + step; y < maxRow; y += step)
        {
            if (!IsPointInPolygon(new(minCol, y), polygon, pointMemo))
            {
                return false;
            }
            if (!IsPointInPolygon(new(maxCol, y), polygon, pointMemo))
            {
                return false;
            }
        }
        
        return true;
    }

    public static bool IsPointInPolygon(Pos point, Pos[] polygon, Dictionary<Pos, bool> memo)
    {
        if (memo.TryGetValue(point, out var cached))
        {
            return cached;
        }

        int crossings = 0;
        var a = polygon[^1];
        
        for (int i = 0; i < polygon.Length; i++)
        {
            var b = polygon[i];
            
            // Check if point is exactly on a vertex
            if (b.Col == point.Col && b.Row == point.Row)
            {
                memo[point] = true;
                return true;
            }

            // Check if point is on a vertical edge
            if (b.Col == a.Col && point.Col == a.Col && point.Row >= Math.Min(a.Row, b.Row) && point.Row <= Math.Max(a.Row, b.Row))
            {
                memo[point] = true;
                return true;
            }

            // Check if point is on a horizontal edge
            if (b.Row == a.Row && point.Row == a.Row && point.Col >= Math.Min(a.Col, b.Col) && point.Col <= Math.Max(a.Col, b.Col))
            {
                memo[point] = true;
                return true;
            }

            // Ray casting: check if edge crosses horizontal ray from point
            if ((b.Row > point.Row) != (a.Row > point.Row))
            {
                var slope = (double)(point.Row - b.Row) / (a.Row - b.Row);
                if (point.Col < b.Col + slope * (a.Col - b.Col))
                {
                    crossings++;
                }
            }
            a = b;
        }

        var isInside = (crossings & 1) == 1;
        memo[point] = isInside;
        return isInside;
    }
}
