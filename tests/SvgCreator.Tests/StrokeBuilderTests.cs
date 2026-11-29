using System.Xml.Linq;
using SkiaSharp;
using SvgCreator.Fitting;
using SvgCreator.Imaging;

namespace SvgCreator.Tests;

public class StrokeBuilderTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static BinaryImage Draw(int width, int height, Action<SKCanvas, SKPaint> draw)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Black, IsAntialias = false })
        {
            canvas.Clear(SKColors.White);
            draw(canvas, paint);
        }

        var pixels = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[(y * width) + x] = bitmap.GetPixel(x, y).Red < 128 ? (byte)1 : (byte)0;
            }
        }

        return new BinaryImage(width, height, pixels);
    }

    [Fact]
    public void Build_ThickBar_GivesOneStraightStrokeOfTheBarsWidth()
    {
        var ink = Draw(60, 20, (c, p) => c.DrawRect(new SKRect(5, 8, 55, 13), p)); // 50×5

        var stroke = Assert.Single(StrokeBuilder.Build(ink, tolerance: 1));

        Assert.False(stroke.Closed);
        Assert.InRange(stroke.Width, 4, 6);
        Assert.All(stroke.Segments, s => Assert.InRange(s.P0.Y, 9.5, 11.5));
        var start = stroke.Segments[0].P0.X;
        var end = stroke.Segments[^1].P3.X;
        Assert.InRange(Math.Abs(end - start), 40, 50); // the skeleton stops short; round caps restore the ends
    }

    [Fact]
    public void Build_Ring_GivesOneClosedStroke()
    {
        var ink = Draw(60, 60, (c, p) =>
        {
            p.Style = SKPaintStyle.Stroke;
            p.StrokeWidth = 4;
            c.DrawCircle(30, 30, 20, p);
        });

        var stroke = Assert.Single(StrokeBuilder.Build(ink, tolerance: 1));

        Assert.True(stroke.Closed);
        Assert.InRange(stroke.Width, 3, 5.5);
        Assert.All(stroke.Segments, s => Assert.InRange(Math.Sqrt(Math.Pow(s.P0.X - 30, 2) + Math.Pow(s.P0.Y - 30, 2)), 18, 22));
    }

    [Fact]
    public void Build_Cross_JoinsOppositeArmsIntoTwoCrossingStrokes()
    {
        var ink = Draw(41, 41, (c, p) =>
        {
            c.DrawRect(new SKRect(5, 19, 36, 22), p);
            c.DrawRect(new SKRect(19, 5, 22, 36), p);
        });

        var strokes = StrokeBuilder.Build(ink, tolerance: 1);

        Assert.Equal(2, strokes.Count);
        Assert.All(strokes, s => Assert.False(s.Closed));

        // One runs left to right, the other top to bottom, each across the whole cross.
        static double Span(StrokePath s, Func<PointD, double> axis) => Math.Abs(axis(s.Segments[^1].P3) - axis(s.Segments[0].P0));
        Assert.Contains(strokes, s => Span(s, p => p.X) > 25);
        Assert.Contains(strokes, s => Span(s, p => p.Y) > 25);
    }

    [Fact]
    public void Build_TJunction_JoinsTheStraightBarAndLeavesTheStem()
    {
        var ink = Draw(41, 41, (c, p) =>
        {
            c.DrawRect(new SKRect(5, 10, 36, 13), p);  // bar
            c.DrawRect(new SKRect(19, 10, 22, 36), p); // stem hanging from it
        });

        var strokes = StrokeBuilder.Build(ink, tolerance: 1);

        Assert.Equal(2, strokes.Count);
    }

    [Fact]
    public void Build_LShape_IsOneStroke()
    {
        // A corner with no third arm is not a junction, so the skeleton never splits it.
        var ink = Draw(41, 41, (c, p) =>
        {
            c.DrawRect(new SKRect(19, 5, 22, 22), p);  // up
            c.DrawRect(new SKRect(19, 19, 36, 22), p); // right
        });

        Assert.Single(StrokeBuilder.Build(ink, tolerance: 1));
    }

    [Fact]
    public void Convert_CenterlineCompact_WritesOnePathPerRoundedWidth()
    {
        using var bitmap = new SKBitmap(60, 40);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Black, IsAntialias = false })
        {
            canvas.Clear(SKColors.White);
            canvas.DrawRect(new SKRect(5, 5, 55, 8), paint);   // 3 px
            canvas.DrawRect(new SKRect(5, 15, 55, 18), paint); // 3 px
            canvas.DrawRect(new SKRect(5, 25, 55, 32), paint); // 7 px
        }

        using var png = new MemoryStream();
        bitmap.Encode(png, SKEncodedImageFormat.Png, 100);
        png.Position = 0;

        var svg = new SvgConverter().Convert(png, new SvgConversionOptions { Mode = ExtractionMode.Threshold, Centerline = true, Compact = true });

        var ink = Assert.Single(XDocument.Parse(svg).Descendants(Svg + "g"), g => (string?)g.Attribute("id") == "ink");
        var paths = ink.Elements(Svg + "path").ToList();
        Assert.Equal(2, paths.Count);
        Assert.All(paths, p => Assert.Null(p.Attribute("id")));
        Assert.Equal(2, ((string)paths.Single(p => (string?)p.Attribute("stroke-width") == "3").Attribute("d")!).Count(c => c == 'M'));
    }

    [Fact]
    public void Convert_Centerline_WritesUnfilledStrokePathsWithIds()
    {
        using var bitmap = new SKBitmap(60, 20);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Black, IsAntialias = false })
        {
            canvas.Clear(SKColors.White);
            canvas.DrawRect(new SKRect(5, 8, 55, 13), paint);
        }

        using var png = new MemoryStream();
        bitmap.Encode(png, SKEncodedImageFormat.Png, 100);
        png.Position = 0;

        var svg = new SvgConverter().Convert(png, new SvgConversionOptions { Mode = ExtractionMode.Threshold, Centerline = true, FillColor = "navy" });

        var ink = Assert.Single(XDocument.Parse(svg).Descendants(Svg + "g"), g => (string?)g.Attribute("id") == "ink");
        Assert.Equal("navy", (string?)ink.Attribute("stroke"));
        Assert.Equal("round", (string?)ink.Attribute("stroke-linecap"));
        var path = Assert.Single(ink.Elements(Svg + "path"));
        Assert.Equal("ink-001", (string?)path.Attribute("id"));
        Assert.Equal("none", (string?)path.Attribute("fill"));
        Assert.DoesNotContain("Z", (string)path.Attribute("d")!, StringComparison.Ordinal);
    }
}
