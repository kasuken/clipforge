using System.Windows;
using System.Windows.Media;
using ClipForge.Models;

namespace ClipForge.Views;

public partial class EditProjectDialog : Wpf.Ui.Controls.FluentWindow
{
    private readonly Project _project;
    private string _selectedColor;
    
    public EditProjectDialog(Project project)
    {
        InitializeComponent();
        _project = project;
        _selectedColor = project.ColorHex;
        
        NameBox.Text = project.Name;
        UpdateColorPreview();
    }
    
    private void UpdateColorPreview()
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(_selectedColor);
            SelectedColorPreview.Background = new SolidColorBrush(color);
        }
        catch
        {
            SelectedColorPreview.Background = new SolidColorBrush(Colors.DodgerBlue);
        }
    }
    
    private void ColorPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string colorHex)
        {
            _selectedColor = colorHex;
            UpdateColorPreview();
        }
    }
    
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            MessageBox.Show("Please enter a project name.", "Validation Error",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        
        _project.Name = name;
        _project.ColorHex = _selectedColor;
        
        DialogResult = true;
        Close();
    }
    
    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
