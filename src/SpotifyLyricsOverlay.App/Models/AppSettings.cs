namespace SpotifyLyricsOverlay.App.Models;

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public const double MinOverlayOpacity = 0.35;
    public const double MaxOverlayOpacity = 1.00;
    public const double DefaultOverlayOpacity = 0.85;

    public const double MinCurrentLyricFontSize = 18;
    public const double MaxCurrentLyricFontSize = 72;
    public const double DefaultCurrentLyricFontSize = 34;

    public const double MinOverlayWidth = 360;
    public const double MaxOverlayWidth = 1200;
    public const double DefaultOverlayWidth = 680;

    public const double MinOverlayHeight = 160;
    public const double MaxOverlayHeight = 800;
    public const double DefaultOverlayHeight = 230;

    public const int MinVisibleLyricLines = 1;
    public const int MaxVisibleLyricLines = 5;
    public const int DefaultVisibleLyricLines = 3;

    public const int MinSynchronizationOffsetMilliseconds = -5000;
    public const int MaxSynchronizationOffsetMilliseconds = 5000;
    public const int DefaultSynchronizationOffsetMilliseconds = 0;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public double OverlayOpacity { get; set; } = DefaultOverlayOpacity;

    public double CurrentLyricFontSize { get; set; } = DefaultCurrentLyricFontSize;

    public double OverlayWidth { get; set; } = DefaultOverlayWidth;

    public double OverlayHeight { get; set; } = DefaultOverlayHeight;

    public double? OverlayLeft { get; set; }

    public double? OverlayTop { get; set; }

    public bool IsAlwaysOnTop { get; set; } = true;

    public int VisibleLyricLines { get; set; } = DefaultVisibleLyricLines;

    public int SynchronizationOffsetMilliseconds { get; set; } = DefaultSynchronizationOffsetMilliseconds;

    public bool IsClickThroughEnabled { get; set; }

    public bool IsOverlayPositionLocked { get; set; }

    public bool StartMinimizedToTray { get; set; }

    public static AppSettings CreateDefault()
    {
        return new AppSettings();
    }

    public static AppSettings CreateValidated(AppSettings? settings)
    {
        if (settings is null)
        {
            return CreateDefault();
        }

        var overlayLeft = NormalizeNullableFinite(settings.OverlayLeft);
        var overlayTop = NormalizeNullableFinite(settings.OverlayTop);
        if (!overlayLeft.HasValue || !overlayTop.HasValue)
        {
            overlayLeft = null;
            overlayTop = null;
        }

        return new AppSettings
        {
            SchemaVersion = CurrentSchemaVersion,
            OverlayOpacity = ClampFinite(settings.OverlayOpacity, MinOverlayOpacity, MaxOverlayOpacity, DefaultOverlayOpacity),
            CurrentLyricFontSize = ClampFinite(settings.CurrentLyricFontSize, MinCurrentLyricFontSize, MaxCurrentLyricFontSize, DefaultCurrentLyricFontSize),
            OverlayWidth = ClampFinite(settings.OverlayWidth, MinOverlayWidth, MaxOverlayWidth, DefaultOverlayWidth),
            OverlayHeight = ClampFinite(settings.OverlayHeight, MinOverlayHeight, MaxOverlayHeight, DefaultOverlayHeight),
            OverlayLeft = overlayLeft,
            OverlayTop = overlayTop,
            IsAlwaysOnTop = settings.IsAlwaysOnTop,
            VisibleLyricLines = Math.Clamp(settings.VisibleLyricLines, MinVisibleLyricLines, MaxVisibleLyricLines),
            SynchronizationOffsetMilliseconds = Math.Clamp(settings.SynchronizationOffsetMilliseconds, MinSynchronizationOffsetMilliseconds, MaxSynchronizationOffsetMilliseconds),
            IsClickThroughEnabled = settings.IsClickThroughEnabled,
            IsOverlayPositionLocked = settings.IsOverlayPositionLocked,
            StartMinimizedToTray = settings.StartMinimizedToTray
        };
    }

    public static double ClampFinite(double value, double minimum, double maximum, double fallback)
    {
        if (!double.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, minimum, maximum);
    }

    private static double? NormalizeNullableFinite(double? value)
    {
        return value.HasValue && double.IsFinite(value.Value) ? value.Value : null;
    }
}
