using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using ClipForge.Interop;
using ClipForge.Models;

namespace ClipForge.Services;

public class ScreenCaptureService : IDisposable
{
    private CancellationTokenSource? _cts;
    private Task? _captureTask;
    private readonly object _lock = new();
    private bool _isPaused;
    private readonly Stopwatch _recordingStopwatch = new();
    private System.Drawing.Rectangle _captureRect;
    
    public RecordingSession? CurrentSession { get; private set; }
    public RecordingState State { get; private set; } = RecordingState.Idle;
    public int FrameRate { get; set; } = 15;
    
    /// <summary>
    /// When true, the mouse cursor is drawn on captured frames.
    /// </summary>
    public bool RecordMouseCursor { get; set; } = true;
    
    public event EventHandler<RecordingFrame>? FrameCaptured;
    public event EventHandler<RecordingState>? StateChanged;
    
    public void StartRecording(CaptureMode mode, Rect? region = null, IntPtr? windowHandle = null, Rect? displayBounds = null)
    {
        CurrentSession = new RecordingSession
        {
            StartTime = DateTime.Now,
            FrameRate = FrameRate,
            Mode = mode
        };
        
        // Determine capture region
        if (mode == CaptureMode.Region && region.HasValue)
        {
            _captureRect = new System.Drawing.Rectangle(
                (int)region.Value.X,
                (int)region.Value.Y,
                (int)region.Value.Width,
                (int)region.Value.Height
            );
            CurrentSession.CaptureRegion = region.Value;
        }
        else if (mode == CaptureMode.Window && windowHandle.HasValue)
        {
            if (NativeMethods.GetWindowRect(windowHandle.Value, out NativeMethods.RECT rect))
            {
                _captureRect = new System.Drawing.Rectangle(
                    rect.Left, rect.Top,
                    rect.Right - rect.Left,
                    rect.Bottom - rect.Top
                );
                CurrentSession.CaptureRegion = new Rect(rect.Left, rect.Top, 
                    rect.Right - rect.Left, rect.Bottom - rect.Top);
            }
        }
        else if (mode == CaptureMode.FullScreen && displayBounds.HasValue)
        {
            // Specific display selected
            _captureRect = new System.Drawing.Rectangle(
                (int)displayBounds.Value.X,
                (int)displayBounds.Value.Y,
                (int)displayBounds.Value.Width,
                (int)displayBounds.Value.Height
            );
            CurrentSession.CaptureRegion = displayBounds.Value;
        }
        else // FullScreen - all displays (fallback)
        {
            _captureRect = new System.Drawing.Rectangle(
                (int)SystemParameters.VirtualScreenLeft,
                (int)SystemParameters.VirtualScreenTop,
                (int)SystemParameters.VirtualScreenWidth,
                (int)SystemParameters.VirtualScreenHeight
            );
            CurrentSession.CaptureRegion = new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight
            );
        }
        
        _cts = new CancellationTokenSource();
        _isPaused = false;
        _recordingStopwatch.Restart();
        
        SetState(RecordingState.Recording);
        _captureTask = Task.Run(() => CaptureLoop(_cts.Token));
    }
    
    private async Task CaptureLoop(CancellationToken ct)
    {
        int frameDelay = 1000 / FrameRate;
        
        while (!ct.IsCancellationRequested)
        {
            if (_isPaused)
            {
                await Task.Delay(100, ct).ConfigureAwait(false);
                continue;
            }
            
            try
            {
                var frame = CaptureScreen();
                if (frame != null)
                {
                    lock (_lock)
                    {
                        CurrentSession?.Frames.Add(frame);
                    }
                    FrameCaptured?.Invoke(this, frame);
                }
            }
            catch (Exception)
            {
                // Skip frame on error
            }
            
            try
            {
                await Task.Delay(frameDelay, ct).ConfigureAwait(false);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
    
    private RecordingFrame? CaptureScreen()
    {
        if (_captureRect.Width <= 0 || _captureRect.Height <= 0)
            return null;
            
        using var bitmap = new Bitmap(_captureRect.Width, _captureRect.Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        
        graphics.CopyFromScreen(
            _captureRect.Left, _captureRect.Top,
            0, 0,
            new System.Drawing.Size(_captureRect.Width, _captureRect.Height),
            CopyPixelOperation.SourceCopy
        );
        
        // Draw cursor if enabled
        if (RecordMouseCursor)
        {
            DrawCursor(graphics, _captureRect);
        }
        
        // Convert to byte array (BGRA format)
        var bitmapData = bitmap.LockBits(
            new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb
        );
        
        try
        {
            var frame = new RecordingFrame
            {
                Width = bitmap.Width,
                Height = bitmap.Height,
                Stride = bitmapData.Stride,
                Timestamp = _recordingStopwatch.Elapsed,
                ImageData = new byte[bitmapData.Stride * bitmap.Height]
            };
            
            Marshal.Copy(bitmapData.Scan0, frame.ImageData, 0, frame.ImageData.Length);
            
            return frame;
        }
        finally
        {
            bitmap.UnlockBits(bitmapData);
        }
    }
    
    public void PauseRecording()
    {
        if (State == RecordingState.Recording)
        {
            _isPaused = true;
            _recordingStopwatch.Stop();
            SetState(RecordingState.Paused);
        }
    }
    
    public void ResumeRecording()
    {
        if (State == RecordingState.Paused)
        {
            _isPaused = false;
            _recordingStopwatch.Start();
            SetState(RecordingState.Recording);
        }
    }
    
    public RecordingSession? StopRecording()
    {
        _cts?.Cancel();
        
        try
        {
            _captureTask?.Wait(TimeSpan.FromSeconds(2));
        }
        catch { }
        
        _recordingStopwatch.Stop();
        
        if (CurrentSession != null)
        {
            CurrentSession.EndTime = DateTime.Now;
            CurrentSession.TrimEndFrame = Math.Max(0, CurrentSession.Frames.Count - 1);
        }
        
        SetState(RecordingState.Stopped);
        var session = CurrentSession;
        return session;
    }
    
    /// <summary>
    /// Set the current session from an externally loaded source (e.g., library).
    /// </summary>
    public void SetSession(RecordingSession session)
    {
        CurrentSession = session;
        SetState(RecordingState.Stopped);
    }
    
    /// <summary>
    /// Capture a single frame from the specified region. Used for screenshot mode.
    /// </summary>
    public RecordingFrame? CaptureFrame(CaptureMode mode, Rect? region = null, IntPtr? windowHandle = null, Rect? displayBounds = null)
    {
        // For Window mode, use PrintWindow to capture the actual window content
        // regardless of what's on top of it
        if (mode == CaptureMode.Window && windowHandle.HasValue)
        {
            return CaptureWindowFrame(windowHandle.Value);
        }
        
        // Determine capture region for screen-based capture
        System.Drawing.Rectangle captureRect;
        
        if (mode == CaptureMode.Region && region.HasValue)
        {
            captureRect = new System.Drawing.Rectangle(
                (int)region.Value.X,
                (int)region.Value.Y,
                (int)region.Value.Width,
                (int)region.Value.Height
            );
        }
        else if (mode == CaptureMode.FullScreen && displayBounds.HasValue)
        {
            captureRect = new System.Drawing.Rectangle(
                (int)displayBounds.Value.X,
                (int)displayBounds.Value.Y,
                (int)displayBounds.Value.Width,
                (int)displayBounds.Value.Height
            );
        }
        else // FullScreen - all displays (fallback)
        {
            captureRect = new System.Drawing.Rectangle(
                (int)SystemParameters.VirtualScreenLeft,
                (int)SystemParameters.VirtualScreenTop,
                (int)SystemParameters.VirtualScreenWidth,
                (int)SystemParameters.VirtualScreenHeight
            );
        }
        
        if (captureRect.Width <= 0 || captureRect.Height <= 0)
            return null;
            
        using var bitmap = new Bitmap(captureRect.Width, captureRect.Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        
        graphics.CopyFromScreen(
            captureRect.Left, captureRect.Top,
            0, 0,
            new System.Drawing.Size(captureRect.Width, captureRect.Height),
            CopyPixelOperation.SourceCopy
        );
        
        // Convert to byte array (BGRA format)
        var bitmapData = bitmap.LockBits(
            new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb
        );
        
        try
        {
            var frame = new RecordingFrame
            {
                Width = bitmap.Width,
                Height = bitmap.Height,
                Stride = bitmapData.Stride,
                Timestamp = TimeSpan.Zero,
                ImageData = new byte[bitmapData.Stride * bitmap.Height]
            };
            
            Marshal.Copy(bitmapData.Scan0, frame.ImageData, 0, frame.ImageData.Length);
            
            return frame;
        }
        finally
        {
            bitmap.UnlockBits(bitmapData);
        }
    }
    
    private void SetState(RecordingState newState)
    {
        State = newState;
        StateChanged?.Invoke(this, newState);
    }
    
    /// <summary>
    /// Captures a window's content using PrintWindow API.
    /// This captures the window content regardless of Z-order (even if obscured).
    /// </summary>
    private RecordingFrame? CaptureWindowFrame(IntPtr hWnd)
    {
        if (!NativeMethods.GetWindowRect(hWnd, out NativeMethods.RECT rect))
            return null;
            
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        
        if (width <= 0 || height <= 0)
            return null;
        
        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        
        var hdc = graphics.GetHdc();
        bool hdcReleased = false;
        
        try
        {
            // PW_RENDERFULLCONTENT = 2 - renders the full window content including DirectComposition
            bool success = NativeMethods.PrintWindow(hWnd, hdc, NativeMethods.PW_RENDERFULLCONTENT);
            
            if (!success)
            {
                // Fallback: try without flags
                success = NativeMethods.PrintWindow(hWnd, hdc, 0);
            }
            
            graphics.ReleaseHdc(hdc);
            hdcReleased = true;
            
            if (!success)
            {
                // Last resort: use screen capture (may not work if window is obscured)
                graphics.CopyFromScreen(
                    rect.Left, rect.Top,
                    0, 0,
                    new System.Drawing.Size(width, height),
                    CopyPixelOperation.SourceCopy);
            }
        }
        finally
        {
            if (!hdcReleased)
            {
                try { graphics.ReleaseHdc(hdc); } catch { }
            }
        }
        
        // Convert to byte array (BGRA format)
        var bitmapData = bitmap.LockBits(
            new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        
        try
        {
            var frame = new RecordingFrame
            {
                Width = bitmap.Width,
                Height = bitmap.Height,
                Stride = bitmapData.Stride,
                Timestamp = TimeSpan.Zero,
                ImageData = new byte[bitmapData.Stride * bitmap.Height]
            };
            
            Marshal.Copy(bitmapData.Scan0, frame.ImageData, 0, frame.ImageData.Length);
            
            return frame;
        }
        finally
        {
            bitmap.UnlockBits(bitmapData);
        }
    }
    
    /// <summary>
    /// Draws the current mouse cursor onto the graphics context.
    /// </summary>
    private void DrawCursor(Graphics graphics, System.Drawing.Rectangle captureRect)
    {
        try
        {
            var cursorInfo = new NativeMethods.CURSORINFO();
            cursorInfo.cbSize = Marshal.SizeOf(cursorInfo);
            
            if (!NativeMethods.GetCursorInfo(ref cursorInfo))
                return;
                
            if ((cursorInfo.flags & NativeMethods.CURSOR_SHOWING) == 0)
                return;
                
            if (cursorInfo.hCursor == IntPtr.Zero)
                return;
            
            // Get cursor hotspot
            int hotspotX = 0, hotspotY = 0;
            IntPtr iconCopy = NativeMethods.CopyIcon(cursorInfo.hCursor);
            if (iconCopy != IntPtr.Zero)
            {
                try
                {
                    if (NativeMethods.GetIconInfo(iconCopy, out NativeMethods.ICONINFO iconInfo))
                    {
                        hotspotX = iconInfo.xHotspot;
                        hotspotY = iconInfo.yHotspot;
                        
                        // Clean up bitmaps
                        if (iconInfo.hbmMask != IntPtr.Zero)
                            NativeMethods.DeleteObject(iconInfo.hbmMask);
                        if (iconInfo.hbmColor != IntPtr.Zero)
                            NativeMethods.DeleteObject(iconInfo.hbmColor);
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(iconCopy);
                }
            }
            
            // Calculate cursor position relative to capture area
            int cursorX = cursorInfo.ptScreenPos.X - captureRect.Left - hotspotX;
            int cursorY = cursorInfo.ptScreenPos.Y - captureRect.Top - hotspotY;
            
            // Only draw if cursor is within capture area
            if (cursorX >= -32 && cursorX < captureRect.Width + 32 &&
                cursorY >= -32 && cursorY < captureRect.Height + 32)
            {
                IntPtr hdc = graphics.GetHdc();
                try
                {
                    NativeMethods.DrawIconEx(hdc, cursorX, cursorY, cursorInfo.hCursor,
                        0, 0, 0, IntPtr.Zero, NativeMethods.DI_NORMAL);
                }
                finally
                {
                    graphics.ReleaseHdc(hdc);
                }
            }
        }
        catch
        {
            // Ignore cursor drawing errors - frame is still valid without cursor
        }
    }
    
    public void Dispose()
    {
        _cts?.Cancel();
        try { _captureTask?.Wait(TimeSpan.FromSeconds(1)); } catch { }
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
