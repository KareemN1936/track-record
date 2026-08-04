using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text.Json;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services;

public sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public JsonSettingsService()
        : this(GetDefaultSettingsPath())
    {
    }

    public JsonSettingsService(string settingsPath)
    {
        SettingsPath = settingsPath ?? throw new ArgumentNullException(nameof(settingsPath));
    }

    public string SettingsPath { get; }

    private static string GetDefaultSettingsPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var settingsDirectory = Path.Combine(localAppData, "SpotifyLyricsOverlay");
        return Path.Combine(settingsDirectory, "settings.json");
    }

    public AppSettings Load()
    {
        if (!File.Exists(SettingsPath))
        {
            return AppSettings.CreateDefault();
        }

        try
        {
            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            return AppSettings.CreateValidated(settings);
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"Could not parse settings file. Defaults will be used. {ex.Message}");
        }
        catch (NotSupportedException ex)
        {
            Debug.WriteLine($"Settings file contains unsupported JSON. Defaults will be used. {ex.Message}");
        }
        catch (IOException ex)
        {
            Debug.WriteLine($"Could not read settings file. Defaults will be used. {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Debug.WriteLine($"Could not access settings file. Defaults will be used. {ex.Message}");
        }
        catch (SecurityException ex)
        {
            Debug.WriteLine($"Could not access settings file due to security restrictions. Defaults will be used. {ex.Message}");
        }

        return AppSettings.CreateDefault();
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var validatedSettings = AppSettings.CreateValidated(settings);
        var settingsDirectory = Path.GetDirectoryName(SettingsPath);
        if (string.IsNullOrWhiteSpace(settingsDirectory))
        {
            return;
        }

        var temporaryPath = Path.Combine(settingsDirectory, $"{Path.GetFileName(SettingsPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            Directory.CreateDirectory(settingsDirectory);
            var json = JsonSerializer.Serialize(validatedSettings, SerializerOptions);
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, SettingsPath, true);
        }
        catch (IOException ex)
        {
            Debug.WriteLine($"Could not save settings file. {ex.Message}");
            DeleteTemporaryFile(temporaryPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            Debug.WriteLine($"Could not access settings path while saving. {ex.Message}");
            DeleteTemporaryFile(temporaryPath);
        }
        catch (SecurityException ex)
        {
            Debug.WriteLine($"Could not save settings due to security restrictions. {ex.Message}");
            DeleteTemporaryFile(temporaryPath);
        }
    }

    private static void DeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine($"Could not delete temporary settings file. {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Debug.WriteLine($"Could not access temporary settings file for deletion. {ex.Message}");
        }
        catch (SecurityException ex)
        {
            Debug.WriteLine($"Could not delete temporary settings file due to security restrictions. {ex.Message}");
        }
    }
}
