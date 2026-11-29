namespace SvgCreator.Tracing;

/// <summary>
/// Joins skeleton strokes through junctions. The skeleton breaks a line wherever another line
/// touches it, leaving many short pieces; at each junction the pair of arms that continue most
/// nearly straight on, at a similar width, become one stroke. Junctions spanning a few adjacent
/// pixels count as one, and the tiny pieces inside such a cluster are dropped (round caps cover them).
/// </summary>
internal static class StrokeChainer
{
    // Arms meeting at up to this bend (degrees away from straight on) may be joined.
    internal const double MaxBendDegrees = 45;

    // Arms whose widths differ by more than this factor stay separate strokes.
    internal const double MaxWidthRatio = 1.6;

    // How far (pixels) along an arm its direction is measured, to ride out the staircase.
    private const int DirectionReach = 5;

    private readonly record struct End(int Path, bool AtStart);

    public static List<SkeletonPath> Chain(List<SkeletonPath> paths, byte[] skeleton, float[] distance, int width, int height)
    {
        var cluster = JunctionClusters(paths, skeleton, width, height);

        // Pieces lying wholly inside one junction cluster only connect its pixels.
        var kept = paths
            .Where(p => p.Closed || p.Pixels.Count > 3 || !cluster.TryGetValue(p.Pixels[0], out var a) || !cluster.TryGetValue(p.Pixels[^1], out var b) || a != b)
            .ToList();

        var widths = kept.Select(p => p.Pixels.Average(i => distance[i])).ToArray();

        // Open ends meeting at each junction cluster.
        var meeting = new Dictionary<int, List<End>>();
        for (var p = 0; p < kept.Count; p++)
        {
            if (kept[p].Closed || kept[p].Pixels.Count < 2)
            {
                continue;
            }

            Add(new End(p, AtStart: true), kept[p].Pixels[0]);
            Add(new End(p, AtStart: false), kept[p].Pixels[^1]);
        }

        // Pair arms greedily, straightest first.
        var link = new Dictionary<End, End>();
        var minDot = -Math.Cos(MaxBendDegrees * Math.PI / 180);
        foreach (var ends in meeting.Values.Where(e => e.Count >= 2))
        {
            var candidates = new List<(double Dot, End A, End B)>();
            for (var i = 0; i < ends.Count; i++)
            {
                for (var j = i + 1; j < ends.Count; j++)
                {
                    var (a, b) = (ends[i], ends[j]);
                    if (a.Path == b.Path)
                    {
                        continue; // a loop through the junction stays open there
                    }

                    var ratio = Math.Max(widths[a.Path], widths[b.Path]) / Math.Max(1e-6, Math.Min(widths[a.Path], widths[b.Path]));
                    var dot = Dot(Direction(kept[a.Path], a.AtStart, width), Direction(kept[b.Path], b.AtStart, width));
                    if (ratio <= MaxWidthRatio && dot <= minDot)
                    {
                        candidates.Add((dot, a, b));
                    }
                }
            }

            foreach (var (_, a, b) in candidates.OrderBy(c => c.Dot))
            {
                if (!link.ContainsKey(a) && !link.ContainsKey(b))
                {
                    link[a] = b;
                    link[b] = a;
                }
            }
        }

        return Assemble(kept, link);

        void Add(End end, int pixel)
        {
            if (!cluster.TryGetValue(pixel, out var id))
            {
                return; // a line end, not a junction
            }

            if (!meeting.TryGetValue(id, out var list))
            {
                meeting[id] = list = [];
            }

            list.Add(end);
        }
    }

    // Junction pixels (path ends with three or more neighbours), grouped when they touch.
    private static Dictionary<int, int> JunctionClusters(List<SkeletonPath> paths, byte[] skeleton, int width, int height)
    {
        var neighbours = new List<int>(8);
        var junctions = new HashSet<int>();
        foreach (var path in paths.Where(p => !p.Closed))
        {
            foreach (var pixel in new[] { path.Pixels[0], path.Pixels[^1] })
            {
                Skeleton.Neighbours(skeleton, pixel, width, height, neighbours);
                if (neighbours.Count >= 3)
                {
                    junctions.Add(pixel);
                }
            }
        }

        var cluster = new Dictionary<int, int>();
        var stack = new Stack<int>();
        foreach (var start in junctions)
        {
            if (cluster.ContainsKey(start))
            {
                continue;
            }

            cluster[start] = start;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                int x = i % width, y = i / width;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        var j = (ny * width) + nx;
                        if ((uint)nx < (uint)width && (uint)ny < (uint)height && junctions.Contains(j) && !cluster.ContainsKey(j))
                        {
                            cluster[j] = start;
                            stack.Push(j);
                        }
                    }
                }
            }
        }

        return cluster;
    }

    // Unit direction leaving the junction along the arm.
    private static (double X, double Y) Direction(SkeletonPath path, bool atStart, int width)
    {
        var pixels = path.Pixels;
        var reach = Math.Min(DirectionReach, pixels.Count - 1);
        int from = atStart ? pixels[0] : pixels[^1];
        int to = atStart ? pixels[reach] : pixels[^(reach + 1)];
        double dx = (to % width) - (from % width), dy = (to / width) - (from / width);
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        return length < 1e-9 ? (0, 0) : (dx / length, dy / length);
    }

    private static double Dot((double X, double Y) a, (double X, double Y) b) => (a.X * b.X) + (a.Y * b.Y);

    // Follows the links from every free end into one chain; links that close on themselves make loops.
    private static List<SkeletonPath> Assemble(List<SkeletonPath> paths, Dictionary<End, End> link)
    {
        var result = new List<SkeletonPath>();
        var done = new bool[paths.Count];

        for (var p = 0; p < paths.Count; p++)
        {
            if (done[p])
            {
                continue;
            }

            if (paths[p].Closed || paths[p].Pixels.Count < 2)
            {
                done[p] = true;
                result.Add(paths[p]);
                continue;
            }

            // Start from an end with no link if there is one, so the chain runs end to end.
            var start = !link.ContainsKey(new End(p, true)) ? new End(p, true)
                : !link.ContainsKey(new End(p, false)) ? new End(p, false)
                : (End?)null;
            if (start is null)
            {
                continue; // inside a chain (picked up from its free end) or part of a loop (below)
            }

            result.Add(Follow(paths, link, done, start.Value, out _));
        }

        // Chains with no free end are loops.
        for (var p = 0; p < paths.Count; p++)
        {
            if (!done[p])
            {
                var chain = Follow(paths, link, done, new End(p, true), out var closed);
                result.Add(chain with { Closed = closed && chain.Pixels.Count > 2 });
            }
        }

        return result;
    }

    private static SkeletonPath Follow(List<SkeletonPath> paths, Dictionary<End, End> link, bool[] done, End start, out bool closed)
    {
        var pixels = new List<int>();
        var entry = start;
        closed = false;
        while (true)
        {
            done[entry.Path] = true;
            var piece = paths[entry.Path].Pixels;
            var ordered = entry.AtStart ? piece : piece.Reverse().ToList();
            pixels.AddRange(pixels.Count > 0 && pixels[^1] == ordered[0] ? ordered.Skip(1) : ordered);

            var exit = new End(entry.Path, !entry.AtStart);
            if (!link.TryGetValue(exit, out var next))
            {
                break;
            }

            if (next == start)
            {
                closed = true;
                break;
            }

            entry = next;
        }

        if (closed && pixels.Count > 1 && pixels[^1] == pixels[0])
        {
            pixels.RemoveAt(pixels.Count - 1);
        }

        return new SkeletonPath(pixels, closed);
    }
}
