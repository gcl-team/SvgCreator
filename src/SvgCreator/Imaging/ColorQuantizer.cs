namespace SvgCreator.Imaging;

/// <summary>
/// An image reduced to a small palette: every pixel holds an index into <see cref="Palette"/>.
/// </summary>
internal sealed record QuantizedImage(int Width, int Height, int[] Indices, (byte R, byte G, byte B)[] Palette);

/// <summary>
/// Reduces an image to its main flat colours: k-means clustering in CIE L*a*b* (so distances follow
/// perceived colour difference), then connected specks smaller than a minimum area, mostly
/// anti-aliasing fringe between two fills, are merged into their most common neighbouring colour.
/// </summary>
internal static class ColorQuantizer
{
    // Clustering runs on at most this many evenly spaced pixels; every pixel is assigned afterwards.
    private const int MaxSamples = 100_000;
    private const int MaxIterations = 30;
    private const int MaxMergePasses = 4;

    public static QuantizedImage Quantize(RgbImage rgb, int colors, int minRegionArea)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(colors, 1);

        var (l, a, b) = rgb.ToLab();
        var n = l.Length;
        var stride = Math.Max(1, n / MaxSamples);
        var samples = new int[(n + stride - 1) / stride];
        for (var s = 0; s < samples.Length; s++)
        {
            samples[s] = s * stride;
        }

        var centers = Cluster(l, a, b, samples, colors);

        var indices = new int[n];
        for (var i = 0; i < n; i++)
        {
            indices[i] = Nearest(centers, l[i], a[i], b[i]);
        }

        // Colours come from each cluster's own pixels, before specks are merged into it.
        var colorsOf = MeanColors(rgb, indices, centers.Count);
        MergeSmallRegions(indices, rgb.Width, rgb.Height, minRegionArea);
        return Compact(rgb.Width, rgb.Height, indices, colorsOf);
    }

    // k-means++ seeding (deterministic) followed by Lloyd iterations over the samples.
    private static List<(float L, float A, float B)> Cluster(float[] l, float[] a, float[] b, int[] samples, int colors)
    {
        var random = new Random(1);
        var centers = new List<(float L, float A, float B)>(colors);
        var first = samples[random.Next(samples.Length)];
        centers.Add((l[first], a[first], b[first]));

        var distance = new float[samples.Length];
        Array.Fill(distance, float.MaxValue);
        while (centers.Count < colors)
        {
            var c = centers[^1];
            double total = 0;
            for (var s = 0; s < samples.Length; s++)
            {
                var i = samples[s];
                distance[s] = Math.Min(distance[s], Distance(c, l[i], a[i], b[i]));
                total += distance[s];
            }

            // Fewer distinct colours than requested: every sample already sits on a centre.
            if (total <= 0)
            {
                break;
            }

            var target = random.NextDouble() * total;
            var pick = samples.Length - 1;
            for (var s = 0; s < samples.Length; s++)
            {
                target -= distance[s];
                if (target <= 0)
                {
                    pick = s;
                    break;
                }
            }

            var p = samples[pick];
            centers.Add((l[p], a[p], b[p]));
        }

        var assignment = new int[samples.Length];
        Array.Fill(assignment, -1);
        for (var iteration = 0; iteration < MaxIterations; iteration++)
        {
            var changed = false;
            var sums = new double[centers.Count * 4];
            for (var s = 0; s < samples.Length; s++)
            {
                var i = samples[s];
                var k = Nearest(centers, l[i], a[i], b[i]);
                changed |= k != assignment[s];
                assignment[s] = k;
                sums[k * 4] += l[i];
                sums[(k * 4) + 1] += a[i];
                sums[(k * 4) + 2] += b[i];
                sums[(k * 4) + 3]++;
            }

            if (!changed)
            {
                break;
            }

            for (var k = 0; k < centers.Count; k++)
            {
                var count = sums[(k * 4) + 3];
                if (count > 0)
                {
                    centers[k] = ((float)(sums[k * 4] / count), (float)(sums[(k * 4) + 1] / count), (float)(sums[(k * 4) + 2] / count));
                }
            }
        }

        return centers;
    }

    private static int Nearest(List<(float L, float A, float B)> centers, float l, float a, float b)
    {
        var best = 0;
        var bestDistance = float.MaxValue;
        for (var k = 0; k < centers.Count; k++)
        {
            var d = Distance(centers[k], l, a, b);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = k;
            }
        }

        return best;
    }

    private static float Distance((float L, float A, float B) c, float l, float a, float b)
    {
        float dl = c.L - l, da = c.A - a, db = c.B - b;
        return (dl * dl) + (da * da) + (db * db);
    }

    /// <summary>
    /// Reassigns every 4-connected same-colour region smaller than <paramref name="minArea"/> pixels
    /// to the colour it shares the most border with. Repeats while anything changes, since a merge
    /// can leave a neighbouring speck still too small.
    /// </summary>
    internal static void MergeSmallRegions(int[] indices, int width, int height, int minArea)
    {
        if (minArea <= 1)
        {
            return;
        }

        var region = new int[indices.Length];
        var stack = new Stack<int>();
        var members = new List<int>();
        var neighbours = new Dictionary<int, int>();

        for (var pass = 0; pass < MaxMergePasses; pass++)
        {
            Array.Fill(region, 0);
            var regionId = 0;
            var changed = false;

            for (var seed = 0; seed < indices.Length; seed++)
            {
                if (region[seed] != 0)
                {
                    continue;
                }

                regionId++;
                var color = indices[seed];
                members.Clear();
                neighbours.Clear();
                region[seed] = regionId;
                stack.Push(seed);
                while (stack.Count > 0)
                {
                    var i = stack.Pop();
                    members.Add(i);
                    int x = i % width, y = i / width;
                    Visit(x > 0 ? i - 1 : -1);
                    Visit(x < width - 1 ? i + 1 : -1);
                    Visit(y > 0 ? i - width : -1);
                    Visit(y < height - 1 ? i + width : -1);
                }

                if (members.Count >= minArea || neighbours.Count == 0)
                {
                    continue;
                }

                var target = neighbours.MaxBy(kv => kv.Value).Key;
                foreach (var i in members)
                {
                    indices[i] = target;
                }

                changed = true;

                void Visit(int j)
                {
                    if (j < 0)
                    {
                        return;
                    }

                    if (indices[j] != color)
                    {
                        neighbours[indices[j]] = neighbours.GetValueOrDefault(indices[j]) + 1;
                    }
                    else if (region[j] == 0)
                    {
                        region[j] = regionId;
                        stack.Push(j);
                    }
                }
            }

            if (!changed)
            {
                return;
            }
        }
    }

    // Each cluster's colour is the mean of its pixels' original RGB.
    private static (byte R, byte G, byte B)[] MeanColors(RgbImage rgb, int[] indices, int clusters)
    {
        var sums = new long[clusters * 4];
        var pixels = rgb.Pixels;
        for (var i = 0; i < indices.Length; i++)
        {
            var k = indices[i] * 4;
            sums[k] += pixels[i * 3];
            sums[k + 1] += pixels[(i * 3) + 1];
            sums[k + 2] += pixels[(i * 3) + 2];
            sums[k + 3]++;
        }

        var colors = new (byte R, byte G, byte B)[clusters];
        for (var k = 0; k < clusters; k++)
        {
            var count = Math.Max(1, sums[(k * 4) + 3]);
            colors[k] = (
                (byte)Math.Round((double)sums[k * 4] / count),
                (byte)Math.Round((double)sums[(k * 4) + 1] / count),
                (byte)Math.Round((double)sums[(k * 4) + 2] / count));
        }

        return colors;
    }

    // Drops clusters no pixel uses any more and renumbers the rest.
    private static QuantizedImage Compact(int width, int height, int[] indices, (byte R, byte G, byte B)[] colors)
    {
        var used = new bool[colors.Length];
        foreach (var k in indices)
        {
            used[k] = true;
        }

        var remap = new int[colors.Length];
        var palette = new List<(byte R, byte G, byte B)>();
        for (var k = 0; k < colors.Length; k++)
        {
            remap[k] = used[k] ? palette.Count : -1;
            if (used[k])
            {
                palette.Add(colors[k]);
            }
        }

        for (var i = 0; i < indices.Length; i++)
        {
            indices[i] = remap[indices[i]];
        }

        return new QuantizedImage(width, height, indices, [.. palette]);
    }
}
