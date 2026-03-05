namespace ClipForge.Models;

/// <summary>
/// Capture target mode.
/// </summary>
public enum CaptureMode
{
    FullScreen,
    Window,
    Region
}

/// <summary>
/// Type of capture operation.
/// </summary>
public enum CaptureType
{
    /// <summary>Multiple frames (video/GIF).</summary>
    Recording,
    /// <summary>Single frame (static image).</summary>
    Screenshot
}

/// <summary>
/// Recording workflow state.
/// </summary>
public enum RecordingState
{
    Idle,
    Recording,
    Paused,
    Stopped
}
