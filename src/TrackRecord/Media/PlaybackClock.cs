namespace TrackRecord.Media;

/// <summary>
/// Estimates the song position between the player's occasional reports, so nothing has to poll the player.
/// </summary>
public sealed class PlaybackClock(TimeProvider time)
{
    /// <summary>Small disagreements are reporting jitter. Following them would make lines jump back and forth.</summary>
    private static readonly TimeSpan Jitter = TimeSpan.FromMilliseconds(180);

    private TimeSpan _position;
    private long _since = time.GetTimestamp();

    public bool IsPlaying { get; private set; }

    public TimeSpan Duration { get; private set; }

    public TimeSpan Position
    {
        get
        {
            var position = IsPlaying ? _position + time.GetElapsedTime(_since) : _position;
            return Duration > TimeSpan.Zero && position > Duration ? Duration : position;
        }
    }

    /// <summary>Takes a report from the player.</summary>
    /// <param name="position">Position at the moment the player measured it.</param>
    /// <param name="age">How long ago that was. Reports often arrive several seconds stale.</param>
    /// <param name="isPlaying">Whether the song is moving.</param>
    /// <param name="duration">Length of the song.</param>
    /// <returns>True if the estimate moved enough to need a redraw.</returns>
    public bool Report(TimeSpan position, TimeSpan age, bool isPlaying, TimeSpan duration)
    {
        var expected = Position;
        var wasPlaying = IsPlaying;
        var reported = position + (isPlaying && age > TimeSpan.Zero ? age : TimeSpan.Zero);

        Duration = duration;
        IsPlaying = isPlaying;
        if (wasPlaying && isPlaying && (reported - expected).Duration() < Jitter)
        {
            return false;
        }

        _position = reported < TimeSpan.Zero ? TimeSpan.Zero : reported;
        _since = time.GetTimestamp();
        return true;
    }

    /// <summary>The song stopped or went on, without word yet of the exact position.</summary>
    public void SetPlaying(bool isPlaying)
    {
        if (isPlaying != IsPlaying)
        {
            _position = Position;
            _since = time.GetTimestamp();
            IsPlaying = isPlaying;
        }
    }

    public void Restart(TimeSpan duration)
    {
        _position = TimeSpan.Zero;
        Duration = duration;
        _since = time.GetTimestamp();
    }
}
