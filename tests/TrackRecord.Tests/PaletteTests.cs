using TrackRecord.Rendering;
using TrackRecord.Settings;

namespace TrackRecord.Tests;

public sealed class PaletteTests
{
    public static TheoryData<byte, byte, byte> Covers =>
        new()
        {
            { 0, 0, 0 },
            { 255, 255, 255 },
            { 128, 128, 128 },
            { 255, 0, 0 },
            { 0, 255, 0 },
            { 0, 0, 255 },
            { 255, 255, 0 },
            { 255, 0, 255 },
            { 0, 255, 255 },
            { 250, 120, 20 },
            { 70, 90, 110 },
            { 20, 5, 40 },
        };

    [Theory]
    [MemberData(nameof(Covers))]
    public void TextIsReadableOnEveryCoverAndTheme(byte red, byte green, byte blue)
    {
        var cover = Fill((_, _) => (red, green, blue));
        foreach (var theme in Enum.GetValues<Theme>())
        {
            var palette = Palette.Create(theme, cover);

            Assert.True(Shade.Contrast(palette.Text, palette.Surface) >= 7, $"{theme} text");
            Assert.True(Shade.Contrast(palette.Accent, palette.Surface) >= 3, $"{theme} accent");

            // The next line is shown at 62%.
            var next = palette.Text.WithAlpha(palette.Strength(0.62f)).Over(palette.Surface);
            Assert.True(Shade.Contrast(next, palette.Surface) >= 4.5, $"{theme} next line {Shade.Contrast(next, palette.Surface):0.0}");
        }
    }

    [Fact]
    public void SurfaceTakesTheHueOfTheCover()
    {
        var blue = Palette.Create(Theme.Cover, Fill((_, _) => (60, 90, 130))).Surface;
        var red = Palette.Create(Theme.Cover, Fill((_, _) => (170, 50, 40))).Surface;

        Assert.True(blue.B > blue.R + 0.05, blue.ToString());
        Assert.True(red.R > red.B + 0.05, red.ToString());
    }

    [Fact]
    public void SmallColourfulSubjectBeatsLargeDullBackground()
    {
        var surface = Palette
            .Create(Theme.Cover, Fill((x, y) => x < 40 && y < 100 ? ((byte)220, (byte)40, (byte)40) : ((byte)90, (byte)92, (byte)96)))
            .Surface;

        Assert.True(surface.R > surface.B, surface.ToString());
    }

    [Fact]
    public void BlackAndWhitePhotoStaysNeutral()
    {
        var surface = Palette
            .Create(Theme.Cover, Fill((x, y) => x == 3 && y == 3 ? ((byte)255, (byte)0, (byte)0) : ((byte)x, (byte)x, (byte)x)))
            .Surface;

        Assert.True(Math.Abs(surface.R - surface.B) < 0.05, surface.ToString());
    }

    private static CoverImage Fill(Func<int, int, (byte R, byte G, byte B)> color)
    {
        const int side = 100;
        var pixels = new byte[side * side * 4];
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var (r, g, b) = color(x, y);
                var i = ((y * side) + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (b, g, r, 255);
            }
        }

        return new CoverImage(side, side, pixels);
    }
}
