using System.Numerics;
using TrackRecord.Rendering;
using Windows.UI.Composition;

namespace TrackRecord.Interface;

public enum Command
{
    Previous,
    PlayPause,
    Next,
    Study,
    Options,
    Hide,

    /// <summary>Stops or continues the clock of the session; the music goes on.</summary>
    Pause,
    Finish,

    /// <summary>The two answers to "Ready when you are".</summary>
    StartAgain,
    NotNow,
}

/// <summary>
/// The buttons and the progress line that appear under the pointer. During a session the same places hold what is needed
/// then: pausing and finishing instead of starting and the options.
/// </summary>
internal sealed class ControlBar : IDisposable
{
    private const string PreviousIcon = "\uF8AC";
    private const string NextIcon = "\uF8AD";
    private const string PlayIcon = "\uF5B0";
    private const string PauseIcon = "\uF8AE";
    private const string StudyIcon = "\uE7BE";
    private const string PauseSessionIcon = "\uE916";
    private const string FinishIcon = "\uE73E";

    /// <summary>Wider buttons say what they do instead of showing an icon.</summary>
    private const float WidestIcon = 44;
    private const string OptionsIcon = "\uE712";
    private const string HideIcon = "\uE921";

    private readonly GraphicsDevice _device;
    private readonly TextEngine _text;
    private readonly Motion _motion;
    private readonly Button[] _buttons;
    private readonly Picture _time;
    private readonly SpriteVisual _rail;
    private readonly SpriteVisual _fill;
    private readonly CompositionColorBrush _railBrush;
    private readonly CompositionColorBrush _fillBrush;

    private Palette? _palette;
    private Box _railBox;
    private Box _timeBox;
    private float _scale = 1;
    private bool _isPlaying;
    private bool _isStudying;
    private bool _isSessionPaused;
    private bool _isBreak;
    private string _timeText = string.Empty;
    private Command? _hovered;

    public ControlBar(GraphicsDevice device, TextEngine text, Motion motion)
    {
        _device = device;
        _text = text;
        _motion = motion;
        var compositor = device.Compositor;
        Root = compositor.CreateContainerVisual();
        Root.Opacity = 0;
        _railBrush = compositor.CreateColorBrush();
        _fillBrush = compositor.CreateColorBrush();
        _rail = compositor.CreateSpriteVisual();
        _rail.Brush = _railBrush;
        _fill = compositor.CreateSpriteVisual();
        _fill.Brush = _fillBrush;
        _time = new Picture(device);
        Root.Children.InsertAtTop(_rail);
        Root.Children.InsertAtTop(_fill);
        Root.Children.InsertAtTop(_time.Visual);
        _buttons =
        [
            .. ((Command[])[Command.Previous, Command.PlayPause, Command.Next, Command.Study, Command.Options, Command.Hide]).Select(
                command => new Button(command, new Picture(device))
            ),
        ];
        foreach (var button in _buttons)
        {
            Root.Children.InsertAtTop(button.Picture.Visual);
        }
    }

    public ContainerVisual Root { get; }

    public void Arrange(ControlLayout layout, Palette palette, float scale)
    {
        _palette = palette;
        _scale = scale;
        _buttons[(int)Command.Previous].Box = layout.Previous;
        _buttons[(int)Command.PlayPause].Box = layout.PlayPause;
        _buttons[(int)Command.Next].Box = layout.Next;
        _buttons[(int)Command.Study].Box = layout.Study;
        _buttons[(int)Command.Options].Box = layout.Options;
        _buttons[(int)Command.Hide].Box = layout.Hide;
        _railBox = layout.Rail;
        _timeBox = layout.Time;
        _rail.IsVisible = _fill.IsVisible = _railBox.Width > 0;
        _time.Visual.IsVisible = false;
        _rail.Size = _railBox.Size;
        _rail.Offset = new Vector3(_railBox.Position, 0);
        _fill.Offset = _rail.Offset;
        _railBrush.Color = palette.Text.WithAlpha(0.22).ToColor();
        _fillBrush.Color = palette.Accent.ToColor();
        _timeText = string.Empty;
        foreach (var button in _buttons)
        {
            Paint(button);
        }
    }

    public void SetPlaying(bool isPlaying)
    {
        if (_isPlaying != isPlaying)
        {
            _isPlaying = isPlaying;
            Paint(_buttons[(int)Command.PlayPause]);
        }
    }

    /// <param name="isStudying">Whether a session is going on.</param>
    /// <param name="isPaused">Whether its clock stands still.</param>
    /// <param name="isBreak">Whether it is time for a break.</param>
    public void SetSession(bool isStudying, bool isPaused, bool isBreak)
    {
        if ((_isStudying, _isSessionPaused, _isBreak) == (isStudying, isPaused, isBreak))
        {
            return;
        }

        (_isStudying, _isSessionPaused, _isBreak) = (isStudying, isPaused, isBreak);

        // Finishing takes the place that exists at every size.
        _buttons[(int)Command.Study].Command =
            isStudying ? Command.Pause
            : isBreak ? Command.StartAgain
            : Command.Study;
        _buttons[(int)Command.Options].Command = isStudying ? Command.Finish : Command.Options;
        Paint(_buttons[(int)Command.Study]);
        Paint(_buttons[(int)Command.Options]);
    }

    public void SetPosition(TimeSpan position, TimeSpan duration)
    {
        if (_railBox.Width <= 0)
        {
            return;
        }

        var part = duration > TimeSpan.Zero ? (float)Math.Clamp(position / duration, 0, 1) : 0;
        _fill.Size = new Vector2(_railBox.Width * part, _railBox.Height);
        SetTime(
            duration <= TimeSpan.Zero ? string.Empty
            : _timeBox.Width < ControlLayout.FullTime ? Format(position)
            : $"{Format(position)} / {Format(duration)}"
        );
    }

    private void SetTime(string text)
    {
        if (text == _timeText || _timeBox.Width <= 0 || _palette is null)
        {
            return;
        }

        _timeText = text;
        using var block = _text.Create(text, _text.Interface, 12, Weight.Regular, _timeBox.Width, 1);
        _time.Visual.IsVisible = text.Length > 0;
        var shade = _palette.Text.WithAlpha(0.72);
        _time.Paint(_timeBox.Size, _scale, canvas => canvas.Text(block, new Vector2(0, 1), shade));
        _time.Place(_timeBox.Position, _scale);
    }

    public Command? CommandAt(Vector2 at) => _buttons.FirstOrDefault(button => button.Box.Contains(at))?.Command;

    public Box BoxOf(Command command) => Array.Find(_buttons, button => button.Command == command)?.Box ?? Box.Empty;

    /// <summary>What a button does, in words.</summary>
    public string Describe(Command command) =>
        command switch
        {
            Command.Previous => "Previous song",
            Command.PlayPause => _isPlaying ? "Pause the music" : "Play",
            Command.Next => "Next song",
            Command.Study => "Study",
            Command.StartAgain => "End the break and start",
            Command.Pause => _isSessionPaused ? "Continue the session" : "Pause the session",
            Command.Finish => "Finish the session",
            Command.Options => "Options",
            _ => "Hide",
        };

    /// <summary>How far along the progress line a point is, or null if it is not on the line.</summary>
    public double? ProgressAt(Vector2 at)
    {
        var target = new Box(_railBox.X, _railBox.Y - 8, _railBox.Width, _railBox.Height + 14);
        return _railBox.Width > 0 && target.Contains(at) ? (at.X - _railBox.X) / _railBox.Width : null;
    }

    public void Hover(Command? command)
    {
        if (command == _hovered)
        {
            return;
        }

        foreach (var button in _buttons)
        {
            if ((button.Command == command || button.Command == _hovered) && button.Box.Width <= WidestIcon)
            {
                _motion.Grow(button.Picture.Visual, button.Command == command ? 1.12f : 1);
            }
        }

        var old = _hovered;
        _hovered = command;
        foreach (var button in _buttons)
        {
            if (button.Box.Width > WidestIcon && (button.Command == command || button.Command == old))
            {
                Paint(button);
            }
        }
    }

    public void Dispose()
    {
        foreach (var button in _buttons)
        {
            button.Picture.Dispose();
        }

        _time.Dispose();
        _rail.Dispose();
        _fill.Dispose();
        Root.Dispose();
    }

    private static string Format(TimeSpan time) => time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");

    private void Paint(Button button)
    {
        button.Picture.Visual.IsVisible = button.Box.Width > 0;
        if (_palette is null || button.Box.Width <= 0)
        {
            return;
        }

        if (button.Box.Width > WidestIcon)
        {
            PaintWords(button, _palette);
            return;
        }

        var isMain = button.Command == Command.PlayPause;
        var icon = button.Command switch
        {
            Command.Previous => PreviousIcon,
            Command.Next => NextIcon,
            Command.Study or Command.StartAgain => StudyIcon,
            Command.Pause => PauseSessionIcon,
            Command.Finish => FinishIcon,
            Command.Options => OptionsIcon,
            Command.Hide => HideIcon,
            _ => _isPlaying ? PauseIcon : PlayIcon,
        };
        var ink =
            isMain ? _palette.Surface
            : button.Command == Command.Pause && _isSessionPaused ? _palette.Accent
            : _palette.Text;
        var disc = _palette.Text;
        const float iconSize = 16;
        using var glyph = _text.Create(icon, _text.Icons, iconSize, Weight.Regular, 60, 1);
        var size = button.Box.Size;
        var corner = new Vector2(MathF.Round((size.X - glyph.Width) / 2), (size.Y - iconSize) / 2);
        button.Picture.Paint(size, _scale, canvas =>
        {
            if (isMain)
            {
                canvas.Box(new Box(0, 0, size.X, size.Y), size.X / 2, disc);
            }

            canvas.Text(glyph, corner, ink);
        });
        button.Picture.Place(button.Box.Position, _scale);
        button.Picture.Visual.CenterPoint = new Vector3(size / 2, 0);
    }

    private void PaintWords(Button button, Palette palette)
    {
        var label = button.Command switch
        {
            Command.Finish => "Finish",
            Command.StartAgain => "Start now",
            Command.Study => "Study",
            _ => _isSessionPaused ? "Continue" : "Pause",
        };

        // Going on is the one thing left to do while everything stands still.
        var isMain = button.Command == Command.StartAgain || (button.Command == Command.Pause && _isSessionPaused);
        var isHovered = button.Command == _hovered;
        var size = button.Box.Size;
        using var text = _text.Create(label, _text.Interface, 13.5f, Weight.Semibold, size.X, 1);
        button.Picture.Paint(size, _scale, canvas =>
        {
            canvas.Box(
                new Box(0, 0, size.X, size.Y),
                size.Y / 2,
                palette.Text.WithAlpha(
                    isMain ? (isHovered ? 1 : 0.92)
                    : isHovered ? 0.22
                    : 0.13
                )
            );
            canvas.Text(
                text,
                new Vector2((size.X - text.Width) / 2, (size.Y - text.Height) / 2),
                isMain ? palette.Surface.WithAlpha(1) : palette.Text
            );
        });
        button.Picture.Place(button.Box.Position, _scale);
        button.Picture.Visual.Scale = Vector3.One;
    }

    private sealed class Button(Command command, Picture picture)
    {
        public Command Command { get; set; } = command;

        public Picture Picture { get; } = picture;

        public Box Box { get; set; }
    }
}
