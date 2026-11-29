using SvgCreator.Fitting;

namespace SvgCreator;

/// <summary>
/// The traced line art of one image: fitted outlines on a canvas of the image's size. What gets
/// rendered, independent of how it looks (<see cref="Svg.SvgStyle"/>).
/// </summary>
/// <remarks>
/// In <see cref="ExtractionMode.Colors"/> and <see cref="ExtractionMode.Regions"/> modes the outlines
/// are also split into <see cref="Layers"/>, each with its own colour, painted in order; <see cref="Contours"/> then holds all of them together
/// (with distinct labels) so whole-drawing analysis such as postmark frame detection still works.
/// </remarks>
internal sealed record TracedDrawing(int Width, int Height, IReadOnlyList<CurveContour> Contours)
{
    /// <summary>Flat colour regions, back to front; <see langword="null"/> for single-ink drawings.</summary>
    public IReadOnlyList<ColorLayer>? Layers { get; init; }
}

/// <summary>
/// Outlines painted in one colour (<c>#rrggbb</c>), written as one SVG group with id <see cref="Id"/>.
/// </summary>
/// <param name="Id">The SVG id of the layer's group.</param>
/// <param name="Color">Fill colour, <c>#rrggbb</c>.</param>
/// <param name="Contours">The layer's outlines; contours sharing a label form one region.</param>
/// <param name="SealSeams">
/// Stroke the outlines in their own colour to close hairline gaps where independently fitted
/// neighbours meet. Not needed when the layer's edges are hidden under something painted later.
/// </param>
internal sealed record ColorLayer(string Id, string Color, IReadOnlyList<CurveContour> Contours, bool SealSeams = true)
{
    /// <summary>Centreline strokes drawn in <see cref="Color"/> after the filled outlines.</summary>
    public IReadOnlyList<StrokePath> Strokes { get; init; } = [];

    /// <summary>
    /// Write <see cref="Strokes"/> as one path per width (rounded to <see cref="Svg.SvgWriter.CompactWidthStep"/>)
    /// instead of one per stroke: much smaller, but strokes lose their individual ids.
    /// </summary>
    public bool CompactStrokes { get; init; }
}
