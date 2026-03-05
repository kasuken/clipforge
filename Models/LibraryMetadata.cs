using System.Text.Json.Serialization;

namespace ClipForge.Models;

/// <summary>
/// Metadata stored alongside saved recordings for persistence.
/// </summary>
public class LibraryMetadata
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;
    
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
    
    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }
    
    [JsonPropertyName("frameCount")]
    public int FrameCount { get; set; }
    
    [JsonPropertyName("frameRate")]
    public int FrameRate { get; set; }
    
    [JsonPropertyName("durationMs")]
    public double DurationMs { get; set; }
    
    [JsonPropertyName("width")]
    public int Width { get; set; }
    
    [JsonPropertyName("height")]
    public int Height { get; set; }
    
    [JsonPropertyName("captureMode")]
    public string CaptureMode { get; set; } = string.Empty;
    
    [JsonPropertyName("projectId")]
    public string ProjectId { get; set; } = "default";
    
    /// <summary>
    /// Convert metadata to a LibraryItem for display.
    /// </summary>
    public LibraryItem ToLibraryItem(string folderPath, string thumbnailPath)
    {
        return new LibraryItem
        {
            Id = Id,
            Name = Name,
            CreatedAt = CreatedAt,
            FrameCount = FrameCount,
            FrameRate = FrameRate,
            Duration = TimeSpan.FromMilliseconds(DurationMs),
            Width = Width,
            Height = Height,
            CaptureMode = Enum.TryParse<CaptureMode>(CaptureMode, out var mode) ? mode : Models.CaptureMode.FullScreen,
            FolderPath = folderPath,
            ThumbnailPath = thumbnailPath,
            ProjectId = ProjectId
        };
    }
    
    /// <summary>
    /// Create metadata from a recording session.
    /// </summary>
    public static LibraryMetadata FromSession(RecordingSession session, string id, string name, string projectId = "default")
    {
        var firstFrame = session.Frames.FirstOrDefault();
        return new LibraryMetadata
        {
            Id = id,
            Name = name,
            CreatedAt = session.StartTime,
            FrameCount = session.Frames.Count,
            FrameRate = session.FrameRate,
            DurationMs = session.Duration.TotalMilliseconds,
            Width = firstFrame?.Width ?? 0,
            Height = firstFrame?.Height ?? 0,
            CaptureMode = session.Mode.ToString(),
            ProjectId = projectId
        };
    }
}
