using System.Text.Json;
using System.Text.Json.Serialization;

namespace Island.Core.Settings;

/// <summary>Reads and writes settings.json. A file it cannot understand is renamed, never overwritten.</summary>
public sealed class SettingsStore(string directory)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    private readonly string _path = Path.Combine(directory, "settings.json");

    /// <summary>Raised after settings have been written.</summary>
    public event Action<IslandSettings>? Changed;

    public IslandSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
                return new IslandSettings();

            var loaded = JsonSerializer.Deserialize<IslandSettings>(File.ReadAllText(_path), Json);
            if (loaded is { Version: IslandSettings.CurrentVersion })
                return Clamp(loaded);
        }
        catch (JsonException)
        {
            // Handled below, like an unknown version.
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new IslandSettings(); // may be fine later, so leave it where it is
        }

        SetAside();
        return new IslandSettings();
    }

    /// <exception cref="IOException">The file could not be written; the previous one is unchanged.</exception>
    public void Save(IslandSettings settings)
    {
        var clamped = Clamp(settings);
        Directory.CreateDirectory(directory);

        // Write beside the real file and swap, so an interrupted write cannot leave half a file.
        string temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(clamped, Json));
        if (File.Exists(_path))
            File.Replace(temporary, _path, destinationBackupFileName: null);
        else
            File.Move(temporary, _path);

        Changed?.Invoke(clamped);
    }

    private void SetAside()
    {
        try
        {
            File.Move(_path, _path + ".bad", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The defaults still apply.
        }
    }

    private static IslandSettings Clamp(IslandSettings settings) => settings with
    {
        HorizontalOffset = Math.Clamp(settings.HorizontalOffset, -2000, 2000),
        VerticalOffset = Math.Clamp(settings.VerticalOffset, 0, 200),
        NotificationSeconds = Math.Clamp(settings.NotificationSeconds, 2, 30),
        ClipboardLimit = Math.Clamp(settings.ClipboardLimit, 10, 200),
        Widgets = (settings.Widgets ?? new()).Clamp(),
        LeaveDelayMilliseconds = Math.Clamp(settings.LeaveDelayMilliseconds, 0, 2000),
        HoverPercent = Math.Clamp(settings.HoverPercent, 50, 200),
        SizePercent = Math.Clamp(settings.SizePercent, 80, 120),
        CornerRadius = Math.Clamp(settings.CornerRadius, 8, 36),
        AnimationSpeedPercent = Math.Clamp(settings.AnimationSpeedPercent, 50, 200),
        OpacityPercent = Math.Clamp(settings.OpacityPercent, 60, 100),
        HotkeyLetter = settings.HotkeyLetter is { Length: 1 } k && char.IsAsciiLetter(k[0]) ? k.ToUpperInvariant() : "I",
        MaxPinnedSites = Math.Clamp(settings.MaxPinnedSites, 1, 8),
    };
}
