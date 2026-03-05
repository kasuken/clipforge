using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClipForge.Interop;

namespace ClipForge.Views;

/// <summary>
/// A small floating toolbar shown during recording.
/// Can be dragged anywhere on screen to stay out of the recording area.
/// Provides stop/pause controls and shows recording duration.
/// Also registers global hotkeys for stop (F9) and pause (F8).
/// </summary>
public partial class RecordingToolbarWindow : Window
{
    private readonly DispatcherTimer _durationTimer;
    private DateTime _recordingStartTime;
    private TimeSpan _pausedDuration;
    private bool _isPaused;
    private IntPtr _hwnd;
    
    /// <summary>
    /// Raised when the user clicks Stop or presses F9.
    /// </summary>
    public event EventHandler? StopRequested;
    
    /// <summary>
    /// Raised when the user clicks Pause/Resume or presses F8.
    /// </summary>
    public event EventHandler<bool>? PauseRequested; // true = pause, false = resume
    
    public bool IsRecording { get; set; } = true;
    
    public RecordingToolbarWindow()
    {
        InitializeComponent();
        DataContext = this;
        
        _durationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _durationTimer.Tick += OnDurationTick;
        
        Loaded += OnLoaded;
        Closed += OnClosed;
        
        // Position in top-right corner of primary screen by default
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 20;
        Top = workArea.Top + 20;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        
        // Register global hotkeys
        RegisterHotkeys();
        
        // Start duration timer
        _recordingStartTime = DateTime.Now;
        _pausedDuration = TimeSpan.Zero;
        _durationTimer.Start();
        
        // Hook for hotkey messages
        var source = System.Windows.Interop.HwndSource.FromHwnd(_hwnd);
        source?.AddHook(WndProc);
    }
    
    private void OnClosed(object? sender, EventArgs e)
    {
        _durationTimer.Stop();
        UnregisterHotkeys();
    }
    
    private void OnDurationTick(object? sender, EventArgs e)
    {
        if (!_isPaused)
        {
            var elapsed = DateTime.Now - _recordingStartTime - _pausedDuration;
            DurationText.Text = elapsed.ToString(@"mm\:ss");
        }
    }
    
    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            DragMove();
        }
    }
    
    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        RequestStop();
    }
    
    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        TogglePause();
    }
    
    private void RequestStop()
    {
        _durationTimer.Stop();
        StopRequested?.Invoke(this, EventArgs.Empty);
        Close();
    }
    
    private void TogglePause()
    {
        _isPaused = !_isPaused;
        
        if (_isPaused)
        {
            // Show play icon
            PauseIcon.Data = Geometry.Parse("M4,0 L20,10 L4,20 Z");
            PauseIcon.Fill = new SolidColorBrush(Colors.White);
            PauseIcon.Stroke = null;
            PauseButton.ToolTip = "Resume (F8)";
        }
        else
        {
            // Show pause icon
            PauseIcon.Data = Geometry.Parse("M6,0 L6,16 M14,0 L14,16");
            PauseIcon.Fill = null;
            PauseIcon.Stroke = new SolidColorBrush(Colors.White);
            PauseIcon.StrokeThickness = 3;
            PauseButton.ToolTip = "Pause (F8)";
        }
        
        PauseRequested?.Invoke(this, _isPaused);
    }
    
    #region Global Hotkeys
    
    private const int HOTKEY_STOP = 1;
    private const int HOTKEY_PAUSE = 2;
    
    private void RegisterHotkeys()
    {
        // F9 for Stop
        NativeMethods.RegisterHotKey(_hwnd, HOTKEY_STOP, NativeMethods.MOD_NONE, NativeMethods.VK_F9);
        // F8 for Pause/Resume
        NativeMethods.RegisterHotKey(_hwnd, HOTKEY_PAUSE, NativeMethods.MOD_NONE, NativeMethods.VK_F8);
    }
    
    private void UnregisterHotkeys()
    {
        NativeMethods.UnregisterHotKey(_hwnd, HOTKEY_STOP);
        NativeMethods.UnregisterHotKey(_hwnd, HOTKEY_PAUSE);
    }
    
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            int hotkeyId = wParam.ToInt32();
            
            if (hotkeyId == HOTKEY_STOP)
            {
                RequestStop();
                handled = true;
            }
            else if (hotkeyId == HOTKEY_PAUSE)
            {
                TogglePause();
                handled = true;
            }
        }
        
        return IntPtr.Zero;
    }
    
    #endregion
}
