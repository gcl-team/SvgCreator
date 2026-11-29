using SvgCreator.Fitting;
using SvgCreator.Imaging;
using SvgCreator.Tracing;

namespace SvgCreator;

/// <summary>
/// <see cref="ExtractionMode.Regions"/>: the drawn lines, plus every area they enclose as its own
/// filled region in that area's colour, like a colouring book. Regions are painted first and grown a
/// little under the ink, so their fitted edges stay hidden beneath the lines painted on top.
/// </summary>
internal static class RegionTracer
{
    // Regions reach this many pixels under the ink: enough to hide their fitted edges (and any
    // seam between neighbours) under the lines, small enough not to poke out past thin lines.
    internal const int UnderlapPixels = 2;

    // With DropBackground, regions whose colour is within this RGB distance of the backdrop go too:
    // the backdrop is often cut into several pieces, e.g. the gap between an arm and the body.
    private const int BackgroundDistance = 30;

    internal sealed record Region(int Area, int MinX, int MinY, int MaxX, int MaxY, bool TouchesBorder)
    {
        public (byte R, byte G, byte B) Color { get; set; }
    }

    public static TracedDrawing Trace(RgbImage rgb, SvgConversionOptions options, CancellationToken cancellationToken)
    {
        var ink = LineArtTracer.ExtractInk(rgb, options);
        cancellationToken.ThrowIfCancellationRequested();

        int width = ink.Width, height = ink.Height;
        var inkPixels = (byte[])ink.Pixels.Clone();
        var colors = options.SplitColors
            ? ColorQuantizer.Quantize(rgb, options.Colors, options.MinComponentArea).Indices
            : null;
        var (labels, regions) = LabelRegions(inkPixels, colors, width, height);
        if (colors is not null)
        {
            regions = MergeSlivers(labels, inkPixels, width, height, regions.Count);
        }

        // Pockets too small to be parts (gaps inside thick lines, specks) become ink.
        for (var i = 0; i < labels.Length; i++)
        {
            if (labels[i] != 0 && regions[labels[i] - 1].Area < options.MinComponentArea)
            {
                inkPixels[i] = 1;
                labels[i] = 0;
            }
        }

        MeasureColors(rgb, labels, regions);
        var background = options.DropBackground ? BackgroundColor(regions) : null;
        cancellationToken.ThrowIfCancellationRequested();

        var layers = new List<ColorLayer>();
        var all = new List<CurveContour>();
        var order = Enumerable.Range(0, regions.Count)
            .Where(k => regions[k].Area >= options.MinComponentArea)
            .Where(k => background is not { } bg || Distance(regions[k].Color, bg) > BackgroundDistance)
            .OrderByDescending(k => regions[k].Area);
        foreach (var k in order)
        {
            var contours = TraceRegion(labels, inkPixels, width, height, k + 1, regions[k]);
            var curves = CurveBuilder.Build(contours, options.CurveTolerance, options.CornerAngle, options.DetectEllipses);
            layers.Add(new ColorLayer($"region-{layers.Count + 1:000}", LineArtTracer.Hex(regions[k].Color), Relabel(curves, all), SealSeams: false));
            cancellationToken.ThrowIfCancellationRequested();
        }

        var inkMap = ComponentLabeler.Label(new BinaryImage(width, height, inkPixels), options.MinComponentArea);
        var inkColor = LineArtTracer.Hex(InkColor(rgb, inkPixels));
        if (options.Centerline)
        {
            var strokes = StrokeBuilder.Build(LineArtTracer.Mask(inkMap), options.CurveTolerance);
            layers.Add(new ColorLayer("ink", inkColor, [], SealSeams: false) { Strokes = strokes, CompactStrokes = options.Compact });
        }
        else
        {
            var inkCurves = CurveBuilder.Build(ContourTracer.Trace(inkMap), options.CurveTolerance, options.CornerAngle, options.DetectEllipses);
            layers.Add(new ColorLayer("ink", inkColor, Relabel(inkCurves, all), SealSeams: false));
        }

        return new TracedDrawing(width, height, all) { Layers = layers };
    }

    // Labels restart per layer; offset them so the combined contour list stays unambiguous.
    private static List<CurveContour> Relabel(IReadOnlyList<CurveContour> curves, List<CurveContour> all)
    {
        var offset = all.Count == 0 ? 0 : all.Max(c => c.Label);
        var relabelled = curves.Select(c => c with { Label = c.Label + offset }).ToList();
        all.AddRange(relabelled);
        return relabelled;
    }

    /// <summary>
    /// Labels the non-ink areas with 4-connectivity: ink is traced 8-connected, so two areas that
    /// meet only diagonally across a line are separated by it, and a diagonal line cannot leak.
    /// With <paramref name="colors"/> (a palette index per pixel), a change of colour is a border too.
    /// </summary>
    internal static (int[] Labels, List<Region> Regions) LabelRegions(byte[] ink, int[]? colors, int width, int height)
    {
        var labels = new int[ink.Length];
        var regions = new List<Region>();
        var stack = new Stack<int>();
        for (var seed = 0; seed < ink.Length; seed++)
        {
            if (ink[seed] != 0 || labels[seed] != 0)
            {
                continue;
            }

            var id = regions.Count + 1;
            var color = colors?[seed] ?? 0;
            int area = 0, minX = width, minY = height, maxX = -1, maxY = -1;
            labels[seed] = id;
            stack.Push(seed);
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                int x = i % width, y = i / width;
                area++;
                (minX, maxX) = (Math.Min(minX, x), Math.Max(maxX, x));
                (minY, maxY) = (Math.Min(minY, y), Math.Max(maxY, y));
                Visit(x > 0 ? i - 1 : -1);
                Visit(x < width - 1 ? i + 1 : -1);
                Visit(y > 0 ? i - width : -1);
                Visit(y < height - 1 ? i + width : -1);
            }

            var touchesBorder = minX == 0 || minY == 0 || maxX == width - 1 || maxY == height - 1;
            regions.Add(new Region(area, minX, minY, maxX, maxY, touchesBorder));

            void Visit(int j)
            {
                if (j >= 0 && ink[j] == 0 && labels[j] == 0 && (colors is null || colors[j] == color))
                {
                    labels[j] = id;
                    stack.Push(j);
                }
            }
        }

        return (labels, regions);
    }

    /// <summary>
    /// Splitting by colour turns the anti-aliased band along every line into thin regions of blend
    /// colours. A region that is nearly all edge (under a quarter of its pixels have all four
    /// neighbours in the region) is merged into the region it shares the most border with, or into
    /// the ink when it touches only ink. Returns the regions re-measured, with labels renumbered.
    /// </summary>
    internal static List<Region> MergeSlivers(int[] labels, byte[] ink, int width, int height, int count)
    {
        var area = new int[count + 1];
        var interior = new int[count + 1];
        for (var i = 0; i < labels.Length; i++)
        {
            var id = labels[i];
            if (id == 0)
            {
                continue;
            }

            area[id]++;
            int x = i % width, y = i / width;
            if (x > 0 && x < width - 1 && y > 0 && y < height - 1
                && labels[i - 1] == id && labels[i + 1] == id && labels[i - width] == id && labels[i + width] == id)
            {
                interior[id]++;
            }
        }

        bool IsSliver(int id) => id != 0 && interior[id] * 4 < area[id];

        // Border shared with each solid neighbour, per sliver.
        var shared = new Dictionary<int, Dictionary<int, int>>();
        for (var i = 0; i < labels.Length; i++)
        {
            var id = labels[i];
            if (!IsSliver(id))
            {
                continue;
            }

            int x = i % width, y = i / width;
            Count(x > 0 ? labels[i - 1] : 0);
            Count(x < width - 1 ? labels[i + 1] : 0);
            Count(y > 0 ? labels[i - width] : 0);
            Count(y < height - 1 ? labels[i + width] : 0);

            void Count(int other)
            {
                if (other != id && other != 0 && !IsSliver(other))
                {
                    var counts = shared.TryGetValue(id, out var c) ? c : shared[id] = [];
                    counts[other] = counts.GetValueOrDefault(other) + 1;
                }
            }
        }

        var target = new int[count + 1];
        for (var id = 1; id <= count; id++)
        {
            target[id] = !IsSliver(id) ? id
                : shared.TryGetValue(id, out var counts) ? counts.MaxBy(kv => kv.Value).Key
                : 0;
        }

        for (var i = 0; i < labels.Length; i++)
        {
            if (labels[i] != 0)
            {
                labels[i] = target[labels[i]];
                if (labels[i] == 0)
                {
                    ink[i] = 1;
                }
            }
        }

        return Measure(labels, width, height);
    }

    // Renumbers labels to 1..N in raster order and measures each region.
    private static List<Region> Measure(int[] labels, int width, int height)
    {
        var renumber = new Dictionary<int, int>();
        var stats = new List<(int Area, int MinX, int MinY, int MaxX, int MaxY)>();
        for (var i = 0; i < labels.Length; i++)
        {
            if (labels[i] == 0)
            {
                continue;
            }

            if (!renumber.TryGetValue(labels[i], out var id))
            {
                id = renumber[labels[i]] = stats.Count + 1;
                stats.Add((0, width, height, -1, -1));
            }

            labels[i] = id;
            int x = i % width, y = i / width;
            var (a, minX, minY, maxX, maxY) = stats[id - 1];
            stats[id - 1] = (a + 1, Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
        }

        return stats
            .Select(r => new Region(r.Area, r.MinX, r.MinY, r.MaxX, r.MaxY, r.MinX == 0 || r.MinY == 0 || r.MaxX == width - 1 || r.MaxY == height - 1))
            .ToList();
    }

    // A region's colour is the mean over its interior (pixels whose four neighbours are in the same
    // region), which skips the anti-aliased fringe along the lines; tiny regions use every pixel.
    private static void MeasureColors(RgbImage rgb, int[] labels, List<Region> regions)
    {
        int width = rgb.Width, height = rgb.Height;
        var interior = new long[regions.Count * 4];
        var every = new long[regions.Count * 4];
        var pixels = rgb.Pixels;
        for (var i = 0; i < labels.Length; i++)
        {
            var id = labels[i];
            if (id == 0)
            {
                continue;
            }

            int x = i % width, y = i / width;
            var inside = x > 0 && x < width - 1 && y > 0 && y < height - 1
                && labels[i - 1] == id && labels[i + 1] == id && labels[i - width] == id && labels[i + width] == id;
            var k = (id - 1) * 4;
            Add(every);
            if (inside)
            {
                Add(interior);
            }

            void Add(long[] sums)
            {
                sums[k] += pixels[i * 3];
                sums[k + 1] += pixels[(i * 3) + 1];
                sums[k + 2] += pixels[(i * 3) + 2];
                sums[k + 3]++;
            }
        }

        for (var r = 0; r < regions.Count; r++)
        {
            var sums = interior[(r * 4) + 3] > 0 ? interior : every;
            var count = Math.Max(1, sums[(r * 4) + 3]);
            regions[r].Color = (
                (byte)Math.Round((double)sums[r * 4] / count),
                (byte)Math.Round((double)sums[(r * 4) + 1] / count),
                (byte)Math.Round((double)sums[(r * 4) + 2] / count));
        }
    }

    // The backdrop is the largest region touching the image border.
    private static (byte R, byte G, byte B)? BackgroundColor(List<Region> regions) =>
        regions.Where(r => r.TouchesBorder).MaxBy(r => r.Area)?.Color;

    private static double Distance((byte R, byte G, byte B) a, (byte R, byte G, byte B) b)
    {
        int dr = a.R - b.R, dg = a.G - b.G, db = a.B - b.B;
        return Math.Sqrt((dr * dr) + (dg * dg) + (db * db));
    }

    // Ink is anti-aliased toward the fills around it; its colour is the mean of the darker half.
    private static (byte R, byte G, byte B) InkColor(RgbImage rgb, byte[] ink)
    {
        var pixels = rgb.Pixels;
        var inked = Enumerable.Range(0, ink.Length).Where(i => ink[i] != 0).ToList();
        if (inked.Count == 0)
        {
            return (0, 0, 0);
        }

        var darkest = inked
            .OrderBy(i => (pixels[i * 3] * 299) + (pixels[(i * 3) + 1] * 587) + (pixels[(i * 3) + 2] * 114))
            .Take(Math.Max(1, inked.Count / 2))
            .ToList();
        return (
            (byte)Math.Round(darkest.Average(i => pixels[i * 3])),
            (byte)Math.Round(darkest.Average(i => pixels[(i * 3) + 1])),
            (byte)Math.Round(darkest.Average(i => pixels[(i * 3) + 2])));
    }

    /// <summary>
    /// Traces one region, grown <see cref="UnderlapPixels"/> into the surrounding ink (never into
    /// other regions), working inside its bounding box so each region costs only its own size.
    /// </summary>
    private static List<Contour> TraceRegion(int[] labels, byte[] ink, int width, int height, int id, Region region)
    {
        var x0 = Math.Max(0, region.MinX - UnderlapPixels);
        var y0 = Math.Max(0, region.MinY - UnderlapPixels);
        var w = Math.Min(width - 1, region.MaxX + UnderlapPixels) - x0 + 1;
        var h = Math.Min(height - 1, region.MaxY + UnderlapPixels) - y0 + 1;

        var mask = new byte[w * h];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                mask[(y * w) + x] = labels[((y0 + y) * width) + x0 + x] == id ? (byte)1 : (byte)0;
            }
        }

        for (var step = 0; step < UnderlapPixels; step++)
        {
            var grown = (byte[])mask.Clone();
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var i = (y * w) + x;
                    if (mask[i] != 0 || ink[((y0 + y) * width) + x0 + x] == 0)
                    {
                        continue;
                    }

                    if ((x > 0 && mask[i - 1] != 0) || (x < w - 1 && mask[i + 1] != 0)
                        || (y > 0 && mask[i - w] != 0) || (y < h - 1 && mask[i + w] != 0))
                    {
                        grown[i] = 1;
                    }
                }
            }

            mask = grown;
        }

        var local = ContourTracer.Trace(ComponentLabeler.Label(new BinaryImage(w, h, mask), 0));
        return local
            .Select(c => c with { Points = c.Points.Select(p => new PointI(p.X + x0, p.Y + y0)).ToList() })
            .ToList();
    }
}
