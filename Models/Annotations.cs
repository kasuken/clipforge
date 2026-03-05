using System;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ClipForge.Models.Annotations;

/// <summary>
/// Defines the types of shape annotations available.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShapeType
{
    Rectangle,
    Ellipse,
    Line,
    Arrow
}

/// <summary>
/// Abstract base class for all annotations.
/// </summary>
public abstract partial class AnnotationBase : ObservableObject
{
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    [ObservableProperty]
    private int _zIndex;

    [ObservableProperty]
    [JsonIgnore]
    private bool _isSelected;

    [ObservableProperty]
    private DateTime _createdAt = DateTime.UtcNow;

    [ObservableProperty]
    private DateTime _modifiedAt = DateTime.UtcNow;

    [JsonIgnore]
    public abstract Rect Bounds { get; }

    protected void UpdateModifiedTimestamp() => ModifiedAt = DateTime.UtcNow;
}

/// <summary>
/// Base class for shape-based annotations.
/// </summary>
public abstract partial class ShapeAnnotation : AnnotationBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Bounds))]
    private Color _strokeColor = Colors.Red;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Bounds))]
    private double _strokeThickness = 2;

    [ObservableProperty]
    private Color _fillColor = Colors.Transparent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Bounds))]
    private Point _startPoint;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Bounds))]
    private Point _endPoint;

    public abstract ShapeType ShapeType { get; }

    [JsonIgnore]
    public override Rect Bounds
    {
        get
        {
            var x = Math.Min(StartPoint.X, EndPoint.X);
            var y = Math.Min(StartPoint.Y, EndPoint.Y);
            var width = Math.Abs(EndPoint.X - StartPoint.X);
            var height = Math.Abs(EndPoint.Y - StartPoint.Y);
            var halfStroke = StrokeThickness / 2;
            return new Rect(x - halfStroke, y - halfStroke, width + StrokeThickness, height + StrokeThickness);
        }
    }

    partial void OnStrokeColorChanged(Color value) => UpdateModifiedTimestamp();
    partial void OnStrokeThicknessChanged(double value) => UpdateModifiedTimestamp();
    partial void OnFillColorChanged(Color value) => UpdateModifiedTimestamp();
    partial void OnStartPointChanged(Point value) => UpdateModifiedTimestamp();
    partial void OnEndPointChanged(Point value) => UpdateModifiedTimestamp();
}

/// <summary>
/// Annotation for rectangle shapes, including rounded rectangles.
/// </summary>
public partial class RectangleAnnotation : ShapeAnnotation
{
    public override ShapeType ShapeType => ShapeType.Rectangle;

    [ObservableProperty]
    private double _cornerRadius;

    partial void OnCornerRadiusChanged(double value) => UpdateModifiedTimestamp();
}

/// <summary>
/// Annotation for ellipse and circle shapes.
/// </summary>
public partial class EllipseAnnotation : ShapeAnnotation
{
    public override ShapeType ShapeType => ShapeType.Ellipse;
}

/// <summary>
/// Annotation for line shapes.
/// </summary>
public partial class LineAnnotation : ShapeAnnotation
{
    public override ShapeType ShapeType => ShapeType.Line;

    [JsonIgnore]
    public override Rect Bounds
    {
        get
        {
            var x = Math.Min(StartPoint.X, EndPoint.X);
            var y = Math.Min(StartPoint.Y, EndPoint.Y);
            var width = Math.Abs(EndPoint.X - StartPoint.X);
            var height = Math.Abs(EndPoint.Y - StartPoint.Y);
            var halfStroke = StrokeThickness / 2;
            return new Rect(
                x - halfStroke,
                y - halfStroke,
                Math.Max(width, StrokeThickness) + StrokeThickness,
                Math.Max(height, StrokeThickness) + StrokeThickness);
        }
    }
}

/// <summary>
/// Annotation for arrow shapes with an arrowhead at the end point.
/// </summary>
public partial class ArrowAnnotation : ShapeAnnotation
{
    public override ShapeType ShapeType => ShapeType.Arrow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Bounds))]
    private double _arrowHeadSize = 10;

    [JsonIgnore]
    public override Rect Bounds
    {
        get
        {
            var x = Math.Min(StartPoint.X, EndPoint.X);
            var y = Math.Min(StartPoint.Y, EndPoint.Y);
            var width = Math.Abs(EndPoint.X - StartPoint.X);
            var height = Math.Abs(EndPoint.Y - StartPoint.Y);
            var expansion = Math.Max(StrokeThickness / 2, ArrowHeadSize);
            return new Rect(x - expansion, y - expansion, width + (expansion * 2), height + (expansion * 2));
        }
    }

    partial void OnArrowHeadSizeChanged(double value) => UpdateModifiedTimestamp();
}
