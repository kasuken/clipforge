using System.Configuration;
using System.Data;
using System.Windows;
using ClipForge.Views;
using ClipForge.ViewModels;
using ClipForge.Models;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ClipForge;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private RecordBarWindow? _recordBar;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private Services.SettingsService? _settingsService;
    private Forms.NotifyIcon? _trayIcon;
    
    private void Application_Startup(object sender, StartupEventArgs e)
    {
        // Load settings first so they can be shared
        _settingsService = new Services.SettingsService();
        _settingsService.Load();
        
        // Create the shared ViewModel
        _mainViewModel = new MainViewModel();
        
        // Create main window (Editor) but keep it hidden initially so the record bar is the first experience
        _mainWindow = new MainWindow();
        _mainWindow.DataContext = _mainViewModel;
        _mainWindow.Closed += (s, args) => _mainWindow = null;
        // Keep MainWindow pointing to the editor window so downstream code (e.g., showing editor after capture) still works
        MainWindow = _mainWindow;
        
        // Create and show the record bar as the homepage experience (with settings for remembering selections)
        _recordBar = new RecordBarWindow(_settingsService);
        _recordBar.RecordRequested += OnRecordRequested;
        _recordBar.ScreenshotRequested += OnScreenshotRequested;
        _recordBar.LibraryRequested += OnLibraryRequested;
        _recordBar.SettingsRequested += OnSettingsRequested;
        _recordBar.Show();
        _recordBar.Activate();
        
        // Setup system tray icon
        SetupTrayIcon();
    }

    private void ShowEditorWindow()
    {
        if (_mainViewModel == null) return;
        // If the editor window was closed, recreate it
        if (_mainWindow == null)
        {
            _mainWindow = new MainWindow();
            _mainWindow.DataContext = _mainViewModel;
            _mainWindow.Closed += (s, args) => _mainWindow = null;
            MainWindow = _mainWindow;
        }

        _mainWindow.Show();
        _mainWindow.Activate();
        _mainWindow.WindowState = WindowState.Normal;
    }
    
    private void SetupTrayIcon()
    {
        // Create context menu for tray icon
        var contextMenu = new Forms.ContextMenuStrip();
        
        // Show Record Bar (main UI)
        var showItem = new Forms.ToolStripMenuItem("Open ClipForge");
        showItem.Font = new Drawing.Font(showItem.Font, Drawing.FontStyle.Bold);
        showItem.Click += (s, e) => ShowRecordBar();
        contextMenu.Items.Add(showItem);
        
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        
        // Quick Record submenu
        var recordMenu = new Forms.ToolStripMenuItem("Quick Record");
        
        var recordScreen = new Forms.ToolStripMenuItem("Full Screen");
        recordScreen.Click += async (s, e) => await StartQuickRecord(CaptureMode.FullScreen);
        recordMenu.DropDownItems.Add(recordScreen);
        
        var recordWindow = new Forms.ToolStripMenuItem("Window");
        recordWindow.Click += async (s, e) => await StartQuickRecord(CaptureMode.Window);
        recordMenu.DropDownItems.Add(recordWindow);
        
        var recordRegion = new Forms.ToolStripMenuItem("Region");
        recordRegion.Click += async (s, e) => await StartQuickRecord(CaptureMode.Region);
        recordMenu.DropDownItems.Add(recordRegion);
        
        contextMenu.Items.Add(recordMenu);
        
        // Quick Screenshot submenu
        var screenshotMenu = new Forms.ToolStripMenuItem("Quick Screenshot");
        
        var screenshotScreen = new Forms.ToolStripMenuItem("Full Screen");
        screenshotScreen.Click += async (s, e) => await StartQuickScreenshot(CaptureMode.FullScreen);
        screenshotMenu.DropDownItems.Add(screenshotScreen);
        
        var screenshotWindow = new Forms.ToolStripMenuItem("Window");
        screenshotWindow.Click += async (s, e) => await StartQuickScreenshot(CaptureMode.Window);
        screenshotMenu.DropDownItems.Add(screenshotWindow);
        
        var screenshotRegion = new Forms.ToolStripMenuItem("Region");
        screenshotRegion.Click += async (s, e) => await StartQuickScreenshot(CaptureMode.Region);
        screenshotMenu.DropDownItems.Add(screenshotRegion);
        
        contextMenu.Items.Add(screenshotMenu);
        
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        
        // Library
        var libraryItem = new Forms.ToolStripMenuItem("Library");
        libraryItem.Click += async (s, e) => await OpenLibrary();
        contextMenu.Items.Add(libraryItem);
        
        // Settings
        var settingsItem = new Forms.ToolStripMenuItem("Settings");
        settingsItem.Click += (s, e) => _mainViewModel?.OpenSettingsCommand.Execute(null);
        contextMenu.Items.Add(settingsItem);
        
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        
        // Exit
        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (s, e) => ExitApplication();
        contextMenu.Items.Add(exitItem);
        
        // Create tray icon
        _trayIcon = new Forms.NotifyIcon
        {
            Text = "ClipForge - Screen Capture",
            ContextMenuStrip = contextMenu,
            Visible = true
        };
        
        // Try to load icon from file, fallback to application icon
        try
        {
            var iconPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "ClipForge.ico");
            if (System.IO.File.Exists(iconPath))
            {
                _trayIcon.Icon = new Drawing.Icon(iconPath);
            }
            else
            {
                // Try to convert the embedded PNG logo to an icon
                try
                {
                    var uri = new Uri("pack://application:,,,/Assets/LogoSmall.png", UriKind.Absolute);
                    var streamInfo = Application.GetResourceStream(uri);
                    if (streamInfo != null)
                    {
                        using var bitmap = new Drawing.Bitmap(streamInfo.Stream);
                        var iconHandle = bitmap.GetHicon();
                        _trayIcon.Icon = Drawing.Icon.FromHandle(iconHandle);
                    }
                    else
                    {
                        _trayIcon.Icon = Drawing.SystemIcons.Application;
                    }
                }
                catch
                {
                    // Use embedded application icon as fallback
                    var exePath = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exePath))
                    {
                        _trayIcon.Icon = Drawing.Icon.ExtractAssociatedIcon(exePath);
                    }
                    else
                    {
                        _trayIcon.Icon = Drawing.SystemIcons.Application;
                    }
                }
            }
        }
        catch
        {
            // Use system default icon as last resort
            _trayIcon.Icon = Drawing.SystemIcons.Application;
        }
        
        // Double-click to open
        _trayIcon.DoubleClick += (s, e) => ShowRecordBar();
    }
    
    private void ShowRecordBar()
    {
        if (_recordBar == null) return;
        
        _recordBar.Show();
        _recordBar.Activate();
        _recordBar.WindowState = WindowState.Normal;
    }
    
    private async Task StartQuickRecord(CaptureMode mode)
    {
        if (_mainViewModel == null) return;
        
        // Hide the record bar during recording
        _recordBar?.Hide();
        
        _mainViewModel.SelectedCaptureMode = mode;
        _mainViewModel.SelectedCaptureType = CaptureType.Recording;
        await _mainViewModel.StartRecordingCommand.ExecuteAsync(null);
    }
    
    private async Task StartQuickScreenshot(CaptureMode mode)
    {
        if (_mainViewModel == null) return;
        
        // Hide the record bar during capture
        _recordBar?.Hide();
        
        _mainViewModel.SelectedCaptureMode = mode;
        _mainViewModel.SelectedCaptureType = CaptureType.Screenshot;
        await _mainViewModel.TakeScreenshotCommand.ExecuteAsync(null);
    }
    
    private async Task OpenLibrary()
    {
        if (_mainViewModel == null) return;
        await _mainViewModel.OpenLibraryCommand.ExecuteAsync(null);
        ShowEditorWindow();
    }
    
    private void ExitApplication()
    {
        // Cleanup tray icon
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        
        Shutdown();
    }
    
    protected override void OnExit(ExitEventArgs e)
    {
        // Cleanup tray icon on exit
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        
        base.OnExit(e);
    }
    
    private async void OnRecordRequested(object? sender, CaptureMode mode)
    {
        if (_mainViewModel == null) return;
        
        // Hide the record bar during recording
        _recordBar?.Hide();
        
        // Set capture mode and start recording
        _mainViewModel.SelectedCaptureMode = mode;
        _mainViewModel.SelectedCaptureType = CaptureType.Recording;
        await _mainViewModel.StartRecordingCommand.ExecuteAsync(null);
    }
    
    private async void OnScreenshotRequested(object? sender, CaptureMode mode)
    {
        if (_mainViewModel == null) return;
        
        // Hide the record bar during capture
        _recordBar?.Hide();
        
        // Set capture mode and take screenshot
        _mainViewModel.SelectedCaptureMode = mode;
        _mainViewModel.SelectedCaptureType = CaptureType.Screenshot;
        await _mainViewModel.TakeScreenshotCommand.ExecuteAsync(null);
    }
    
    private async void OnLibraryRequested(object? sender, EventArgs e)
    {
        if (_mainViewModel == null) return;
        // Show the main window with editor mode
        await _mainViewModel.OpenLibraryCommand.ExecuteAsync(null);
        ShowEditorWindow();
        
        // Keep record bar visible for quick access
    }
    
    private void OnSettingsRequested(object? sender, EventArgs e)
    {
        if (_mainViewModel == null) return;
        _mainViewModel.OpenSettingsCommand.Execute(null);
    }
}
