using System.Text;
using System.Xml;
using static SvgCreator.Svg.SvgFormat;

namespace SvgCreator.Svg;

/// <summary>
/// Draws an analogue clock: a ring of Roman numerals and minute dots, an inner face in two layers
/// that can be hidden separately (the quarter from IX to XII, a ladder rim around a dark recess; and
/// the rest, rays, a worn plate and rim ticks), three ornate hands of different sizes and a light flare. Everything is drawn around the clock's
/// centre at (0, 0) inside a translated group, so each hand's <c>rotate(degrees)</c> turns it about
/// the centre. Sizes are fractions of the clock's radius and written with <see cref="SvgFormat.Number"/>.
/// </summary>
internal static class ClockWriter
{
    // The numeral ring's radius, as a fraction of the canvas's shorter side.
    private const double RadiusFraction = 0.4;

    // Dial: numerals and minute dots sit on the clock's radius (1).
    private const double NumeralSize = 0.085;
    private const double DotRadius = 0.009;
    private const string NumeralFont = "'Times New Roman', Georgia, serif";

    // Inner face, as fractions of the radius.
    private const double ClipRadius = 0.92;     // the layers' wedges reach past the face

    private static readonly string[] Numerals = ["XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI"];

    // The hands, pointing at XII before they're turned: the hour hand is short and broad, the minute
    // hand long and slimmer, the second hand longest, a needle with a long counterweight.
    private static readonly HandShape HourHand = new(Length: 0.50, Width: 0.085, Shaft: 0.035, Tail: 0.14, Ridge: 0.004);
    private static readonly HandShape MinuteHand = new(Length: 0.76, Width: 0.065, Shaft: 0.022, Tail: 0.16, Ridge: 0.004);
    private static readonly HandShape SecondHand = new(Length: 0.88, Width: 0.032, Shaft: 0.008, Tail: 0.24, Ridge: 0.002);

    /// <summary>The ids of the hand groups, for a page script to turn.</summary>
    public const string HourHandId = "hour-hand";

    /// <inheritdoc cref="HourHandId"/>
    public const string MinuteHandId = "minute-hand";

    /// <inheritdoc cref="HourHandId"/>
    public const string SecondHandId = "second-hand";

    /// <summary>The ids of the inner face's two layers.</summary>
    public const string QuarterLayerId = "clock-quarter";

    /// <inheritdoc cref="QuarterLayerId"/>
    public const string RestLayerId = "clock-rest";

    // Constant definitions share constant ids; the clips depend on the canvas size.
    private const string BevelId = "svgcreator-clock-bevel";
    private const string ShadowId = "svgcreator-clock-hand-shadow";
    private const string HazeId = "svgcreator-clock-haze";
    private const string StreakId = "svgcreator-clock-streak";
    private const string CoreId = "svgcreator-clock-core";
    private const string FalloffId = "svgcreator-clock-falloff";

    private sealed record HandShape(double Length, double Width, double Shaft, double Tail, double Ridge);

    /// <summary>The hands' angles in degrees clockwise from XII, each including the smaller units.</summary>
    public static (double Hour, double Minute, double Second) Angles(TimeOnly time)
    {
        var seconds = time.Second + (time.Millisecond / 1000.0);
        var minutes = time.Minute + (seconds / 60);
        var hours = (time.Hour % 12) + (minutes / 60);
        return (hours * 30, minutes * 6, seconds * 6);
    }

    public static string Write(ClockOptions options)
    {
        var (width, height) = (options.Width, options.Height);
        var r = RadiusFraction * Math.Min(width, height);
        var clip = $"svgcreator-clock-{Integer(width)}x{Integer(height)}";
        var angles = Angles(options.Time);

        return SvgWriter.WriteDocument(width, height, options.DialColor, SvgStyle.Clean, (xml, _) =>
        {
            WriteDefinitions(xml, r, clip);

            xml.WriteStartElement("rect", Namespace);
            xml.WriteAttributeString("class", "clock-background");
            xml.WriteAttributeString("width", Integer(width));
            xml.WriteAttributeString("height", Integer(height));
            xml.WriteAttributeString("fill", options.BackgroundColor);
            xml.WriteEndElement();

            xml.WriteStartElement("g", Namespace);
            xml.WriteAttributeString("class", "clock");
            xml.WriteAttributeString("transform", $"translate({Number(width / 2.0)} {Number(height / 2.0)})");

            if (options.Glow)
            {
                // A faint haze behind the face, so the flare seems to light the air around it.
                xml.WriteStartElement("ellipse", Namespace);
                xml.WriteAttributeString("class", "clock-haze");
                xml.WriteAttributeString("rx", Number(width * 0.45));
                xml.WriteAttributeString("ry", Number(r * 0.75));
                xml.WriteAttributeString("fill", $"url(#{HazeId})");
                xml.WriteEndElement();
            }

            WriteQuarterLayer(xml, $"{clip}-quarter", $"{clip}-light", options.FaceColor, r);
            WriteRestLayer(xml, $"{clip}-rest", $"{clip}-light", $"{clip}-grunge", options.FaceColor, r);
            WriteDial(xml, options.DialColor, r);

            xml.WriteStartElement("g", Namespace);
            xml.WriteAttributeString("class", "clock-hands");
            xml.WriteAttributeString("filter", $"url(#{ShadowId})");
            WriteHand(xml, HourHandId, "clock-hand clock-hand-hour", HourHand, angles.Hour, options.HandColor, r);
            WriteHand(xml, MinuteHandId, "clock-hand clock-hand-minute", MinuteHand, angles.Minute, options.HandColor, r);
            WriteHand(xml, SecondHandId, "clock-hand clock-hand-second", SecondHand, angles.Second, options.HandColor, r);
            WriteHub(xml, options.HandColor, r);
            xml.WriteEndElement();

            if (options.Glow)
            {
                WriteGlow(xml, width, r);
            }

            xml.WriteEndElement();
        });
    }

    private static void WriteDefinitions(XmlWriter xml, double r, string clip)
    {
        xml.WriteStartElement("defs", Namespace);

        // The two layers' wedges, from the centre: IX to XII clockwise, and XII round to IX.
        var c = Number(ClipRadius * r);
        WriteClip(xml, $"{clip}-quarter", $"M0 0L-{c} 0A{c} {c} 0 0 1 0 -{c}Z");
        WriteClip(xml, $"{clip}-rest", $"M0 0L0 -{c}A{c} {c} 0 1 1 -{c} 0Z");

        // Wear for the plate: fractal noise, about 45 cycles per radius, becomes the plate's alpha,
        // so the metal shows patchy and scratched.
        xml.WriteStartElement("filter", Namespace);
        xml.WriteAttributeString("id", $"{clip}-grunge");
        xml.WriteStartElement("feTurbulence", Namespace);
        xml.WriteAttributeString("type", "fractalNoise");
        xml.WriteAttributeString("baseFrequency", Number(45 / r));
        xml.WriteAttributeString("numOctaves", "3");
        xml.WriteAttributeString("seed", "2");
        xml.WriteAttributeString("result", "noise");
        xml.WriteEndElement();
        xml.WriteStartElement("feColorMatrix", Namespace);
        xml.WriteAttributeString("in", "noise");
        xml.WriteAttributeString("values", "0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  1.8 0 0 0 -0.2");
        xml.WriteAttributeString("result", "wear");
        xml.WriteEndElement();
        xml.WriteStartElement("feComposite", Namespace);
        xml.WriteAttributeString("in", "SourceGraphic");
        xml.WriteAttributeString("in2", "wear");
        xml.WriteAttributeString("operator", "in");
        xml.WriteEndElement();
        xml.WriteEndElement();

        // Shaded over a hand's own colour, across its width: dark on the left flank, a bright ridge
        // down the middle, lit on the right. It turns with the hand, so the light turns too.
        xml.WriteStartElement("linearGradient", Namespace);
        xml.WriteAttributeString("id", BevelId);
        WriteStop(xml, 0, "#000", 0.45);
        WriteStop(xml, 0.45, "#000", 0.05);
        WriteStop(xml, 0.5, "#fff", 0.55);
        WriteStop(xml, 0.7, "#fff", 0.15);
        WriteStop(xml, 1, "#000", 0.2);
        xml.WriteEndElement();

        xml.WriteStartElement("filter", Namespace);
        xml.WriteAttributeString("id", ShadowId);
        xml.WriteAttributeString("x", "-50%");
        xml.WriteAttributeString("y", "-50%");
        xml.WriteAttributeString("width", "200%");
        xml.WriteAttributeString("height", "200%");
        xml.WriteStartElement("feDropShadow", Namespace);
        xml.WriteAttributeString("dx", "0");
        xml.WriteAttributeString("dy", Number(0.008 * r));
        xml.WriteAttributeString("stdDeviation", Number(0.008 * r));
        xml.WriteAttributeString("flood-color", "#000");
        xml.WriteAttributeString("flood-opacity", "0.7");
        xml.WriteEndElement();
        xml.WriteEndElement();

        // Light from the centre: full near the flare, a third of it at the rim.
        WriteRadial(xml, FalloffId, [(0, "#fff", 1), (0.3, "#fff", 0.9), (0.7, "#fff", 0.55), (1, "#fff", 0.3)]);
        xml.WriteStartElement("mask", Namespace);
        xml.WriteAttributeString("id", $"{clip}-light");
        xml.WriteStartElement("circle", Namespace);
        xml.WriteAttributeString("r", Number(ClipRadius * r));
        xml.WriteAttributeString("fill", $"url(#{FalloffId})");
        xml.WriteEndElement();
        xml.WriteEndElement();

        WriteRadial(xml, HazeId, [(0, "#2c4372", 0.45), (0.5, "#16223d", 0.2), (1, "#000", 0)]);
        WriteRadial(xml, StreakId, [(0, "#fff", 0.95), (0.08, "#dbe6ff", 0.7), (0.35, "#7d9ad8", 0.25), (1, "#3a5aa0", 0)]);
        WriteRadial(xml, CoreId, [(0, "#fff", 1), (0.12, "#f2f6ff", 0.85), (0.35, "#a9c0f0", 0.3), (1, "#5d7cc4", 0)]);

        xml.WriteEndElement();
    }

    private static void WriteClip(XmlWriter xml, string id, string data)
    {
        xml.WriteStartElement("clipPath", Namespace);
        xml.WriteAttributeString("id", id);
        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("d", data);
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteRadial(XmlWriter xml, string id, (double Offset, string Color, double Opacity)[] stops)
    {
        xml.WriteStartElement("radialGradient", Namespace);
        xml.WriteAttributeString("id", id);
        foreach (var (offset, color, opacity) in stops)
        {
            WriteStop(xml, offset, color, opacity);
        }

        xml.WriteEndElement();
    }

    private static void WriteStop(XmlWriter xml, double offset, string color, double opacity)
    {
        xml.WriteStartElement("stop", Namespace);
        xml.WriteAttributeString("offset", Number(offset));
        xml.WriteAttributeString("stop-color", color);
        xml.WriteAttributeString("stop-opacity", Number(opacity));
        xml.WriteEndElement();
    }

    // The quarter, IX to XII: a deep ladder rim of two rows of windows inside a thin outer rail,
    // around a dark recess braced by three struts. It is clipped to its wedge, so it ends cleanly at
    // IX and XII.
    private static void WriteQuarterLayer(XmlWriter xml, string clipId, string maskId, string color, double r)
    {
        StartLayer(xml, QuarterLayerId, clipId, maskId);

        WriteSector(xml, "clock-recess", 0, 0.6 * r, 270, 360, "#000", 0.35);
        var rings = new StringBuilder();
        AppendArc(rings, 0.45 * r, 270, 360);
        AppendArc(rings, 0.3 * r, 270, 360);
        WriteStrokedPath(xml, "clock-recess-rings", rings.ToString(), color, 0.004 * r, 0.35);

        var struts = new StringBuilder();
        foreach (var a in new[] { 288.0, 315.0, 342.0 })
        {
            AppendTaperedBar(struts, 0.12 * r, 0.6 * r, a, 1.5, 3.2);
        }

        WriteFilledPath(xml, "clock-struts", struts.ToString(), color, 0.55);

        WriteLadder(xml, 270, 360, color, r);
        WriteArcBand(xml, "clock-outer-rail", 0.875 * r, 0.893 * r, 270, 360, color, 0.6, r);

        xml.WriteEndElement();
    }

    // The rest, XII round to IX: a fan of rays toward II, a worn plate across the lower half, an arc
    // of rim ticks from II round to VIII, and the ladder rim carried on past VIII up to IX. It is
    // clipped to its wedge, so the two layers meet cleanly.
    private static void WriteRestLayer(XmlWriter xml, string clipId, string maskId, string grungeId, string color, double r)
    {
        StartLayer(xml, RestLayerId, clipId, maskId);

        WriteSector(xml, "clock-recess", 0, 0.3 * r, 0, 270, "#000", 0.3);

        // The worn plate: grey metal eaten by noise, with a groove and two seams.
        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("class", "clock-plate");
        xml.WriteAttributeString("filter", $"url(#{grungeId})");
        WriteArcBand(xml, "clock-plate-metal", 0.3 * r, 0.74 * r, 100, 235, color, 0.5, r);
        var grooves = new StringBuilder();
        AppendArc(grooves, 0.52 * r, 100, 235);
        AppendMove(grooves, Polar(0.3 * r, 145));
        AppendLine(grooves, Polar(0.74 * r, 145));
        AppendMove(grooves, Polar(0.3 * r, 190));
        AppendLine(grooves, Polar(0.74 * r, 190));
        WriteStrokedPath(xml, "clock-plate-grooves", grooves.ToString(), "#000", 0.008 * r, 0.5);
        xml.WriteEndElement();

        // Rim ticks on a thin rail, longer every 30°.
        WriteArcBand(xml, "clock-tick-rail", 0.86 * r, 0.872 * r, 60, 235, color, 0.6, r);
        StringBuilder ticks = new(), majors = new();
        for (var a = 60; a <= 234; a += 6)
        {
            var major = a % 30 == 0;
            var sb = major ? majors : ticks;
            AppendMove(sb, Polar((major ? 0.76 : 0.8) * r, a));
            AppendLine(sb, Polar((major ? 0.9 : 0.86) * r, a));
        }

        WriteStrokedPath(xml, "clock-ticks", ticks.ToString(), color, 0.006 * r, 0.6);
        WriteStrokedPath(xml, "clock-ticks-major", majors.ToString(), color, 0.014 * r, 0.85);

        WriteLadder(xml, 235, 270, color, r);

        // A fan of rays of uneven length, toward II.
        double[] lengths = [0.18, 0.1, 0.24, 0.14, 0.2, 0.08, 0.22];
        var rays = new StringBuilder();
        var i = 0;
        for (var a = 12.0; a <= 58; a += 2.5, i++)
        {
            AppendMove(rays, Polar(0.5 * r, a));
            AppendLine(rays, Polar((0.5 + lengths[i % lengths.Length]) * r, a));
        }

        AppendArc(rays, 0.48 * r, 8, 62);
        WriteStrokedPath(xml, "clock-rays", rays.ToString(), color, 0.007 * r, 0.6);


        xml.WriteEndElement();
    }

    private static void StartLayer(XmlWriter xml, string id, string clipId, string maskId)
    {
        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("id", id);
        xml.WriteAttributeString("class", $"clock-face {id}");
        xml.WriteAttributeString("clip-path", $"url(#{clipId})");

        xml.WriteAttributeString("mask", $"url(#{maskId})");
    }

    // The ladder rim between two angles: a metal band with two rows of dark windows, a cell every 12°.
    private static void WriteLadder(XmlWriter xml, double from, double to, string color, double r)
    {
        const double Pitch = 12;
        WriteArcBand(xml, "clock-ladder", 0.62 * r, 0.855 * r, from, to, color, 0.62, r);

        var windows = new StringBuilder();
        for (var a = from; a < to - 1; a += Pitch)
        {
            var end = Math.Min(a + Pitch, to);
            AppendSector(windows, 0.64 * r, 0.725 * r, a + 1.6, end - 1.6);
            AppendSector(windows, 0.745 * r, 0.835 * r, a + 1.6, end - 1.6);
        }

        WriteFilledPath(xml, "clock-ladder-windows", windows.ToString(), "#000", 0.6);
    }

    // A ring segment with a lit outer edge and a shadowed inner edge, so it looks raised.
    private static void WriteArcBand(XmlWriter xml, string className, double inner, double outer, double from, double to, string color, double opacity, double r)
    {
        WriteSector(xml, className, inner, outer, from, to, color, opacity);
        var light = new StringBuilder();
        AppendArc(light, outer, from, to);
        WriteStrokedPath(xml, $"{className}-light", light.ToString(), "#fff", 0.003 * r, 0.4);
        if (inner > 0)
        {
            var dark = new StringBuilder();
            AppendArc(dark, inner, from, to);
            WriteStrokedPath(xml, $"{className}-dark", dark.ToString(), "#000", 0.004 * r, 0.6);
        }
    }

    private static void WriteSector(XmlWriter xml, string className, double inner, double outer, double from, double to, string color, double opacity)
    {
        var sb = new StringBuilder();
        AppendSector(sb, inner, outer, from, to);
        WriteFilledPath(xml, className, sb.ToString(), color, opacity);
    }

    // A radial bar from one radius to another, widening outward (widths in degrees).
    private static void AppendTaperedBar(StringBuilder sb, double inner, double outer, double angle, double innerWidth, double outerWidth)
    {
        AppendMove(sb, Polar(inner, angle - (innerWidth / 2)));
        AppendLine(sb, Polar(outer, angle - (outerWidth / 2)));
        AppendLine(sb, Polar(outer, angle + (outerWidth / 2)));
        AppendLine(sb, Polar(inner, angle + (innerWidth / 2)));
        sb.Append('Z');
    }

    // An arc clockwise from one angle to another.
    private static void AppendArc(StringBuilder sb, double radius, double from, double to)
    {
        AppendMove(sb, Polar(radius, from));
        var (x, y) = Polar(radius, to);
        sb.Append('A').Append(Number(radius)).Append(' ').Append(Number(radius))
            .Append(to - from > 180 ? " 0 1 1 " : " 0 0 1 ").Append(Number(x)).Append(' ').Append(Number(y));
    }

    private static void AppendDot(StringBuilder sb, (double X, double Y) centre, double radius) =>
        sb.Append('M').Append(Number(centre.X - radius)).Append(' ').Append(Number(centre.Y))
            .Append('a').Append(Number(radius)).Append(' ').Append(Number(radius)).Append(" 0 1 0 ").Append(Number(2 * radius)).Append(" 0")
            .Append('a').Append(Number(radius)).Append(' ').Append(Number(radius)).Append(" 0 1 0 ").Append(Number(-2 * radius)).Append(" 0");

    // Minute dots between the numerals, and the numerals, each turned so its top faces outward.
    private static void WriteDial(XmlWriter xml, string color, double r)
    {
        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("class", "clock-dial");
        xml.WriteAttributeString("fill", color);

        var dot = DotRadius * r;
        var dots = new StringBuilder();
        for (var i = 0; i < 60; i++)
        {
            if (i % 5 == 0)
            {
                continue;
            }

            AppendDot(dots, Polar(r, i * 6.0), dot);
        }

        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("class", "clock-dots");
        xml.WriteAttributeString("d", dots.ToString());
        xml.WriteEndElement();

        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("class", "clock-numerals");
        xml.WriteAttributeString("font-family", NumeralFont);
        xml.WriteAttributeString("font-size", Number(NumeralSize * r));
        xml.WriteAttributeString("text-anchor", "middle");
        xml.WriteAttributeString("dominant-baseline", "central");
        for (var i = 0; i < 12; i++)
        {
            xml.WriteStartElement("text", Namespace);
            if (i != 0)
            {
                xml.WriteAttributeString("transform", $"rotate({Integer(i * 30)})");
            }

            xml.WriteAttributeString("y", Number(-r));
            xml.WriteString(Numerals[i]);
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    // A hand is a group turned about the centre; inside it the blade points at XII. The blade is
    // filled with the hand's colour, then shaded with the bevel and given a bright ridge.
    private static void WriteHand(XmlWriter xml, string id, string className, HandShape shape, double angle, string color, double r)
    {
        var blade = Blade(shape, r);

        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("id", id);
        xml.WriteAttributeString("class", className);
        xml.WriteAttributeString("transform", $"rotate({Number(angle)})");

        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("d", blade);
        xml.WriteAttributeString("fill", color);
        xml.WriteAttributeString("stroke", "#000");
        xml.WriteAttributeString("stroke-opacity", "0.35");
        xml.WriteAttributeString("stroke-width", Number(0.003 * r));
        xml.WriteAttributeString("stroke-linejoin", "round");
        xml.WriteEndElement();

        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("d", blade);
        xml.WriteAttributeString("fill", $"url(#{BevelId})");
        xml.WriteEndElement();

        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("d", $"M0 {Number(-0.96 * shape.Length * r)}L0 {Number(0.6 * shape.Tail * r)}");
        xml.WriteAttributeString("stroke", "#fff");
        xml.WriteAttributeString("stroke-opacity", "0.45");
        xml.WriteAttributeString("stroke-width", Number(shape.Ridge * r));
        xml.WriteEndElement();

        xml.WriteEndElement();
    }

    /// <summary>
    /// A spear-like blade pointing up: concave flanks swell from the tip to swept-back barbs, step in
    /// to a narrow neck, and a tapering shaft runs through the centre to a diamond counterweight.
    /// </summary>
    private static string Blade(HandShape shape, double r)
    {
        var (l, w, s, t) = (shape.Length * r, shape.Width * r, shape.Shaft * r, shape.Tail * r);
        var neck = Math.Max(s, 0.28 * w);
        var sb = new StringBuilder();

        void Point(double x, double y) => sb.Append(Number(x)).Append(' ').Append(Number(y));
        void Curve((double X, double Y) c1, (double X, double Y) c2, (double X, double Y) end)
        {
            sb.Append('C');
            Point(c1.X, c1.Y);
            sb.Append(' ');
            Point(c2.X, c2.Y);
            sb.Append(' ');
            Point(end.X, end.Y);
        }

        void Line(double x, double y)
        {
            sb.Append('L');
            Point(x, y);
        }

        sb.Append('M');
        Point(0, -l);
        Curve((0.25 * w, -0.93 * l), (0.85 * w, -0.84 * l), (w, -0.66 * l));
        Line(neck, -0.74 * l);
        Curve((0.6 * neck, -0.5 * l), (1.4 * s, -0.2 * l), (s, 0));
        Line(2.2 * s, 0.5 * t);
        Line(0, t);
        Line(-2.2 * s, 0.5 * t);
        Line(-s, 0);
        Curve((-1.4 * s, -0.2 * l), (-0.6 * neck, -0.5 * l), (-neck, -0.74 * l));
        Line(-w, -0.66 * l);
        Curve((-0.85 * w, -0.84 * l), (-0.25 * w, -0.93 * l), (0, -l));
        sb.Append('Z');
        return sb.ToString();
    }

    // The cap over the hands' pivot: it doesn't turn, so it's outside the hand groups.
    private static void WriteHub(XmlWriter xml, string color, double r)
    {
        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("class", "clock-hub");
        WriteCircle(xml, 0.045 * r, fill: color, stroke: "#000", strokeWidth: 0.003 * r, strokeOpacity: 0.4);
        WriteCircle(xml, 0.045 * r, fill: $"url(#{BevelId})");
        WriteCircle(xml, 0.016 * r, fill: "#1d2127");
        xml.WriteEndElement();
    }

    // The flare: a thin horizontal streak across the canvas and a bright core, added with screen
    // blending so they only lighten. They're one group, so removing it removes the flare.
    private static void WriteGlow(XmlWriter xml, int width, double r)
    {
        xml.WriteStartElement("g", Namespace);
        xml.WriteAttributeString("class", "clock-glow");
        xml.WriteAttributeString("style", "mix-blend-mode:screen;pointer-events:none");

        xml.WriteStartElement("ellipse", Namespace);
        xml.WriteAttributeString("rx", Number(width * 0.5));
        xml.WriteAttributeString("ry", Number(0.06 * r));
        xml.WriteAttributeString("fill", $"url(#{StreakId})");
        xml.WriteEndElement();

        xml.WriteStartElement("circle", Namespace);
        xml.WriteAttributeString("r", Number(0.3 * r));
        xml.WriteAttributeString("fill", $"url(#{CoreId})");
        xml.WriteAttributeString("opacity", "0.85");
        xml.WriteEndElement();

        xml.WriteEndElement();
    }

    private static void WriteCircle(
        XmlWriter xml, double radius, string? fill = null, double fillOpacity = 1,
        string? stroke = null, double strokeWidth = 0, double strokeOpacity = 1)
    {
        xml.WriteStartElement("circle", Namespace);
        xml.WriteAttributeString("r", Number(radius));
        xml.WriteAttributeString("fill", fill ?? "none");
        if (fill is not null && fillOpacity < 1)
        {
            xml.WriteAttributeString("fill-opacity", Number(fillOpacity));
        }

        if (stroke is not null)
        {
            xml.WriteAttributeString("stroke", stroke);
            xml.WriteAttributeString("stroke-width", Number(strokeWidth));
            if (strokeOpacity < 1)
            {
                xml.WriteAttributeString("stroke-opacity", Number(strokeOpacity));
            }
        }

        xml.WriteEndElement();
    }

    private static void WriteStrokedPath(XmlWriter xml, string className, string data, string color, double strokeWidth, double opacity)
    {
        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("class", className);
        xml.WriteAttributeString("d", data);
        xml.WriteAttributeString("fill", "none");
        xml.WriteAttributeString("stroke", color);
        xml.WriteAttributeString("stroke-width", Number(strokeWidth));
        xml.WriteAttributeString("stroke-opacity", Number(opacity));
        xml.WriteEndElement();
    }

    private static void WriteFilledPath(XmlWriter xml, string className, string data, string color, double opacity)
    {
        xml.WriteStartElement("path", Namespace);
        xml.WriteAttributeString("class", className);
        xml.WriteAttributeString("d", data);
        xml.WriteAttributeString("fill", color);
        xml.WriteAttributeString("fill-opacity", Number(opacity));
        xml.WriteEndElement();
    }

    // A point at an angle in degrees clockwise from XII (SVG's y points down).
    internal static (double X, double Y) Polar(double radius, double degrees)
    {
        var a = degrees * Math.PI / 180;
        return (radius * Math.Sin(a), -radius * Math.Cos(a));
    }

    private static void AppendMove(StringBuilder sb, (double X, double Y) p) =>
        sb.Append('M').Append(Number(p.X)).Append(' ').Append(Number(p.Y));

    private static void AppendLine(StringBuilder sb, (double X, double Y) p) =>
        sb.Append('L').Append(Number(p.X)).Append(' ').Append(Number(p.Y));

    // A ring segment between two radii and two angles (clockwise from XII); an inner radius of 0
    // makes it a pie slice.
    private static void AppendSector(StringBuilder sb, double inner, double outer, double from, double to)
    {
        var large = to - from > 180 ? " 0 1 " : " 0 0 ";
        AppendMove(sb, Polar(outer, from));
        var (x1, y1) = Polar(outer, to);
        sb.Append('A').Append(Number(outer)).Append(' ').Append(Number(outer)).Append(large).Append("1 ").Append(Number(x1)).Append(' ').Append(Number(y1));
        if (inner <= 0)
        {
            sb.Append("L0 0Z");
            return;
        }

        AppendLine(sb, Polar(inner, to));
        var (x2, y2) = Polar(inner, from);
        sb.Append('A').Append(Number(inner)).Append(' ').Append(Number(inner)).Append(large).Append("0 ").Append(Number(x2)).Append(' ').Append(Number(y2));
        sb.Append('Z');
    }
}
