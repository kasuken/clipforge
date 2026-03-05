using CommunityToolkit.Mvvm.ComponentModel;

namespace ClipForge.Models;

/// <summary>
/// Represents a saved recording in the library.
/// </summary>
public partial class LibraryItem : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    
    /// <summary>
    /// The project this item belongs to.
    /// </summary>
    public string ProjectId { get; set; } = "default";
    
    public int FrameCount { get; set; }
    public int FrameRate { get; set; }
    public TimeSpan Duration { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public CaptureMode CaptureMode { get; set; }
    
    /// <summary>
    /// Path to the folder containing this recording's data.
    /// </summary>
    public string FolderPath { get; set; } = string.Empty;
    
    /// <summary>
    /// Path to the thumbnail image for quick preview.
    /// </summary>
    public string ThumbnailPath { get; set; } = string.Empty;
    
    /// <summary>
    /// Whether this item is currently selected in the UI.
    /// </summary>
    [ObservableProperty]
    private bool _isSelected;
    
    /// <summary>
    /// Human-readable duration string.
    /// </summary>
    public string DurationDisplay => Duration.ToString(@"mm\:ss\.ff");
    
    /// <summary>
    /// Human-readable created date string.
    /// </summary>
    public string CreatedAtDisplay => CreatedAt.ToString("MMM d, yyyy h:mm tt");
    
    /// <summary>
    /// Resolution display string.
    /// </summary>
    public string ResolutionDisplay => $"{Width} × {Height}";
}
