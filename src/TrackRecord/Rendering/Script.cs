namespace TrackRecord.Rendering;

/// <summary>Answers the few questions about writing systems that change how a line is set.</summary>
public static class Script
{
    /// <summary>Follows the first letter with a direction, as Unicode does for a paragraph.</summary>
    public static bool IsRightToLeft(string text)
    {
        foreach (var letter in text)
        {
            if (char.IsLetter(letter))
            {
                return IsRightToLeft(letter);
            }
        }

        return false;
    }

    /// <summary>
    /// In a song mostly written right to left, a line that opens with "La la" still belongs on the right as long as
    /// it has a word in that script.
    /// </summary>
    public static bool IsRightToLeft(string text, bool isSongRightToLeft) =>
        IsRightToLeft(text) || (isSongRightToLeft && text.Any(IsRightToLeft));

    /// <summary>True if more lines run right to left than not.</summary>
    public static bool IsMostlyRightToLeft(IReadOnlyCollection<string> lines) =>
        lines.Count(static line => IsRightToLeft(line)) * 2 > lines.Count(static line => line.Any(char.IsLetter));

    private static bool IsRightToLeft(char letter) =>
        letter is (>= '\u0590' and <= '\u08FF') or (>= '\uFB1D' and <= '\uFDFF') or (>= '\uFE70' and <= '\uFEFC') && char.IsLetter(letter);

    /// <summary>
    /// Chinese, Japanese and Korean share characters that are drawn differently, so the whole song decides.
    /// </summary>
    public static string LanguageOf(IEnumerable<string> lines)
    {
        var hasHan = false;
        foreach (var line in lines)
        {
            foreach (var letter in line)
            {
                switch (letter)
                {
                    case >= '\u3040' and <= '\u30FF':
                        return "ja-JP";
                    case >= '\uAC00' and <= '\uD7AF':
                        return "ko-KR";
                    case >= '\u4E00' and <= '\u9FFF':
                        hasHan = true;
                        break;
                }
            }
        }

        return hasHan ? "zh-Hans" : string.Empty;
    }
}
