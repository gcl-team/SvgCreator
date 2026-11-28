using SvgCreator.Svg;

namespace SvgCreator;

/// <summary>
/// Default <see cref="IClockGenerator"/>: generates the clock (<see cref="ClockWriter"/>).
/// It takes no image; everything is drawn.
/// </summary>
public sealed class ClockGenerator : IClockGenerator
{
    /// <inheritdoc/>
    public string Create(ClockOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        return ClockWriter.Write(options);
    }
}
