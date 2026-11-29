namespace SvgCreator;

/// <summary>
/// Options controlling how an image is turned into line art.
/// </summary>
public sealed record SvgConversionOptions
{
    /// <summary>The default options.</summary>
    public static SvgConversionOptions Default { get; } = new();

    /// <summary>How ink is extracted from the image. Default: <see cref="ExtractionMode.Lines"/>.</summary>
    public ExtractionMode Mode { get; init; } = ExtractionMode.Lines;

    /// <summary>
    /// <see cref="ExtractionMode.Lines"/>: how many luminance levels (0-255) darker than its surroundings
    /// a pixel must be to count as a line. Lower finds fainter lines (and more noise). Default: 12.
    /// </summary>
    public double LineContrast { get; init; } = 12;

    /// <summary>
    /// <see cref="ExtractionMode.Lines"/>: weaker contrast that <em>continues</em> a line already started
    /// by <see cref="LineContrast"/> (hysteresis). Keeps lines closed where they fade, such as hair
    /// strands thinning to a tip, without picking up isolated faint texture. Set equal to
    /// <see cref="LineContrast"/> to disable. Default: 6.
    /// </summary>
    public double WeakLineContrast { get; init; } = 6;

    /// <summary>
    /// <see cref="ExtractionMode.Lines"/>: blur radius (Gaussian sigma, in pixels) applied before
    /// comparing a pixel with its surroundings. Larger ignores fine texture and suits thicker lines
    /// and higher-resolution images. Default: 1.
    /// </summary>
    public double LineSigma { get; init; } = 1.0;

    /// <summary>
    /// <see cref="ExtractionMode.Lines"/>: how different in colour (CIE ΔE in the a*b* plane,
    /// ignoring brightness) two neighbouring regions must be for their boundary to become a line.
    /// Finds boundaries between hues of similar brightness that the artist did not outline, such as
    /// pink hair on pale skin; boundaries that already have a drawn line are not doubled. Lower finds
    /// subtler boundaries (and more noise); 0 disables colour edges. Default: 20.
    /// </summary>
    public double ColorContrast { get; init; } = 20;

    /// <summary>
    /// <see cref="ExtractionMode.Threshold"/>: luminance (0-255) below which a pixel counts as ink.
    /// Transparent pixels are treated as white. Default: 128.
    /// </summary>
    public int Threshold { get; init; } = 128;

    /// <summary>
    /// <see cref="ExtractionMode.Colors"/> (and <see cref="ExtractionMode.Regions"/> with
    /// <see cref="SplitColors"/>): how many flat colours the image is reduced to. More keeps
    /// subtler shades (and gradients as bands) at the cost of more regions. Must be 2-256. Default: 16.
    /// </summary>
    public int Colors { get; init; } = 16;

    /// <summary>
    /// <see cref="ExtractionMode.Colors"/> and <see cref="ExtractionMode.Regions"/>: leave out the
    /// colour covering most of the image border (in Regions mode, every region of that colour), so a
    /// plain backdrop becomes transparent. Default: <see langword="false"/>.
    /// </summary>
    public bool DropBackground { get; init; }

    /// <summary>
    /// <see cref="ExtractionMode.Regions"/>: also split enclosed areas where their colour changes
    /// (reduced to <see cref="Colors"/> flat colours), so colour borders the artist did not outline,
    /// such as highlights, blush or hair against skin, separate regions too. Gradients split into
    /// bands. Default: <see langword="false"/> (only drawn lines separate regions).
    /// </summary>
    public bool SplitColors { get; init; }

    /// <summary>
    /// Draw the ink as centreline strokes (one unfilled path per stroke, with its own width and id)
    /// instead of filled outlines: about half the curves, and each stroke can be animated drawing
    /// itself. Each stroke has a single width, so tapering lines lose their taper. Applies to the ink
    /// of <see cref="ExtractionMode.Lines"/>, <see cref="ExtractionMode.Threshold"/> and
    /// <see cref="ExtractionMode.Regions"/>; ignored in <see cref="ExtractionMode.Colors"/> mode.
    /// Default: <see langword="false"/>.
    /// </summary>
    public bool Centerline { get; init; }

    /// <summary>
    /// With <see cref="Centerline"/>: write all strokes of (nearly) the same width as one path, widths
    /// rounded to 0.5 px, instead of one path per stroke. Much smaller files for static use, but
    /// strokes lose their individual ids, so they can't be animated one by one.
    /// Default: <see langword="false"/>.
    /// </summary>
    public bool Compact { get; init; }

    /// <summary>
    /// Ink components with fewer pixels than this are discarded as noise. In
    /// <see cref="ExtractionMode.Colors"/> mode, colour regions this small (mostly anti-aliasing
    /// fringe) are merged into their surrounding colour instead; in <see cref="ExtractionMode.Regions"/>
    /// mode, enclosed areas this small are filled with ink. Default: 4.
    /// </summary>
    public int MinComponentArea { get; init; } = 4;

    /// <summary>
    /// Maximum distance in pixels the fitted Bézier curves may deviate from the traced outline.
    /// Larger values give fewer, smoother curves. Must be greater than 0. Default: 1.
    /// </summary>
    public double CurveTolerance { get; init; } = 1.0;

    /// <summary>
    /// Outline turns sharper than this angle in degrees (180 = straight) are kept as crisp corners
    /// instead of being smoothed. Must be in (0, 180]. Default: 135.
    /// </summary>
    public double CornerAngle { get; init; } = 135;

    /// <summary>
    /// Recognize outlines that are circles or ellipses and write them as native SVG shapes
    /// (<c>&lt;circle&gt;</c>, <c>&lt;ellipse&gt;</c>, or a stroked one for rings) instead of Bézier
    /// curves: exact, smaller and easy to edit. Default: <see langword="true"/>.
    /// </summary>
    public bool DetectEllipses { get; init; } = true;

    /// <summary>How the ink is rendered. Default: <see cref="OutputStyle.Clean"/>.</summary>
    public OutputStyle Style { get; init; } = OutputStyle.Clean;

    /// <summary>
    /// <see cref="OutputStyle.Stamp"/>: seed for the stamp texture. The same seed always gives the
    /// same impression; a different one gives a differently worn print. Default: 1.
    /// </summary>
    public int StampSeed { get; init; } = 1;

    /// <summary>
    /// Ink colour (ignored in <see cref="ExtractionMode.Colors"/> mode, which keeps the image's colours), as a CSS colour: hex (<c>#c0392b</c>, <c>#000</c>, with optional alpha),
    /// a named colour (<c>navy</c>) or <c>rgb()</c>/<c>hsl()</c> notation. Default: <c>#000</c>.
    /// </summary>
    public string FillColor { get; init; } = "#000";

    internal void Validate()
    {
        if (!Enum.IsDefined(Mode))
        {
            throw new ArgumentOutOfRangeException(nameof(Mode), Mode, "Unknown extraction mode.");
        }

        if (!Enum.IsDefined(Style))
        {
            throw new ArgumentOutOfRangeException(nameof(Style), Style, "Unknown output style.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(StampSeed);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(LineContrast);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(WeakLineContrast);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(WeakLineContrast, LineContrast);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(LineSigma);
        ArgumentOutOfRangeException.ThrowIfNegative(ColorContrast);
        ArgumentOutOfRangeException.ThrowIfNegative(Threshold);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Threshold, 255);
        ArgumentOutOfRangeException.ThrowIfNegative(MinComponentArea);
        ArgumentOutOfRangeException.ThrowIfLessThan(Colors, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Colors, 256);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(CurveTolerance);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(CornerAngle);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(CornerAngle, 180);
        CssColor.ThrowIfInvalid(FillColor, nameof(FillColor));
    }
}
