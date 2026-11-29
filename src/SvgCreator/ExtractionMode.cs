namespace SvgCreator;

/// <summary>How ink is separated from the background before tracing.</summary>
public enum ExtractionMode
{
    /// <summary>
    /// Finds drawn lines and region boundaries by local contrast (Difference of Gaussians).
    /// Best for coloured artwork such as anime illustrations.
    /// </summary>
    Lines,

    /// <summary>
    /// Every pixel darker than <see cref="SvgConversionOptions.Threshold"/> is ink.
    /// Best for clean black-on-white line art or silhouettes.
    /// </summary>
    Threshold,

    /// <summary>
    /// Reduces the image to <see cref="SvgConversionOptions.Colors"/> flat colours and traces every
    /// colour region as a filled Bézier outline, keeping the artwork's colours. Each colour becomes
    /// its own SVG group and each region its own addressable path. Best for flat-shaded illustrations.
    /// </summary>
    Colors,

    /// <summary>
    /// Traces the drawn lines as in <see cref="Lines"/>, plus every area the lines enclose as its own
    /// filled region in the area's average colour, painted under the ink. Like a colouring book: when
    /// the artwork's outlines are closed, each enclosed part (a strand of hair, an eye, a sleeve)
    /// becomes one addressable shape. Lines with gaps let neighbouring areas merge into one region.
    /// </summary>
    Regions,
}
