using System.Numerics;
using Windows.UI.Composition;

namespace TrackRecord.Rendering;

/// <summary>
/// The app's only movements. Each one is handed to Windows and then ends; nothing here repeats, because a
/// moving window keeps the graphics chip awake even when the app itself does no work.
/// </summary>
internal sealed class Motion
{
    private readonly Compositor _compositor;
    private readonly CompositionEasingFunction _settle;

    public Motion(Compositor compositor)
    {
        _compositor = compositor;
        _settle = compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.7f), new Vector2(0.1f, 1f));
    }

    public static TimeSpan Quick { get; } = TimeSpan.FromMilliseconds(140);

    /// <summary>
    /// What takes over a place waits this long for the other to leave it, so the two are never seen on top of each other.
    /// </summary>
    public static TimeSpan Turn { get; } = TimeSpan.FromMilliseconds(110);

    public static TimeSpan Fading { get; } = TimeSpan.FromMilliseconds(280);

    public static TimeSpan Focusing { get; } = TimeSpan.FromMilliseconds(300);

    public static TimeSpan Scrolling { get; } = TimeSpan.FromMilliseconds(460);

    public static TimeSpan Springing { get; } = TimeSpan.FromMilliseconds(340);

    /// <summary>For a page that opens or gives up a strip of itself.</summary>
    public static TimeSpan Opening { get; } = TimeSpan.FromMilliseconds(420);

    /// <summary>Follows the "animation effects" switch in Windows accessibility settings.</summary>
    public bool Enabled { get; set; } = true;

    public void Fade(Visual visual, float to, TimeSpan duration, bool animate = true, TimeSpan delay = default)
    {
        if (!animate || !Enabled)
        {
            visual.StopAnimation(nameof(Visual.Opacity));
            visual.Opacity = to;
            return;
        }

        using var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1, to, _settle);
        animation.Duration = duration;
        animation.DelayTime = delay;
        visual.StartAnimation(nameof(Visual.Opacity), animation);
    }

    /// <summary>Lets a blurred word come into focus.</summary>
    public void Focus(Visual sharp, Visual blurred, DropShadow blur)
    {
        Fade(sharp, 1, Focusing);
        Fade(blurred, 0, Focusing);
        if (!Enabled)
        {
            return;
        }

        using var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1, 0, _settle);
        animation.Duration = Focusing;
        blur.StartAnimation(nameof(DropShadow.BlurRadius), animation);
    }

    public void Slide(Visual visual, Vector2 to, TimeSpan duration, bool animate = true, TimeSpan delay = default)
    {
        var target = new Vector3(to, 0);
        if (!animate || !Enabled)
        {
            visual.StopAnimation(nameof(Visual.Offset));
            visual.Offset = target;
            return;
        }

        using var animation = _compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(1, target, _settle);
        animation.Duration = duration;
        animation.DelayTime = delay;
        visual.StartAnimation(nameof(Visual.Offset), animation);
    }

    public void Grow(Visual visual, float to)
    {
        var target = new Vector3(to, to, 1);
        if (!Enabled)
        {
            visual.StopAnimation(nameof(Visual.Scale));
            visual.Scale = target;
            return;
        }

        using var animation = _compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(1, target, _settle);
        animation.Duration = Quick;
        visual.StartAnimation(nameof(Visual.Scale), animation);
    }

    public void Stretch(CompositionRoundedRectangleGeometry shape, Vector2 offset, Vector2 size, bool animate = true)
    {
        Go(nameof(shape.Offset), offset, value => shape.Offset = value);
        Go(nameof(shape.Size), size, value => shape.Size = value);

        void Go(string property, Vector2 to, Action<Vector2> set)
        {
            if (!animate || !Enabled)
            {
                shape.StopAnimation(property);
                set(to);
            }
            else
            {
                using var animation = _compositor.CreateVector2KeyFrameAnimation();
                animation.InsertKeyFrame(1, to, _settle);
                animation.Duration = Opening;
                shape.StartAnimation(property, animation);
            }
        }
    }

    /// <summary>Lets something shoot out too far and then back to where it belongs.</summary>
    public void Spring(Visual visual, Vector2 from, Vector2 farthest, Vector2 to, TimeSpan delay)
    {
        visual.Offset = new Vector3(to, 0);
        if (!Enabled)
        {
            return;
        }

        using var animation = _compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(0, new Vector3(from, 0));
        animation.InsertKeyFrame(0.35f, new Vector3(farthest, 0), _settle);
        animation.InsertKeyFrame(1, new Vector3(to, 0), _settle);
        animation.Duration = Springing;
        animation.DelayTime = delay;
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        visual.StartAnimation(nameof(Visual.Offset), animation);
    }

    /// <summary>Moves one side of a clip.</summary>
    /// <param name="clip">What to change.</param>
    /// <param name="side">Name of the side, such as <see cref="InsetClip.BottomInset"/>.</param>
    /// <param name="from">Where to start, or null for where it is now.</param>
    /// <param name="to">Where to end.</param>
    /// <param name="duration">How long it takes.</param>
    /// <param name="delay">How long to wait first.</param>
    /// <param name="animate">Whether to move there or simply be there.</param>
    /// <param name="isLinear">Whether to move at one speed, to keep pace with something else.</param>
    public void Uncover(
        InsetClip clip,
        string side,
        float? from,
        float to,
        TimeSpan duration,
        TimeSpan delay = default,
        bool animate = true,
        bool isLinear = false
    )
    {
        animate &= Enabled;
        using var animation = _compositor.CreateScalarKeyFrameAnimation();
        if (from is { } start)
        {
            animation.InsertKeyFrame(0, start);
        }

        if (isLinear)
        {
            using var steady = _compositor.CreateLinearEasingFunction();
            animation.InsertKeyFrame(1, to, steady);
        }
        else
        {
            animation.InsertKeyFrame(1, to, _settle);
        }

        animation.Duration = animate ? duration : TimeSpan.FromMilliseconds(1);
        animation.DelayTime = animate ? delay : default;
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        clip.StartAnimation(side, animation);
    }

    public void Tint(CompositionColorBrush brush, Shade to, bool animate = true)
    {
        if (!Tint(brush, nameof(CompositionColorBrush.Color), to, animate))
        {
            brush.Color = to.ToColor();
        }
    }

    public void Tint(CompositionColorGradientStop stop, Shade to, bool animate = true)
    {
        if (!Tint(stop, nameof(CompositionColorGradientStop.Color), to, animate))
        {
            stop.Color = to.ToColor();
        }
    }

    /// <returns>False if the caller has to set the colour itself, because there is no animation.</returns>
    private bool Tint(CompositionObject target, string property, Shade to, bool animate)
    {
        if (!animate || !Enabled)
        {
            target.StopAnimation(property);
            return false;
        }

        using var animation = _compositor.CreateColorKeyFrameAnimation();
        animation.InsertKeyFrame(1, to.ToColor(), _settle);
        animation.Duration = Scrolling;
        target.StartAnimation(property, animation);
        return true;
    }
}
