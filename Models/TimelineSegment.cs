using System.Windows;
using System.Windows.Media;

namespace ClipForge.Models;

/// <summary>
/// Represents a segment of the timeline that can be selected and deleted.
/// </summary>
public class TimelineSegment
{
    public int Index { get; set; }
    public int StartFrame { get; set; }
    public int EndFrame { get; set; }
    public int FrameCount => EndFrame - StartFrame + 1;
    
    // Visual properties for display
    public double Width { get; set; }
    public Thickness Margin { get; set; }
    public Brush Background { get; set; } = Brushes.DodgerBlue;
    public Brush BorderBrush { get; set; } = Brushes.Transparent;
    
    /// <summary>
    /// Display label - can be set to time-based or frame-based depending on settings.
    /// </summary>
    public string Label { get; set; } = "";
    
    public bool IsSelected { get; set; }
    
    public void SetSelected(bool selected)
    {
        IsSelected = selected;
        if (selected)
        {
            Background = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD4)); // Accent blue
            BorderBrush = Brushes.White;
        }
        else
        {
            Background = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60)); // Gray
            BorderBrush = Brushes.Transparent;
        }
    }
}
