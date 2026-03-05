using System.Collections.ObjectModel;
using ClipForge.Models.Annotations;

namespace ClipForge.Models;

public class RecordingSession
{
    public List<RecordingFrame> Frames { get; set; } = new();
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int FrameRate { get; set; } = 15;
    public CaptureMode Mode { get; set; }
    public System.Windows.Rect CaptureRegion { get; set; }
    
    /// <summary>
    /// Annotations stored per frame index. For single-frame screenshots, use frame 0.
    /// </summary>
    public Dictionary<int, List<ShapeAnnotation>> FrameAnnotations { get; set; } = new();
    
    public TimeSpan Duration => EndTime.HasValue 
        ? EndTime.Value - StartTime 
        : TimeSpan.Zero;
        
    public int TrimStartFrame { get; set; } = 0;
    public int TrimEndFrame { get; set; } = -1; // -1 means use last frame
    
    public IEnumerable<RecordingFrame> GetTrimmedFrames()
    {
        int endFrame = TrimEndFrame < 0 ? Frames.Count - 1 : TrimEndFrame;
        return Frames.Skip(TrimStartFrame).Take(endFrame - TrimStartFrame + 1);
    }
    
    /// <summary>
    /// Gets annotations for a specific frame, creating an empty list if none exist.
    /// </summary>
    public List<ShapeAnnotation> GetAnnotationsForFrame(int frameIndex)
    {
        if (!FrameAnnotations.TryGetValue(frameIndex, out var list))
        {
            list = new List<ShapeAnnotation>();
            FrameAnnotations[frameIndex] = list;
        }
        return list;
    }
    
    /// <summary>
    /// Sets annotations for a specific frame.
    /// </summary>
    public void SetAnnotationsForFrame(int frameIndex, IEnumerable<ShapeAnnotation> annotations)
    {
        FrameAnnotations[frameIndex] = annotations.ToList();
    }
    
    /// <summary>
    /// Checks if any frame has annotations.
    /// </summary>
    public bool HasAnnotations => FrameAnnotations.Any(kvp => kvp.Value.Count > 0);
}
