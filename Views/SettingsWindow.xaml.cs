using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using ClipForge.Models;
using ClipForge.Services;
using Wpf.Ui.Controls;

namespace ClipForge.Views;

/// <summary>
/// Settings window for configuring application preferences.
/// </summary>
public partial class SettingsWindow : FluentWindow
{
    private readonly SettingsService _settingsService;
    private bool _isInitializing = true;
    private ObservableCollection<RegionPreset> _presets = new();

    public SettingsWindow(SettingsService settingsService)
    {
        _settingsService = settingsService;
        InitializeComponent();
        LoadSettings();
        _isInitializing = false;
    }

    private void LoadSettings()
    {
        var settings = _settingsService.Settings;

        // Frame Rate
        var fpsIndex = settings.DefaultFrameRate switch
        {
            15 => 0,
            20 => 1,
            24 => 2,
            30 => 3,
            60 => 4,
            _ => 3 // Default to 30
        };
        FrameRateComboBox.SelectedIndex = fpsIndex;

        // Capture Mode
        CaptureModeComboBox.SelectedIndex = (int)settings.DefaultCaptureMode;

        // Record Mouse Cursor
        RecordMouseCursorToggle.IsChecked = settings.RecordMouseCursor;

        // Countdown Seconds
        CountdownSecondsSlider.Value = settings.CountdownSeconds;

        // Show Frame Numbers
        ShowFrameNumbersToggle.IsChecked = settings.ShowFrameNumbers;

        // Quality sliders
        GifQualitySlider.Value = settings.GifQuality;
        Mp4QualitySlider.Value = settings.Mp4Quality;
        
        // Region Presets
        _presets = new ObservableCollection<RegionPreset>(settings.RegionPresets);
        PresetsItemsControl.ItemsSource = _presets;
    }

    private void FrameRateComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;

        var fps = FrameRateComboBox.SelectedIndex switch
        {
            0 => 15,
            1 => 20,
            2 => 24,
            3 => 30,
            4 => 60,
            _ => 30
        };

        _settingsService.Update(s => s.DefaultFrameRate = fps);
    }

    private void CaptureModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;

        var mode = (CaptureMode)CaptureModeComboBox.SelectedIndex;
        _settingsService.Update(s => s.DefaultCaptureMode = mode);
    }

    private void RecordMouseCursorToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        var isChecked = RecordMouseCursorToggle.IsChecked ?? true;
        _settingsService.Update(s => s.RecordMouseCursor = isChecked);
    }

    private void CountdownSecondsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing) return;

        _settingsService.Update(s => s.CountdownSeconds = (int)CountdownSecondsSlider.Value);
    }

    private void ShowFrameNumbersToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        var isChecked = ShowFrameNumbersToggle.IsChecked ?? false;
        _settingsService.Update(s => s.ShowFrameNumbers = isChecked);
    }

    private void GifQualitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing) return;

        _settingsService.Update(s => s.GifQuality = (int)GifQualitySlider.Value);
    }

    private void Mp4QualitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing) return;

        _settingsService.Update(s => s.Mp4Quality = (int)Mp4QualitySlider.Value);
    }
    
    private void AddPreset_Click(object sender, RoutedEventArgs e)
    {
        var name = NewPresetNameTextBox.Text?.Trim();
        var width = (int?)NewPresetWidthBox.Value;
        var height = (int?)NewPresetHeightBox.Value;
        
        if (string.IsNullOrEmpty(name) || width == null || height == null || width < 100 || height < 100)
        {
            return;
        }
        
        var preset = new RegionPreset(name, width.Value, height.Value);
        _presets.Add(preset);
        
        // Save to settings
        _settingsService.Update(s => s.RegionPresets = new System.Collections.Generic.List<RegionPreset>(_presets));
        
        // Clear inputs
        NewPresetNameTextBox.Text = "";
        NewPresetWidthBox.Value = null;
        NewPresetHeightBox.Value = null;
    }
    
    private void DeletePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Wpf.Ui.Controls.Button button && button.Tag is RegionPreset preset)
        {
            _presets.Remove(preset);
            
            // Save to settings
            _settingsService.Update(s => s.RegionPresets = new System.Collections.Generic.List<RegionPreset>(_presets));
        }
    }
}
