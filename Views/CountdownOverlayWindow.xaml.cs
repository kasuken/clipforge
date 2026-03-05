using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ClipForge.Interop;

namespace ClipForge.Views;

/// <summary>
/// Shows a countdown overlay on top of a selected window before recording starts.
/// Provides clear visual feedback about which window will be recorded.
/// </summary>
public partial class CountdownOverlayWindow : Window
{
    private readonly DispatcherTimer _countdownTimer;
    private readonly DispatcherTimer _pulseTimer;
    private int _currentCount;
    private readonly IntPtr _targetWindowHandle;
    private bool _pulseState;
    
    /// <summary>
    /// Event raised when countdown completes and recording should start.
    /// </summary>
    public event EventHandler? CountdownComplete;
    
    /// <summary>
    /// Event raised if the user cancels the countdown.
    /// </summary>
    public event EventHandler? Cancelled;
    
    public CountdownOverlayWindow(IntPtr windowHandle, Rect windowBounds, int countdownSeconds = 3)
    {
        InitializeComponent();
        
        _targetWindowHandle = windowHandle;
        _currentCount = countdownSeconds;
        
        // Position over the target window
        Left = windowBounds.Left - 4;
        Top = windowBounds.Top - 4;
        Width = windowBounds.Width + 8;
        Height = windowBounds.Height + 8;
        
        // Get window title for display
        var titleBuilder = new StringBuilder(256);
        NativeMethods.GetWindowText(windowHandle, titleBuilder, titleBuilder.Capacity);
        WindowTitle.Text = titleBuilder.ToString();
        
        // Setup countdown timer
        _countdownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _countdownTimer.Tick += OnCountdownTick;
        
        // Setup pulse timer for border animation
        _pulseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _pulseTimer.Tick += OnPulseTick;
        
        // Handle escape key to cancel
        KeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                Cancel();
            }
        };
        
        Loaded += OnLoaded;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Start with current count displayed
        CountdownText.Text = _currentCount.ToString();
        
        // Start the pulse animation
        _pulseTimer.Start();
        
        // Start the countdown
        _countdownTimer.Start();
        
        // Bring to front and focus
        Activate();
        Focus();
    }
    
    private void OnPulseTick(object? sender, EventArgs e)
    {
        _pulseState = !_pulseState;
        
        var color = _pulseState 
            ? Color.FromRgb(0x00, 0xFF, 0xFF) 
            : Color.FromRgb(0x00, 0xAA, 0xFF);
        
        BorderBrushColor.Color = color;
    }
    
    private void OnCountdownTick(object? sender, EventArgs e)
    {
        _currentCount--;
        
        if (_currentCount <= 0)
        {
            // Countdown complete
            _countdownTimer.Stop();
            _pulseTimer.Stop();
            
            // Bring the target window to the foreground before recording starts
            BringWindowToForeground(_targetWindowHandle);
            
            CountdownComplete?.Invoke(this, EventArgs.Empty);
            Close();
        }
        else
        {
            // Update display
            CountdownText.Text = _currentCount.ToString();
            
            // Scale animation for countdown number
            var scaleTransform = new ScaleTransform(1.5, 1.5);
            CountdownText.RenderTransform = scaleTransform;
            CountdownText.RenderTransformOrigin = new Point(0.5, 0.5);
            
            var scaleAnimation = new DoubleAnimation(1.5, 1.0, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            
            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimation);
            scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimation);
        }
    }
    
    /// <summary>
    /// Brings the specified window to the foreground, handling various edge cases.
    /// </summary>
    private void BringWindowToForeground(IntPtr hWnd)
    {
        // If window is minimized, restore it
        if (NativeMethods.IsIconic(hWnd))
        {
            NativeMethods.ShowWindow(hWnd, NativeMethods.SW_RESTORE);
        }
        
        // Get the current foreground window's thread
        var foregroundThread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        var targetThread = NativeMethods.GetWindowThreadProcessId(hWnd, out _);
        
        // Attach to the foreground thread to be allowed to set foreground window
        if (foregroundThread != targetThread)
        {
            NativeMethods.AttachThreadInput(foregroundThread, targetThread, true);
        }
        
        // Bring window to top and set as foreground
        NativeMethods.BringWindowToTop(hWnd);
        NativeMethods.SetForegroundWindow(hWnd);
        
        // Detach threads
        if (foregroundThread != targetThread)
        {
            NativeMethods.AttachThreadInput(foregroundThread, targetThread, false);
        }
        
        // Small delay to ensure window is in foreground
        System.Threading.Thread.Sleep(100);
    }
    
    private void Cancel()
    {
        _countdownTimer.Stop();
        _pulseTimer.Stop();
        
        Cancelled?.Invoke(this, EventArgs.Empty);
        Close();
    }
}
