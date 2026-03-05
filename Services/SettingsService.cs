using System;
using System.IO;
using System.Text.Json;
using ClipForge.Models;

namespace ClipForge.Services;

/// <summary>
/// Manages application settings persistence to %LocalAppData%\ClipForge\settings.json.
/// </summary>
public class SettingsService
{
    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ClipForge");

    private static readonly string SettingsFilePath = Path.Combine(SettingsFolder, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private AppSettings _currentSettings = new();

    /// <summary>
    /// Current application settings.
    /// </summary>
    public AppSettings Settings => _currentSettings;

    /// <summary>
    /// Loads settings from disk. If file doesn't exist, uses defaults.
    /// Merges any missing built-in presets.
    /// </summary>
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                _currentSettings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
                
                // Merge any missing built-in presets
                MergeBuiltInPresets();
            }
            else
            {
                _currentSettings = new AppSettings();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load settings: {ex.Message}");
            _currentSettings = new AppSettings();
        }

        return _currentSettings;
    }
    
    /// <summary>
    /// Ensures all built-in presets exist in settings. Adds any missing ones.
    /// </summary>
    private void MergeBuiltInPresets()
    {
        var builtInPresets = new AppSettings().RegionPresets;
        var existingNames = _currentSettings.RegionPresets.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        
        bool added = false;
        foreach (var preset in builtInPresets)
        {
            if (!existingNames.Contains(preset.Name))
            {
                _currentSettings.RegionPresets.Add(preset);
                added = true;
            }
        }
        
        // Also ensure default project exists
        if (!_currentSettings.Projects.Any(p => p.IsDefault))
        {
            _currentSettings.Projects.Insert(0, Project.CreateDefault());
            added = true;
        }
        
        if (added)
        {
            Save();
        }
    }

    /// <summary>
    /// Saves current settings to disk.
    /// </summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsFolder);
            var json = JsonSerializer.Serialize(_currentSettings, JsonOptions);
            File.WriteAllText(SettingsFilePath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save settings: {ex.Message}");
        }
    }

    /// <summary>
    /// Updates settings and saves to disk.
    /// </summary>
    public void Update(Action<AppSettings> updateAction)
    {
        updateAction(_currentSettings);
        Save();
    }
}
