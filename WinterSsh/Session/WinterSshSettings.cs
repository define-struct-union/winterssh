using System;
using System.IO;
using System.Text.Json;

namespace WinterSsh.Session;

/// <summary>Optional settings from <c>%APPDATA%\winterssh\settings.json</c>; every value has a default.</summary>
public sealed class WinterSshSettings
{
    /// <summary>Also show the card after a normal logout (Ctrl+D, exit), not only after a lost connection.</summary>
    public bool ShowCardOnLogout { get; set; } = true;

    /// <summary>Connect timeout of the background state query.</summary>
    public int ConnectTimeoutSeconds { get; set; } = 4;

    /// <summary>Pause between state queries while the server is unreachable.</summary>
    public int RetryDelaySeconds { get; set; } = 3;

    /// <summary>Default location of the settings file.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "winterssh", "settings.json");

    /// <summary>Loads the settings; a missing or broken file yields the defaults.</summary>
    public static WinterSshSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (File.Exists(path))
            {
                var options = new JsonSerializerOptions
                {
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                    PropertyNameCaseInsensitive = true,
                };
                return JsonSerializer.Deserialize<WinterSshSettings>(File.ReadAllText(path), options) ?? new WinterSshSettings();
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"winterssh: ignoring invalid settings file {path}: {ex.Message}");
        }

        return new WinterSshSettings();
    }
}
