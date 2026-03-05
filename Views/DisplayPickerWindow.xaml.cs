using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClipForge.Interop;
using ClipForge.Models;

namespace ClipForge.Views;

/// <summary>
/// A window that displays available monitors/displays for the user to select from.
/// </summary>
public partial class DisplayPickerWindow : Window
{
    private readonly ObservableCollection<DisplayInfo> _displays = new();
    private DisplayInfo? _selectedDisplayItem;
    
    /// <summary>
    /// The selected display, or null if cancelled.
    /// </summary>
    public DisplayInfo? SelectedDisplay { get; private set; }
    
    /// <summary>
    /// Whether the dialog was cancelled.
    /// </summary>
    public bool Cancelled { get; private set; } = true;
    
    public DisplayPickerWindow()
    {
        InitializeComponent();
        
        DisplayList.ItemsSource = _displays;
        
        Loaded += OnLoaded;
        KeyDown += OnKeyDown;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        LoadDisplays();
    }
    
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Cancelled = true;
            Close();
        }
        else if (e.Key == Key.Enter && _selectedDisplayItem != null)
        {
            SelectedDisplay = _selectedDisplayItem;
            Cancelled = false;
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
    
    private void LoadDisplays()
    {
        _displays.Clear();
        
        var monitors = new List<MonitorInfo>();
        
        // Enumerate all monitors using Win32 API
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdcMonitor, ref NativeMethods.RECT lprcMonitor, IntPtr dwData) =>
        {
            var monitorInfo = new NativeMethods.MONITORINFOEX();
            monitorInfo.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
            
            if (NativeMethods.GetMonitorInfo(hMonitor, ref monitorInfo))
            {
                monitors.Add(new MonitorInfo
                {
                    DeviceName = monitorInfo.szDevice,
                    Bounds = new Rect(
                        monitorInfo.rcMonitor.Left,
                        monitorInfo.rcMonitor.Top,
                        monitorInfo.rcMonitor.Right - monitorInfo.rcMonitor.Left,
                        monitorInfo.rcMonitor.Bottom - monitorInfo.rcMonitor.Top),
                    IsPrimary = (monitorInfo.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0
                });
            }
            
            return true;
        }, IntPtr.Zero);
        
        // Calculate virtual screen bounds for "All Displays"
        if (monitors.Count > 0)
        {
            double minX = monitors.Min(m => m.Bounds.X);
            double minY = monitors.Min(m => m.Bounds.Y);
            double maxX = monitors.Max(m => m.Bounds.X + m.Bounds.Width);
            double maxY = monitors.Max(m => m.Bounds.Y + m.Bounds.Height);
            
            // Add "All Displays" option first (only if more than one display)
            if (monitors.Count > 1)
            {
                _displays.Add(new DisplayInfo
                {
                    Name = "All Displays",
                    Bounds = new Rect(minX, minY, maxX - minX, maxY - minY),
                    IsPrimary = false,
                    IsAllDisplays = true,
                    DeviceName = "Virtual"
                });
            }
        }
        
        // Add individual displays
        int displayIndex = 1;
        foreach (var monitor in monitors.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Bounds.X))
        {
            var displayName = monitor.IsPrimary 
                ? "Primary Display" 
                : $"Display {displayIndex}";
            
            _displays.Add(new DisplayInfo
            {
                Name = displayName,
                Bounds = monitor.Bounds,
                IsPrimary = monitor.IsPrimary,
                IsAllDisplays = false,
                DeviceName = monitor.DeviceName
            });
            
            if (!monitor.IsPrimary)
            {
                displayIndex++;
            }
        }
    }
    
    private void DisplayItem_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is Border border && border.Tag is DisplayInfo display)
        {
            // Don't change style if this is the selected item
            if (display == _selectedDisplayItem) return;
            
            border.Background = new SolidColorBrush(Color.FromArgb(0x50, 0x00, 0xAA, 0xFF));
            border.BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 0x00, 0xAA, 0xFF));
        }
    }
    
    private void DisplayItem_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is Border border && border.Tag is DisplayInfo display)
        {
            // Don't change style if this is the selected item
            if (display == _selectedDisplayItem) return;
            
            border.Background = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
            border.BorderBrush = Brushes.Transparent;
        }
    }
    
    private void DisplayItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border clickedBorder && clickedBorder.Tag is DisplayInfo display)
        {
            // Deselect previous item
            if (_selectedDisplayItem != null)
            {
                // Find and reset the previous border
                foreach (var item in _displays)
                {
                    if (item == _selectedDisplayItem)
                    {
                        var container = FindBorderForDisplay(item);
                        if (container != null)
                        {
                            container.Background = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
                            container.BorderBrush = Brushes.Transparent;
                        }
                        break;
                    }
                }
            }
            
            // Select new item
            _selectedDisplayItem = display;
            clickedBorder.Background = new SolidColorBrush(Color.FromArgb(0x60, 0x00, 0xAA, 0xFF));
            clickedBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x00, 0xAA, 0xFF));
            
            SelectButton.IsEnabled = true;
            
            // Double-click to select immediately
            if (e.ClickCount == 2)
            {
                SelectedDisplay = _selectedDisplayItem;
                Cancelled = false;
                Close();
            }
        }
    }
    
    private Border? FindBorderForDisplay(DisplayInfo display)
    {
        // Walk through the ItemsControl to find the border for a specific display
        foreach (var item in DisplayList.Items)
        {
            var container = DisplayList.ItemContainerGenerator.ContainerFromItem(item) as ContentPresenter;
            if (container != null)
            {
                var border = FindVisualChild<Border>(container);
                if (border?.Tag == display)
                {
                    return border;
                }
            }
        }
        return null;
    }
    
    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
                return found;
            
            var result = FindVisualChild<T>(child);
            if (result != null)
                return result;
        }
        return null;
    }
    
    private void SelectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedDisplayItem != null)
        {
            SelectedDisplay = _selectedDisplayItem;
            Cancelled = false;
            Close();
        }
    }
    
    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Cancelled = true;
        Close();
    }
    
    private class MonitorInfo
    {
        public string DeviceName { get; set; } = "";
        public Rect Bounds { get; set; }
        public bool IsPrimary { get; set; }
    }
}

/// <summary>
/// Converter that returns Visibility.Collapsed when bool is true (inverse of BooleanToVisibilityConverter).
/// </summary>
public class InverseBoolToVisibilityConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            return boolValue ? Visibility.Collapsed : Visibility.Visible;
        }
        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
