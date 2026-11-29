using SvgCreator.Imaging;

namespace SvgCreator.Tests;

public class ColorQuantizerTests
{
    private static RgbImage Image(int width, int height, Func<int, int, (byte R, byte G, byte B)> color)
    {
        var pixels = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = color(x, y);
                var p = ((y * width) + x) * 3;
                (pixels[p], pixels[p + 1], pixels[p + 2]) = (r, g, b);
            }
        }

        return new RgbImage(width, height, pixels);
    }

    [Fact]
    public void Quantize_TwoColourImage_KeepsBothColoursExactly()
    {
        var rgb = Image(10, 10, (x, _) => x < 5 ? ((byte)200, (byte)30, (byte)30) : ((byte)20, (byte)40, (byte)220));

        var q = ColorQuantizer.Quantize(rgb, colors: 8, minRegionArea: 0);

        Assert.Equal(2, q.Palette.Length);
        Assert.Contains(((byte)200, (byte)30, (byte)30), q.Palette);
        Assert.Contains(((byte)20, (byte)40, (byte)220), q.Palette);
        Assert.NotEqual(q.Indices[0], q.Indices[9]);
    }

    [Fact]
    public void Quantize_SpeckSmallerThanMinArea_MergesIntoSurroundingColour()
    {
        // A lone green pixel inside a white field.
        var rgb = Image(9, 9, (x, y) => x == 4 && y == 4 ? ((byte)0, (byte)200, (byte)0) : ((byte)255, (byte)255, (byte)255));

        var q = ColorQuantizer.Quantize(rgb, colors: 4, minRegionArea: 2);

        var only = Assert.Single(q.Palette);
        Assert.Equal(((byte)255, (byte)255, (byte)255), only);
        Assert.All(q.Indices, i => Assert.Equal(0, i));
    }

    [Fact]
    public void MergeSmallRegions_ReassignsToColourWithLongestSharedBorder()
    {
        // The single 1 touches colour 0 on three sides and colour 2 on one.
        int[] indices =
        [
            0, 0, 0,
            0, 1, 2,
            0, 0, 2,
        ];

        ColorQuantizer.MergeSmallRegions(indices, 3, 3, minArea: 2);

        Assert.Equal(0, indices[4]);
    }
}
