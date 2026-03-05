using System.Windows;
using System.Windows.Controls;
using ClipForge.Models;
using ClipForge.Services;

namespace ClipForge.Views;

public partial class ProjectManagerWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly SettingsService _settingsService;
    private readonly List<LibraryItem> _allLibraryItems;
    
    public ProjectManagerWindow(SettingsService settingsService, List<LibraryItem> libraryItems)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _allLibraryItems = libraryItems;
        
        RefreshProjectsList();
    }
    
    private void RefreshProjectsList()
    {
        // Update item counts for each project
        var projects = _settingsService.Settings.Projects;
        foreach (var project in projects)
        {
            project.ItemCount = _allLibraryItems.Count(item => item.ProjectId == project.Id);
        }
        
        ProjectsList.ItemsSource = null;
        ProjectsList.ItemsSource = projects;
    }
    
    private void AddProject_Click(object sender, RoutedEventArgs e)
    {
        var name = NewProjectNameBox.Text?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return;
        }
        
        // Check for duplicate name
        if (_settingsService.Settings.Projects.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show("A project with that name already exists.", "Duplicate Name", 
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        
        // Create new project with a random accent color
        var colors = new[] { "#FFE81123", "#FF00CC6A", "#FF0078D4", "#FF8764B8", "#FFFF8C00", "#FF00B4FF" };
        var random = new Random();
        var project = new Project(name)
        {
            ColorHex = colors[random.Next(colors.Length)]
        };
        
        _settingsService.Settings.Projects.Add(project);
        _settingsService.Save();
        
        NewProjectNameBox.Text = string.Empty;
        RefreshProjectsList();
    }
    
    private void EditProject_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || element.Tag is not Project project)
            return;
        
        if (project.IsDefault)
            return;
        
        var dialog = new EditProjectDialog(project);
        dialog.Owner = this;
        
        if (dialog.ShowDialog() == true)
        {
            _settingsService.Save();
            RefreshProjectsList();
        }
    }
    
    private void DeleteProject_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || element.Tag is not Project project)
            return;
        
        if (project.IsDefault)
            return;
        
        var result = MessageBox.Show(
            $"Delete project \"{project.Name}\"?\n\nItems in this project will be moved to the Default project.",
            "Delete Project",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        
        if (result != MessageBoxResult.Yes)
            return;
        
        // Move all items to default project
        foreach (var item in _allLibraryItems.Where(i => i.ProjectId == project.Id))
        {
            item.ProjectId = "default";
        }
        
        // Remove the project
        _settingsService.Settings.Projects.Remove(project);
        _settingsService.Save();
        
        RefreshProjectsList();
    }
    
    private void ProjectsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Optional: handle selection if needed
    }
    
    private void Done_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
