using SvgCreator.Imaging;
using SvgCreator.Tracing;

namespace SvgCreator.Fitting;

/// <summary>A centreline drawn as a stroke of one width: open, or closed back to its start.</summary>
internal sealed record StrokePath(IReadOnlyList<CubicBezier> Segments, bool Closed, double Width);

/// <summary>
/// Turns ink into centreline strokes: skeleton (<see cref="Skeleton"/>) → strokes between ends and
/// junctions → strokes joined straight on through junctions (<see cref="StrokeChainer"/>) → light
/// smoothing of the pixel staircase → Schneider fit of each stroke. Each stroke's width is the ink's
/// average width along it, so round caps and joins rebuild the line's body.
/// </summary>
internal static class StrokeBuilder
{
    public static List<StrokePath> Build(BinaryImage ink, double tolerance)
    {
        int width = ink.Width, height = ink.Height;
        var distance = Skeleton.Distance(ink.Pixels, width, height);
        var skeleton = (byte[])ink.Pixels.Clone();
        Skeleton.Thin(skeleton, width, height);

        var strokes = new List<StrokePath>();
        var paths = StrokeChainer.Chain(Skeleton.Paths(skeleton, distance, width, height), skeleton, distance, width, height);
        foreach (var path in paths)
        {
            var points = path.Pixels.Select(i => new PointD((i % width) + 0.5, (i / width) + 0.5)).ToArray();

            // A line w px wide has its centre about (w + 1) / 2 from the background.
            var strokeWidth = Math.Max(1, (2 * path.Pixels.Average(i => distance[i])) - 1);
            strokes.Add(new StrokePath(Fit(Smooth(points, path.Closed), path.Closed, tolerance), path.Closed, strokeWidth));
        }

        return strokes;
    }

    // One [1 2 1] pass rounds off the skeleton's pixel staircase; open ends stay put.
    private static PointD[] Smooth(PointD[] points, bool closed)
    {
        var n = points.Length;
        if (n < 3)
        {
            return points;
        }

        var smoothed = new PointD[n];
        for (var i = 0; i < n; i++)
        {
            if (!closed && (i == 0 || i == n - 1))
            {
                smoothed[i] = points[i];
                continue;
            }

            var prev = points[(i - 1 + n) % n];
            var next = points[(i + 1) % n];
            smoothed[i] = (prev + (points[i] * 2) + next) * 0.25;
        }

        return smoothed;
    }

    private static List<CubicBezier> Fit(PointD[] points, bool closed, double tolerance)
    {
        var segments = new List<CubicBezier>();
        if (points.Length == 1)
        {
            // A dot: a zero-length stroke, which round caps draw as a disc.
            segments.Add(CubicBezier.Line(points[0], points[0]));
            return segments;
        }

        if (points.Length == 2)
        {
            segments.Add(CubicBezier.Line(points[0], points[1]));
            return segments;
        }

        if (!closed)
        {
            BezierFitter.Fit(points, BezierFitter.StartTangent(points), BezierFitter.EndTangent(points), tolerance, segments);
            return segments;
        }

        // Closed: two halves joined with shared tangents, as for outlines.
        var n = points.Length;
        var half = n / 2;
        var t0 = Tangent(points, 0);
        var tHalf = Tangent(points, half);
        var first = points[..(half + 1)];
        var second = points[half..].Append(points[0]).ToArray();
        BezierFitter.Fit(first, t0, -tHalf, tolerance, segments);
        BezierFitter.Fit(second, tHalf, -t0, tolerance, segments);
        return segments;
    }

    private static PointD Tangent(PointD[] points, int i)
    {
        var n = points.Length;
        var k = Math.Max(1, Math.Min(3, n / 4));
        return (points[(i + k) % n] - points[(i - k + n) % n]).Normalize(new PointD(1, 0));
    }
}
