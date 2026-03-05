namespace ClipForge.Models;

/// <summary>
/// Represents a predefined region size for capture.
/// </summary>
public class RegionPreset
{
    /// <summary>
    /// Display name for the preset (e.g., "1080p", "YouTube Thumbnail").
    /// </summary>
    public string Name { get; set; } = "";
    
    /// <summary>
    /// Width in pixels.
    /// </summary>
    public int Width { get; set; }
    
    /// <summary>
    /// Height in pixels.
    /// </summary>
    public int Height { get; set; }
    
    /// <summary>
    /// Display string for UI.
    /// </summary>
    public string DisplayText => $"{Name} ({Width} × {Height})";
    
    public RegionPreset() { }
    
    public RegionPreset(string name, int width, int height)
    {
        Name = name;
        Width = width;
        Height = height;
    }
}
