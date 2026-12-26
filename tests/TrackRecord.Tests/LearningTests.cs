using TrackRecord.Learning;
using TrackRecord.Lyrics;
using TrackRecord.Settings;

namespace TrackRecord.Tests;

public class LearningTests
{
    private const string Line = "Carry the lantern down to the water's edge, my dear";

    private static string[] Words(string line, IReadOnlyList<WordSpan> spans) =>
        [.. spans.Select(span => line.Substring(span.Start, span.Length))];

    [Theory]
    [InlineData("Don't go, uh-huh (no)", "Don't|go|uh-huh|no")]
    [InlineData("  \u2026 'cause I'm 22 -", "cause|I'm|22")]
    [InlineData(
        "\u0633\u0627\u0643\u0646 \u0641\u064A \u0627\u0644\u0628\u062D\u0631\u060C",
        "\u0633\u0627\u0643\u0646|\u0641\u064A|\u0627\u0644\u0628\u062D\u0631"
    )]
    [InlineData("\u6D77\u306E\u5149\u3092\u898B\u3066 baby\u6D77", "\u6D77\u306E|\u5149\u3092|\u898B\u3066|baby|\u6D77")]
    [InlineData("cafe\u0301 \U0001F600 ok", "cafe\u0301|ok")]
    [InlineData("\u266A \u2026 !", "")]
    public void Finds_the_sung_words(string line, string expected) =>
        Assert.Equal(expected, string.Join('|', Words(line, HiddenWords.Split(line))));

    [Fact]
    public void Each_step_hides_more_and_never_gives_a_word_back()
    {
        var before = HiddenWords.Choose(Line, 0);
        Assert.Empty(before);
        for (var step = 1; step <= HiddenWords.LastStep; step++)
        {
            var now = HiddenWords.Choose(Line, step);
            Assert.True(now.Count > before.Count);
            Assert.All(before, word => Assert.Contains(word, now));
            Assert.Equal(now.OrderBy(word => word.Start), now);
            before = now;
        }

        Assert.Equal(HiddenWords.Split(Line), before);
    }

    [Fact]
    public void The_first_word_is_the_cue_and_stays_until_the_end()
    {
        Assert.DoesNotContain(HiddenWords.Choose(Line, HiddenWords.LastStep - 1), word => word.Start == 0);
        Assert.Equal(HiddenWords.Choose(Line, 2), HiddenWords.Choose(Line, 2));
    }

    [Fact]
    public void A_one_word_line_does_not_vanish_at_once()
    {
        Assert.Empty(HiddenWords.Choose("Yeah!", 1));
        Assert.Single(HiddenWords.Choose("Yeah!", 3));
        Assert.Empty(HiddenWords.Choose("\u266A", 5));
    }

    [Theory]
    [InlineData(0.4)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(30)]
    public void Words_appear_in_order_and_before_the_next_line(double seconds)
    {
        var words = HiddenWords.Split(Line);
        var times = RevealTimes.For(Line.Length, words, TimeSpan.FromSeconds(seconds));
        Assert.Equal(words.Count, times.Count);
        Assert.Equal(times.Order(), times);
        Assert.True(times[0] > TimeSpan.Zero);
        Assert.True(times[^1] < TimeSpan.FromSeconds(seconds));

        // With a long instrumental after it, the line is still revealed at singing pace.
        Assert.True(times[^1] < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void The_last_line_is_revealed_without_a_next_line() =>
        Assert.True(RevealTimes.For(Line.Length, HiddenWords.Split(Line), null)[^1] < TimeSpan.FromSeconds(10));

    [Fact]
    public void Listening_to_the_song_counts_once()
    {
        var practice = new Practice(Song(10));
        for (var i = -1; i < 9; i++)
        {
            Assert.False(practice.At(i));
        }

        Assert.True(practice.At(9));
        Assert.True(practice.IsDone);
        Assert.False(practice.At(10));
        Assert.False(practice.At(9));
    }

    [Fact]
    public void Skipping_to_the_end_does_not_count()
    {
        var practice = new Practice(Song(10));
        practice.At(0);
        practice.At(1);
        Assert.False(practice.At(9));
        Assert.False(practice.IsDone);
    }

    [Fact]
    public void Steps_stay_in_range_and_survive_a_pause_in_learning()
    {
        Assert.Equal(0, SongFix.None.HidingStep);
        Assert.Equal(HiddenWords.LastStep, SongFix.None.WithStep(99).HidingStep);
        Assert.Equal(SongFix.Known, SongFix.None.WithStep(99).Step);
        var paused = SongFix.None.WithStep(3) with { IsLearning = false };
        Assert.Equal((0, 3), (paused.HidingStep, paused.Step));
        Assert.Equal(1, new SongFix(Step: -7, IsLearning: true).HidingStep);
    }

    [Fact]
    public void A_song_without_lines_never_counts() => Assert.False(new Practice([]).At(0));

    /// <summary>Lines one second apart, with a pause at the end.</summary>
    private static LyricLine[] Song(int count) =>
        [
            .. Enumerable.Range(0, count).Select(i => new LyricLine(TimeSpan.FromSeconds(i), $"Line {i}")),
            new LyricLine(TimeSpan.FromSeconds(count), string.Empty),
        ];
}
