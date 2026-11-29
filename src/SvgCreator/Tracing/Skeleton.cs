namespace SvgCreator.Tracing;

/// <summary>
/// One centreline stroke through the skeleton, as pixel indices in drawing order. A closed stroke
/// returns to its start without repeating it.
/// </summary>
internal sealed record SkeletonPath(IReadOnlyList<int> Pixels, bool Closed);

/// <summary>
/// Reduces ink to its centrelines: Zhang–Suen thinning to a 1-pixel skeleton, then the skeleton
/// split into strokes that run between line ends and junctions. A chamfer distance transform of the
/// ink gives each skeleton pixel the line's half-width there.
/// </summary>
internal static class Skeleton
{
    /// <summary>Thins <paramref name="ink"/> (1 = ink) in place to a 1-pixel-wide, 8-connected skeleton.</summary>
    public static void Thin(byte[] ink, int width, int height)
    {
        var remove = new List<int>();
        bool changed;
        do
        {
            changed = false;
            for (var pass = 0; pass < 2; pass++)
            {
                remove.Clear();
                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        var i = (y * width) + x;
                        if (ink[i] == 0)
                        {
                            continue;
                        }

                        // Neighbours P2..P9, clockwise from north.
                        int p2 = At(x, y - 1), p3 = At(x + 1, y - 1), p4 = At(x + 1, y), p5 = At(x + 1, y + 1);
                        int p6 = At(x, y + 1), p7 = At(x - 1, y + 1), p8 = At(x - 1, y), p9 = At(x - 1, y - 1);
                        var count = p2 + p3 + p4 + p5 + p6 + p7 + p8 + p9;
                        if (count is < 2 or > 6)
                        {
                            continue;
                        }

                        var transitions = (p2 < p3 ? 1 : 0) + (p3 < p4 ? 1 : 0) + (p4 < p5 ? 1 : 0) + (p5 < p6 ? 1 : 0)
                            + (p6 < p7 ? 1 : 0) + (p7 < p8 ? 1 : 0) + (p8 < p9 ? 1 : 0) + (p9 < p2 ? 1 : 0);
                        if (transitions != 1)
                        {
                            continue;
                        }

                        var keep = pass == 0
                            ? p2 * p4 * p6 != 0 || p4 * p6 * p8 != 0
                            : p2 * p4 * p8 != 0 || p2 * p6 * p8 != 0;
                        if (!keep)
                        {
                            remove.Add(i);
                        }
                    }
                }

                foreach (var i in remove)
                {
                    ink[i] = 0;
                }

                changed |= remove.Count > 0;
            }
        }
        while (changed);

        int At(int x, int y) => (uint)x < (uint)width && (uint)y < (uint)height ? ink[(y * width) + x] : 0;
    }

    /// <summary>
    /// Chamfer (3-4) distance from each ink pixel to the nearest background, in pixels: 1 for ink
    /// touching background, so a line <c>w</c> pixels wide peaks near <c>(w + 1) / 2</c> at its centre.
    /// </summary>
    public static float[] Distance(byte[] ink, int width, int height)
    {
        const int inf = int.MaxValue / 2;
        var d = new int[ink.Length];
        for (var i = 0; i < d.Length; i++)
        {
            d[i] = ink[i] != 0 ? inf : 0;
        }

        // Outside the image counts as background.
        int Get(int x, int y) => (uint)x < (uint)width && (uint)y < (uint)height ? d[(y * width) + x] : 0;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = (y * width) + x;
                if (d[i] == 0)
                {
                    continue;
                }

                d[i] = Math.Min(d[i], Math.Min(Math.Min(Get(x - 1, y) + 3, Get(x, y - 1) + 3), Math.Min(Get(x - 1, y - 1) + 4, Get(x + 1, y - 1) + 4)));
            }
        }

        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = width - 1; x >= 0; x--)
            {
                var i = (y * width) + x;
                if (d[i] == 0)
                {
                    continue;
                }

                d[i] = Math.Min(d[i], Math.Min(Math.Min(Get(x + 1, y) + 3, Get(x, y + 1) + 3), Math.Min(Get(x + 1, y + 1) + 4, Get(x - 1, y + 1) + 4)));
            }
        }

        var result = new float[d.Length];
        for (var i = 0; i < d.Length; i++)
        {
            result[i] = d[i] / 3f;
        }

        return result;
    }

    /// <summary>
    /// Splits a skeleton into strokes. Pixels are joined with m-adjacency (a diagonal step only where
    /// no shared orthogonal neighbour offers the same connection), so a staircase counts as a plain
    /// run instead of a tangle of tiny junctions. Strokes run between nodes (ends and junctions);
    /// what remains are closed loops. Spurs, short branches thinning leaves at corners and blobs, are
    /// removed first: a branch from a line end to a junction shorter than the line is wide there.
    /// </summary>
    public static List<SkeletonPath> Paths(byte[] skeleton, float[] distance, int width, int height)
    {
        PruneSpurs(skeleton, distance, width, height);
        return Walk(skeleton, width, height);
    }

    private static void PruneSpurs(byte[] skeleton, float[] distance, int width, int height)
    {
        foreach (var path in Walk(skeleton, width, height))
        {
            if (path.Closed || path.Pixels.Count < 2)
            {
                continue;
            }

            int first = path.Pixels[0], last = path.Pixels[^1];
            var firstDegree = Degree(skeleton, first, width, height);
            var lastDegree = Degree(skeleton, last, width, height);
            int junction;
            if (firstDegree == 1 && lastDegree >= 3)
            {
                junction = last;
            }
            else if (lastDegree == 1 && firstDegree >= 3)
            {
                junction = first;
            }
            else
            {
                continue;
            }

            // The line's full width at the junction, plus a pixel of slack.
            if (path.Pixels.Count <= (2 * distance[junction]) + 1)
            {
                foreach (var i in path.Pixels)
                {
                    if (i != junction)
                    {
                        skeleton[i] = 0;
                    }
                }
            }
        }
    }

    private static List<SkeletonPath> Walk(byte[] skeleton, int width, int height)
    {
        var paths = new List<SkeletonPath>();
        var used = new HashSet<long>();
        var onPath = new bool[skeleton.Length];
        var neighbours = new List<int>(8);

        long Edge(int a, int b) => a < b ? ((long)a * skeleton.Length) + b : ((long)b * skeleton.Length) + a;

        // Open strokes from every node; a lone pixel is a dot.
        for (var i = 0; i < skeleton.Length; i++)
        {
            if (skeleton[i] == 0)
            {
                continue;
            }

            Neighbours(skeleton, i, width, height, neighbours);
            if (neighbours.Count == 2)
            {
                continue;
            }

            if (neighbours.Count == 0)
            {
                paths.Add(new SkeletonPath([i], Closed: false));
                onPath[i] = true;
                continue;
            }

            foreach (var first in neighbours.ToArray())
            {
                if (!used.Add(Edge(i, first)))
                {
                    continue;
                }

                var pixels = new List<int> { i };
                int prev = i, cur = first;
                var step = new List<int>(8);
                while (true)
                {
                    pixels.Add(cur);
                    Neighbours(skeleton, cur, width, height, step);
                    if (step.Count != 2)
                    {
                        break;
                    }

                    var next = step[0] == prev ? step[1] : step[0];
                    if (!used.Add(Edge(cur, next)))
                    {
                        break;
                    }

                    (prev, cur) = (cur, next);
                }

                foreach (var p in pixels)
                {
                    onPath[p] = true;
                }

                paths.Add(new SkeletonPath(pixels, Closed: false));
            }
        }

        // Whatever is left has degree 2 everywhere: closed loops.
        var loop = new List<int>(8);
        for (var i = 0; i < skeleton.Length; i++)
        {
            if (skeleton[i] == 0 || onPath[i])
            {
                continue;
            }

            var pixels = new List<int> { i };
            onPath[i] = true;
            int prev = -1, cur = i;
            while (true)
            {
                Neighbours(skeleton, cur, width, height, loop);
                var next = loop.FirstOrDefault(n => n != prev && !onPath[n], -1);
                if (next < 0)
                {
                    break;
                }

                pixels.Add(next);
                onPath[next] = true;
                (prev, cur) = (cur, next);
            }

            paths.Add(new SkeletonPath(pixels, Closed: pixels.Count > 2));
        }

        return paths;
    }

    private static int Degree(byte[] skeleton, int i, int width, int height)
    {
        var list = new List<int>(8);
        Neighbours(skeleton, i, width, height, list);
        return list.Count;
    }

    // m-adjacency: the four orthogonal neighbours, plus a diagonal one only when neither pixel
    // between them is set (otherwise that pixel already makes the connection).
    internal static void Neighbours(byte[] skeleton, int i, int width, int height, List<int> output)
    {
        output.Clear();
        int x = i % width, y = i / width;
        bool Set(int nx, int ny) => (uint)nx < (uint)width && (uint)ny < (uint)height && skeleton[(ny * width) + nx] != 0;

        bool n = Set(x, y - 1), e = Set(x + 1, y), s = Set(x, y + 1), w = Set(x - 1, y);
        if (n)
        {
            output.Add(i - width);
        }

        if (e)
        {
            output.Add(i + 1);
        }

        if (s)
        {
            output.Add(i + width);
        }

        if (w)
        {
            output.Add(i - 1);
        }

        if (!n && !e && Set(x + 1, y - 1))
        {
            output.Add(i - width + 1);
        }

        if (!s && !e && Set(x + 1, y + 1))
        {
            output.Add(i + width + 1);
        }

        if (!s && !w && Set(x - 1, y + 1))
        {
            output.Add(i + width - 1);
        }

        if (!n && !w && Set(x - 1, y - 1))
        {
            output.Add(i - width - 1);
        }
    }
}
