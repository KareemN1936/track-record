using System.Numerics;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Study;

namespace TrackRecord.Interface;

/// <summary>What the share panel needs from the rest of the app.</summary>
internal interface IShareHost
{
    Palette Palette { get; }

    /// <summary>Font of the large number, as the user chose it.</summary>
    string Family { get; }

    /// <summary>What the last picture lay on. People tend to like one of them.</summary>
    Backdrop Backdrop { get; set; }

    void CloseShare();
}

/// <summary>
/// Shows a picture before it leaves the app, because nobody sends one they have not seen. Names can be taken off it
/// first. Then it can be copied, dragged into a chat, handed to Windows or saved.
/// </summary>
internal sealed class ShareWindow : PanelWindow
{
    private const float PanelWidth = 632;
    private const float PanelHeight = 448;
    private const float PictureWidth = 320;
    private const float PictureScale = PictureWidth / 548.223f;
    private const float RightX = Pad + PictureWidth + 28;
    private const float RightWidth = PanelWidth - RightX - Pad;

    /// <summary>Where a picture waits for the app that takes it.</summary>
    private static readonly string Outbox = Path.Combine(Path.GetTempPath(), "Track Record");

    private static readonly Box Preview = new(Pad, Pad, PictureWidth, 400);

    private readonly GraphicsDevice _device;
    private readonly IShareHost _host;
    private readonly IReadOnlyList<ShareCard> _cards;
    private int _chosen;
    private PictureStyle _style;

    /// <summary>What happened to the picture last, said on the button that did it.</summary>
    private (string Button, string Result)? _done;

    public ShareWindow(
        GraphicsDevice device,
        TextEngine text,
        Motion motion,
        IShareHost host,
        PanelPlace place,
        IReadOnlyList<ShareCard> cards
    )
        : base(device, text, motion, "Track Record share", new Vector2(PanelWidth, PanelHeight))
    {
        _device = device;
        _host = host;
        _cards = cards;
        _style = new PictureStyle(host.Backdrop, true, new HashSet<int>());
        AddItems();
        Open(place);
    }

    protected override Palette Palette => _host.Palette;

    private ShareCard Card => _cards[_chosen];

    private Shade Quiet => Palette.Text.WithAlpha(Palette.Strength(0.66f));

    protected override void Draw(Canvas canvas)
    {
        canvas.Shadow(Preview with { Y = Preview.Y + 2 }, 6, 12, Palette.IsLight ? 0.2f : 0.4f);
        canvas.Clipped(Preview, inside =>
            inside.Scaled(Preview.Position, PictureScale, picture => SharePicture.Draw(picture, Text, Card, _style, _host.Family))
        );
        Write(canvas, "Share", new Box(RightX + 34, 24, 140, 32), Palette.Text, 22, weight: Weight.Semibold);

        // Always at the same place, right above the buttons.
        using var hint = Text.Create(
            "Click a song to hide its name. Drag the picture into a chat or a folder.",
            Text.Interface,
            13,
            Weight.Regular,
            RightWidth
        );
        canvas.Text(hint, new Vector2(RightX, 284 - 16 - hint.Height), Quiet);
    }

    private void AddItems()
    {
        Items.Clear();
        AddPicture();
        AddIcon("\uE72B", 17, new Box(RightX - 9, 23, 34, 34), _host.CloseShare, "Back");

        // What does not apply leaves no gap.
        var y = 76f;
        if (_cards.Count > 1)
        {
            AddKinds(y);
            y += 50;
        }

        AddBackdrops(y);
        y += 46;
        if (Card.Subject.Length > 0)
        {
            Items.Add(
                new Item(
                    new Box(RightX - 8, y, RightWidth + 16, 34),
                    () => Change(_style with { ShowsSubject = !_style.ShowsSubject }),
                    (canvas, item) => DrawToggle(canvas, item, "Show the subject", _style.ShowsSubject)
                )
            );
        }

        AddAction("Copy picture", new Box(RightX, 284, RightWidth, 44), Copy, isMain: true);
        AddAction("Send to\u2026", new Box(RightX, 338, (RightWidth - 10) / 2, 36), Send);
        AddAction("Save", new Box(RightX + ((RightWidth + 10) / 2), 338, (RightWidth - 10) / 2, 36), Save);
        AddAction("Copy as text", new Box(RightX, 384, RightWidth, 36), CopyText);
    }

    private void Change(PictureStyle style)
    {
        _style = style;
        _host.Backdrop = style.Backdrop;
        _done = null;
        AddItems();
    }

    /// <summary>The picture itself, and on it a place for every name that can be hidden.</summary>
    private void AddPicture()
    {
        Items.Add(new Item(Preview, () => Drag(null), static (_, _) => { }) { TakesFocus = false });
        var tabs = SharePicture.TabsOf(Card);
        for (var i = 0; i < tabs.Count; i++)
        {
            if (Card.Tabs[i].IsQuiet)
            {
                continue;
            }

            var index = i;
            var tab = tabs[i];
            var box = new Box(
                Preview.X + (tab.X * PictureScale),
                Preview.Y + (tab.Y * PictureScale),
                tab.Width * PictureScale,
                tab.Height * PictureScale
            );
            Items.Add(
                new Item(
                    box,
                    () => Drag(index),
                    (canvas, item) =>
                    {
                        if (item == Hovered)
                        {
                            canvas.Outline(box, 3, 1.5f, Palette.Text.WithAlpha(0.5));
                        }
                    }
                )
                {
                    TakesFocus = false,
                    Tip = _style.Nameless.Contains(index) ? $"Show {Card.Tabs[index].Title}" : $"Hide {Card.Tabs[index].Title}",
                }
            );
        }
    }

    /// <summary>A press on the picture is the beginning of a drag, or a click on one of its songs.</summary>
    private void Drag(int? song)
    {
        if (DragOut.IsDragging(Handle))
        {
            if (WriteFile(Outbox) is { } path)
            {
                KeepOpen(() => DragOut.Begin(Handle, path));
            }

            return;
        }

        if (song is { } index)
        {
            var nameless = new HashSet<int>(_style.Nameless);
            if (!nameless.Remove(index))
            {
                nameless.Add(index);
            }

            Change(_style with { Nameless = nameless });
        }
    }

    /// <summary>The time or the artist: what someone wants to show is one of the two.</summary>
    private void AddKinds(float y)
    {
        const float width = RightWidth / 2;
        for (var i = 0; i < _cards.Count; i++)
        {
            var index = i;
            var box = new Box(RightX + (i * width), y, width, 34);
            Items.Add(
                new Item(
                    box,
                    () =>
                    {
                        _chosen = index;
                        Change(_style with { Nameless = new HashSet<int>() });
                    },
                    (canvas, item) =>
                    {
                        var isChosen = index == _chosen;
                        if (index == 0)
                        {
                            canvas.Box(new Box(RightX, box.Y, RightWidth, box.Height), 17, Palette.Text.WithAlpha(0.07));
                        }

                        if (isChosen)
                        {
                            canvas.Box(box.Shrink(3), 14, Palette.IsLight ? Shade.White : Palette.Text.WithAlpha(0.18));
                        }

                        WriteCentred(
                            canvas,
                            _cards[index].Name,
                            box with
                            {
                                X = box.X + 12,
                                Width = box.Width - 24,
                            },
                            Palette.Text.WithAlpha(isChosen || item == Hovered ? 1 : 0.7),
                            13.5f,
                            isChosen ? Weight.Semibold : Weight.Regular
                        );
                    }
                )
            );
        }
    }

    private void AddBackdrops(float y)
    {
        var x = RightX;
        foreach (var backdrop in Enum.GetValues<Backdrop>())
        {
            var box = new Box(x, y, 32, 32);
            Items.Add(
                new Item(
                    box,
                    () => Change(_style with { Backdrop = backdrop }),
                    (canvas, item) =>
                    {
                        canvas.Box(box.Shrink(4), 12, SharePicture.DeskOf(Card, backdrop));
                        canvas.Outline(box.Shrink(4), 12, 1, Palette.Text.WithAlpha(0.2));
                        if (_style.Backdrop == backdrop || item == Hovered)
                        {
                            canvas.Outline(box, 16, 2, Palette.Text.WithAlpha(_style.Backdrop == backdrop ? 0.9 : 0.3));
                        }
                    }
                )
                {
                    Tip = backdrop switch
                    {
                        Backdrop.Light => "Light",
                        Backdrop.Dark => "Dark",
                        _ => "In colour",
                    },
                }
            );
            x += 42;
        }
    }

    private void AddAction(string label, Box box, Func<string?> run, bool isMain = false) =>
        Items.Add(
            new Item(
                box,
                () =>
                {
                    if (run() is { } result)
                    {
                        _done = (label, result);
                    }
                },
                (canvas, item) =>
                {
                    var words = _done is { } done && done.Button == label ? done.Result : label;
                    canvas.Box(
                        box,
                        box.Height / 2,
                        isMain ? Palette.Text.WithAlpha(item == Hovered ? 1 : 0.92) : Palette.Text.WithAlpha(item == Hovered ? 0.13 : 0.07)
                    );
                    WriteCentred(
                        canvas,
                        words,
                        box,
                        isMain ? Palette.Surface : Palette.Text,
                        isMain ? 15 : 13.5f,
                        isMain ? Weight.Semibold : Weight.Medium
                    );
                }
            )
        );

    private string Copy()
    {
        var pixels = Render();
        return Clipboard.SetPicture(
            Handle,
            PngFile.Encode(pixels, SharePicture.Width, SharePicture.Height),
            pixels,
            SharePicture.Width,
            SharePicture.Height
        )
            ? "Copied. Now paste it"
            : "Try again";
    }

    private string CopyText() =>
        Clipboard.SetText(Handle, Card.Without(!_style.ShowsSubject, _style.Nameless).ToText()) ? "Text copied" : "Try again";

    private string Save() =>
        WriteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Track Record")) is null
            ? "Not saved"
            : "In Pictures";

    /// <summary>The window of Windows opens a moment later and takes the focus, which must not close this panel.</summary>
    private string? Send()
    {
        if (WriteFile(Outbox) is not { } path)
        {
            return "Try again";
        }

        StayOpen();
        SendLater();
        return null;

        async void SendLater()
        {
            if (!await ShareSheet.OpenAsync(Handle, path, NameOf(Card)))
            {
                _done = ("Send to\u2026", "Not available");
                Refresh();
            }
        }
    }

    /// <summary>
    /// A picture that was sent or dragged has to stay for as long as the other app reads it. After that it is only in
    /// the way, and its name says what someone studied.
    /// </summary>
    public static void RemoveOldFiles()
    {
        try
        {
            if (!Directory.Exists(Outbox))
            {
                return;
            }

            foreach (
                var picture in Directory
                    .EnumerateFiles(Outbox, "*.png")
                    .Where(static path => DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromHours(1))
            )
            {
                File.Delete(picture);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next start tries again.
        }
    }

    private byte[] Render() => SharePicture.Render(_device, Text, Card, _style, _host.Family);

    private string? WriteFile(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, string.Concat(NameOf(Card).Split(Path.GetInvalidFileNameChars())) + ".png");
            File.WriteAllBytes(path, PngFile.Encode(Render(), SharePicture.Width, SharePicture.Height));
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string NameOf(ShareCard card)
    {
        var subject = _style.ShowsSubject && card.Subject.Length > 0 ? card.Subject : card.Instead;
        return $"{card.Headline.Replace(':', '.')} {card.Meaning} {subject}, {card.When}";
    }
}
