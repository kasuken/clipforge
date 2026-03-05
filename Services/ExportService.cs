using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClipForge.Models;
using ClipForge.Models.Annotations;
using ClipForge.Helpers;
using ImageMagick;

namespace ClipForge.Services;

public class ExportService
{
    public event EventHandler<int>? ProgressChanged;
    
    /// <summary>
    /// Renders a frame with its annotations baked in.
    /// </summary>
    private byte[] RenderFrameWithAnnotations(RecordingFrame frame, List<ShapeAnnotation> annotations)
    {
        if (annotations.Count == 0)
            return frame.ImageData;
        
        // Create base bitmap from frame data
        var baseBitmap = ImageHelpers.CreateBitmapSourceFromFrame(frame);
        
        // Create DrawingVisual for compositing
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // Draw the base image
            dc.DrawImage(baseBitmap, new Rect(0, 0, frame.Width, frame.Height));
            
            // Draw each annotation
            foreach (var annotation in annotations.OrderBy(a => a.ZIndex))
            {
                DrawAnnotation(dc, annotation);
            }
        }
        
        // Render to a new bitmap
        var target = new RenderTargetBitmap(
            frame.Width, frame.Height,
            96, 96,
            PixelFormats.Pbgra32);
        target.Render(visual);
        
        // Convert back to BGRA byte array
        var outputStride = frame.Width * 4;
        var outputData = new byte[frame.Height * outputStride];
        target.CopyPixels(outputData, outputStride, 0);
        
        return outputData;
    }
    
    /// <summary>
    /// Draws an annotation onto a DrawingContext.
    /// </summary>
    private void DrawAnnotation(DrawingContext dc, ShapeAnnotation annotation)
    {
        var strokeBrush = new SolidColorBrush(annotation.StrokeColor);
        var fillBrush = annotation.FillColor.A > 0 
            ? new SolidColorBrush(annotation.FillColor) 
            : null;
        var pen = new Pen(strokeBrush, annotation.StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        
        var x = Math.Min(annotation.StartPoint.X, annotation.EndPoint.X);
        var y = Math.Min(annotation.StartPoint.Y, annotation.EndPoint.Y);
        var width = Math.Abs(annotation.EndPoint.X - annotation.StartPoint.X);
        var height = Math.Abs(annotation.EndPoint.Y - annotation.StartPoint.Y);
        
        switch (annotation)
        {
            case RectangleAnnotation rect:
                if (rect.CornerRadius > 0)
                {
                    var geometry = new RectangleGeometry(
                        new Rect(x, y, width, height),
                        rect.CornerRadius, rect.CornerRadius);
                    dc.DrawGeometry(fillBrush, pen, geometry);
                }
                else
                {
                    dc.DrawRectangle(fillBrush, pen, new Rect(x, y, width, height));
                }
                break;
                
            case EllipseAnnotation:
                var centerX = x + width / 2;
                var centerY = y + height / 2;
                dc.DrawEllipse(fillBrush, pen, new Point(centerX, centerY), width / 2, height / 2);
                break;
                
            case ArrowAnnotation arrow:
                DrawArrow(dc, annotation.StartPoint, annotation.EndPoint, pen, strokeBrush, arrow.ArrowHeadSize);
                break;
                
            case LineAnnotation:
                dc.DrawLine(pen, annotation.StartPoint, annotation.EndPoint);
                break;
        }
    }
    
    /// <summary>
    /// Draws an arrow with arrowhead.
    /// </summary>
    private void DrawArrow(DrawingContext dc, Point start, Point end, Pen pen, Brush headBrush, double headSize)
    {
        // Draw the line
        dc.DrawLine(pen, start, end);
        
        // Draw arrowhead
        var direction = end - start;
        var length = direction.Length;
        if (length > 0)
        {
            direction.Normalize();
            var perpendicular = new Vector(-direction.Y, direction.X);
            var arrowBase = end - direction * headSize;
            var arrowLeft = arrowBase + perpendicular * (headSize / 2);
            var arrowRight = arrowBase - perpendicular * (headSize / 2);
            
            var arrowHead = new StreamGeometry();
            using (var ctx = arrowHead.Open())
            {
                ctx.BeginFigure(end, true, true);
                ctx.LineTo(arrowLeft, true, true);
                ctx.LineTo(arrowRight, true, true);
            }
            arrowHead.Freeze();
            dc.DrawGeometry(headBrush, null, arrowHead);
        }
    }
    
    public async Task ExportToGifAsync(RecordingSession session, string outputPath, int quality = 80, CancellationToken ct = default)
    {
        var frames = session.GetTrimmedFrames().ToList();
        if (frames.Count == 0)
            throw new InvalidOperationException("No frames to export");
        
        int frameDelay = 100 / session.FrameRate; // centiseconds for GIF
        
        using var collection = new MagickImageCollection();
        
        // Get the frame index offset for trimmed frames
        int frameIndexOffset = session.TrimStartFrame;
        
        for (int i = 0; i < frames.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            
            var frame = frames[i];
            var originalFrameIndex = frameIndexOffset + i;
            var annotations = session.GetAnnotationsForFrame(originalFrameIndex);
            
            // Render frame with annotations baked in
            var frameData = RenderFrameWithAnnotations(frame, annotations);
            
            var settings = ImageHelpers.CreateMagickReadSettings(frame.Width, frame.Height);
            
            var image = new MagickImage(frameData, settings);
            image.AnimationDelay = (uint)frameDelay;
            image.GifDisposeMethod = GifDisposeMethod.Background;
            
            // Optimize colors for better GIF quality
            image.Quantize(new QuantizeSettings 
            { 
                Colors = 256,
                DitherMethod = DitherMethod.FloydSteinberg
            });
            
            collection.Add(image);
            
            ProgressChanged?.Invoke(this, (int)((i + 1.0) / frames.Count * 50));
        }
        
        // Optimize GIF
        collection.Optimize();
        ProgressChanged?.Invoke(this, 75);
        
        await Task.Run(() => collection.Write(outputPath, MagickFormat.Gif), ct);
        ProgressChanged?.Invoke(this, 100);
    }
    
    public async Task ExportToMp4Async(RecordingSession session, string outputPath, CancellationToken ct = default)
    {
        // For MP4, we'll write individual frames and suggest using FFmpeg
        // This is a simplified version - could be enhanced with actual FFmpeg integration
        
        var frames = session.GetTrimmedFrames().ToList();
        if (frames.Count == 0)
            throw new InvalidOperationException("No frames to export");
        
        var tempDir = Path.Combine(Path.GetTempPath(), $"ClipForge_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        
        // Get the frame index offset for trimmed frames
        int frameIndexOffset = session.TrimStartFrame;
        
        try
        {
            // Write frames as PNG files
            for (int i = 0; i < frames.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                
                var frame = frames[i];
                var originalFrameIndex = frameIndexOffset + i;
                var annotations = session.GetAnnotationsForFrame(originalFrameIndex);
                
                // Render frame with annotations baked in
                var frameData = RenderFrameWithAnnotations(frame, annotations);
                
                var settings = ImageHelpers.CreateMagickReadSettings(frame.Width, frame.Height);
                
                using var image = new MagickImage(frameData, settings);
                var framePath = Path.Combine(tempDir, $"frame_{i:D6}.png");
                await Task.Run(() => image.Write(framePath, MagickFormat.Png), ct);
                
                ProgressChanged?.Invoke(this, (int)((i + 1.0) / frames.Count * 80));
            }
            
            // Use FFmpeg if available, otherwise fallback to GIF-like format
            var ffmpegPath = FindFFmpeg();
            if (!string.IsNullOrEmpty(ffmpegPath))
            {
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = $"-y -framerate {session.FrameRate} -i \"{tempDir}\\frame_%06d.png\" -c:v libx264 -pix_fmt yuv420p \"{outputPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                
                using var process = System.Diagnostics.Process.Start(startInfo);
                if (process != null)
                {
                    await process.WaitForExitAsync(ct);
                }
            }
            else
            {
                // Fallback: save as animated WebP or inform user
                throw new InvalidOperationException("FFmpeg not found. Please install FFmpeg for MP4 export, or use GIF format.");
            }
            
            ProgressChanged?.Invoke(this, 100);
        }
        finally
        {
            // Cleanup temp files
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
    
    private static string? FindFFmpeg()
    {
        // Check common locations
        var paths = new[]
        {
            "ffmpeg",
            "ffmpeg.exe",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe"),
            @"C:\ffmpeg\bin\ffmpeg.exe",
            @"C:\Program Files\ffmpeg\bin\ffmpeg.exe"
        };
        
        foreach (var path in paths)
        {
            try
            {
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = path,
                    Arguments = "-version",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                
                using var process = System.Diagnostics.Process.Start(startInfo);
                if (process != null)
                {
                    process.WaitForExit(1000);
                    if (process.ExitCode == 0) return path;
                }
            }
            catch { }
        }
        
        // Check PATH
        var envPath = Environment.GetEnvironmentVariable("PATH");
        if (envPath != null)
        {
            foreach (var dir in envPath.Split(Path.PathSeparator))
            {
                var ffmpegPath = Path.Combine(dir, "ffmpeg.exe");
                if (File.Exists(ffmpegPath)) return ffmpegPath;
            }
        }
        
        return null;
    }
    
}
