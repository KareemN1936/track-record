using System.Numerics;
using TrackRecord.Interface;
using TrackRecord.Placement;
using TrackRecord.Rendering;

namespace TrackRecord.Tests;

public sealed class PlacingTests
{
    private static readonly PixelBox Work = new(0, 0, 1366, 720);

    [Theory]
    [InlineData(1f)]
    [InlineData(1.25f)]
    [InlineData(2f)]
    public void SavedPlaceComesBackExactly(float scale)
    {
        var monitor = new MonitorArea("M", new PixelBox(-1920, 0, 1920, 1080), new PixelBox(-1920, 0, 1920, 1040));
        var box = new PixelBox(-1500, 300, (int)(400 * scale), (int)(150 * scale));

        Assert.Equal(box, Placing.ToPixels(Placing.FromPixels(box, monitor, scale), monitor.Work, scale));
    }

    [Fact]
    public void EdgePlaceStaysAtTheEdgeOnASmallerScreen()
    {
        var big = new MonitorArea("M", new PixelBox(0, 0, 3840, 2160), new PixelBox(0, 0, 3840, 2100));
        var place = Placing.FromPixels(new PixelBox(3040, 1800, 800, 300), big, 2);
        var small = Placing.ToPixels(place, Work, 1);

        Assert.Equal((Work.Right, Work.Bottom), (small.Right, small.Bottom));
        Assert.Equal((400, 150), (small.Width, small.Height));
    }

    [Fact]
    public void WindowLargerThanTheScreenIsMadeToFit()
    {
        var box = Placing.ToPixels(new("M", 0.5, 0.5, 1200, 900), Work, 2);

        Assert.Equal(Work, box);
    }

    /// <summary>The options must not cover the overlay, not even after they gave it another shape.</summary>
    [Theory]
    [InlineData(1f, 1366, 728)]
    [InlineData(1f, 1920, 1040)]
    [InlineData(1.5f, 2560, 1392)]
    public void ThePanelStaysClearOfEveryShape(float scale, int screenWidth, int screenHeight)
    {
        var work = new PixelBox(0, 0, screenWidth, screenHeight);
        var (width, height) = ((int)(568 * scale), (int)(396 * scale));
        foreach (var x in new[] { 0.0, 0.02, 0.92, 1 })
        {
            foreach (var y in new[] { 0.0, 0.06, 0.3, 0.7, 1 })
            {
                PixelBox[] shapes =
                [
                    .. Enum.GetValues<Shape>()
                        .Select(shape =>
                        {
                            var size = OverlayLayout.PresetSize(shape);
                            return Placing.ToPixels(new("M", x, y, size.Width, size.Height), work, scale);
                        }),
                ];
                foreach (var overlay in shapes)
                {
                    var panel = Placing.Beside(overlay, shapes, work, width, height, (int)(12 * scale));

                    Assert.All(shapes, shape => Assert.Equal(0, panel.OverlapWith(shape)));
                    Assert.Equal(1, panel.OverlapWith(work), 6);
                }
            }
        }
    }

    [Fact]
    public void WithoutRoomThePanelCoversAsLittleAsItCan()
    {
        var overlay = new PixelBox(323, 204, 720, 320);
        var panel = Placing.Beside(overlay, [], Work, 568, 396, 12);

        Assert.Equal(1, panel.OverlapWith(Work), 6);
        Assert.InRange(panel.OverlapWith(overlay), 0, 0.5);
    }

    [Theory]
    [InlineData(-300, 100, 0, 100)]
    [InlineData(1200, 600, 798, 324)]
    [InlineData(200, 50, 200, 50)]
    public void APanelLeftHalfOffTheScreenComesBackWhole(int x, int y, int expectedX, int expectedY)
    {
        var panel = Placing.Inside(new PixelBox(x, y, 568, 396), Work, 0);

        Assert.Equal((expectedX, expectedY), (panel.X, panel.Y));
    }

    [Theory]
    [InlineData(25, 16)]
    [InlineData(60, 60)]
    [InlineData(470, 463)]
    [InlineData(915, 910)]
    public void SnapsNearEdgesAndCentre(int x, int expected) =>
        Assert.Equal(expected, Placing.Snap(new PixelBox(x, 300, 440, 100), Work, 1).X);
}

public sealed class ClearSpotTests
{
    private static readonly PixelBox Work = new(0, 0, 1360, 720);

    private static readonly (int, int) Away = (-500, -500);

    [Fact]
    public void MovesOffTextToTheEmptySide()
    {
        // Text fills the left 60% of the screen.
        var found = Find(Map((x, _) => x < 816), new PixelBox(300, 300, 400, 150));

        Assert.NotNull(found);
        Assert.True(found.Value.X >= 816, found.ToString());
        Assert.True(found.Value.Right <= Work.Right && found.Value.Bottom <= Work.Bottom);
    }

    [Fact]
    public void PrefersTheNearerOfTwoEmptyPlaces()
    {
        var found = Find(Map((x, y) => x is >= 460 and < 900 || y < 200), new PixelBox(480, 400, 400, 150));

        Assert.True(found!.Value.X < 460, found.ToString());
    }

    [Fact]
    public void StaysCloseToWhereTheUserPutIt()
    {
        var map = Map((x, _) => x is >= 460 and < 900);
        var found = ClearSpot.Find(map, Work, new PixelBox(480, 400, 400, 150), new PixelBox(950, 400, 400, 150), Away, false);

        Assert.True(found!.Value.X >= 900, found.ToString());
    }

    [Fact]
    public void MovesEvenWhenItCoversOnlyAFewWords()
    {
        // One line of text, 24 pixels high, under a tall overlay.
        var found = Find(Map((x, y) => y is >= 400 and < 424 && x < 900), new PixelBox(300, 250, 260, 320));

        Assert.True(found is { } place && (place.X >= 900 || place.Y >= 424 || place.Bottom <= 400), found.ToString());
    }

    [Theory]
    [InlineData(260, 320)]
    [InlineData(440, 148)]
    [InlineData(560, 68)]
    [InlineData(340, 460)]
    [InlineData(720, 320)]
    public void NeverGoesToTheMiddle(int width, int height)
    {
        // Only the middle is empty, plus one patch at an edge that is a little calmer than the rest.
        var random = new Random(7);
        for (var round = 0; round < 40; round++)
        {
            var density = 0.3 + (random.NextDouble() * 0.6);
            var map = Map((x, y) => !(x is > 200 and < 1160 && y is > 120 and < 600) && random.NextDouble() < density);
            var from = new PixelBox(random.Next(0, Work.Width - width), random.Next(0, Work.Height - height), width, height);
            if (ClearSpot.Find(map, Work, from, from, Away, round % 2 == 0) is not { } place)
            {
                continue;
            }

            var atEdge = place.X == 16 || place.Y == 16 || place.Right == Work.Right - 16 || place.Bottom == Work.Bottom - 16;
            var coversCentre = place.X < 680 && place.Right > 680 && place.Y < 360 && place.Bottom > 360;
            Assert.True(atEdge, place.ToString());
            Assert.False(coversCentre && width < 700, place.ToString());
        }
    }

    [Fact]
    public void NeverGoesWhereThePointerIs()
    {
        var found = ClearSpot.Find(
            Map((x, _) => x < 816),
            Work,
            new PixelBox(300, 300, 300, 150),
            new PixelBox(300, 300, 300, 150),
            (1000, 375),
            false
        );

        Assert.False(found!.Value is var box && box.X <= 1000 && box.Right >= 1000 && box.Y <= 375 && box.Bottom >= 375, found.ToString());
    }

    [Fact]
    public void StaysOnAnEmptyOrAnEntirelyBusyScreen()
    {
        var box = new PixelBox(300, 300, 400, 150);

        Assert.Null(Find(Map((_, _) => false), box));
        Assert.Null(Find(Map((_, _) => true), box));
        Assert.Null(Find(Map((_, _) => true), box, wasAsked: true));
    }

    [Fact]
    public void StaysWhenItDoesNotFitAnywhereElse() => Assert.Null(Find(Map((x, _) => x < 700), new PixelBox(0, 0, 1360, 720)));

    private static PixelBox? Find(DetailMap map, PixelBox current, bool wasAsked = false) =>
        ClearSpot.Find(map, Work, current, current, Away, wasAsked);

    private static DetailMap Map(Func<int, int, bool> hasDetail)
    {
        const int tile = 8;
        var columns = Work.Width / tile;
        var rows = Work.Height / tile;
        var detail = new float[columns * rows];
        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < columns; x++)
            {
                detail[(y * columns) + x] = hasDetail(x * tile, y * tile) ? 1 : 0;
            }
        }

        return new DetailMap(columns, rows, tile, detail);
    }
}

public sealed class OverlayLayoutTests
{
    [Fact]
    public void EverythingStaysInsideAtEverySize()
    {
        for (var width = OverlayLayout.SmallestWidth; width <= OverlayLayout.LargestWidth; width += 47)
        {
            for (var height = OverlayLayout.SmallestHeight; height <= OverlayLayout.LargestHeight; height += 23)
            {
                var layout = OverlayLayout.Create(width, height, 1);
                foreach (
                    var box in (Box[])[layout.Cover, layout.Lyrics, layout.BigCover, layout.BigHeading, layout.Controls, layout.Heading]
                )
                {
                    var where = $"{layout.Shape} {width}x{height}: {box}";
                    Assert.True(box.X >= 0 && box.Y >= 0 && box.Right <= width + 0.5f && box.Bottom <= height + 0.5f, where);
                    Assert.True(box == Box.Empty || (box.Width > 20 && box.Height > 20), where);
                }

                Assert.Equal(layout.Cover.Width, layout.Cover.Height, 0.01f);
                Assert.Equal(layout.BigCover.Width, layout.BigCover.Height, 0.01f);
                Assert.False(Overlap(layout.Cover, layout.Lyrics), $"{layout.Shape} {width}x{height}: the cover touches the lyrics");
                Assert.False(Overlap(layout.BigCover, layout.BigHeading), $"{layout.Shape} {width}x{height}: text touches the cover");
            }
        }
    }

    [Fact]
    public void ControlsNeverTouchAnythingAtAnySize()
    {
        for (var width = OverlayLayout.SmallestWidth; width <= OverlayLayout.LargestWidth; width += width < 520 ? 1 : 13)
        {
            for (var height = OverlayLayout.SmallestHeight; height <= OverlayLayout.LargestHeight; height += height < 260 ? 1 : 11)
            {
                var layout = OverlayLayout.Create(width, height, 1);
                foreach (var besideBigCover in (bool[])[false, true])
                {
                    var controls = ControlLayout.Create(layout, besideBigCover);
                    var boxes = controls.Boxes.ToList();
                    boxes.Add(besideBigCover ? layout.BigCover : layout.Cover);
                    if (besideBigCover || layout.Shape is Shape.Line or Shape.Card)
                    {
                        boxes.Add(layout.BigHeadingBeside(controls));
                    }
                    else
                    {
                        boxes.Add(layout.Heading);
                    }

                    for (var i = 0; i < boxes.Count; i++)
                    {
                        var box = boxes[i];
                        if (box.Width <= 0 && box.Height <= 0)
                        {
                            continue;
                        }

                        if (box.X < 0 || box.Y < 0 || box.Right > width || box.Bottom > height || box.Width <= 0 || box.Height < 3)
                        {
                            Assert.Fail($"{layout.Shape} {width}x{height} big {besideBigCover}: {box} is outside or squashed");
                        }

                        for (var j = i + 1; j < boxes.Count; j++)
                        {
                            if (boxes[j].Width > 0 && Overlap(box, boxes[j]))
                            {
                                Assert.Fail($"{layout.Shape} {width}x{height} big {besideBigCover}: {box} touches {boxes[j]}");
                            }
                        }
                    }

                    Assert.True(
                        controls.PlayPause.Width > 0 && controls.Next.Width > 0 && controls.Options.Width > 0,
                        $"{layout.Shape} {width}x{height}: a needed button is missing"
                    );
                }
            }
        }
    }

    [Fact]
    public void EveryShapeCanBeHiddenAndStudiedWith()
    {
        (float Width, float Height)[] sizes = [.. Enum.GetValues<Shape>().Select(OverlayLayout.PresetSize), (260, 320), (260, 56)];
        foreach (var (width, height) in sizes)
        {
            var controls = ControlLayout.Create(OverlayLayout.Create(width, height, 1), besideBigCover: false);
            Assert.True(controls.Hide.Width > 0, $"{width}x{height}");
            Assert.True(controls.Study.Width > 0 || height == 56, $"{width}x{height}");
        }
    }

    [Fact]
    public void StudyingNeverPutsOneThingOnAnother()
    {
        ForEverySize(
            (width, height) =>
            {
                foreach (var digits in (int[])[1, 2, 3])
                {
                    var layout = StudyLayout.ForWork(width, height, digits);
                    var where = $"{layout.Shape} {width}x{height} with {digits} digits";
                    Assert.Equal(layout.Cover, layout.BigCover);
                    Assert.True(layout.Clock.Width >= (digits < 2 ? 27 : 50), $"{where}: {layout.Clock}");
                    AssertApart(where, layout.Page, layout.Cover, layout.BigHeading, layout.Clock, layout.Labels);
                    AssertApart(where + " tabs", new Vector2(width, height), new Box(0, 0, layout.Page.X, layout.Page.Y), layout.Tabs);
                    foreach (var hasMusic in (bool[])[true, false])
                    {
                        var controls = ControlLayout.Create(layout, besideBigCover: false, hasMusic);
                        AssertApart(where + " hovered", layout.Page, [layout.Cover, layout.BigHeadingBeside(controls), .. controls.Boxes]);
                        Assert.True(
                            controls.Study.Width > 0 && controls.Options.Width > 0 && controls.Hide.Width > 0,
                            $"{where}: no way to pause, finish or hide"
                        );
                        Assert.True(controls.PlayPause.Width > 0 == hasMusic, $"{where}: {controls.PlayPause}");
                    }
                }
            }
        );
    }

    [Theory]
    [InlineData(340, 460)]
    [InlineData(260, 320)]
    [InlineData(720, 320)]
    [InlineData(900, 700)]
    public void WithEnoughRoomTheTimeStaysUnderThePointer(float width, float height)
    {
        var layout = StudyLayout.ForWork(width, height, 2);
        var controls = ControlLayout.Create(layout, besideBigCover: false);

        Assert.DoesNotContain(controls.Boxes, box => box.Overlaps(layout.Clock) || box.Overlaps(layout.Labels));
    }

    [Fact]
    public void TheQuestionAfterABreakAlwaysHasItsAnswers()
    {
        ForEverySize(
            (width, height) =>
            {
                var layout = StudyLayout.ForQuestion(width, height);
                var where = $"{layout.Shape} {width}x{height}";
                var (start, later) = layout.Choices();
                AssertApart(where, layout.Page, layout.Cover, layout.BigHeading, layout.Clock, start, later);
                Assert.True(start.Width >= 72 && layout.Clock.Height >= 20 && layout.Clock.Width >= 60, $"{where}: {start} {layout.Clock}");
                Assert.True(later.Width > 0 || width < 380, $"{where}: no way to say not now");
            }
        );
    }

    [Fact]
    public void ABreakShowsLyricsAndTimeWithoutOverlap()
    {
        ForEverySize(
            (width, height) =>
            {
                foreach (var digits in (int[])[1, 2])
                {
                    var layout = StudyLayout.ForBreak(width, height, 1, digits);
                    var where = $"{layout.Shape} {width}x{height}";
                    var time = layout.Clock.Width > 0 ? layout.Clock : layout.Caption;
                    Assert.True(time.Width > 0, $"{where}: no time");
                    AssertApart(
                        where,
                        layout.Page,
                        layout.Cover,
                        layout.Heading,
                        layout.Lyrics,
                        layout.Clock,
                        layout.Labels,
                        layout.Caption
                    );
                    AssertApart(
                        where + " without lyrics",
                        layout.Page,
                        layout.BigCover,
                        layout.BigHeading,
                        layout.Clock,
                        layout.Labels,
                        layout.Caption
                    );
                    Assert.True(layout.Lyrics.Height >= 36, $"{where}: {layout.Lyrics}");
                    foreach (var besideBigCover in (bool[])[false, true])
                    {
                        var controls = ControlLayout.Create(layout, besideBigCover) with { Rail = Box.Empty };
                        AssertApart(
                            where + " hovered",
                            layout.Page,
                            [besideBigCover ? layout.BigCover : layout.Cover, layout.BigHeadingBeside(controls), .. controls.Boxes]
                        );
                        Assert.True(controls.PlayPause.Width > 0 && controls.Hide.Width + controls.Options.Width > 0, where);
                    }
                }
            }
        );
    }

    private static void ForEverySize(Action<float, float> check)
    {
        for (var width = OverlayLayout.SmallestWidth; width <= OverlayLayout.LargestWidth; width += width < 620 ? 3 : 13)
        {
            for (var height = OverlayLayout.SmallestHeight; height <= OverlayLayout.LargestHeight; height += height < 340 ? 1 : 11)
            {
                check(width, height);
            }
        }
    }

    private static void AssertApart(string where, Vector2 room, params Box[] boxes)
    {
        for (var i = 0; i < boxes.Length; i++)
        {
            if (boxes[i] == Box.Empty)
            {
                continue;
            }

            if (
                boxes[i].X < 0
                || boxes[i].Y < 0
                || boxes[i].Right > room.X + 0.01f
                || boxes[i].Bottom > room.Y + 0.01f
                || boxes[i].Width < 12
                || boxes[i].Height < 12
            )
            {
                Assert.Fail($"{where}: {boxes[i]} is outside or squashed");
            }

            for (var j = i + 1; j < boxes.Length; j++)
            {
                if (boxes[j] != Box.Empty && Overlap(boxes[i], boxes[j]))
                {
                    Assert.Fail($"{where}: {boxes[i]} touches {boxes[j]}");
                }
            }
        }
    }

    [Fact]
    public void PresetsHaveTheirOwnShape() =>
        Assert.All(Enum.GetValues<Shape>(), static shape =>
            Assert.Equal(shape, OverlayLayout.ShapeFor(OverlayLayout.PresetSize(shape).Width, OverlayLayout.PresetSize(shape).Height))
        );

    private static bool Overlap(Box a, Box b) =>
        a.X < b.Right - 0.5f && b.X < a.Right - 0.5f && a.Y < b.Bottom - 0.5f && b.Y < a.Bottom - 0.5f;
}

public sealed class ScriptTests
{
    [Theory]
    [InlineData("مرحبا", true)]
    [InlineData("... (مرحبا) hello", true)]
    [InlineData("שלום", true)]
    [InlineData("hello مرحبا", false)]
    [InlineData("1234 !", false)]
    [InlineData("", false)]
    public void DetectsDirection(string text, bool expected) => Assert.Equal(expected, Script.IsRightToLeft(text));

    [Theory]
    [InlineData("La la يا ليل", true, true)]
    [InlineData("La la يا ليل", false, false)]
    [InlineData("La la la", true, false)]
    [InlineData("يا ليل", false, true)]
    public void SongDecidesTheSideOfMixedLines(string text, bool song, bool expected) =>
        Assert.Equal(expected, Script.IsRightToLeft(text, song));

    [Fact]
    public void MostLinesDecideTheDirectionOfTheSong()
    {
        Assert.True(Script.IsMostlyRightToLeft(["مرحبا", "سلام", "hello", ""]));
        Assert.False(Script.IsMostlyRightToLeft(["مرحبا", "hello", "again"]));
        Assert.False(Script.IsMostlyRightToLeft([]));
    }

    [Theory]
    [InlineData("漢字|かな", "ja-JP")]
    [InlineData("안녕|漢字", "ko-KR")]
    [InlineData("你好", "zh-Hans")]
    [InlineData("hello", "")]
    public void DetectsLanguage(string lines, string expected) => Assert.Equal(expected, Script.LanguageOf(lines.Split('|')));
}
