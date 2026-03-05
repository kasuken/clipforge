using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using ClipForge.Models;
using Wpf.Ui.Controls;

namespace ClipForge.Views;

/// <summary>
/// Window for selecting between freeform region selection or a predefined size.
/// </summary>
public partial class RegionPresetPickerWindow : FluentWindow
{
    /// <summary>
    /// True if user cancelled.
    /// </summary>
    public bool Cancelled { get; private set; } = true;
    
    /// <summary>
    /// True if user selected freeform (click and drag).
    /// </summary>
    public bool IsFreeform { get; private set; }
    
    /// <summary>
    /// The selected preset (if not freeform).
    /// </summary>
    public RegionPreset? SelectedPreset { get; private set; }
    
    public RegionPresetPickerWindow(IEnumerable<RegionPreset> presets)
    {
        InitializeComponent();
        
        var presetList = new List<RegionPreset>(presets);
        PresetsItemsControl.ItemsSource = presetList;
        
        // Show empty state if no presets
        NoPresetsText.Visibility = presetList.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    
    private void FreeformButton_Click(object sender, RoutedEventArgs e)
    {
        SelectFreeform();
    }
    
    private void FreeformBorder_Click(object sender, MouseButtonEventArgs e)
    {
        SelectFreeform();
    }
    
    private void SelectFreeform()
    {
        Cancelled = false;
        IsFreeform = true;
        SelectedPreset = null;
        Close();
    }
    
    private void PresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Wpf.Ui.Controls.Button button && button.Tag is RegionPreset preset)
        {
            SelectPreset(preset);
        }
    }
    
    private void PresetBorder_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is RegionPreset preset)
        {
            SelectPreset(preset);
        }
    }
    
    private void SelectPreset(RegionPreset preset)
    {
        Cancelled = false;
        IsFreeform = false;
        SelectedPreset = preset;
        Close();
    }
    
    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Cancelled = true;
        Close();
    }
}
