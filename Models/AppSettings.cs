using System.Collections.Generic;

namespace ClipForge.Models;

/// <summary>
/// Application settings persisted to user's AppData folder.
/// </summary>
public class AppSettings
{
    /// <summary>
    /// Default capture frame rate (FPS). Higher = smoother but larger files.
    /// </summary>
    public int DefaultFrameRate { get; set; } = 30;

    /// <summary>
    /// Default capture mode when starting the app (FullScreen, Window, Region).
    /// </summary>
    public CaptureMode DefaultCaptureMode { get; set; } = CaptureMode.FullScreen;

    /// <summary>
    /// Default capture type when starting the app (Recording or Screenshot).
    /// </summary>
    public CaptureType DefaultCaptureType { get; set; } = CaptureType.Recording;

    /// <summary>
    /// When true, shows frame numbers instead of time-based display in editor.
    /// This is a power-user option; by default we show time (video-centric).
    /// </summary>
    public bool ShowFrameNumbers { get; set; } = false;

    /// <summary>
    /// Quality setting for GIF export (1-100). Higher = better quality but larger files.
    /// </summary>
    public int GifQuality { get; set; } = 80;

    /// <summary>
    /// Quality setting for MP4 export (CRF value, 0-51). Lower = better quality.
    /// </summary>
    public int Mp4Quality { get; set; } = 23;

    /// <summary>
    /// When true, the mouse cursor is captured during screen recording.
    /// </summary>
    public bool RecordMouseCursor { get; set; } = true;

    /// <summary>
    /// Countdown duration in seconds before recording starts (3-15).
    /// </summary>
    public int CountdownSeconds { get; set; } = 3;
    
    /// <summary>
    /// Predefined region sizes for quick selection.
    /// </summary>
    public List<RegionPreset> RegionPresets { get; set; } = new()
    {
        new RegionPreset("1080p", 1920, 1080),
        new RegionPreset("720p", 1280, 720),
        new RegionPreset("Square", 1080, 1080),
        new RegionPreset("Instagram Story", 1080, 1920),
        new RegionPreset("YouTube Thumbnail", 1280, 720),
        new RegionPreset("Chrome/Edge Store Large", 1280, 800),
        new RegionPreset("Chrome/Edge Store Small", 640, 400)
    };
    
    /// <summary>
    /// List of user-created projects for organizing recordings.
    /// Always includes the default project.
    /// </summary>
    public List<Project> Projects { get; set; } = new()
    {
        Project.CreateDefault()
    };
    
    /// <summary>
    /// Currently selected project ID for new captures.
    /// </summary>
    public string SelectedProjectId { get; set; } = "default";
}
