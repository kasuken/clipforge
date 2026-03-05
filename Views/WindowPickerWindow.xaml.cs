using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClipForge.Interop;

namespace ClipForge.Views;

/// <summary>
/// A window that displays thumbnails of all open windows for the user to pick from.
/// This provides a cleaner UX than hover-to-select approaches.
/// </summary>
public partial class WindowPickerWindow : Window
{
    private ObservableCollection<WindowInfo> _allWindows = new();
    private ObservableCollection<WindowInfo> _filteredWindows = new();
    
    /// <summary>
    /// The handle of the selected window, or IntPtr.Zero if cancelled.
    /// </summary>
    public IntPtr SelectedWindowHandle { get; private set; } = IntPtr.Zero;
    
    /// <summary>
    /// The bounds of the selected window.
    /// </summary>
    public Rect SelectedWindowBounds { get; private set; }
    
    /// <summary>
    /// Whether a window was successfully selected.
    /// </summary>
    public bool WindowSelected { get; private set; }
    
    public WindowPickerWindow()
    {
        InitializeComponent();
        
        WindowList.ItemsSource = _filteredWindows;
        
        Loaded += OnLoaded;
        KeyDown += OnKeyDown;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RefreshWindowList();
        SearchBox.Focus();
    }
    
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            WindowSelected = false;
            Close();
        }
    }
    
    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            DragMove();
        }
    }
    
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        WindowSelected = false;
        Close();
    }
    
    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshWindowList();
    }
    
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var searchText = SearchBox.Text.Trim().ToLowerInvariant();
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(searchText) 
            ? Visibility.Visible 
            : Visibility.Collapsed;
        
        FilterWindows(searchText);
    }
    
    private void FilterWindows(string searchText)
    {
        _filteredWindows.Clear();
        
        var filtered = string.IsNullOrEmpty(searchText)
            ? _allWindows
            : _allWindows.Where(w => 
                w.Title.ToLowerInvariant().Contains(searchText) ||
                w.ProcessName.ToLowerInvariant().Contains(searchText));
        
        foreach (var window in filtered)
        {
            _filteredWindows.Add(window);
        }
        
        UpdateWindowCount();
    }
    
    private void UpdateWindowCount()
    {
        WindowCountText.Text = $"{_filteredWindows.Count} window{(_filteredWindows.Count == 1 ? "" : "s")} available";
    }
    
    private void RefreshWindowList()
    {
        _allWindows.Clear();
        _filteredWindows.Clear();
        
        // Get our own window handle to exclude
        var ourHandle = new WindowInteropHelper(this).Handle;
        
        NativeMethods.EnumWindows((hWnd, lParam) =>
        {
            // Skip our own window
            if (hWnd == ourHandle) return true;
            
            // Skip invisible windows
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;
            
            // Skip minimized windows (we can still capture them, but thumbnails won't work well)
            if (NativeMethods.IsIconic(hWnd)) return true;
            
            // Get window title
            var titleLength = NativeMethods.GetWindowTextLength(hWnd);
            if (titleLength == 0) return true;
            
            var titleBuilder = new StringBuilder(titleLength + 1);
            NativeMethods.GetWindowText(hWnd, titleBuilder, titleBuilder.Capacity);
            var title = titleBuilder.ToString();
            
            // Skip empty titles
            if (string.IsNullOrWhiteSpace(title)) return true;
            
            // Skip certain system windows
            if (title == "Program Manager" || title == "Windows Input Experience") return true;
            
            // Get window bounds
            if (!NativeMethods.GetWindowRect(hWnd, out NativeMethods.RECT rect)) return true;
            
            // Skip zero-size windows
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0) return true;
            
            // Get process name
            NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
            var processName = "";
            try
            {
                var process = System.Diagnostics.Process.GetProcessById((int)processId);
                processName = process.ProcessName;
            }
            catch { }
            
            // Create window info with thumbnail
            var windowInfo = new WindowInfo
            {
                Handle = hWnd,
                Title = title,
                ProcessName = processName,
                Bounds = new Rect(rect.Left, rect.Top, width, height)
            };
            
            // Capture thumbnail
            windowInfo.Thumbnail = CaptureWindowThumbnail(hWnd, width, height);
            
            // Get icon
            windowInfo.Icon = GetWindowIcon(hWnd);
            
            _allWindows.Add(windowInfo);
            
            return true;
        }, IntPtr.Zero);
        
        // Sort by title
        var sorted = _allWindows.OrderBy(w => w.Title).ToList();
        _allWindows.Clear();
        foreach (var w in sorted)
        {
            _allWindows.Add(w);
        }
        
        FilterWindows(SearchBox.Text.Trim().ToLowerInvariant());
    }
    
    private ImageSource? CaptureWindowThumbnail(IntPtr hWnd, int width, int height)
    {
        try
        {
            // Calculate thumbnail size (max 180x110 to fit in the grid)
            const int maxWidth = 180;
            const int maxHeight = 110;
            
            double scale = Math.Min((double)maxWidth / width, (double)maxHeight / height);
            int thumbWidth = (int)(width * scale);
            int thumbHeight = (int)(height * scale);
            
            if (thumbWidth <= 0 || thumbHeight <= 0) return null;
            
            // Use PrintWindow for better results with modern apps
            using var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            
            var hdc = graphics.GetHdc();
            bool success = NativeMethods.PrintWindow(hWnd, hdc, NativeMethods.PW_RENDERFULLCONTENT);
            graphics.ReleaseHdc(hdc);
            
            if (!success)
            {
                // Fallback to screen capture
                if (NativeMethods.GetWindowRect(hWnd, out NativeMethods.RECT rect))
                {
                    graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, 
                        new System.Drawing.Size(width, height), 
                        CopyPixelOperation.SourceCopy);
                }
            }
            
            // Create scaled thumbnail
            using var thumbBitmap = new Bitmap(thumbWidth, thumbHeight);
            using var thumbGraphics = Graphics.FromImage(thumbBitmap);
            thumbGraphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            thumbGraphics.DrawImage(bitmap, 0, 0, thumbWidth, thumbHeight);
            
            // Convert to WPF ImageSource
            return BitmapToImageSource(thumbBitmap);
        }
        catch
        {
            return null;
        }
    }
    
    private ImageSource? GetWindowIcon(IntPtr hWnd)
    {
        try
        {
            // Try to get the window's icon
            var iconHandle = NativeMethods.SendMessage(hWnd, NativeMethods.WM_GETICON, NativeMethods.ICON_SMALL2, IntPtr.Zero);
            if (iconHandle == IntPtr.Zero)
            {
                iconHandle = NativeMethods.SendMessage(hWnd, NativeMethods.WM_GETICON, NativeMethods.ICON_SMALL, IntPtr.Zero);
            }
            if (iconHandle == IntPtr.Zero)
            {
                iconHandle = NativeMethods.GetClassLongPtr(hWnd, NativeMethods.GCL_HICONSM);
            }
            if (iconHandle == IntPtr.Zero)
            {
                iconHandle = NativeMethods.GetClassLongPtr(hWnd, NativeMethods.GCL_HICON);
            }
            
            if (iconHandle != IntPtr.Zero)
            {
                using var icon = System.Drawing.Icon.FromHandle(iconHandle);
                using var bitmap = icon.ToBitmap();
                return BitmapToImageSource(bitmap);
            }
        }
        catch { }
        
        return null;
    }
    
    private static ImageSource BitmapToImageSource(Bitmap bitmap)
    {
        var bitmapData = bitmap.LockBits(
            new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        
        try
        {
            var bitmapSource = BitmapSource.Create(
                bitmap.Width, bitmap.Height,
                96, 96,
                PixelFormats.Bgra32,
                null,
                bitmapData.Scan0,
                bitmapData.Stride * bitmap.Height,
                bitmapData.Stride);
            bitmapSource.Freeze();
            return bitmapSource;
        }
        finally
        {
            bitmap.UnlockBits(bitmapData);
        }
    }
    
    private void WindowItem_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is Border border)
        {
            border.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x60, 0x00, 0xAA, 0xFF));
            border.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x00, 0xAA, 0xFF));
        }
    }
    
    private void WindowItem_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is Border border)
        {
            border.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
            border.BorderBrush = System.Windows.Media.Brushes.Transparent;
        }
    }
    
    private void WindowItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border border && border.Tag is WindowInfo windowInfo)
        {
            SelectedWindowHandle = windowInfo.Handle;
            SelectedWindowBounds = windowInfo.Bounds;
            WindowSelected = true;
            Close();
        }
    }
}

/// <summary>
/// Information about a window available for selection.
/// </summary>
public class WindowInfo
{
    public IntPtr Handle { get; set; }
    public string Title { get; set; } = "";
    public string ProcessName { get; set; } = "";
    public Rect Bounds { get; set; }
    public ImageSource? Thumbnail { get; set; }
    public ImageSource? Icon { get; set; }
}
