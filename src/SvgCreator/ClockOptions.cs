namespace SvgCreator;

/// <summary>
/// Options for <see cref="ClockGenerator"/>: an analogue clock on a dark ground, with a ring of
/// Roman numerals and minute dots, an inner face in two layers that can be hidden separately (the
/// quarter from IX to XII, and the rest), three ornate hands and a light flare. The hands are groups with the ids
/// <c>hour-hand</c>, <c>minute-hand</c> and <c>second-hand</c>, each turned about the clock's centre
/// by a single <c>rotate(degrees)</c> transform, so a page script can keep them in time.
/// </summary>
public sealed record ClockOptions
{
    /// <summary>Width of the SVG canvas in pixels. Default: 1200.</summary>
    public int Width { get; init; } = 1200;

    /// <summary>Height of the SVG canvas in pixels. Default: 800.</summary>
    public int Height { get; init; } = 800;

    /// <summary>The time the hands show. Default: 7:29:04.</summary>
    public TimeOnly Time { get; init; } = new(7, 29, 4);

    /// <summary>Background colour, as a CSS colour. Default: near-black <c>#04060b</c>.</summary>
    public string BackgroundColor { get; init; } = "#04060b";

    /// <summary>Colour of the numerals and minute dots, as a CSS colour. Default: <c>#e9edf3</c>.</summary>
    public string DialColor { get; init; } = "#e9edf3";

    /// <summary>Colour of the inner face's tracks, bands and gear, as a CSS colour. Default: steel grey <c>#9aa2ad</c>.</summary>
    public string FaceColor { get; init; } = "#9aa2ad";

    /// <summary>Colour of the hands, as a CSS colour; a bevel is shaded over it. Default: silver <c>#c9d0d9</c>.</summary>
    public string HandColor { get; init; } = "#c9d0d9";

    /// <summary>Whether to draw the light flare: a bright core and a horizontal streak. Default: true.</summary>
    public bool Glow { get; init; } = true;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Height);
        CssColor.ThrowIfInvalid(BackgroundColor, nameof(BackgroundColor));
        CssColor.ThrowIfInvalid(DialColor, nameof(DialColor));
        CssColor.ThrowIfInvalid(FaceColor, nameof(FaceColor));
        CssColor.ThrowIfInvalid(HandColor, nameof(HandColor));
    }
}
