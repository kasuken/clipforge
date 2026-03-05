using System.Windows;

namespace ClipForge.Models;

/// <summary>
/// Represents information about a display/monitor for capture selection.
/// </summary>
public class DisplayInfo
{
    /// <summary>
    /// Display name like "Primary Display", "Display 2", etc.
    /// </summary>
    public string Name { get; set; } = string.Empty;
    
    /// <summary>
    /// The display bounds rectangle in screen coordinates.
    /// </summary>
    public Rect Bounds { get; set; }
    
    /// <summary>
    /// Whether this is the primary display.
    /// </summary>
    public bool IsPrimary { get; set; }
    
    /// <summary>
    /// Special flag for the "All Displays" option.
    /// </summary>
    public bool IsAllDisplays { get; set; }
    
    /// <summary>
    /// The device name like \\.\DISPLAY1
    /// </summary>
    public string DeviceName { get; set; } = string.Empty;
    
    /// <summary>
    /// Resolution display string (e.g., "1920 × 1080").
    /// </summary>
    public string ResolutionDisplay => $"{(int)Bounds.Width} × {(int)Bounds.Height}";
    
    /// <summary>
    /// Position display string (e.g., "0, 0").
    /// </summary>
    public string PositionDisplay => $"{(int)Bounds.X}, {(int)Bounds.Y}";
}
