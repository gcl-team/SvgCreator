using System.Xml.Linq;
using SkiaSharp;

namespace SvgCreator.Tests;

public class RegionTracerTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    // A white canvas with a black square outline 4 px thick; the inside is filled with `inside`.
    // With a gap, the outline is broken at the top so the inside leaks into the outside.
    private static MemoryStream OutlinedSquare(SKColor inside, bool gap = false, SKColor? spot = null)
    {
        using var bitmap = new SKBitmap(60, 60);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { IsAntialias = false })
        {
            canvas.Clear(SKColors.White);
            paint.Color = inside;
            canvas.DrawRect(new SKRect(10, 10, 50, 50), paint);
            if (spot is { } s)
            {
                paint.Color = s;
                canvas.DrawRect(new SKRect(20, 20, 30, 30), paint);
            }

            paint.Color = SKColors.Black;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 4;
            canvas.DrawRect(new SKRect(10, 10, 50, 50), paint);
            if (gap)
            {
                paint.Color = inside;
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawRect(new SKRect(25, 6, 35, 14), paint);
            }
        }

        var png = new MemoryStream();
        bitmap.Encode(png, SKEncodedImageFormat.Png, 100);
        png.Position = 0;
        return png;
    }

    private static List<XElement> Layers(MemoryStream png, SvgConversionOptions options) =>
        XDocument.Parse(new SvgConverter().Convert(png, options with { Mode = ExtractionMode.Regions }))
            .Descendants(Svg + "g")
            .Where(g => g.Attribute("id") is not null)
            .ToList();

    [Fact]
    public void Regions_EnclosedArea_BecomesItsOwnRegionInItsColour_UnderTheInk()
    {
        using var png = OutlinedSquare(new SKColor(200, 40, 40));

        var layers = Layers(png, new SvgConversionOptions());

        Assert.Equal(["region-001", "region-002", "ink"], layers.Select(g => (string)g.Attribute("id")!));
        Assert.Equal("#ffffff", (string?)layers[0].Attribute("fill")); // outside: the largest region
        Assert.Equal("#c82828", (string?)layers[1].Attribute("fill")); // inside, measured away from the line
        Assert.Equal("#000000", (string?)layers[2].Attribute("fill"));
    }

    [Fact]
    public void Regions_GapInOutline_MergesInsideAndOutside()
    {
        using var png = OutlinedSquare(SKColors.White, gap: true);

        var layers = Layers(png, new SvgConversionOptions());

        Assert.Equal(["region-001", "ink"], layers.Select(g => (string)g.Attribute("id")!));
    }

    [Fact]
    public void Regions_DropBackground_LeavesOutBackdropRegion()
    {
        using var png = OutlinedSquare(new SKColor(200, 40, 40));

        var layers = Layers(png, new SvgConversionOptions { DropBackground = true });

        Assert.Equal(["#c82828", "#000000"], layers.Select(g => (string)g.Attribute("fill")!));
    }

    [Fact]
    public void Regions_UnoutlinedSpot_SplitsOnlyWithSplitColors()
    {
        var red = new SKColor(200, 40, 40);
        // About the same luma as the red (≈ 88), so no drawn-line edge separates them; only hue does.
        var green = new SKColor(40, 120, 60);

        using (var png = OutlinedSquare(red, spot: green))
        {
            // Without splitting (and without colour-edge lines, which can outline such a spot on
            // their own), the spot is part of the inside region.
            Assert.Equal(3, Layers(png, new SvgConversionOptions { ColorContrast = 0 }).Count);
        }

        using (var png = OutlinedSquare(red, spot: green))
        {
            var layers = Layers(png, new SvgConversionOptions { SplitColors = true, Colors = 4 });

            Assert.Equal(["#ffffff", "#c82828", "#28783c", "#000000"], layers.Select(g => (string)g.Attribute("fill")!));
        }
    }

    [Fact]
    public void MergeSlivers_ThinStripJoinsTheSolidRegionBesideIt()
    {
        // Region 1 is a solid 6×6 block; region 2 is a 1-px strip down its right side.
        const int width = 7, height = 6;
        var labels = new int[width * height];
        for (var i = 0; i < labels.Length; i++)
        {
            labels[i] = i % width < 6 ? 1 : 2;
        }

        var ink = new byte[width * height];
        var regions = RegionTracer.MergeSlivers(labels, ink, width, height, count: 2);

        Assert.Equal(36 + 6, Assert.Single(regions).Area);
        Assert.All(labels, l => Assert.Equal(1, l));
        Assert.All(ink, i => Assert.Equal(0, i));
    }

    [Fact]
    public void MergeSlivers_StripTouchingOnlyInk_BecomesInk()
    {
        // A 1-px strip (region 1) between two ink columns.
        const int width = 3, height = 5;
        var labels = new int[width * height];
        var ink = new byte[width * height];
        for (var i = 0; i < labels.Length; i++)
        {
            if (i % width == 1)
            {
                labels[i] = 1;
            }
            else
            {
                ink[i] = 1;
            }
        }

        var regions = RegionTracer.MergeSlivers(labels, ink, width, height, count: 1);

        Assert.Empty(regions);
        Assert.All(ink, i => Assert.Equal(1, i));
    }
}
