namespace TrackRecord.Placement;

/// <summary>A coarse map of where the screen has detail. Holds no picture, only one number per tile.</summary>
/// <param name="Columns">Tiles across.</param>
/// <param name="Rows">Tiles down.</param>
/// <param name="TileSize">Size of a tile in real pixels.</param>
/// <param name="Detail">0 for an even area, 1 for text, icons or a photo; row by row.</param>
public sealed record DetailMap(int Columns, int Rows, double TileSize, float[] Detail);

/// <summary>Finds the calmest place for the overlay along the edges of a monitor. Never in the middle.</summary>
public static class ClearSpot
{
    /// <summary>Less than this under the overlay is a stray line or a window edge, not something being read.</summary>
    private const double Covering = 0.02;

    /// <summary>Swapping one busy corner for another only distracts, so the new place must be this much calmer.</summary>
    private const double MuchCalmer = 0.6;

    private const int PointerRoom = 24;

    private const int Margin = 16;

    /// <summary>Crossing the whole screen must save this much detail to beat staying close.</summary>
    private const double DistanceCost = 0.03;

    /// <param name="map">Detail of the work area.</param>
    /// <param name="work">The work area in real pixels.</param>
    /// <param name="current">Where the overlay is now.</param>
    /// <param name="home">Where the user last put it. Of equally calm places, the one closest to this wins.</param>
    /// <param name="pointer">The mouse, which is where the user is working, so never a place to go.</param>
    /// <param name="wasAsked">True if the user asked for a better place, which is then worth less of an improvement.</param>
    /// <returns>The better place, or null to stay.</returns>
    public static PixelBox? Find(DetailMap map, PixelBox work, PixelBox current, PixelBox home, (int X, int Y) pointer, bool wasAsked)
    {
        var sums = Accumulate(map);
        var currentDetail = DetailUnder(map, sums, work, current);
        var maxX = work.Right - current.Width - Margin;
        var maxY = work.Bottom - current.Height - Margin;
        var step = Math.Max(1, (int)(map.TileSize * 2));
        var diagonal = Math.Sqrt(((double)work.Width * work.Width) + ((double)work.Height * work.Height));

        PixelBox? best = null;
        var bestCost = double.MaxValue;
        var bestDetail = 1.0;
        foreach (var y in Steps(work.Y + Margin, maxY, step))
        {
            foreach (var x in Steps(work.X + Margin, maxX, step))
            {
                var box = current with { X = x, Y = y };
                if (!IsAside(box, work, maxX, maxY))
                {
                    continue;
                }

                if (
                    pointer.X > box.X - PointerRoom
                    && pointer.X < box.Right + PointerRoom
                    && pointer.Y > box.Y - PointerRoom
                    && pointer.Y < box.Bottom + PointerRoom
                )
                {
                    continue;
                }

                var detail = DetailUnder(map, sums, work, box);
                var distance = Math.Sqrt(Math.Pow(x - home.X, 2) + Math.Pow(y - home.Y, 2)) / diagonal;
                var cost = detail + (distance * DistanceCost);
                if (cost < bestCost)
                {
                    (best, bestCost, bestDetail) = (box, cost, detail);
                }
            }
        }

        var isWorthIt = wasAsked ? bestDetail < currentDetail : currentDetail >= Covering && bestDetail <= currentDetail * MuchCalmer;
        return best is not null && isWorthIt ? best : null;
    }

    /// <summary>
    /// True if the box lies against an edge and clear of the middle third of the screen. An overlay too large to
    /// avoid the middle may only go to the corners.
    /// </summary>
    private static bool IsAside(PixelBox box, PixelBox work, int maxX, int maxY)
    {
        var atSide = box.X == work.X + Margin || box.X == maxX;
        var atTopOrBottom = box.Y == work.Y + Margin || box.Y == maxY;
        var middle = new PixelBox(work.X + (work.Width / 3), work.Y + (work.Height / 3), work.Width / 3, work.Height / 3);
        var canAvoidMiddle = box.Width + Margin <= work.Width / 3 || box.Height + Margin <= work.Height / 3;
        if (!canAvoidMiddle)
        {
            return atSide && atTopOrBottom;
        }

        var touchesMiddle = box.X < middle.Right && box.Right > middle.X && box.Y < middle.Bottom && box.Bottom > middle.Y;
        return (atSide || atTopOrBottom) && !touchesMiddle;
    }

    /// <summary>Includes the last position, so the overlay can always sit against the far edge.</summary>
    private static IEnumerable<int> Steps(int from, int to, int step)
    {
        for (var value = from; value < to; value += step)
        {
            yield return value;
        }

        if (to >= from)
        {
            yield return to;
        }
    }

    /// <summary>Running totals, so the detail under any rectangle takes four lookups.</summary>
    private static double[] Accumulate(DetailMap map)
    {
        var width = map.Columns + 1;
        var sums = new double[width * (map.Rows + 1)];
        for (var y = 0; y < map.Rows; y++)
        {
            var row = 0.0;
            for (var x = 0; x < map.Columns; x++)
            {
                row += map.Detail[(y * map.Columns) + x];
                sums[((y + 1) * width) + x + 1] = sums[(y * width) + x + 1] + row;
            }
        }

        return sums;
    }

    private static double DetailUnder(DetailMap map, double[] sums, PixelBox work, PixelBox box)
    {
        var left = Math.Clamp((int)((box.X - work.X) / map.TileSize), 0, map.Columns);
        var top = Math.Clamp((int)((box.Y - work.Y) / map.TileSize), 0, map.Rows);
        var right = Math.Clamp((int)Math.Ceiling((box.Right - work.X) / map.TileSize), left, map.Columns);
        var bottom = Math.Clamp((int)Math.Ceiling((box.Bottom - work.Y) / map.TileSize), top, map.Rows);
        var tiles = (right - left) * (bottom - top);
        if (tiles == 0)
        {
            return 1;
        }

        var width = map.Columns + 1;
        return (sums[(bottom * width) + right] - sums[(top * width) + right] - sums[(bottom * width) + left] + sums[(top * width) + left])
            / tiles;
    }
}
