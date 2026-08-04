using System.ComponentModel;
using System.Runtime.CompilerServices;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class OverlaySettingsViewModel : INotifyPropertyChanged
{
    private const double SecondaryLyricFontRatio = 0.65;
    private const double MinimumSecondaryLyricFontSize = 13;

    private double _overlayOpacity;
    private double _currentLyricFontSize;
    private double _overlayWidth;
    private double _overlayHeight;
    private double? _overlayLeft;
    private double? _overlayTop;
    private bool _isAlwaysOnTop;
    private int _visibleLyricLines;
    private int _synchronizationOffsetMilliseconds;
    private bool _isClickThroughEnabled;
    private bool _isOverlayPositionLocked;
    private bool _startMinimizedToTray;

    public OverlaySettingsViewModel(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var validatedSettings = AppSettings.CreateValidated(settings);
        _overlayOpacity = validatedSettings.OverlayOpacity;
        _currentLyricFontSize = validatedSettings.CurrentLyricFontSize;
        _overlayWidth = validatedSettings.OverlayWidth;
        _overlayHeight = validatedSettings.OverlayHeight;
        _overlayLeft = validatedSettings.OverlayLeft;
        _overlayTop = validatedSettings.OverlayTop;
        _isAlwaysOnTop = validatedSettings.IsAlwaysOnTop;
        _visibleLyricLines = validatedSettings.VisibleLyricLines;
        _synchronizationOffsetMilliseconds = validatedSettings.SynchronizationOffsetMilliseconds;
        _isClickThroughEnabled = validatedSettings.IsClickThroughEnabled;
        _isOverlayPositionLocked = validatedSettings.IsOverlayPositionLocked;
        _startMinimizedToTray = validatedSettings.StartMinimizedToTray;
    }

    public double OverlayOpacity
    {
        get => _overlayOpacity;
        set => SetField(ref _overlayOpacity, AppSettings.ClampFinite(value, AppSettings.MinOverlayOpacity, AppSettings.MaxOverlayOpacity, AppSettings.DefaultOverlayOpacity));
    }

    public double CurrentLyricFontSize
    {
        get => _currentLyricFontSize;
        set
        {
            var clampedValue = AppSettings.ClampFinite(value, AppSettings.MinCurrentLyricFontSize, AppSettings.MaxCurrentLyricFontSize, AppSettings.DefaultCurrentLyricFontSize);
            if (SetField(ref _currentLyricFontSize, clampedValue))
            {
                OnPropertyChanged(nameof(SecondaryLyricFontSize));
                OnPropertyChanged(nameof(CurrentLyricFontSizeDisplay));
            }
        }
    }

    public double SecondaryLyricFontSize => Math.Max(MinimumSecondaryLyricFontSize, Math.Round(CurrentLyricFontSize * SecondaryLyricFontRatio, 1));

    public double OverlayWidth
    {
        get => _overlayWidth;
        set => SetField(ref _overlayWidth, AppSettings.ClampFinite(value, AppSettings.MinOverlayWidth, AppSettings.MaxOverlayWidth, AppSettings.DefaultOverlayWidth));
    }

    public double OverlayHeight
    {
        get => _overlayHeight;
        set => SetField(ref _overlayHeight, AppSettings.ClampFinite(value, AppSettings.MinOverlayHeight, AppSettings.MaxOverlayHeight, AppSettings.DefaultOverlayHeight));
    }

    public double? OverlayLeft
    {
        get => _overlayLeft;
        set => SetNullableField(ref _overlayLeft, NormalizeNullableFinite(value));
    }

    public double? OverlayTop
    {
        get => _overlayTop;
        set => SetNullableField(ref _overlayTop, NormalizeNullableFinite(value));
    }

    public bool IsAlwaysOnTop
    {
        get => _isAlwaysOnTop;
        set => SetField(ref _isAlwaysOnTop, value);
    }

    public int VisibleLyricLines
    {
        get => _visibleLyricLines;
        set
        {
            if (SetField(ref _visibleLyricLines, Math.Clamp(value, AppSettings.MinVisibleLyricLines, AppSettings.MaxVisibleLyricLines)))
            {
                OnPropertyChanged(nameof(VisibleLyricLinesDisplay));
            }
        }
    }

    public int SynchronizationOffsetMilliseconds
    {
        get => _synchronizationOffsetMilliseconds;
        set => SetField(ref _synchronizationOffsetMilliseconds, Math.Clamp(value, AppSettings.MinSynchronizationOffsetMilliseconds, AppSettings.MaxSynchronizationOffsetMilliseconds));
    }

    public double SynchronizationOffsetSliderValue
    {
        get => SynchronizationOffsetMilliseconds - AppSettings.MinSynchronizationOffsetMilliseconds;
        set => SynchronizationOffsetMilliseconds = (int)Math.Round(value + AppSettings.MinSynchronizationOffsetMilliseconds);
    }

    public bool IsClickThroughEnabled
    {
        get => _isClickThroughEnabled;
        set => SetField(ref _isClickThroughEnabled, value);
    }

    public bool IsOverlayPositionLocked
    {
        get => _isOverlayPositionLocked;
        set => SetField(ref _isOverlayPositionLocked, value);
    }

    public bool StartMinimizedToTray
    {
        get => _startMinimizedToTray;
        set => SetField(ref _startMinimizedToTray, value);
    }

    public string OverlayOpacityPercentage => $"{Math.Round(OverlayOpacity * 100):0}%";

    public string CurrentLyricFontSizeDisplay => $"{CurrentLyricFontSize:0}";

    public string VisibleLyricLinesDisplay => $"{VisibleLyricLines}";

    public string SynchronizationOffsetDisplay => $"{SynchronizationOffsetMilliseconds:+#;-#;0} ms";

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppSettings ToModel()
    {
        return new AppSettings
        {
            OverlayOpacity = OverlayOpacity,
            CurrentLyricFontSize = CurrentLyricFontSize,
            OverlayWidth = OverlayWidth,
            OverlayHeight = OverlayHeight,
            OverlayLeft = OverlayLeft,
            OverlayTop = OverlayTop,
            IsAlwaysOnTop = IsAlwaysOnTop,
            VisibleLyricLines = VisibleLyricLines,
            SynchronizationOffsetMilliseconds = SynchronizationOffsetMilliseconds,
            IsClickThroughEnabled = IsClickThroughEnabled,
            IsOverlayPositionLocked = IsOverlayPositionLocked,
            StartMinimizedToTray = StartMinimizedToTray
        };
    }

    public void ResetAppearance()
    {
        OverlayOpacity = AppSettings.DefaultOverlayOpacity;
        CurrentLyricFontSize = AppSettings.DefaultCurrentLyricFontSize;
    }

    public void ResetLayout()
    {
        OverlayWidth = AppSettings.DefaultOverlayWidth;
        OverlayHeight = AppSettings.DefaultOverlayHeight;
        OverlayLeft = null;
        OverlayTop = null;
    }

    private bool SetField(ref double field, double value, [CallerMemberName] string? propertyName = null)
    {
        if (field.Equals(value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);

        if (propertyName == nameof(OverlayOpacity))
        {
            OnPropertyChanged(nameof(OverlayOpacityPercentage));
        }

        return true;
    }

    private bool SetField(ref int field, int value, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        if (propertyName == nameof(SynchronizationOffsetMilliseconds))
        {
            OnPropertyChanged(nameof(SynchronizationOffsetDisplay));
            OnPropertyChanged(nameof(SynchronizationOffsetSliderValue));
        }

        return true;
    }

    private bool SetField(ref bool field, bool value, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private bool SetNullableField(ref double? field, double? value, [CallerMemberName] string? propertyName = null)
    {
        if (Nullable.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private static double? NormalizeNullableFinite(double? value)
    {
        return value.HasValue && double.IsFinite(value.Value) ? value.Value : null;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
