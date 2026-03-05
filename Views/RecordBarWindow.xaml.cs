using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClipForge.Services;

namespace ClipForge.Views
{
    /// <summary>
    /// Compact floating record bar window for initiating screen captures.
    /// V3 Gaming/OBS style with theme colors.
    /// </summary>
    public partial class RecordBarWindow : Window
    {
        private readonly SettingsService? _settingsService;
        private Models.CaptureMode _selectedCaptureMode = Models.CaptureMode.FullScreen;
        private bool _isRecordMode = true; // true = Record, false = Screenshot
        
        /// <summary>
        /// Fired when the user clicks Start in Record mode.
        /// </summary>
        public event EventHandler<Models.CaptureMode>? RecordRequested;
        
        /// <summary>
        /// Fired when the user clicks Start in Screenshot mode.
        /// </summary>
        public event EventHandler<Models.CaptureMode>? ScreenshotRequested;
        
        /// <summary>
        /// Fired when the user clicks the Library button.
        /// </summary>
        public event EventHandler? LibraryRequested;
        
        /// <summary>
        /// Fired when the user clicks the Settings button.
        /// </summary>
        public event EventHandler? SettingsRequested;
        
        public RecordBarWindow()
        {
            InitializeComponent();
        }
        
        public RecordBarWindow(SettingsService settingsService) : this()
        {
            _settingsService = settingsService;
            
            // Restore last selections from settings
            var settings = settingsService.Settings;
            _selectedCaptureMode = settings.DefaultCaptureMode;
            _isRecordMode = settings.DefaultCaptureType == Models.CaptureType.Recording;
            
            // Apply the restored selections to UI (after Loaded to ensure resources are available)
            Loaded += (s, e) =>
            {
                UpdateMode(_isRecordMode);
                UpdateCaptureMode(_selectedCaptureMode);
            };
        }
        
        /// <summary>
        /// Allow dragging the window by clicking anywhere on the bar.
        /// </summary>
        private void Grid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }
        
        // Mode toggle (Record vs Screenshot)
        private void UpdateMode(bool isRecordMode)
        {
            _isRecordMode = isRecordMode;
            
            // Save to settings
            _settingsService?.Update(s => s.DefaultCaptureType = isRecordMode 
                ? Models.CaptureType.Recording 
                : Models.CaptureType.Screenshot);
            
            // Update mode button visuals
            var recordActiveBrush = (Brush)FindResource("SystemFillColorCriticalBrush");
            var inactiveBrush = Brushes.Transparent;
            var activeText = Brushes.White;
            var inactiveText = (Brush)FindResource("TextFillColorSecondaryBrush");
            var primaryBrush = (Brush)FindResource("AccentFillColorDefaultBrush");
            
            if (isRecordMode)
            {
                // Record mode is active - red background, white text
                RecordModeBtn.Background = recordActiveBrush;
                RecordEllipse.Fill = activeText;
                RecordText.Foreground = activeText;
                
                // Screenshot mode is inactive - transparent background, secondary text
                ScreenshotModeBtn.Background = inactiveBrush;
                SnapIcon.Foreground = inactiveText;
                SnapText.Foreground = inactiveText;
                
                // Show record button, hide capture
                RecordButton.Visibility = Visibility.Visible;
                CaptureButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                // Record mode is inactive - transparent background, secondary text
                RecordModeBtn.Background = inactiveBrush;
                RecordEllipse.Fill = inactiveText;
                RecordText.Foreground = inactiveText;
                
                // Screenshot mode is active - accent background, white text
                ScreenshotModeBtn.Background = primaryBrush;
                SnapIcon.Foreground = activeText;
                SnapText.Foreground = activeText;
                
                // Show capture button, hide record
                RecordButton.Visibility = Visibility.Collapsed;
                CaptureButton.Visibility = Visibility.Visible;
            }
        }
        
        private void RecordMode_Click(object sender, RoutedEventArgs e)
        {
            UpdateMode(true);
        }
        
        private void RecordMode_Click(object sender, MouseButtonEventArgs e)
        {
            UpdateMode(true);
        }
        
        private void ScreenshotMode_Click(object sender, RoutedEventArgs e)
        {
            UpdateMode(false);
        }
        
        private void ScreenshotMode_Click(object sender, MouseButtonEventArgs e)
        {
            UpdateMode(false);
        }
        
        // Capture target selection (Screen/Window/Region)
        private void UpdateCaptureMode(Models.CaptureMode mode)
        {
            _selectedCaptureMode = mode;
            
            // Save to settings
            _settingsService?.Update(s => s.DefaultCaptureMode = mode);
            
            var activeBg = (Brush)FindResource("ControlFillColorSecondaryBrush");
            var inactiveBg = Brushes.Transparent;
            var activeIcon = (Brush)FindResource("TextFillColorPrimaryBrush");
            var inactiveIcon = (Brush)FindResource("TextFillColorSecondaryBrush");
            
            // Update backgrounds
            ScreenBtn.Background = mode == Models.CaptureMode.FullScreen ? activeBg : inactiveBg;
            WindowBtn.Background = mode == Models.CaptureMode.Window ? activeBg : inactiveBg;
            RegionBtn.Background = mode == Models.CaptureMode.Region ? activeBg : inactiveBg;
            
            // Update icon colors
            WindowIcon.Foreground = mode == Models.CaptureMode.Window ? activeIcon : inactiveIcon;
            RegionIcon.Foreground = mode == Models.CaptureMode.Region ? activeIcon : inactiveIcon;
        }
        
        private void ScreenTarget_Click(object sender, RoutedEventArgs e)
        {
            UpdateCaptureMode(Models.CaptureMode.FullScreen);
        }
        
        private void ScreenTarget_Click(object sender, MouseButtonEventArgs e)
        {
            UpdateCaptureMode(Models.CaptureMode.FullScreen);
        }
        
        private void WindowTarget_Click(object sender, RoutedEventArgs e)
        {
            UpdateCaptureMode(Models.CaptureMode.Window);
        }
        
        private void WindowTarget_Click(object sender, MouseButtonEventArgs e)
        {
            UpdateCaptureMode(Models.CaptureMode.Window);
        }
        
        private void RegionTarget_Click(object sender, RoutedEventArgs e)
        {
            UpdateCaptureMode(Models.CaptureMode.Region);
        }
        
        private void RegionTarget_Click(object sender, MouseButtonEventArgs e)
        {
            UpdateCaptureMode(Models.CaptureMode.Region);
        }
        
        // Unified start button
        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isRecordMode)
            {
                RecordRequested?.Invoke(this, _selectedCaptureMode);
            }
            else
            {
                ScreenshotRequested?.Invoke(this, _selectedCaptureMode);
            }
        }
        
        private void LibraryButton_Click(object sender, RoutedEventArgs e)
        {
            LibraryRequested?.Invoke(this, EventArgs.Empty);
        }
        
        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }
        
        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            // Hide the record bar and return to the Editor (MainWindow)
            Hide();
            var mainWindow = Application.Current.MainWindow;
            if (mainWindow != null)
            {
                mainWindow.Show();
                mainWindow.Activate();
            }
        }
    }
}
