namespace SvgCreator;

/// <summary>
/// Makes analogue clock SVG documents.
/// </summary>
public interface IClockGenerator
{
    /// <summary>Makes a clock.</summary>
    /// <param name="options">The clock's size, time and colours.</param>
    /// <returns>The SVG document as a string.</returns>
    string Create(ClockOptions options);
}
