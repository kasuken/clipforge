using CommunityToolkit.Mvvm.ComponentModel;

namespace ClipForge.Models;

/// <summary>
/// Represents a project for organizing recordings and screenshots.
/// </summary>
public partial class Project : ObservableObject
{
    /// <summary>
    /// Unique identifier for the project.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    
    /// <summary>
    /// Display name of the project.
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;
    
    /// <summary>
    /// When the project was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    
    /// <summary>
    /// Accent color for the project (hex string like #FF0078D4).
    /// </summary>
    [ObservableProperty]
    private string _colorHex = "#FF0078D4";
    
    /// <summary>
    /// Whether this is the default project that cannot be deleted.
    /// </summary>
    public bool IsDefault { get; set; }
    
    /// <summary>
    /// Whether this project is currently selected in the UI.
    /// </summary>
    [ObservableProperty]
    private bool _isSelected;
    
    /// <summary>
    /// Number of items in this project (calculated, not persisted).
    /// </summary>
    [ObservableProperty]
    private int _itemCount;
    
    /// <summary>
    /// Creates a new project with the given name.
    /// </summary>
    public Project(string name)
    {
        Name = name;
    }
    
    /// <summary>
    /// Parameterless constructor for serialization.
    /// </summary>
    public Project() { }
    
    /// <summary>
    /// Creates the default project.
    /// </summary>
    public static Project CreateDefault() => new Project("Default")
    {
        Id = "default",
        IsDefault = true,
        ColorHex = "#FF0078D4"
    };
}
