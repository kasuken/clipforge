using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClipForge.Models;
using ClipForge.Models.Annotations;
using ClipForge.Services;
using ClipForge.Helpers;

namespace ClipForge.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ScreenCaptureService _captureService;
    private readonly ExportService _exportService;
    private readonly LibraryService _libraryService;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _playbackTimer;
    private bool _isPlaying;
    private LibraryItem? _currentLibraryItem;
    private Views.RecordingToolbarWindow? _recordingToolbar;
    
    // Cut points that divide the timeline into segments
    private List<int> _cutPoints = new();
    
    // Timeline width - updated from view when control resizes
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayheadPosition))]
    [NotifyPropertyChangedFor(nameof(PlayheadTriangleLeft))]
    private double _timelineWidth = 850;
    
    [ObservableProperty]
    private RecordingState _recordingState = RecordingState.Idle;
    
    [ObservableProperty]
    private CaptureMode _selectedCaptureMode = CaptureMode.FullScreen;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScreenshotMode))]
    [NotifyPropertyChangedFor(nameof(IsRecordingMode))]
    private CaptureType _selectedCaptureType = CaptureType.Recording;
    
    public bool IsScreenshotMode => SelectedCaptureType == CaptureType.Screenshot;
    public bool IsRecordingMode => SelectedCaptureType == CaptureType.Recording;
    
    /// <summary>
    /// True if the current session in editor mode is a single-frame screenshot (no timeline needed).
    /// </summary>
    public bool IsCurrentSessionScreenshot => IsEditorMode && CurrentSession?.Frames.Count == 1;
    
    /// <summary>
    /// True if the current session in editor mode is a multi-frame recording (timeline needed).
    /// </summary>
    public bool IsCurrentSessionRecording => IsEditorMode && CurrentSession?.Frames.Count > 1;
    
    [ObservableProperty]
    private bool _isEditorMode;
    
    [ObservableProperty]
    private ImageSource? _previewImage;
    
    [ObservableProperty]
    private ImageSource? _currentFrameImage;
    
    [ObservableProperty]
    private int _frameCount;
    
    [ObservableProperty]
    private string _recordingDuration = "00:00";
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionDisplay))]
    private int _frameRate = 15;
    
    [ObservableProperty]
    private int _trimStart;
    
    [ObservableProperty]
    private int _trimEnd;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayheadPosition))]
    [NotifyPropertyChangedFor(nameof(PlayheadTriangleLeft))]
    [NotifyPropertyChangedFor(nameof(PositionDisplay))]
    private int _currentFrame;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionDisplay))]
    private int _maxFrame;
    
    [ObservableProperty]
    private int _exportProgress;
    
    [ObservableProperty]
    private bool _isExporting;
    
    [ObservableProperty]
    private string _statusMessage = "Ready";
    
    // Library
    [ObservableProperty]
    private ObservableCollection<LibraryItem> _libraryItems = new();
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedLibraryItem))]
    private LibraryItem? _selectedLibraryItem;
    
    [ObservableProperty]
    private bool _isLoadingLibrary;
    
    [ObservableProperty]
    private bool _isSavingRecording;
    
    [ObservableProperty]
    private int _saveProgress;
    
    public bool HasSelectedLibraryItem => SelectedLibraryItem != null;
    
    // Projects
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredLibraryItems))]
    private Project? _selectedProject;
    
    [ObservableProperty]
    private ObservableCollection<Project> _projects = new();
    
    /// <summary>
    /// Library items filtered by the currently selected project.
    /// If no project is selected or "All" is shown, returns all items.
    /// </summary>
    public IEnumerable<LibraryItem> FilteredLibraryItems => 
        SelectedProject == null 
            ? LibraryItems 
            : LibraryItems.Where(i => i.ProjectId == SelectedProject.Id);
    
    /// <summary>
    /// Refreshes the projects list and updates item counts.
    /// </summary>
    public void RefreshProjects()
    {
        var projects = _settingsService.Settings.Projects;
        foreach (var project in projects)
        {
            project.ItemCount = LibraryItems.Count(i => i.ProjectId == project.Id);
            project.IsSelected = SelectedProject?.Id == project.Id;
        }
        Projects = new ObservableCollection<Project>(projects);
    }
    
    // Segment-based editing
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedSegment))]
    [NotifyPropertyChangedFor(nameof(SelectedSegmentInfo))]
    private int _selectedSegmentIndex = -1;
    
    [ObservableProperty]
    private ObservableCollection<TimelineSegment> _segments = new();
    
    public bool HasSelectedSegment => SelectedSegmentIndex >= 0 && SelectedSegmentIndex < Segments.Count;
    public string SelectedSegmentInfo => HasSelectedSegment 
        ? FormatSegmentInfo(Segments[SelectedSegmentIndex])
        : "";
    public int SegmentCount => Segments.Count;
    
    // Settings-aware display properties (video-centric by default)
    public bool ShowFrameNumbers => _settingsService.Settings.ShowFrameNumbers;
    
    /// <summary>
    /// Current position display - time-based by default, frame-based if ShowFrameNumbers is enabled.
    /// </summary>
    public string PositionDisplay => ShowFrameNumbers
        ? $"Frame {CurrentFrame} / {MaxFrame}"
        : $"{FormatTime(CurrentFrame)} / {FormatTime(MaxFrame)}";
    
    /// <summary>
    /// Duration display during recording - always time-based for familiarity.
    /// </summary>
    public string CaptureStatusDisplay => $"{RecordingDuration}";
    
    private string FormatTime(int frameIndex)
    {
        if (FrameRate <= 0) return "0:00.0";
        var seconds = frameIndex / (double)FrameRate;
        var ts = TimeSpan.FromSeconds(seconds);
        return ts.TotalMinutes >= 1 
            ? ts.ToString(@"m\:ss\.f") 
            : ts.ToString(@"s\.f") + "s";
    }
    
    private string FormatSegmentInfo(TimelineSegment segment)
    {
        if (ShowFrameNumbers)
        {
            return $"Frames {segment.StartFrame}-{segment.EndFrame} ({segment.FrameCount} frames)";
        }
        var duration = (segment.EndFrame - segment.StartFrame + 1) / (double)FrameRate;
        return $"{FormatTime(segment.StartFrame)} - {FormatTime(segment.EndFrame)} ({duration:F1}s)";
    }
    
    // Dragging state for smooth playhead movement
    private bool _isDraggingPlayhead;
    private double _dragPlayheadPosition;
    
    // Image editing state
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCropOverlay))]
    private bool _isCropMode;
    
    [ObservableProperty]
    private Rect _cropRect = new Rect(0, 0, 1, 1); // Normalized 0-1 coordinates
    
    /// <summary>
    /// True if crop overlay should be shown (crop mode active on a screenshot).
    /// </summary>
    public bool ShowCropOverlay => IsCropMode && IsCurrentSessionScreenshot;
    
    // Shape annotation tool state
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShapeToolActive))]
    [NotifyPropertyChangedFor(nameof(ShowAnnotationCanvas))]
    [NotifyPropertyChangedFor(nameof(IsDrawingMode))]
    private bool _isAnnotationMode;
    
    /// <summary>
    /// True when in select mode (can select/move/resize shapes but not draw new ones).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDrawingMode))]
    private bool _isSelectMode = true;
    
    [ObservableProperty]
    private ShapeType _currentShapeType = ShapeType.Rectangle;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentShapeStrokeColorHex))]
    private Color _currentShapeStrokeColor = Colors.Red;
    
    [ObservableProperty]
    private double _currentShapeStrokeThickness = 3;
    
    [ObservableProperty]
    private Color _currentShapeFillColor = Colors.Transparent;
    
    // HSV color components for the color picker
    [ObservableProperty]
    private double _colorHue = 0; // 0-360
    
    [ObservableProperty]
    private double _colorSaturation = 100; // 0-100
    
    [ObservableProperty]
    private double _colorBrightness = 100; // 0-100
    
    // Flag to prevent recursive color updates when syncing HSV from a color
    private bool _isSyncingColorFromHsv = false;
    
    /// <summary>
    /// Hex string representation of the current stroke color.
    /// </summary>
    public string CurrentShapeStrokeColorHex => $"#{CurrentShapeStrokeColor.R:X2}{CurrentShapeStrokeColor.G:X2}{CurrentShapeStrokeColor.B:X2}";
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedAnnotation))]
    private ShapeAnnotation? _selectedAnnotation;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnnotations))]
    private ObservableCollection<ShapeAnnotation> _annotations = new();
    
    /// <summary>
    /// True if a shape tool is currently active.
    /// </summary>
    public bool IsShapeToolActive => IsAnnotationMode;
    
    /// <summary>
    /// True if annotation canvas should be shown. 
    /// Always visible on screenshots when there are annotations OR annotation mode is active.
    /// </summary>
    public bool ShowAnnotationCanvas => IsCurrentSessionScreenshot && (IsAnnotationMode || HasAnnotations);
    
    /// <summary>
    /// True if there are any annotations on the current frame.
    /// </summary>
    public bool HasAnnotations => Annotations.Count > 0;
    
    /// <summary>
    /// True if drawing mode is active (not in select mode and annotation mode is on).
    /// </summary>
    public bool IsDrawingMode => IsAnnotationMode && !IsSelectMode;
    
    /// <summary>
    /// True if an annotation is currently selected.
    /// </summary>
    public bool HasSelectedAnnotation => SelectedAnnotation != null;
    
    // Playhead position for visual display - uses drag position when dragging for smooth movement
    public double PlayheadPosition => _isDraggingPlayhead 
        ? _dragPlayheadPosition 
        : (MaxFrame > 0 ? (CurrentFrame / (double)MaxFrame) * TimelineWidth : 0);
    public double PlayheadTriangleLeft => PlayheadPosition - 6; // Center the triangle (half of 12px width)
    
    public RecordingSession? CurrentSession => _captureService.CurrentSession;
    
    public MainViewModel()
    {
        _captureService = new ScreenCaptureService();
        _exportService = new ExportService();
        _libraryService = new LibraryService();
        _settingsService = new SettingsService();
        
        // Load user settings
        var settings = _settingsService.Load();
        FrameRate = settings.DefaultFrameRate;
        SelectedCaptureMode = settings.DefaultCaptureMode;
        
        _captureService.FrameCaptured += OnFrameCaptured;
        _captureService.StateChanged += OnStateChanged;
        _exportService.ProgressChanged += OnExportProgressChanged;
        _libraryService.SaveProgressChanged += OnSaveProgressChanged;
        
        // Setup playback timer for preview
        _playbackTimer = new DispatcherTimer();
        _playbackTimer.Tick += OnPlaybackTick;
    }
    
    /// <summary>
    /// Access to settings service for UI binding.
    /// </summary>
    public SettingsService SettingsService => _settingsService;
    
    private void OnSaveProgressChanged(object? sender, int progress)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            SaveProgress = progress;
        });
    }
    
    private void OnPlaybackTick(object? sender, EventArgs e)
    {
        if (CurrentSession == null) return;
        
        if (CurrentFrame >= MaxFrame)
        {
            CurrentFrame = 0;
        }
        else
        {
            CurrentFrame++;
        }
    }
    
    private void OnFrameCaptured(object? sender, RecordingFrame frame)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            FrameCount = CurrentSession?.Frames.Count ?? 0;
            
            // Update preview image
            PreviewImage = ImageHelpers.CreateBitmapSourceFromFrame(frame);
            
            // Update duration
            RecordingDuration = frame.Timestamp.ToString(@"mm\:ss");
        });
    }
    
    private void OnStateChanged(object? sender, RecordingState state)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            RecordingState = state;
            StatusMessage = state switch
            {
                RecordingState.Recording => "Recording...",
                RecordingState.Paused => "Paused",
                RecordingState.Stopped => "Recording stopped",
                _ => "Ready"
            };
        });
    }
    
    private void OnExportProgressChanged(object? sender, int progress)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            ExportProgress = progress;
        });
    }
    
    [RelayCommand]
    private async Task StartRecording()
    {
        // Hide the record bar during recording setup
        HideRecordBar();
        
        _captureService.FrameRate = FrameRate;
        
        Rect? region = null;
        IntPtr? windowHandle = null;
        Rect? displayBounds = null;
        
        if (SelectedCaptureMode == CaptureMode.Region)
        {
            // Show preset picker first
            var presetPicker = new Views.RegionPresetPickerWindow(_settingsService.Settings.RegionPresets);
            presetPicker.ShowDialog();
            
            if (presetPicker.Cancelled)
            {
                StatusMessage = "Region selection cancelled";
                ShowRecordBar();
                return;
            }
            
            Views.RegionSelectionWindow regionWindow;
            if (presetPicker.IsFreeform)
            {
                regionWindow = new Views.RegionSelectionWindow();
            }
            else
            {
                regionWindow = new Views.RegionSelectionWindow(presetPicker.SelectedPreset!);
            }
            
            regionWindow.ShowDialog();
            
            if (!regionWindow.RegionSelected)
            {
                StatusMessage = "Region selection cancelled";
                ShowRecordBar();
                return;
            }
            
            region = regionWindow.SelectedRegion;
            
            // Small delay before starting
            StatusMessage = "Starting in 1 second...";
            await Task.Delay(1000);
        }
        else if (SelectedCaptureMode == CaptureMode.Window)
        {
            // Show window picker dialog
            var windowPicker = new Views.WindowPickerWindow();
            windowPicker.ShowDialog();
            
            if (!windowPicker.WindowSelected)
            {
                StatusMessage = "Window selection cancelled";
                ShowRecordBar();
                return;
            }
            
            windowHandle = windowPicker.SelectedWindowHandle;
            var windowBounds = windowPicker.SelectedWindowBounds;
            
            // Show countdown overlay on the selected window
            var countdownCompleted = false;
            var countdownCancelled = false;
            
            var countdownSeconds = _settingsService.Settings.CountdownSeconds;
            var countdown = new Views.CountdownOverlayWindow(windowHandle.Value, windowBounds, countdownSeconds);
            countdown.CountdownComplete += (s, e) => countdownCompleted = true;
            countdown.Cancelled += (s, e) => countdownCancelled = true;
            countdown.ShowDialog();
            
            if (countdownCancelled || !countdownCompleted)
            {
                StatusMessage = "Recording cancelled";
                ShowRecordBar();
                return;
            }
        }
        else // FullScreen
        {
            // Show display picker to select which monitor to record
            var displayPicker = new Views.DisplayPickerWindow();
            displayPicker.ShowDialog();
            
            if (displayPicker.Cancelled || displayPicker.SelectedDisplay == null)
            {
                StatusMessage = "Display selection cancelled";
                ShowRecordBar();
                return;
            }
            
            // Use the selected display bounds (null for IsAllDisplays which uses virtual screen)
            var selectedDisplay = displayPicker.SelectedDisplay;
            if (!selectedDisplay.IsAllDisplays)
            {
                displayBounds = selectedDisplay.Bounds;
            }
            
            // Small delay before starting to allow user to switch windows
            StatusMessage = "Starting in 1 second...";
            await Task.Delay(1000);
        }
        
        // Show the floating recording toolbar
        _recordingToolbar = new Views.RecordingToolbarWindow();
        _recordingToolbar.StopRequested += async (s, e) => await StopRecordingFromToolbar();
        _recordingToolbar.PauseRequested += (s, isPaused) =>
        {
            if (isPaused)
                _captureService.PauseRecording();
            else
                _captureService.ResumeRecording();
        };
        _recordingToolbar.Show();
        
        // Apply mouse cursor recording setting
        _captureService.RecordMouseCursor = _settingsService.Settings.RecordMouseCursor;
        _captureService.StartRecording(SelectedCaptureMode, region, windowHandle, displayBounds);
    }
    
    /// <summary>
    /// Shows the record bar window if it exists.
    /// </summary>
    private void ShowRecordBar()
    {
        // Find the RecordBarWindow in the application's windows
        foreach (Window window in Application.Current.Windows)
        {
            if (window is Views.RecordBarWindow recordBar)
            {
                recordBar.Show();
                recordBar.Activate();
                break;
            }
        }
    }
    
    /// <summary>
    /// Hides the record bar window if it exists.
    /// </summary>
    private void HideRecordBar()
    {
        // Find the RecordBarWindow in the application's windows
        foreach (Window window in Application.Current.Windows)
        {
            if (window is Views.RecordBarWindow recordBar)
            {
                recordBar.Hide();
                break;
            }
        }
    }
    
    [RelayCommand]
    private async Task TakeScreenshot()
    {
        // Hide the record bar during screenshot
        HideRecordBar();
        
        Rect? region = null;
        IntPtr? windowHandle = null;
        Rect? displayBounds = null;
        
        if (SelectedCaptureMode == CaptureMode.Region)
        {
            // Show preset picker first
            var presetPicker = new Views.RegionPresetPickerWindow(_settingsService.Settings.RegionPresets);
            presetPicker.ShowDialog();
            
            if (presetPicker.Cancelled)
            {
                StatusMessage = "Region selection cancelled";
                ShowRecordBar();
                return;
            }
            
            Views.RegionSelectionWindow regionWindow;
            if (presetPicker.IsFreeform)
            {
                regionWindow = new Views.RegionSelectionWindow();
            }
            else
            {
                regionWindow = new Views.RegionSelectionWindow(presetPicker.SelectedPreset!);
            }
            
            regionWindow.ShowDialog();
            
            if (!regionWindow.RegionSelected)
            {
                StatusMessage = "Region selection cancelled";
                ShowRecordBar();
                return;
            }
            
            region = regionWindow.SelectedRegion;
        }
        else if (SelectedCaptureMode == CaptureMode.Window)
        {
            var windowPicker = new Views.WindowPickerWindow();
            windowPicker.ShowDialog();
            
            if (!windowPicker.WindowSelected)
            {
                StatusMessage = "Window selection cancelled";
                ShowRecordBar();
                return;
            }
            
            windowHandle = windowPicker.SelectedWindowHandle;
            // Use the bounds captured at selection time to avoid timing issues
            region = windowPicker.SelectedWindowBounds;
        }
        else // FullScreen
        {
            var displayPicker = new Views.DisplayPickerWindow();
            displayPicker.ShowDialog();
            
            if (displayPicker.Cancelled || displayPicker.SelectedDisplay == null)
            {
                StatusMessage = "Display selection cancelled";
                ShowRecordBar();
                return;
            }
            
            var selectedDisplay = displayPicker.SelectedDisplay;
            if (!selectedDisplay.IsAllDisplays)
            {
                displayBounds = selectedDisplay.Bounds;
            }
        }
        
        // Small delay to ensure any dialogs are fully closed
        await Task.Delay(100);
        
        // Capture single frame - Window mode now uses PrintWindow API directly
        var frame = _captureService.CaptureFrame(SelectedCaptureMode, region, windowHandle, displayBounds);
        
        if (frame == null)
        {
            StatusMessage = "Screenshot capture failed";
            ShowRecordBar();
            return;
        }
        
        // Create a session with single frame
        var session = new RecordingSession
        {
            StartTime = DateTime.Now,
            EndTime = DateTime.Now,
            FrameRate = 1,
            Mode = SelectedCaptureMode
        };
        session.Frames.Add(frame);
        
        // Set up the session in capture service
        _captureService.SetSession(session);
        
        // Enter editor mode
        TrimStart = 0;
        TrimEnd = 0;
        MaxFrame = 0;
        CurrentFrame = 0;
        FrameCount = 1;
        SelectedSegmentIndex = -1;
        _cutPoints.Clear();
        IsCropMode = false;
        ResetCropToFullImage();
        UpdateCurrentFrameImage();
        RebuildSegments();
        IsEditorMode = true;
        OnPropertyChanged(nameof(IsCurrentSessionScreenshot));
        OnPropertyChanged(nameof(IsCurrentSessionRecording));
        OnPropertyChanged(nameof(ShowCropOverlay));
        
        StatusMessage = "Screenshot captured. Export as PNG, JPG, or BMP.";
        
        // Show main window in editor mode
        var mainWindow = Application.Current.MainWindow;
        if (mainWindow != null)
        {
            // Ensure window is in normal state (not minimized)
            if (mainWindow.WindowState == WindowState.Minimized)
            {
                mainWindow.WindowState = WindowState.Normal;
            }
            mainWindow.Show();
            mainWindow.Activate();
            // Bring window to front
            mainWindow.Topmost = true;
            mainWindow.Topmost = false;
            mainWindow.Focus();
        }
        
        // Record bar stays hidden - user can click "New Recording" in editor to show it again
        
        // Auto-save to library
        await SaveCurrentSessionToLibrary(session);
        await LoadLibraryAsync();
    }
    
    private async Task StopRecordingFromToolbar()
    {
        // Close toolbar if still open
        if (_recordingToolbar != null)
        {
            _recordingToolbar.Close();
            _recordingToolbar = null;
        }
        
        // Stop and process the recording
        await StopRecording();
        
        // Record bar stays hidden - user can click "New Recording" in editor to show it again
    }
    
    private async Task StopRecording()
    {
        // Close toolbar if still open (in case called directly)
        if (_recordingToolbar != null)
        {
            _recordingToolbar.Close();
            _recordingToolbar = null;
        }
        
        var session = _captureService.StopRecording();
        
        if (session != null && session.Frames.Count > 0)
        {
            TrimStart = 0;
            TrimEnd = session.Frames.Count - 1;
            MaxFrame = session.Frames.Count - 1;
            CurrentFrame = 0;
            SelectedSegmentIndex = -1;
            _cutPoints.Clear();
            UpdateCurrentFrameImage();
            RebuildSegments();
            IsEditorMode = true;
            OnPropertyChanged(nameof(IsCurrentSessionScreenshot));
            OnPropertyChanged(nameof(IsCurrentSessionRecording));
            _playbackTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / FrameRate);
            var duration = session.Frames.Count / (double)FrameRate;
            StatusMessage = $"Recording saved ({duration:F1}s). Use Cut to split timeline.";
            
            // Show main window in editor mode
            var mainWindow = Application.Current.MainWindow;
            if (mainWindow != null)
            {
                // Ensure window is in normal state (not minimized)
                if (mainWindow.WindowState == WindowState.Minimized)
                {
                    mainWindow.WindowState = WindowState.Normal;
                }
                mainWindow.Show();
                mainWindow.Activate();
                // Bring window to front
                mainWindow.Topmost = true;
                mainWindow.Topmost = false;
                mainWindow.Focus();
            }
            
            // Auto-save to library in background
            await SaveCurrentSessionToLibrary(session);
            
            // Load library to show in film strip
            await LoadLibraryAsync();
        }
        else
        {
            StatusMessage = "Nothing captured";
            // Show record bar again since there's no recording to edit
            ShowRecordBar();
        }
    }
    
    private async Task LoadLibraryAsync()
    {
        try
        {
            var items = await _libraryService.LoadLibraryAsync();
            LibraryItems = new ObservableCollection<LibraryItem>(items);
            
            // Select default project if none selected
            if (SelectedProject == null)
            {
                var savedProjectId = _settingsService.Settings.SelectedProjectId;
                SelectedProject = _settingsService.Settings.Projects.FirstOrDefault(p => p.Id == savedProjectId)
                    ?? _settingsService.Settings.Projects.FirstOrDefault(p => p.IsDefault);
            }
            
            RefreshProjects();
        }
        catch
        {
            // Silently fail - library is optional
        }
    }
    
    private async Task SaveCurrentSessionToLibrary(RecordingSession session)
    {
        try
        {
            IsSavingRecording = true;
            SaveProgress = 0;
            
            // Save to the currently selected project (or default)
            var projectId = _settingsService.Settings.SelectedProjectId ?? "default";
            _currentLibraryItem = await _libraryService.SaveRecordingAsync(session, projectId);
            
            StatusMessage = $"Saved to library. Use Cut to split timeline.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Save failed: {ex.Message}. Use Cut to split timeline.";
        }
        finally
        {
            IsSavingRecording = false;
        }
    }
    
    [RelayCommand]
    private void BackToCapture()
    {
        _playbackTimer.Stop();
        _isPlaying = false;
        IsEditorMode = false;
        RecordingState = RecordingState.Idle;
        PreviewImage = null;
        CurrentFrameImage = null;
        FrameCount = 0;
        SelectedSegmentIndex = -1;
        _cutPoints.Clear();
        Segments.Clear();
        _currentLibraryItem = null;
        SelectedLibraryItem = null;
        StatusMessage = "Ready";
        
        // Hide main window and show the record bar
        var mainWindow = Application.Current.MainWindow;
        mainWindow?.Hide();
        ShowRecordBar();
    }
    
    [RelayCommand]
    private void OpenSettings()
    {
        var settingsWindow = new Views.SettingsWindow(_settingsService);
        
        // Set owner to the currently active/visible window
        var mainWindow = Application.Current.MainWindow;
        if (mainWindow != null && mainWindow.IsVisible)
        {
            settingsWindow.Owner = mainWindow;
        }
        
        settingsWindow.ShowDialog();
        
        // Reload settings that may have changed
        FrameRate = _settingsService.Settings.DefaultFrameRate;
        SelectedCaptureMode = _settingsService.Settings.DefaultCaptureMode;
        
        // Update display properties
        OnPropertyChanged(nameof(ShowFrameNumbers));
        OnPropertyChanged(nameof(PositionDisplay));
        OnPropertyChanged(nameof(SelectedSegmentInfo));
        OnPropertyChanged(nameof(Projects));
        RebuildSegments();
    }
    
    [RelayCommand]
    private void ManageProjects()
    {
        var projectWindow = new Views.ProjectManagerWindow(_settingsService, LibraryItems.ToList());
        
        var mainWindow = Application.Current.MainWindow;
        if (mainWindow != null && mainWindow.IsVisible)
        {
            projectWindow.Owner = mainWindow;
        }
        
        projectWindow.ShowDialog();
        
        // Refresh projects list and item counts
        RefreshProjects();
        OnPropertyChanged(nameof(FilteredLibraryItems));
    }
    
    /// <summary>
    /// Move a library item to a different project.
    /// </summary>
    public async Task MoveItemToProjectAsync(LibraryItem item, Project project)
    {
        await _libraryService.MoveToProjectAsync(item, project.Id);
        OnPropertyChanged(nameof(FilteredLibraryItems));
    }
    
    /// <summary>
    /// Sets the selected project for filtering and for new captures.
    /// </summary>
    public void SelectProject(Project? project)
    {
        SelectedProject = project;
        if (project != null)
        {
            _settingsService.Settings.SelectedProjectId = project.Id;
            _settingsService.Save();
        }
        RefreshProjects();
        OnPropertyChanged(nameof(FilteredLibraryItems));
    }
    
    [RelayCommand]
    private async Task OpenLibrary()
    {
        // Open editor mode with just the library (no current recording)
        IsEditorMode = true;
        OnPropertyChanged(nameof(IsCurrentSessionScreenshot));
        OnPropertyChanged(nameof(IsCurrentSessionRecording));
        CurrentFrameImage = null;
        FrameCount = 0;
        MaxFrame = 0;
        CurrentFrame = 0;
        SelectedSegmentIndex = -1;
        _cutPoints.Clear();
        Segments.Clear();
        _currentLibraryItem = null;
        SelectedLibraryItem = null;
        StatusMessage = "Select a recording from the library below.";
        
        // Load library items
        await LoadLibraryAsync();
    }
    
    /// <summary>
    /// Select and load a library item from the film strip (called from code-behind).
    /// </summary>
    public async void SelectLibraryItem(LibraryItem item)
    {
        // Deselect all first
        foreach (var li in LibraryItems)
        {
            li.IsSelected = false;
        }
        
        // Select this one
        item.IsSelected = true;
        SelectedLibraryItem = item;
        
        OnPropertyChanged(nameof(HasSelectedLibraryItem));
        
        // Immediately load the recording into the editor
        await LoadRecordingFromLibrary(item);
    }
    
    /// <summary>
    /// Load a recording from library into the editor.
    /// </summary>
    private async Task LoadRecordingFromLibrary(LibraryItem item)
    {
        IsLoadingLibrary = true;
        StatusMessage = "Loading recording...";
        
        try
        {
            var progress = new Progress<int>(p => 
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    StatusMessage = $"Loading recording... {p}%";
                });
            });
            
            var session = await _libraryService.LoadRecordingAsync(item, progress);
            
            if (session != null && session.Frames.Count > 0)
            {
                // Clear current library item - edits will create a new one
                _currentLibraryItem = null;
                
                // Setup session for editing
                _captureService.SetSession(session);
                
                TrimStart = 0;
                TrimEnd = session.Frames.Count - 1;
                MaxFrame = session.Frames.Count - 1;
                CurrentFrame = 0;
                FrameCount = session.Frames.Count;
                FrameRate = session.FrameRate;
                SelectedSegmentIndex = -1;
                _cutPoints.Clear();
                IsCropMode = false;
                ResetCropToFullImage();
                
                // Load annotations for frame 0
                LoadAnnotationsFromSession(0);
                
                UpdateCurrentFrameImage();
                RebuildSegments();
                
                // Update session type properties
                OnPropertyChanged(nameof(IsCurrentSessionScreenshot));
                OnPropertyChanged(nameof(IsCurrentSessionRecording));
                OnPropertyChanged(nameof(ShowCropOverlay));
                OnPropertyChanged(nameof(ShowAnnotationCanvas));
                
                _playbackTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / FrameRate);
                
                if (session.Frames.Count == 1)
                {
                    StatusMessage = $"Loaded screenshot '{item.Name}'. Export as PNG, JPG, or BMP.";
                }
                else
                {
                    var duration = session.Frames.Count / (double)FrameRate;
                    StatusMessage = $"Loaded '{item.Name}' ({duration:F1}s). Edits will save as new recording.";
                }
            }
            else
            {
                StatusMessage = "Failed to load recording - no content found";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load recording: {ex.Message}";
        }
        finally
        {
            IsLoadingLibrary = false;
        }
    }
    
    [RelayCommand]
    private void DeleteSelectedLibraryItem()
    {
        if (SelectedLibraryItem == null) return;
        
        try
        {
            var name = SelectedLibraryItem.Name;
            _libraryService.DeleteRecording(SelectedLibraryItem);
            LibraryItems.Remove(SelectedLibraryItem);
            SelectedLibraryItem = null;
            StatusMessage = $"Deleted '{name}'";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to delete: {ex.Message}";
        }
    }
    
    // Settings commands
    [RelayCommand]
    private void ToggleFrameNumbers()
    {
        _settingsService.Update(s => s.ShowFrameNumbers = !s.ShowFrameNumbers);
        OnPropertyChanged(nameof(ShowFrameNumbers));
        OnPropertyChanged(nameof(PositionDisplay));
        OnPropertyChanged(nameof(SelectedSegmentInfo));
        RebuildSegments();
    }
    
    // Playback commands
    [RelayCommand]
    private void TogglePlayback()
    {
        if (_isPlaying)
        {
            _playbackTimer.Stop();
            _isPlaying = false;
            StatusMessage = "Paused";
        }
        else
        {
            _playbackTimer.Start();
            _isPlaying = true;
            StatusMessage = "Playing...";
        }
    }
    
    [RelayCommand]
    private void NextFrame()
    {
        if (CurrentFrame < MaxFrame)
        {
            CurrentFrame++;
        }
    }
    
    [RelayCommand]
    private void PreviousFrame()
    {
        if (CurrentFrame > 0)
        {
            CurrentFrame--;
        }
    }
    
    // Cut at playhead - creates a split in the timeline
    [RelayCommand]
    private void CutAtPlayhead()
    {
        if (CurrentSession == null || CurrentFrame <= 0 || CurrentFrame >= MaxFrame) return;
        
        // Don't add duplicate cut points
        if (_cutPoints.Contains(CurrentFrame))
        {
            StatusMessage = "Cut already exists at this frame";
            return;
        }
        
        _cutPoints.Add(CurrentFrame);
        _cutPoints.Sort();
        
        RebuildSegments();
        StatusMessage = $"Cut at {FormatTime(CurrentFrame)}. Click a segment to select, then Delete to remove.";
    }
    
    // Select a segment by index (called from code-behind)
    public void SelectSegment(int segmentIndex)
    {
        // Deselect all first
        foreach (var seg in Segments)
        {
            seg.SetSelected(false);
        }
        
        if (segmentIndex >= 0 && segmentIndex < Segments.Count)
        {
            SelectedSegmentIndex = segmentIndex;
            Segments[segmentIndex].SetSelected(true);
            
            // Don't move playhead - let user control it independently
            
            StatusMessage = $"Selected segment {segmentIndex + 1}: {FormatSegmentInfo(Segments[segmentIndex])}. Press Delete to remove.";
        }
        else
        {
            SelectedSegmentIndex = -1;
        }
        
        // Force UI refresh
        OnPropertyChanged(nameof(HasSelectedSegment));
        OnPropertyChanged(nameof(SelectedSegmentInfo));
        
        // Refresh the segments collection to update visuals
        var temp = new ObservableCollection<TimelineSegment>(Segments);
        Segments = temp;
    }
    
    [RelayCommand]
    private async Task DeleteSelectedSegment()
    {
        if (!HasSelectedSegment || CurrentSession == null) return;
        
        var segment = Segments[SelectedSegmentIndex];
        int startFrame = segment.StartFrame;
        int endFrame = segment.EndFrame;
        int deleteCount = endFrame - startFrame + 1;
        
        // Remove frames in the selected segment
        for (int i = 0; i < deleteCount; i++)
        {
            if (startFrame < CurrentSession.Frames.Count)
            {
                CurrentSession.Frames.RemoveAt(startFrame);
            }
        }
        
        // Update cut points - remove the cut point that defined the start of this segment
        // and adjust all subsequent cut points
        _cutPoints.Remove(startFrame);
        for (int i = 0; i < _cutPoints.Count; i++)
        {
            if (_cutPoints[i] > startFrame)
            {
                _cutPoints[i] -= deleteCount;
            }
        }
        // Remove any cut points that are now out of bounds
        _cutPoints.RemoveAll(c => c <= 0 || c >= CurrentSession.Frames.Count);
        
        // Update state
        FrameCount = CurrentSession.Frames.Count;
        MaxFrame = Math.Max(0, CurrentSession.Frames.Count - 1);
        TrimEnd = MaxFrame;
        
        // Adjust current frame
        CurrentFrame = Math.Clamp(startFrame, 0, MaxFrame);
        
        SelectedSegmentIndex = -1;
        
        RebuildSegments();
        UpdateCurrentFrameImage();
        
        var deletedDuration = deleteCount / (double)FrameRate;
        StatusMessage = $"Removed {deletedDuration:F1}s. Saving changes...";
        
        // Auto-save as new library item
        await SaveCurrentSessionToLibrary(CurrentSession);
        await LoadLibraryAsync();
    }
    
    private void RebuildSegments()
    {
        Segments.Clear();
        
        if (CurrentSession == null || CurrentSession.Frames.Count == 0) return;
        
        // Build segment list from cut points
        var boundaries = new List<int> { 0 };
        boundaries.AddRange(_cutPoints.Where(c => c > 0 && c < CurrentSession.Frames.Count));
        boundaries.Add(CurrentSession.Frames.Count);
        
        for (int i = 0; i < boundaries.Count - 1; i++)
        {
            int startFrame = boundaries[i];
            int endFrame = boundaries[i + 1] - 1;
            
            if (endFrame < startFrame) continue;
            
            // Calculate visual properties based on current timeline width
            double segmentWidth = ((endFrame - startFrame + 1) / (double)CurrentSession.Frames.Count) * TimelineWidth;
            double marginLeft = (startFrame / (double)CurrentSession.Frames.Count) * TimelineWidth;
            
            // Create label - time-based by default, frame-based if ShowFrameNumbers is enabled
            string label = ShowFrameNumbers 
                ? $"{startFrame}-{endFrame}"
                : FormatSegmentLabel(startFrame, endFrame);
            
            var segment = new TimelineSegment
            {
                Index = i,
                StartFrame = startFrame,
                EndFrame = endFrame,
                Width = Math.Max(20, segmentWidth - 2), // Min width of 20, leave 2px gap
                Margin = new Thickness(marginLeft, 0, 0, 0),
                Label = label
            };
            segment.SetSelected(i == SelectedSegmentIndex);
            
            Segments.Add(segment);
        }
        
        OnPropertyChanged(nameof(SegmentCount));
        OnPropertyChanged(nameof(HasSelectedSegment));
        OnPropertyChanged(nameof(SelectedSegmentInfo));
    }
    
    private string FormatSegmentLabel(int startFrame, int endFrame)
    {
        if (FrameRate <= 0) return "";
        var duration = (endFrame - startFrame + 1) / (double)FrameRate;
        return $"{duration:F1}s";
    }
    
    partial void OnTimelineWidthChanged(double value)
    {
        // Recalculate segment positions when timeline width changes
        RebuildSegments();
    }
    
    /// <summary>
    /// Start dragging the playhead - enables smooth visual tracking.
    /// </summary>
    public void StartDragging()
    {
        _isDraggingPlayhead = true;
    }
    
    /// <summary>
    /// End dragging the playhead - snaps to final frame.
    /// </summary>
    public void EndDragging()
    {
        _isDraggingPlayhead = false;
        OnPropertyChanged(nameof(PlayheadPosition));
        OnPropertyChanged(nameof(PlayheadTriangleLeft));
    }
    
    /// <summary>
    /// Scrub to a position based on mouse X coordinate relative to timeline width.
    /// During dragging, provides smooth visual movement.
    /// </summary>
    public void ScrubToPosition(double relativeX)
    {
        if (MaxFrame <= 0 || TimelineWidth <= 0) return;
        
        // Clamp position to valid range
        double clampedX = Math.Clamp(relativeX, 0, TimelineWidth);
        
        // During drag, set playhead position directly for smooth movement
        if (_isDraggingPlayhead)
        {
            _dragPlayheadPosition = clampedX;
            OnPropertyChanged(nameof(PlayheadPosition));
            OnPropertyChanged(nameof(PlayheadTriangleLeft));
        }
        
        // Always update frame (this also updates the preview image)
        double ratio = clampedX / TimelineWidth;
        int newFrame = (int)Math.Round(ratio * MaxFrame);
        if (newFrame != CurrentFrame)
        {
            CurrentFrame = newFrame;
        }
    }
    
    partial void OnCurrentFrameChanged(int oldValue, int newValue)
    {
        // Save annotations for the previous frame before switching
        SaveAnnotationsToSession(oldValue);
        
        // Load annotations for the new frame
        LoadAnnotationsFromSession(newValue);
        
        UpdateCurrentFrameImage();
        OnPropertyChanged(nameof(PlayheadPosition));
        OnPropertyChanged(nameof(PlayheadTriangleLeft));
        OnPropertyChanged(nameof(PositionDisplay));
    }
    
    /// <summary>
    /// Saves the current Annotations collection to the session's FrameAnnotations.
    /// </summary>
    private void SaveAnnotationsToSession(int frameIndex)
    {
        if (CurrentSession == null || frameIndex < 0) return;
        CurrentSession.SetAnnotationsForFrame(frameIndex, Annotations);
    }
    
    /// <summary>
    /// Loads annotations for the specified frame from the session.
    /// </summary>
    private void LoadAnnotationsFromSession(int frameIndex)
    {
        if (CurrentSession == null || frameIndex < 0)
        {
            Annotations = new ObservableCollection<ShapeAnnotation>();
            return;
        }
        
        var frameAnnotations = CurrentSession.GetAnnotationsForFrame(frameIndex);
        Annotations = new ObservableCollection<ShapeAnnotation>(frameAnnotations);
        SelectedAnnotation = null;
        
        OnPropertyChanged(nameof(ShowAnnotationCanvas));
        OnPropertyChanged(nameof(HasAnnotations));
        AnnotationsChanged?.Invoke(this, EventArgs.Empty);
    }
    
    partial void OnTrimStartChanged(int value)
    {
        if (CurrentSession != null)
        {
            CurrentSession.TrimStartFrame = value;
            if (CurrentFrame < value) CurrentFrame = value;
        }
    }
    
    partial void OnTrimEndChanged(int value)
    {
        if (CurrentSession != null)
        {
            CurrentSession.TrimEndFrame = value;
            if (CurrentFrame > value) CurrentFrame = value;
        }
    }
    
    private void UpdateCurrentFrameImage()
    {
        if (CurrentSession == null || CurrentSession.Frames.Count == 0) return;
        
        var frameIndex = Math.Clamp(CurrentFrame, 0, CurrentSession.Frames.Count - 1);
        var frame = CurrentSession.Frames[frameIndex];
        
        CurrentFrameImage = ImageHelpers.CreateBitmapSourceFromFrame(frame);
    }
    
    /// <summary>
    /// Helper method that handles the common export workflow: null check, save dialog, progress tracking, and error handling.
    /// </summary>
    private async Task ExportWithDialogAsync(string filter, string defaultExt, string formatName, Func<string, Task> exportAction)
    {
        if (CurrentSession == null) return;
        
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = filter,
            DefaultExt = defaultExt,
            FileName = $"recording_{DateTime.Now:yyyyMMdd_HHmmss}"
        };
        
        if (dialog.ShowDialog() == true)
        {
            IsExporting = true;
            ExportProgress = 0;
            StatusMessage = $"Exporting {formatName}...";
            
            try
            {
                await exportAction(dialog.FileName);
                StatusMessage = $"Saved to {dialog.FileName}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Export failed: {ex.Message}";
            }
            finally
            {
                IsExporting = false;
            }
        }
    }
    
    [RelayCommand]
    private Task ExportAsGif() =>
        ExportWithDialogAsync("GIF Image|*.gif", ".gif", "GIF", path => _exportService.ExportToGifAsync(CurrentSession!, path));
    
    [RelayCommand]
    private Task ExportAsVideo() =>
        ExportWithDialogAsync("MP4 Video|*.mp4", ".mp4", "MP4", path => _exportService.ExportToMp4Async(CurrentSession!, path));
    
    [RelayCommand]
    private Task ExportAsPng() =>
        ExportWithDialogAsync("PNG Image|*.png", ".png", "PNG", path => ExportImageAsync(path, System.Drawing.Imaging.ImageFormat.Png));
    
    [RelayCommand]
    private Task ExportAsJpg() =>
        ExportWithDialogAsync("JPEG Image|*.jpg", ".jpg", "JPG", path => ExportImageAsync(path, System.Drawing.Imaging.ImageFormat.Jpeg));
    
    [RelayCommand]
    private Task ExportAsBmp() =>
        ExportWithDialogAsync("BMP Image|*.bmp", ".bmp", "BMP", path => ExportImageAsync(path, System.Drawing.Imaging.ImageFormat.Bmp));
    
    // Image editing commands
    
    [RelayCommand]
    private void ToggleCropMode()
    {
        IsCropMode = !IsCropMode;
        if (IsCropMode)
        {
            // Reset crop rect to full image when entering crop mode
            ResetCropToFullImage();
            StatusMessage = "Crop mode: drag edges or corners to adjust. Click Apply Crop when done.";
        }
        else
        {
            StatusMessage = "Crop cancelled.";
        }
        OnPropertyChanged(nameof(ShowCropOverlay));
    }
    
    /// <summary>
    /// Resets crop rect to full image and notifies the crop control to reset.
    /// </summary>
    public void ResetCropToFullImage()
    {
        CropRect = new Rect(0, 0, 1, 1);
        CropResetRequested?.Invoke(this, EventArgs.Empty);
    }
    
    /// <summary>
    /// Event fired when crop control should reset to full image bounds.
    /// </summary>
    public event EventHandler? CropResetRequested;
    
    /// <summary>
    /// Raised when the image dimensions change and canvas bounds need immediate synchronous update.
    /// Passes the new image dimensions directly since binding may not have updated yet.
    /// </summary>
    public event EventHandler<ImageDimensionsEventArgs>? ImageBoundsChanged;
    
    /// <summary>
    /// Event args containing image dimensions for synchronous canvas update.
    /// </summary>
    public class ImageDimensionsEventArgs : EventArgs
    {
        public int Width { get; }
        public int Height { get; }
        
        public ImageDimensionsEventArgs(int width, int height)
        {
            Width = width;
            Height = height;
        }
    }
    
    [RelayCommand]
    private void CancelCrop()
    {
        IsCropMode = false;
        ResetCropToFullImage();
        OnPropertyChanged(nameof(ShowCropOverlay));
        StatusMessage = "Crop cancelled.";
    }
    
    [RelayCommand]
    private async Task ApplyCrop()
    {
        if (CurrentSession == null || CurrentSession.Frames.Count == 0) return;
        
        // Get the current frame
        var frameIndex = Math.Clamp(CurrentFrame, 0, CurrentSession.Frames.Count - 1);
        var frame = CurrentSession.Frames[frameIndex];
        
        // Calculate pixel coordinates from normalized crop rect
        int cropX = (int)Math.Round(CropRect.X * frame.Width);
        int cropY = (int)Math.Round(CropRect.Y * frame.Height);
        int cropWidth = (int)Math.Round(CropRect.Width * frame.Width);
        int cropHeight = (int)Math.Round(CropRect.Height * frame.Height);
        
        // Clamp to valid bounds
        cropX = Math.Clamp(cropX, 0, frame.Width - 1);
        cropY = Math.Clamp(cropY, 0, frame.Height - 1);
        cropWidth = Math.Clamp(cropWidth, 1, frame.Width - cropX);
        cropHeight = Math.Clamp(cropHeight, 1, frame.Height - cropY);
        
        // Skip if no actual crop needed
        if (cropX == 0 && cropY == 0 && cropWidth == frame.Width && cropHeight == frame.Height)
        {
            IsCropMode = false;
            OnPropertyChanged(nameof(ShowCropOverlay));
            StatusMessage = "No crop applied (full image selected).";
            return;
        }
        
        // Create cropped image data
        int newStride = cropWidth * 4; // BGRA = 4 bytes per pixel
        byte[] croppedData = new byte[cropHeight * newStride];
        
        for (int y = 0; y < cropHeight; y++)
        {
            int srcOffset = ((cropY + y) * frame.Stride) + (cropX * 4);
            int dstOffset = y * newStride;
            Array.Copy(frame.ImageData, srcOffset, croppedData, dstOffset, newStride);
        }
        
        // Update the frame with cropped data
        frame.ImageData = croppedData;
        frame.Width = cropWidth;
        frame.Height = cropHeight;
        frame.Stride = newStride;
        
        // Exit crop mode first
        IsCropMode = false;
        ResetCropToFullImage();
        OnPropertyChanged(nameof(ShowCropOverlay));
        
        // Update the displayed image FIRST (critical for correct canvas scale factors)
        UpdateCurrentFrameImage();
        
        // Force synchronous canvas bounds update BEFORE modifying annotations
        // This ensures scale factors are correct when annotations are re-rendered
        // Pass the new dimensions directly since the binding hasn't updated yet
        ImageBoundsChanged?.Invoke(this, new ImageDimensionsEventArgs(cropWidth, cropHeight));
        
        // Transform annotations to the new cropped coordinate system
        TransformAnnotationsForCrop(cropX, cropY, cropWidth, cropHeight);
        
        // Force WPF binding update by creating a new collection with the transformed annotations
        // (WPF binding doesn't detect property changes on objects within a collection)
        Annotations = new ObservableCollection<ShapeAnnotation>(Annotations);
        
        // Save the transformed annotations back to the session
        SaveAnnotationsToSession(frameIndex);
        
        // Notify that annotations may have changed
        OnPropertyChanged(nameof(HasAnnotations));
        OnPropertyChanged(nameof(ShowAnnotationCanvas));
        
        StatusMessage = $"Cropped to {cropWidth}x{cropHeight}. Saving...";
        
        // Auto-save to library
        await SaveCurrentSessionToLibrary(CurrentSession);
        await LoadLibraryAsync();
        
        StatusMessage = $"Cropped to {cropWidth}x{cropHeight} and saved.";
    }
    
    /// <summary>
    /// Transforms all annotation coordinates to match a new cropped coordinate system.
    /// Removes annotations that fall completely outside the crop region.
    /// </summary>
    private void TransformAnnotationsForCrop(int cropX, int cropY, int cropWidth, int cropHeight)
    {
        var cropBounds = new Rect(0, 0, cropWidth, cropHeight);
        var annotationsToRemove = new List<ShapeAnnotation>();
        
        foreach (var annotation in Annotations)
        {
            // Transform coordinates: subtract crop origin to shift to new coordinate system
            var newStartPoint = new Point(
                annotation.StartPoint.X - cropX,
                annotation.StartPoint.Y - cropY);
            var newEndPoint = new Point(
                annotation.EndPoint.X - cropX,
                annotation.EndPoint.Y - cropY);
            
            // Calculate the annotation's bounds after transformation
            var annotationBounds = new Rect(
                Math.Min(newStartPoint.X, newEndPoint.X),
                Math.Min(newStartPoint.Y, newEndPoint.Y),
                Math.Abs(newEndPoint.X - newStartPoint.X),
                Math.Abs(newEndPoint.Y - newStartPoint.Y));
            
            // Check if annotation is completely outside crop bounds
            if (!cropBounds.IntersectsWith(annotationBounds) && 
                !cropBounds.Contains(newStartPoint) && 
                !cropBounds.Contains(newEndPoint))
            {
                annotationsToRemove.Add(annotation);
                continue;
            }
            
            // Clamp coordinates to stay within the new image bounds
            newStartPoint = new Point(
                Math.Clamp(newStartPoint.X, 0, cropWidth),
                Math.Clamp(newStartPoint.Y, 0, cropHeight));
            newEndPoint = new Point(
                Math.Clamp(newEndPoint.X, 0, cropWidth),
                Math.Clamp(newEndPoint.Y, 0, cropHeight));
            
            // Update the annotation with transformed coordinates
            annotation.StartPoint = newStartPoint;
            annotation.EndPoint = newEndPoint;
        }
        
        // Remove annotations that were completely outside the crop region
        foreach (var annotation in annotationsToRemove)
        {
            Annotations.Remove(annotation);
        }
        
        // Deselect if the selected annotation was removed
        if (SelectedAnnotation != null && annotationsToRemove.Contains(SelectedAnnotation))
        {
            SelectedAnnotation = null;
        }
    }
    
    /// <summary>
    /// Update crop rect from the crop control (called from code-behind).
    /// </summary>
    public void UpdateCropRect(Rect normalizedRect)
    {
        CropRect = normalizedRect;
    }
    
    // Shape annotation commands
    
    [RelayCommand]
    private void ToggleAnnotationMode()
    {
        IsAnnotationMode = !IsAnnotationMode;
        if (IsAnnotationMode)
        {
            // Exit crop mode if active
            if (IsCropMode)
            {
                IsCropMode = false;
                OnPropertyChanged(nameof(ShowCropOverlay));
            }
            // Default to select mode when entering annotation mode
            IsSelectMode = true;
            StatusMessage = "Shapes mode: Use Select tool to edit existing shapes, or pick a shape to draw.";
        }
        else
        {
            // Deselect but keep annotations visible
            SelectedAnnotation = null;
            StatusMessage = HasAnnotations ? "Shape editing disabled. Shapes remain visible." : "Shape tool disabled.";
        }
        OnPropertyChanged(nameof(ShowAnnotationCanvas));
    }
    
    [RelayCommand]
    private void EnterSelectMode()
    {
        IsSelectMode = true;
        
        // Ensure annotation mode is active
        if (!IsAnnotationMode)
        {
            IsAnnotationMode = true;
            // Exit crop mode if active
            if (IsCropMode)
            {
                IsCropMode = false;
                OnPropertyChanged(nameof(ShowCropOverlay));
            }
            OnPropertyChanged(nameof(ShowAnnotationCanvas));
        }
        
        StatusMessage = "Select mode: Click shapes to select, drag to move, use handles to resize.";
    }
    
    [RelayCommand]
    private void SelectShapeType(ShapeType shapeType)
    {
        CurrentShapeType = shapeType;
        
        // Exit select mode when picking a shape to draw
        IsSelectMode = false;
        
        // Ensure annotation mode is active
        if (!IsAnnotationMode)
        {
            IsAnnotationMode = true;
            // Exit crop mode if active
            if (IsCropMode)
            {
                IsCropMode = false;
                OnPropertyChanged(nameof(ShowCropOverlay));
            }
            OnPropertyChanged(nameof(ShowAnnotationCanvas));
        }
        
        var shapeName = shapeType.ToString().ToLower();
        StatusMessage = $"Draw a {shapeName} by clicking and dragging. Use Select tool to edit existing shapes.";
    }
    
    [RelayCommand]
    private void SetShapeStrokeColor(Color color)
    {
        CurrentShapeStrokeColor = color;
        
        // Also update selected annotation if any
        if (SelectedAnnotation != null)
        {
            SelectedAnnotation.StrokeColor = color;
            // Force re-render of the canvas
            AnnotationsChanged?.Invoke(this, EventArgs.Empty);
            StatusMessage = $"Updated shape color.";
        }
    }
    
    [RelayCommand]
    private void SetShapeStrokeThickness(double thickness)
    {
        CurrentShapeStrokeThickness = thickness;
        
        // Also update selected annotation if any
        if (SelectedAnnotation != null)
        {
            SelectedAnnotation.StrokeThickness = thickness;
            // Force re-render of the canvas
            AnnotationsChanged?.Invoke(this, EventArgs.Empty);
            StatusMessage = $"Updated stroke thickness to {thickness:F0}px.";
        }
    }
    
    /// <summary>
    /// Updates the current stroke color from the HSV sliders.
    /// Called when any of the color sliders change.
    /// </summary>
    public void UpdateColorFromHsv()
    {
        // Don't update if we're in the middle of syncing HSV from a color
        if (_isSyncingColorFromHsv) return;
        
        var color = ColorHelpers.HsvToRgb(ColorHue, ColorSaturation / 100.0, ColorBrightness / 100.0);
        SetShapeStrokeColor(color);
    }
    
    /// <summary>
    /// Syncs the HSV sliders to match a given color (e.g., when selecting a preset or an existing shape).
    /// </summary>
    public void SyncHsvFromColor(Color color)
    {
        _isSyncingColorFromHsv = true;
        try
        {
            var (h, s, v) = ColorHelpers.RgbToHsv(color);
            // Update the properties (will trigger slider ValueChanged but UpdateColorFromHsv will early-exit)
            ColorHue = h;
            ColorSaturation = s * 100;
            ColorBrightness = v * 100;
        }
        finally
        {
            _isSyncingColorFromHsv = false;
        }
    }
    
    [RelayCommand]
    private void DeleteSelectedAnnotation()
    {
        if (SelectedAnnotation != null)
        {
            Annotations.Remove(SelectedAnnotation);
            SelectedAnnotation = null;
            
            // Save annotations to session storage
            SaveAnnotationsToSession(CurrentFrame);
            
            // Update visibility properties
            OnPropertyChanged(nameof(HasAnnotations));
            OnPropertyChanged(nameof(ShowAnnotationCanvas));
            
            StatusMessage = "Annotation deleted.";
        }
    }
    
    /// <summary>
    /// Event fired when annotations need to be re-rendered.
    /// </summary>
    public event EventHandler? AnnotationsChanged;
    
    /// <summary>
    /// Called when an annotation is added from the canvas.
    /// </summary>
    public void OnAnnotationAdded(ShapeAnnotation annotation)
    {
        // Set this as the selected annotation so property changes affect it immediately
        SelectedAnnotation = annotation;
        
        // Sync HSV sliders to match the new shape's color
        SyncHsvFromColor(annotation.StrokeColor);
        
        // Save annotations to session storage
        SaveAnnotationsToSession(CurrentFrame);
        
        // Update visibility properties
        OnPropertyChanged(nameof(HasAnnotations));
        OnPropertyChanged(nameof(ShowAnnotationCanvas));
        
        StatusMessage = $"Added {annotation.ShapeType.ToString().ToLower()} annotation. Change color/thickness or click to select and edit.";
    }
    
    /// <summary>
    /// Called when an annotation is selected on the canvas.
    /// </summary>
    public void OnAnnotationSelected(ShapeAnnotation? annotation)
    {
        SelectedAnnotation = annotation;
        
        if (annotation != null)
        {
            // Update current colors to match selected annotation
            CurrentShapeStrokeColor = annotation.StrokeColor;
            CurrentShapeStrokeThickness = annotation.StrokeThickness;
            CurrentShapeFillColor = annotation.FillColor;
            
            // Sync HSV sliders to match the selected shape's color
            SyncHsvFromColor(annotation.StrokeColor);
            
            StatusMessage = $"Selected {annotation.ShapeType.ToString().ToLower()}. Change colors/thickness or press Delete to remove.";
        }
    }
    
    /// <summary>
    /// Called when an annotation is modified on the canvas.
    /// </summary>
    public void OnAnnotationModified(ShapeAnnotation annotation)
    {
        // Save annotations to session storage after modification
        SaveAnnotationsToSession(CurrentFrame);
        
        StatusMessage = $"Modified {annotation.ShapeType.ToString().ToLower()} annotation.";
    }
    
    /// <summary>
    /// Exports the current frame as an image file.
    /// </summary>
    private Task ExportImageAsync(string filePath, System.Drawing.Imaging.ImageFormat format)
    {
        return Task.Run(() =>
        {
            // Get current frame (or first frame for single-frame screenshots)
            var frame = CurrentSession!.Frames[Math.Clamp(CurrentFrame, 0, CurrentSession.Frames.Count - 1)];
            
            using var bitmap = new System.Drawing.Bitmap(
                frame.Width, 
                frame.Height, 
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            
            var bitmapData = bitmap.LockBits(
                new System.Drawing.Rectangle(0, 0, frame.Width, frame.Height),
                System.Drawing.Imaging.ImageLockMode.WriteOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            
            try
            {
                System.Runtime.InteropServices.Marshal.Copy(
                    frame.ImageData, 0, bitmapData.Scan0, frame.ImageData.Length);
            }
            finally
            {
                bitmap.UnlockBits(bitmapData);
            }
            
            bitmap.Save(filePath, format);
        });
    }
}
