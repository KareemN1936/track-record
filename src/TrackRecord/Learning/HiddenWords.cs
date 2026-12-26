using System.Globalization;

namespace TrackRecord.Learning;

/// <summary>Part of a line, as positions in its text.</summary>
public readonly record struct WordSpan(int Start, int Length)
{
    public int End => Start + Length;
}

/// <summary>
/// Chooses which words of a line to hide. The choice depends only on the line itself, so a chorus hides the same words
/// every time it returns, and a word that is hidden once stays hidden in every later step.
/// </summary>
public static class HiddenWords
{
    /// <summary>The step at which every word is hidden.</summary>
    public const int LastStep = 5;

    /// <summary>A line of one word would vanish entirely, so it waits until the song is half known.</summary>
    private const int FirstStepForSingleWords = 3;

    /// <summary>Scripts without spaces are cut into pieces of this many characters.</summary>
    private const int PieceLength = 2;

    private static ReadOnlySpan<double> Shares => [0, 0.25, 0.45, 0.65, 0.85, 1];

    /// <summary>Share of the words that is hidden, from 0 to 1.</summary>
    public static double ShareAt(int step) => Shares[Math.Clamp(step, 0, LastStep)];

    /// <summary>The words to hide, in the order they are written.</summary>
    public static IReadOnlyList<WordSpan> Choose(string line, int step)
    {
        if (step <= 0)
        {
            return [];
        }

        var words = Split(line);
        if (words.Count == 0 || step >= LastStep)
        {
            return words;
        }

        if (words.Count == 1)
        {
            return step >= FirstStepForSingleWords ? words : [];
        }

        var count = Math.Clamp((int)Math.Round(words.Count * ShareAt(step), MidpointRounding.AwayFromZero), 1, words.Count - 1);
        return
        [
            .. Enumerable.Range(0, words.Count).OrderByDescending(i => Weight(line, words, i)).Take(count).Order().Select(i => words[i]),
        ];
    }

    /// <summary>Everything in the line that is sung. Punctuation between words stays visible as a hint.</summary>
    public static IReadOnlyList<WordSpan> Split(string line)
    {
        var words = new List<WordSpan>();
        var start = -1;
        var end = 0;
        var pieces = 0;
        var elements = StringInfo.GetTextElementEnumerator(line);
        while (elements.MoveNext())
        {
            var at = elements.ElementIndex;
            var element = elements.GetTextElement();
            var isUnspaced = IsUnspaced(element[0]);
            if (!IsPartOfWord(line, at, element, start >= 0))
            {
                Finish();
                continue;
            }

            // Each piece of an unspaced script stands alone, also next to a Latin word.
            if (start >= 0 && (isUnspaced ? pieces is 0 or PieceLength : pieces > 0))
            {
                Finish();
            }

            if (start < 0)
            {
                start = at;
            }

            pieces += isUnspaced ? 1 : 0;
            end = at + element.Length;
        }

        Finish();
        return words;

        void Finish()
        {
            if (start >= 0)
            {
                words.Add(new WordSpan(start, end - start));
            }

            start = -1;
            pieces = 0;
        }
    }

    private static bool IsPartOfWord(string line, int at, string element, bool isInside)
    {
        if (char.IsLetterOrDigit(element, 0))
        {
            return true;
        }

        // An apostrophe or hyphen belongs to the word only between letters: don't, uh-huh.
        var after = at + element.Length;
        return isInside && element[0] is '\'' or '\u2019' or '-' && after < line.Length && char.IsLetterOrDigit(line, after);
    }

    private static bool IsUnspaced(char letter) =>
        letter
            is (>= '\u0E00' and <= '\u0EFF')
                or (>= '\u1000' and <= '\u109F')
                or (>= '\u1780' and <= '\u17FF')
                or (>= '\u3040' and <= '\u30FF')
                or (>= '\u3400' and <= '\u9FFF')
                or (>= '\uD840' and <= '\uD887');

    /// <summary>
    /// Long words and the last word, which usually rhymes, are worth remembering first. The first word is the cue for
    /// the rest and goes last. A little chance keeps the choice from looking mechanical.
    /// </summary>
    private static double Weight(string line, IReadOnlyList<WordSpan> words, int index)
    {
        var weight = Math.Min(words[index].Length, 8) + (Chance(line, index) * 4);
        if (index == words.Count - 1)
        {
            weight += 3;
        }

        return index == 0 ? weight - 20 : weight;
    }

    /// <summary>From 0 to 1, always the same for the same word. The built-in hash differs each time the app starts.</summary>
    private static double Chance(string line, int index)
    {
        var hash = 2166136261u;
        foreach (var letter in line)
        {
            hash = (hash ^ char.ToLowerInvariant(letter)) * 16777619;
        }

        hash = (hash ^ (uint)index) * 16777619;
        hash ^= hash >> 15;
        return (hash * 2246822519u >> 8) / (double)(1 << 24);
    }
}
