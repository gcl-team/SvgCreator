using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SvgCreator.Svg;

namespace SvgCreator.Tests;

public partial class ClockTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static readonly ClockOptions Small = new() { Width = 300, Height = 200 };

    private static XElement Create(ClockOptions options) => XDocument.Parse(new ClockGenerator().Create(options)).Root!;

    private static XElement ById(XElement root, string id) => root.Descendants().Single(e => (string?)e.Attribute("id") == id);

    [GeneratedRegex(@"^rotate\(([-\d.]+)\)$")]
    private static partial Regex Rotate();

    private static double Rotation(XElement hand) =>
        double.Parse(Rotate().Match((string)hand.Attribute("transform")!).Groups[1].Value, CultureInfo.InvariantCulture);

    [Fact]
    public void Golden() => SvgGoldenTests.AssertGolden("clock.svg", new ClockGenerator().Create(Small));

    [Fact]
    public void Create_DefaultTimeIs7_29_04()
    {
        var root = Create(Small);

        Assert.Equal(224.5333, Rotation(ById(root, "hour-hand")), 3);
        Assert.Equal(174.4, Rotation(ById(root, "minute-hand")), 3);
        Assert.Equal(24, Rotation(ById(root, "second-hand")), 3);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0)]
    [InlineData(3, 0, 0, 90, 0, 0)]
    [InlineData(15, 0, 0, 90, 0, 0)]
    [InlineData(12, 30, 30, 15.25, 183, 180)]
    [InlineData(23, 59, 59, 359.9917, 359.9, 354)]
    public void Angles_IncludeTheSmallerUnits(int h, int m, int s, double hour, double minute, double second)
    {
        var angles = ClockWriter.Angles(new TimeOnly(h, m, s));

        Assert.Equal(hour, angles.Hour, 3);
        Assert.Equal(minute, angles.Minute, 3);
        Assert.Equal(second, angles.Second, 3);
    }

    [Fact]
    public void Create_HandsAreSizedHourShortestSecondLongest()
    {
        var root = Create(Small);

        // Each blade starts at its tip, straight up from the centre: "M0 -length".
        double Length(string id) => -double.Parse(
            ((string)ById(root, id).Elements(Svg + "path").First().Attribute("d")!).Split('C')[0][3..],
            CultureInfo.InvariantCulture);

        var (hour, minute, second) = (Length("hour-hand"), Length("minute-hand"), Length("second-hand"));
        Assert.True(hour < minute && minute < second, $"hour {hour}, minute {minute}, second {second}");
    }

    [Fact]
    public void Create_HandsTurnAboutTheClockCentre()
    {
        var root = Create(Small);
        var clock = root.Elements(Svg + "g").Single(g => (string?)g.Attribute("class") == "clock");

        Assert.Equal("translate(150 100)", (string?)clock.Attribute("transform"));
        foreach (var id in new[] { "hour-hand", "minute-hand", "second-hand" })
        {
            Assert.Matches(Rotate(), (string)ById(root, id).Attribute("transform")!);
        }
    }

    [Fact]
    public void Create_FaceHasAQuarterAndARestLayer()
    {
        var root = Create(Small);
        var clips = root.Descendants(Svg + "clipPath").ToDictionary(c => (string)c.Attribute("id")!);

        var quarter = ById(root, "clock-quarter");
        var rest = ById(root, "clock-rest");
        Assert.NotEmpty(quarter.Elements());
        Assert.NotEmpty(rest.Elements());

        // The quarter is the small arc from IX up to XII; the rest is the large arc back round.
        Assert.Equal("url(#svgcreator-clock-300x200-quarter)", (string?)quarter.Attribute("clip-path"));
        Assert.Equal("url(#svgcreator-clock-300x200-rest)", (string?)rest.Attribute("clip-path"));
        Assert.Contains(" 0 0 1 ", (string)clips["svgcreator-clock-300x200-quarter"].Element(Svg + "path")!.Attribute("d")!);
        Assert.Contains(" 0 1 1 ", (string)clips["svgcreator-clock-300x200-rest"].Element(Svg + "path")!.Attribute("d")!);
    }

    [Fact]
    public void Create_HasTwelveRomanNumerals()
    {
        var numerals = Create(Small).Descendants(Svg + "text").Select(t => t.Value).ToList();

        Assert.Equal(["XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI"], numerals);
    }

    [Fact]
    public void Create_GlowCanBeLeftOut()
    {
        var root = Create(Small with { Glow = false });

        Assert.DoesNotContain(root.Descendants(), e => ((string?)e.Attribute("class"))?.StartsWith("clock-glow", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(root.Descendants(), e => (string?)e.Attribute("class") == "clock-haze");
    }

    [Fact]
    public void Create_RejectsAnInvalidColour() =>
        Assert.Throws<ArgumentException>(() => new ClockGenerator().Create(Small with { HandColor = "not a colour" }));
}
