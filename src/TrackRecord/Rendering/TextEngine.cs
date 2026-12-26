using System.Numerics;
using TrackRecord.Learning;
using TrackRecord.Settings;
using Windows.Win32;
using Windows.Win32.Graphics.DirectWrite;

namespace TrackRecord.Rendering;

public enum Weight
{
    Regular = 400,
    Medium = 500,
    Semibold = 600,
    Bold = 700,
}

/// <summary>Measured text, ready to draw.</summary>
internal sealed unsafe class TextBlock : IDisposable
{
    private const int MostBalancedLines = 8;

    public TextBlock(IDWriteTextLayout* layout)
    {
        Layout = layout;
        DWRITE_TEXT_METRICS metrics;
        layout->GetMetrics(&metrics);
        Width = metrics.widthIncludingTrailingWhitespace;
        Left = metrics.left;
        Height = metrics.height;
        Lines = (int)metrics.lineCount;
    }

    public IDWriteTextLayout* Layout { get; private set; }

    public float Width { get; private set; }

    /// <summary>Where the words begin. Right-to-left text begins at the far side of its box.</summary>
    public float Left { get; }

    public float Height { get; }

    public int Lines { get; }

    /// <summary>Moves balanced right-to-left text back to the right edge.</summary>
    public float Inset { get; private set; }

    /// <summary>Width of the longest word, which cannot be wrapped.</summary>
    public float LongestWord
    {
        get
        {
            float width;
            Layout->DetermineMinWidth(&width);
            return width;
        }
    }

    /// <summary>
    /// How far to move large letters to the left so that their ink, not the air beside it, lines up with small text. The
    /// air differs from digit to digit.
    /// </summary>
    public float Lean
    {
        get
        {
            DWRITE_OVERHANG_METRICS overhang;
            Layout->GetOverhangMetrics(&overhang);
            return -overhang.left - 1;
        }
    }

    /// <summary>Where the next letter would go: the top of the last row, after its last letter.</summary>
    public Vector2 End
    {
        get
        {
            DWRITE_HIT_TEST_METRICS metrics;
            float x,
                y;
            Layout->HitTestTextPosition(uint.MaxValue, true, &x, &y, &metrics);
            return new Vector2(x, y);
        }
    }

    /// <summary>Measures again after the look of the letters changed.</summary>
    public TextBlock Measured()
    {
        DWRITE_TEXT_METRICS metrics;
        Layout->GetMetrics(&metrics);
        Width = metrics.widthIncludingTrailingWhitespace;
        return this;
    }

    /// <summary>
    /// Makes wrapped rows about equally long, so a line never ends with one lonely word. Keeps the number of rows.
    /// </summary>
    public void Balance(float width, bool isRightToLeft)
    {
        if (Lines is < 2 or > MostBalancedLines)
        {
            return;
        }

        var (tooNarrow, fits) = (width / Lines * 0.8f, width);
        while (fits - tooNarrow > 3)
        {
            var middle = (tooNarrow + fits) / 2;
            if (Wraps(middle))
            {
                fits = middle;
            }
            else
            {
                tooNarrow = middle;
            }
        }

        Layout->SetMaxWidth(fits);
        Inset = isRightToLeft ? width - fits : 0;

        // A long word that no longer fits would be broken in two, which keeps the number of rows but not the word.
        bool Wraps(float candidate)
        {
            Layout->SetMaxWidth(candidate);
            DWRITE_TEXT_METRICS metrics;
            Layout->GetMetrics(&metrics);
            float longestWord;
            Layout->DetermineMinWidth(&longestWord);
            return metrics.lineCount == (uint)Lines && longestWord <= candidate;
        }
    }

    /// <summary>The box around part of the text, as it will be drawn.</summary>
    public Box BoundsOf(WordSpan part)
    {
        // There cannot be more boxes than letters, so this always fits.
        var rows = new DWRITE_HIT_TEST_METRICS[part.Length];
        uint count;
        fixed (DWRITE_HIT_TEST_METRICS* first = rows)
        {
            Layout->HitTestTextRange((uint)part.Start, (uint)part.Length, 0, 0, first, (uint)rows.Length, &count);
        }

        var (left, top, right, bottom) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (var i = 0; i < (int)count; i++)
        {
            left = MathF.Min(left, rows[i].left);
            top = MathF.Min(top, rows[i].top);
            right = MathF.Max(right, rows[i].left + rows[i].width);
            bottom = MathF.Max(bottom, rows[i].top + rows[i].height);
        }

        return new Box(left + Inset, top, right - left, bottom - top);
    }

    public void Dispose()
    {
        if (Layout is not null)
        {
            Layout->Release();
            Layout = null;
        }
    }
}

/// <summary>Lays out text in any script. Only uses fonts that ship with Windows, so nothing is bundled.</summary>
internal sealed unsafe class TextEngine : IDisposable
{
    private readonly IDWriteFactory* _factory;
    private readonly Dictionary<string, bool> _installed = [];

    public TextEngine()
    {
        var iid = IDWriteFactory.IID_Guid;
        void* factory;
        PInvoke.DWriteCreateFactory(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_ISOLATED, &iid, &factory).ThrowOnFailure();
        _factory = (IDWriteFactory*)factory;
        Icons = FirstInstalled("Segoe Fluent Icons", "Segoe MDL2 Assets");
        Interface = FirstInstalled("Segoe UI Variable Text", "Segoe UI");
    }

    /// <summary>Family with the Windows icon set.</summary>
    public string Icons { get; }

    /// <summary>Family for controls and small text.</summary>
    public string Interface { get; }

    public string FamilyFor(Typeface typeface) =>
        typeface switch
        {
            Typeface.Editorial => FirstInstalled("Sitka Display", "Georgia"),
            Typeface.Condensed => FirstInstalled("Bahnschrift", "Arial Narrow"),
            _ => FirstInstalled("Segoe UI Variable Display", "Segoe UI"),
        };

    /// <param name="text">What to lay out.</param>
    /// <param name="family">Font family; Windows picks another for scripts it lacks.</param>
    /// <param name="size">Font size in 96 DPI units.</param>
    /// <param name="weight">Boldness.</param>
    /// <param name="width">Available width.</param>
    /// <param name="maxLines">1 keeps the text on one line and ends it with an ellipsis; 0 wraps freely.</param>
    /// <param name="language">Chooses between Chinese, Japanese and Korean letter shapes.</param>
    /// <param name="isRightToLeft">Which side the text starts from; null lets the text decide.</param>
    public TextBlock Create(
        string text,
        string family,
        float size,
        Weight weight,
        float width,
        int maxLines = 0,
        string language = "",
        bool? isRightToLeft = null
    )
    {
        IDWriteTextFormat* format;
        IDWriteTextLayout* layout;
        var stretch =
            family == "Bahnschrift"
                ? DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_SEMI_CONDENSED
                : DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL;
        fixed (
            char* familyName = family,
                languageName = language,
                characters = text
        )
        {
            _factory->CreateTextFormat(
                familyName,
                null,
                (DWRITE_FONT_WEIGHT)weight,
                DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_NORMAL,
                stretch,
                size,
                languageName,
                &format
            );
            try
            {
                if (isRightToLeft ?? Script.IsRightToLeft(text))
                {
                    format->SetReadingDirection(DWRITE_READING_DIRECTION.DWRITE_READING_DIRECTION_RIGHT_TO_LEFT);
                }

                format->SetLineSpacing(DWRITE_LINE_SPACING_METHOD.DWRITE_LINE_SPACING_METHOD_UNIFORM, size * 1.28f, size * 1.0f);
                if (maxLines == 1)
                {
                    format->SetWordWrapping(DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_NO_WRAP);
                }

                _factory->CreateTextLayout(characters, (uint)text.Length, format, Math.Max(1, width), 10000, &layout);
                if (maxLines == 1)
                {
                    IDWriteInlineObject* ellipsis;
                    _factory->CreateEllipsisTrimmingSign(format, &ellipsis);
                    var trimming = new DWRITE_TRIMMING { granularity = DWRITE_TRIMMING_GRANULARITY.DWRITE_TRIMMING_GRANULARITY_CHARACTER };
                    layout->SetTrimming(&trimming, ellipsis);
                    ellipsis->Release();
                }
            }
            finally
            {
                format->Release();
            }
        }

        return new TextBlock(layout);
    }

    /// <summary>One row of text for a large number. Its digits stand on the line; some fonts let them hang below it otherwise.</summary>
    public TextBlock CreateNumber(string number, string family, float size)
    {
        var block = Create(number, family, size, Weight.Semibold, 10000, 1);
        IDWriteTypography* typography;
        _factory->CreateTypography(&typography);
        typography->AddFontFeature(
            new DWRITE_FONT_FEATURE { nameTag = DWRITE_FONT_FEATURE_TAG.DWRITE_FONT_FEATURE_TAG_LINING_FIGURES, parameter = 1 }
        );
        block.Layout->SetTypography(typography, new DWRITE_TEXT_RANGE { startPosition = 0, length = (uint)number.Length });
        typography->Release();
        if (number.IndexOf('h', StringComparison.Ordinal) is var hour and > 0)
        {
            // In "5h40" the letter only parts the two numbers.
            block.Layout->SetFontSize(size * 0.46f, new DWRITE_TEXT_RANGE { startPosition = (uint)hour, length = 1 });
        }

        return block.Measured();
    }

    /// <summary>One row of text that first gets smaller letters and only then an ellipsis.</summary>
    public TextBlock CreateFitting(string text, string family, float size, float smallest, Weight weight, float width)
    {
        using (var whole = Create(text, family, size, weight, 10000, 1))
        {
            if (whole.Width > width)
            {
                size = MathF.Max(smallest, MathF.Floor(size * width / whole.Width * 2) / 2);
            }
        }

        return Create(text, family, size, weight, width, 1);
    }

    public void Dispose() => _factory->Release();

    private string FirstInstalled(string preferred, string fallback) => IsInstalled(preferred) ? preferred : fallback;

    private bool IsInstalled(string family)
    {
        if (_installed.TryGetValue(family, out var known))
        {
            return known;
        }

        IDWriteFontCollection* fonts;
        _factory->GetSystemFontCollection(&fonts, false);
        uint index;
        Windows.Win32.Foundation.BOOL exists;
        fixed (char* name = family)
        {
            fonts->FindFamilyName(name, &index, &exists);
        }

        fonts->Release();
        return _installed[family] = exists;
    }
}
