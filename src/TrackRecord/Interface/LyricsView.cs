using System.Numerics;
using TrackRecord.Learning;
using TrackRecord.Lyrics;
using TrackRecord.Rendering;
using Windows.UI.Composition;

namespace TrackRecord.Interface;

/// <summary>The scrolling lyrics. Only lines near the current one exist as pictures; the rest are just measurements.</summary>
internal sealed class LyricsView : IDisposable
{
    private const float LineGap = 0.52f;

    /// <summary>Room around each line for letters that reach outside their box, such as Arabic or a slanted serif.</summary>
    private const float Overhang = 0.4f;

    /// <summary>Blur of a hidden word, relative to its size: enough that its length can be seen but not its letters.</summary>
    private const float Blur = 0.8f;

    /// <summary>How far a blur may reach past the sides of the lyrics before it is cut off.</summary>
    private const float SideRoom = 12;

    /// <summary>Words due this close together appear at once, which is calmer and wakes the app less often.</summary>
    private static readonly TimeSpan Together = TimeSpan.FromMilliseconds(120);

    private readonly GraphicsDevice _device;
    private readonly TextEngine _text;
    private readonly Motion _motion;
    private readonly ContainerVisual _strip;
    private readonly List<Row> _rows = [];

    private IReadOnlyList<LyricLine> _lines = [];
    private string _language = string.Empty;
    private bool _isRightToLeft;
    private LyricStyle _style;
    private Box _area;
    private float _anchor;
    private float _size;
    private float _scale = 1;
    private float _visibleHeight;
    private int _index = -1;
    private int _hovered = -1;
    private float _browse;
    private bool _isTimed = true;
    private int _step;
    private TimeSpan _into;

    public LyricsView(GraphicsDevice device, TextEngine text, Motion motion)
    {
        _device = device;
        _text = text;
        _motion = motion;
        Root = device.Compositor.CreateContainerVisual();
        Root.Clip = device.Compositor.CreateInsetClip(-SideRoom, 0, -SideRoom, 0);
        _strip = device.Compositor.CreateContainerVisual();
        Root.Children.InsertAtTop(_strip);
    }

    public ContainerVisual Root { get; }

    public bool HasLines => _rows.Count > 0;

    public bool IsBrowsing { get; private set; }

    /// <summary>
    /// How long until the next hidden word is due. The app sleeps until then: an animation that waits for its turn
    /// would keep Windows redrawing the screen all the while.
    /// </summary>
    public TimeSpan NextReveal { get; private set; } = TimeSpan.MaxValue;

    /// <param name="lines">The words to show.</param>
    /// <param name="isTimed">False for lyrics without real times, which get no highlighted line.</param>
    public void SetLines(IReadOnlyList<LyricLine> lines, bool isTimed)
    {
        _lines = lines;
        _isTimed = isTimed;
        var words = lines.Select(static line => line.Text).ToArray();
        _language = Script.LanguageOf(words);
        _isRightToLeft = Script.IsMostlyRightToLeft(words);
        _index = -1;
        _browse = 0;
        IsBrowsing = false;
        Rebuild();
    }

    public void Arrange(Box area, float anchor, float size, LyricStyle style, float scale)
    {
        _area = area;
        _anchor = anchor;
        _size = size;
        _style = style;
        _scale = scale;
        _visibleHeight = area.Height;
        Root.Size = area.Size;
        Root.Offset = new Vector3(MathF.Round(area.X * scale) / scale, MathF.Round(area.Y * scale) / scale, 0);
        Rebuild();
    }

    /// <summary>Paints the lines again after their colours or the graphics device changed.</summary>
    public void Repaint(LyricStyle style)
    {
        _style = style;
        foreach (var row in _rows)
        {
            row.Release();
        }

        Update(animate: false);
    }

    /// <summary>Hides words to be remembered. 0 hides nothing.</summary>
    public void SetStep(int step)
    {
        if (step != _step)
        {
            _step = step;
            Repaint(_style);
        }
    }

    /// <param name="index">The line being sung.</param>
    /// <param name="position">Position in the song, which decides when each hidden word appears.</param>
    public void Show(int index, TimeSpan position)
    {
        _into = index >= 0 && index < _lines.Count ? position - _lines[index].Start : TimeSpan.Zero;
        NextReveal = TimeSpan.MaxValue;
        Advance(index);
        if (_step > 0)
        {
            for (var i = 0; i < _rows.Count; i++)
            {
                RevealWords(i);
            }
        }
    }

    private void Advance(int index)
    {
        if (index == _index)
        {
            return;
        }

        // A long jump, such as seeking, would otherwise race through half the song.
        var isNear = Math.Abs(index - _index) <= 6;
        _index = index;
        if (!IsBrowsing)
        {
            Update(isNear);
        }
        else
        {
            UpdateOpacity(true);
        }
    }

    /// <summary>Hides lines below this height, to make room for the controls.</summary>
    public void LimitHeight(float height)
    {
        if (MathF.Abs(height - _visibleHeight) > 0.5f)
        {
            _visibleHeight = height;
            UpdateOpacity(true);
        }
    }

    public void Browse(float distance)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var start = IsBrowsing ? _browse : ScrollFor(FocusRow());
        var last = _rows[^1];
        var lowest = MathF.Min(0, (_area.Height * 0.5f) - last.Top - last.Height);
        _browse = Math.Clamp(start + distance, lowest, _area.Height * 0.3f);
        IsBrowsing = true;
        Update(true);
    }

    public void StopBrowsing()
    {
        if (IsBrowsing)
        {
            IsBrowsing = false;
            Update(true);
        }
    }

    /// <summary>The song position of the line under the pointer, if it has one.</summary>
    public TimeSpan? Hover(Vector2? at)
    {
        var found = at is { } point && _isTimed ? RowAt(point) : -1;
        if (found != _hovered)
        {
            var old = _hovered;
            _hovered = found;
            UpdateOpacity(true);

            // Pointing at a line is how to peek at it.
            RevealWords(old);
            RevealWords(found);
        }

        return found >= 0 ? _lines[found].Start : null;
    }

    public void Dispose()
    {
        ClearRows();
        _strip.Dispose();
        Root.Dispose();
    }

    private void Rebuild()
    {
        ClearRows();
        _hovered = -1;
        if (_lines.Count == 0 || _area.Width < 20 || _area.Height < 10)
        {
            return;
        }

        // One very long line in a small window: make this song's text smaller rather than cutting words off.
        var size = _size;
        Measure(size);
        for (var attempt = 0; attempt < 8 && size > 11 && _rows.Max(static row => row.Height) > _area.Height; attempt++)
        {
            size *= 0.88f;
            Measure(size);
        }

        Update(animate: false);
    }

    private void Measure(float size)
    {
        ClearRows();
        var top = 0f;
        foreach (var line in _lines)
        {
            if (line.IsPause)
            {
                _rows.Add(new Row(string.Empty, top, 0, size));
                continue;
            }

            using var text = CreateText(line.Text, size);
            _rows.Add(new Row(line.Text, top, text.Height, size));
            top += text.Height + (size * LineGap);
        }
    }

    private TextBlock CreateText(string text, float size)
    {
        var isRightToLeft = Script.IsRightToLeft(text, _isRightToLeft);
        return _text.Create(text, _style.Family, size, _style.Weight, _area.Width - 2, 0, _language, isRightToLeft);
    }

    private void Update(bool animate)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var scroll = IsBrowsing ? _browse : ScrollFor(FocusRow());
        CreateNearbyRows(scroll);
        _motion.Slide(_strip, new Vector2(0, MathF.Round(scroll * _scale) / _scale), IsBrowsing ? Motion.Quick : Motion.Scrolling, animate);
        UpdateOpacity(animate);
    }

    private float ScrollFor(int focus)
    {
        var row = _rows[focus];
        var next = NextSungRow(focus + 1);
        var room = _area.Height;
        float top;
        if (_anchor >= 0.5f)
        {
            // Small shapes: centre the current line together with whatever follows and still fits.
            var bottom = row.Top + row.Height;
            while (next >= 0 && _rows[next].Top + _rows[next].Height - row.Top <= room)
            {
                bottom = _rows[next].Top + _rows[next].Height;
                next = NextSungRow(next + 1);
            }

            top = (room - (bottom - row.Top)) / 2;
        }
        else
        {
            // Normally at the same height every time; higher only when the next line is so long it would not fit.
            var needed = next >= 0 ? _rows[next].Top + _rows[next].Height - row.Top : row.Height;
            needed = needed <= room ? needed : row.Height;
            top = Math.Clamp((room * _anchor) - (row.Height / 2), 0, Math.Max(0, room - needed));
        }

        return top - row.Top;
    }

    private void CreateNearbyRows(float scroll)
    {
        var margin = _area.Height * 0.6f;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var isNear = row.Height > 0 && row.Top + row.Height + scroll > -margin && row.Top + scroll < _area.Height + margin;
            if (!isNear)
            {
                row.Release();
            }
            else if (row.Picture is null)
            {
                Paint(row);
                RevealWords(i);
            }
        }
    }

    private void Paint(Row row)
    {
        var overhang = MathF.Ceiling(row.Size * Overhang);
        var picture = new Picture(_device);
        using var text = CreateText(row.Text, row.Size);

        // Only for the few lines being painted; balancing keeps the height that was measured for all of them.
        text.Balance(_area.Width - 2, Script.IsRightToLeft(row.Text, _isRightToLeft));
        var shade = _style.Color;
        var hidden = _isTimed ? HiddenWords.Choose(row.Text, _step) : [];
        picture.Paint(new Vector2(_area.Width + (2 * overhang), row.Height + (2 * overhang)), _scale, canvas =>
            canvas.TextWithout(text, hidden, new Vector2(overhang), shade, _style.Edge)
        );
        picture.Place(new Vector2(-overhang, row.Top - overhang), _scale);
        picture.Visual.Opacity = 0;
        if (_style.Edge is { } edge)
        {
            var shadow = _device.Compositor.CreateDropShadow();
            shadow.Mask = picture.Brush;
            shadow.BlurRadius = 9;
            shadow.Color = edge.ToColor();
            picture.Visual.Shadow = shadow;
        }

        row.Picture = picture;
        row.Opacity = 0;
        row.Words = [.. hidden.Select(word => PaintWord(row, text, word, new Vector2(overhang)))];
        _strip.Children.InsertAtTop(picture.Visual);
    }

    private Word PaintWord(Row row, TextBlock text, WordSpan span, Vector2 origin)
    {
        // Whole pixels, so the word sits exactly in the gap left for it.
        var room = MathF.Ceiling(row.Size * Overhang);
        var bounds = text.BoundsOf(span);
        var corner = origin + bounds.Position - new Vector2(room);
        corner = new Vector2(MathF.Floor(corner.X * _scale), MathF.Floor(corner.Y * _scale)) / _scale;
        var size = bounds.Size + new Vector2((2 * room) + 1);

        var picture = new Picture(_device);
        picture.Paint(size, _scale, canvas => canvas.Word(text, span, origin - corner, _style.Color, _style.Edge));
        picture.Place(corner, _scale);
        picture.Visual.Opacity = 0;

        // A shadow in the colour of the text, cast by the word alone, is a blur that Windows draws by itself.
        var blur = _device.Compositor.CreateDropShadow();
        blur.Mask = picture.Brush;
        blur.Color = _style.Color.ToColor();
        blur.BlurRadius = row.Size * Blur;
        var veil = _device.Compositor.CreateSpriteVisual();
        veil.Size = picture.Visual.Size;
        veil.Offset = picture.Visual.Offset;
        veil.Shadow = blur;
        row.Picture!.Visual.Children.InsertAtTop(veil);
        row.Picture.Visual.Children.InsertAtTop(picture.Visual);
        return new Word(span, picture, veil, blur, row.Size * Blur);
    }

    /// <summary>
    /// Sung lines are readable, coming lines keep their secrets, and the words of the current line appear just after
    /// they are sung.
    /// </summary>
    private void RevealWords(int index)
    {
        if (index < 0 || index >= _rows.Count || _rows[index].Words is not { Count: > 0 } words)
        {
            return;
        }

        if (index < _index || index == _hovered)
        {
            foreach (var word in words)
            {
                Reveal(word);
            }

            return;
        }

        IReadOnlyList<TimeSpan>? times = null;
        if (index == _index)
        {
            TimeSpan? length = index + 1 < _lines.Count ? _lines[index + 1].Start - _lines[index].Start : null;
            times = RevealTimes.For(_lines[index].Text.Length, [.. words.Select(static word => word.Span)], length);
        }

        for (var i = 0; i < words.Count; i++)
        {
            var left = times is null ? TimeSpan.MaxValue : times[i] - _into;
            if (left > Together)
            {
                Hide(words[i]);
                NextReveal = left < NextReveal ? left : NextReveal;
            }
            else
            {
                Reveal(words[i]);
            }
        }

        void Reveal(Word word)
        {
            if (word.IsHidden)
            {
                word.IsHidden = false;
                _motion.Focus(word.Picture.Visual, word.Veil, word.Blur);
            }
        }

        static void Hide(Word word)
        {
            if (word.IsHidden)
            {
                return;
            }

            word.IsHidden = true;
            word.Picture.Visual.StopAnimation(nameof(Visual.Opacity));
            word.Veil.StopAnimation(nameof(Visual.Opacity));
            word.Blur.StopAnimation(nameof(DropShadow.BlurRadius));
            word.Picture.Visual.Opacity = 0;
            word.Veil.Opacity = 1;
            word.Blur.BlurRadius = word.Radius;
        }
    }

    private void UpdateOpacity(bool animate)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var focus = FocusRow();
        var scroll = IsBrowsing ? _browse : ScrollFor(focus);
        var isSung = _index >= 0 && focus == _index;
        var distance = 0;
        for (var i = focus; i < _rows.Count; i++)
        {
            if (_rows[i].Height > 0)
            {
                SetOpacity(i, distance == 0 && !isSung ? 1 : distance);
                distance++;
            }
        }

        distance = -1;
        for (var i = focus - 1; i >= 0; i--)
        {
            if (_rows[i].Height > 0)
            {
                SetOpacity(i, distance--);
            }
        }

        void SetOpacity(int i, int steps)
        {
            var row = _rows[i];
            if (row.Picture is null)
            {
                return;
            }

            var top = row.Top + scroll;
            var fits = top >= -1.5f && top + row.Height <= Math.Min(_area.Height, _visibleHeight) + 1.5f;
            var opacity =
                !fits ? 0
                : i == _hovered ? 1
                : IsBrowsing && steps != 0 ? 0.72f
                : _isTimed ? _style.Strength(LadderStep(steps))
                : 0.88f;
            if (MathF.Abs(row.Opacity - opacity) < 0.005f)
            {
                return;
            }

            row.Opacity = opacity;
            _motion.Fade(row.Picture.Visual, opacity, Motion.Fading, animate);
        }
    }

    /// <summary>How strongly a line is shown by its distance from the current one; negative is already sung.</summary>
    private static float LadderStep(int steps) =>
        steps switch
        {
            0 => 1,
            1 => 0.62f,
            2 => 0.5f,
            > 2 => 0.42f,
            -1 => 0.42f,
            _ => 0.34f,
        };

    private int FocusRow()
    {
        var next = NextSungRow(Math.Max(0, _index));
        if (next >= 0)
        {
            return next;
        }

        for (var i = _rows.Count - 1; i > 0; i--)
        {
            if (_rows[i].Height > 0)
            {
                return i;
            }
        }

        return 0;
    }

    private int NextSungRow(int from)
    {
        for (var i = from; i < _rows.Count; i++)
        {
            if (_rows[i].Height > 0)
            {
                return i;
            }
        }

        return -1;
    }

    private int RowAt(Vector2 point)
    {
        if (!_area.Contains(point) || point.Y - _area.Y > _visibleHeight || _rows.Count == 0)
        {
            return -1;
        }

        var y = point.Y - _area.Y - (IsBrowsing ? _browse : ScrollFor(FocusRow()));
        return _rows.FindIndex(row => row.Opacity > 0 && y >= row.Top - 4 && y < row.Top + row.Height + 4);
    }

    private void ClearRows()
    {
        foreach (var row in _rows)
        {
            row.Release();
        }

        _rows.Clear();
    }

    private sealed class Row(string text, float top, float height, float size)
    {
        public string Text { get; } = text;

        public float Top { get; } = top;

        public float Height { get; } = height;

        public float Size { get; } = size;

        public Picture? Picture { get; set; }

        public float Opacity { get; set; }

        /// <summary>The hidden words of this line.</summary>
        public IReadOnlyList<Word> Words { get; set; } = [];

        public void Release()
        {
            foreach (var word in Words)
            {
                word.Picture.Dispose();
                word.Veil.Dispose();
                word.Blur.Dispose();
            }

            Words = [];
            Picture?.Dispose();
            Picture = null;
            Opacity = 0;
        }
    }

    private sealed class Word(WordSpan span, Picture picture, SpriteVisual veil, DropShadow blur, float radius)
    {
        public WordSpan Span { get; } = span;

        public Picture Picture { get; } = picture;

        public SpriteVisual Veil { get; } = veil;

        public DropShadow Blur { get; } = blur;

        public float Radius { get; } = radius;

        public bool IsHidden { get; set; } = true;
    }
}

/// <param name="Family">Font family.</param>
/// <param name="Weight">Boldness.</param>
/// <param name="Color">Colour at full strength.</param>
/// <param name="Edge">Surrounds the words with this colour when little or no panel separates them from the screen.</param>
/// <param name="Strength">Adjusts how strongly faded lines are shown for the current theme.</param>
internal readonly record struct LyricStyle(string Family, Weight Weight, Shade Color, Shade? Edge, Func<float, float> Strength);
