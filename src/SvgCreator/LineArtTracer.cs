using SvgCreator.Fitting;
using SvgCreator.Imaging;
using SvgCreator.Tracing;

namespace SvgCreator;

/// <summary>
/// The tracing half of the pipeline: grayscale → line extraction → connected components →
/// edge contour tracing → Bézier curve fitting. In <see cref="ExtractionMode.Colors"/> mode the
/// first step instead reduces the image to flat colours, and each colour is traced on its own;
/// <see cref="ExtractionMode.Regions"/> mode is handled by <see cref="RegionTracer"/>.
/// </summary>
internal static class LineArtTracer
{
    public static TracedDrawing Trace(RgbImage rgb, SvgConversionOptions options, CancellationToken cancellationToken)
    {
        switch (options.Mode)
        {
            case ExtractionMode.Colors:
                return TraceColors(rgb, options, cancellationToken);
            case ExtractionMode.Regions:
                return RegionTracer.Trace(rgb, options, cancellationToken);
        }

        var binary = ExtractInk(rgb, options);
        cancellationToken.ThrowIfCancellationRequested();

        var components = ComponentLabeler.Label(binary, options.MinComponentArea);
        cancellationToken.ThrowIfCancellationRequested();

        if (options.Centerline)
        {
            var strokes = StrokeBuilder.Build(Mask(components), options.CurveTolerance);
            var layer = new ColorLayer("ink", options.FillColor, [], SealSeams: false) { Strokes = strokes, CompactStrokes = options.Compact };
            return new TracedDrawing(rgb.Width, rgb.Height, []) { Layers = [layer] };
        }

        var contours = ContourTracer.Trace(components);
        cancellationToken.ThrowIfCancellationRequested();

        var curves = CurveBuilder.Build(contours, options.CurveTolerance, options.CornerAngle, options.DetectEllipses);
        return new TracedDrawing(rgb.Width, rgb.Height, curves);
    }

    /// <summary>The ink kept after labelling, as a mask: specks below the minimum area are gone.</summary>
    internal static BinaryImage Mask(ComponentMap components) =>
        new(components.Width, components.Height, [.. components.Labels.Select(l => l != 0 ? (byte)1 : (byte)0)]);

    /// <summary>The ink mask: drawn lines (Lines and Regions modes) or dark pixels (Threshold mode).</summary>
    internal static BinaryImage ExtractInk(RgbImage rgb, SvgConversionOptions options)
    {
        var gray = rgb.ToGray();

        // When regions split by colour, colour borders already separate them; colour-edge lines
        // would only add stray ink dashes where they fail to close.
        var colorEdges = options.ColorContrast > 0 && !(options.Mode == ExtractionMode.Regions && options.SplitColors);
        return options.Mode == ExtractionMode.Threshold
            ? Binarizer.Apply(gray, options.Threshold)
            : LineExtractor.Extract(
                gray,
                colorEdges ? rgb.ToLabChroma() : null,
                options.LineSigma,
                options.LineContrast,
                options.WeakLineContrast,
                options.ColorContrast);
    }

    private static TracedDrawing TraceColors(RgbImage rgb, SvgConversionOptions options, CancellationToken cancellationToken)
    {
        var quantized = ColorQuantizer.Quantize(rgb, options.Colors, options.MinComponentArea);
        cancellationToken.ThrowIfCancellationRequested();

        var background = options.DropBackground ? BorderColor(quantized) : -1;

        // Light colours first, dark last: outlines then sit over fills, as in the artwork, and the
        // half-pixel seam strokes of dark lines are never covered by the fills beside them.
        var order = Enumerable.Range(0, quantized.Palette.Length)
            .Where(k => k != background)
            .OrderByDescending(k => Luma(quantized.Palette[k]))
            .ToList();

        var layers = new List<ColorLayer>(order.Count);
        var all = new List<CurveContour>();
        var mask = new byte[quantized.Indices.Length];
        foreach (var k in order)
        {
            for (var i = 0; i < mask.Length; i++)
            {
                mask[i] = quantized.Indices[i] == k ? (byte)1 : (byte)0;
            }

            // Specks were already merged away, so every remaining region is kept.
            var components = ComponentLabeler.Label(new BinaryImage(quantized.Width, quantized.Height, mask), 0);
            var curves = CurveBuilder.Build(ContourTracer.Trace(components), options.CurveTolerance, options.CornerAngle, options.DetectEllipses);
            cancellationToken.ThrowIfCancellationRequested();

            // Labels restart in every layer; offset them so the combined list stays unambiguous.
            var offset = all.Count == 0 ? 0 : all.Max(c => c.Label);
            var relabelled = curves.Select(c => c with { Label = c.Label + offset }).ToList();
            all.AddRange(relabelled);

            layers.Add(new ColorLayer($"color-{layers.Count + 1:00}", Hex(quantized.Palette[k]), relabelled));
        }

        return new TracedDrawing(quantized.Width, quantized.Height, all) { Layers = layers };
    }

    // The colour covering most of the image border.
    private static int BorderColor(QuantizedImage image)
    {
        var counts = new int[image.Palette.Length];
        int w = image.Width, h = image.Height;
        for (var x = 0; x < w; x++)
        {
            counts[image.Indices[x]]++;
            counts[image.Indices[((h - 1) * w) + x]]++;
        }

        for (var y = 0; y < h; y++)
        {
            counts[image.Indices[y * w]]++;
            counts[image.Indices[(y * w) + w - 1]]++;
        }

        return Array.IndexOf(counts, counts.Max());
    }

    internal static string Hex((byte R, byte G, byte B) c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    internal static int Luma((byte R, byte G, byte B) c) => (c.R * 299) + (c.G * 587) + (c.B * 114);
}
