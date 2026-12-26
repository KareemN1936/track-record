namespace TrackRecord.Rendering;

/// <summary>What a surface is made of. Each is a small tile of light and dark specks that repeats without a seam.</summary>
internal static class Texture
{
    /// <summary>Width and height of a tile in pixels.</summary>
    public const int Size = 256;

    private static byte[]? _paper;
    private static byte[]? _cloth;

    /// <summary>Soft clouds, fine grain and a few fibres.</summary>
    public static byte[] Paper => _paper ??= ToPixels(MakePaper());

    /// <summary>Woven threads, none of them exactly like its neighbour.</summary>
    public static byte[] Cloth => _cloth ??= ToPixels(MakeCloth());

    private static float[] MakePaper()
    {
        var random = new Random(7);
        var fine = Noise(random);
        var soft = Blur(Noise(random), 1);
        var clouds = Blur(Blur(Noise(random), 12), 12);
        var values = new float[Size * Size];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = (fine[i] * 0.34f) + (soft[i] * 0.8f) + (clouds[i] * 2);
        }

        for (var fibre = 0; fibre < 46; fibre++)
        {
            var x = random.NextDouble() * Size;
            var y = random.NextDouble() * Size;
            var angle = random.NextDouble() * Math.Tau;
            var bend = (random.NextDouble() - 0.5) * 0.16;
            var strength = random.NextDouble() < 0.5 ? 0.2f : -0.2f;
            for (var step = random.Next(6, 16); step > 0; step--)
            {
                values[At((int)x, (int)y)] += strength;
                x += Math.Cos(angle);
                y += Math.Sin(angle);
                angle += bend;
            }
        }

        return values;
    }

    private static float[] MakeCloth()
    {
        var random = new Random(11);
        var fine = Noise(random);
        var across = Threads(random);
        var down = Threads(random);
        var values = new float[Size * Size];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                // Every thread goes over one and under the next. Those on top catch the light.
                var isAcross = (((x / 2) + (y / 2)) & 1) == 0;
                var edge = (isAcross ? y : x) % 2 == 0 ? 0.16f : -0.2f;
                values[At(x, y)] =
                    edge + (isAcross ? 0.1f : -0.08f) + ((isAcross ? across[y / 2] : down[x / 2]) * 0.42f) + (fine[At(x, y)] * 0.2f);
            }
        }

        return values;
    }

    private static float[] Threads(Random random) => [.. Enumerable.Range(0, Size / 2).Select(_ => (float)((random.NextDouble() * 2) - 1))];

    private static float[] Noise(Random random) =>
        [.. Enumerable.Range(0, Size * Size).Select(_ => (float)((random.NextDouble() * 2) - 1))];

    private static float[] Blur(float[] values, int reach)
    {
        var once = new float[values.Length];
        var twice = new float[values.Length];
        var share = 1f / ((2 * reach) + 1);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                for (var step = -reach; step <= reach; step++)
                {
                    once[At(x, y)] += values[At(x + step, y)] * share;
                }
            }
        }

        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                for (var step = -reach; step <= reach; step++)
                {
                    twice[At(x, y)] += once[At(x, y + step)] * share;
                }
            }
        }

        return twice;
    }

    /// <summary>Going out on one side means coming in on the other, so tiles fit together.</summary>
    private static int At(int x, int y) => (((y % Size) + Size) % Size * Size) + (((x % Size) + Size) % Size);

    /// <summary>Above zero becomes see-through white, below zero see-through black.</summary>
    private static byte[] ToPixels(float[] values)
    {
        var pixels = new byte[values.Length * 4];
        for (var i = 0; i < values.Length; i++)
        {
            var alpha = (byte)(Math.Min(1, Math.Abs(values[i])) * 255);
            pixels.AsSpan(i * 4, 3).Fill(values[i] > 0 ? alpha : (byte)0);
            pixels[(i * 4) + 3] = alpha;
        }

        return pixels;
    }
}
