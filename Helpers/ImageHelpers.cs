using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClipForge.Models;
using ImageMagick;

namespace ClipForge.Helpers;

/// <summary>
/// Static helper methods for image conversion and creation.
/// Consolidates repeated BitmapSource and MagickImage patterns.
/// </summary>
public static class ImageHelpers
{
    /// <summary>
    /// Creates a frozen BitmapSource from a RecordingFrame's BGRA image data.
    /// </summary>
    public static BitmapSource CreateBitmapSourceFromFrame(RecordingFrame frame)
    {
        var bitmap = BitmapSource.Create(
            frame.Width, frame.Height,
            96, 96,
            PixelFormats.Bgra32,
            null,
            frame.ImageData,
            frame.Stride);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Creates MagickReadSettings for reading raw BGRA frame data.
    /// </summary>
    public static MagickReadSettings CreateMagickReadSettings(int width, int height)
    {
        return new MagickReadSettings
        {
            Width = (uint)width,
            Height = (uint)height,
            Format = MagickFormat.Bgra,
            Depth = 8
        };
    }
}
