namespace ClipForge.Models;

public class RecordingFrame
{
    public byte[] ImageData { get; set; } = Array.Empty<byte>();
    public int Width { get; set; }
    public int Height { get; set; }
    public TimeSpan Timestamp { get; set; }
    public int Stride { get; set; }
}
