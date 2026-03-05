using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClipForge.Models.Annotations;

namespace ClipForge.Controls;

/// <summary>
/// Canvas control for drawing and editing shape annotations.
/// Supports drawing, selecting, moving, and resizing shapes.
/// </summary>
public partial class AnnotationCanvas : UserControl
{
    #region Constants

    private const double MinShapeSize = 5;
    private const double HitTestTolerance = 8;
    private const double HandleHitTestTolerance = 10;

    #endregion

    #region Dependency Properties

    public static readonly DependencyProperty AnnotationsProperty = DependencyProperty.Register(
        nameof(Annotations),
        typeof(ObservableCollection<ShapeAnnotation>),
        typeof(AnnotationCanvas),
        new PropertyMetadata(null, OnAnnotationsChanged));

    public static readonly DependencyProperty CurrentShapeTypeProperty = DependencyProperty.Register(
        nameof(CurrentShapeType),
        typeof(ShapeType),
        typeof(AnnotationCanvas),
        new PropertyMetadata(ShapeType.Rectangle));

    public static readonly DependencyProperty CurrentStrokeColorProperty = DependencyProperty.Register(
        nameof(CurrentStrokeColor),
        typeof(Color),
        typeof(AnnotationCanvas),
        new PropertyMetadata(Colors.Red, OnCurrentStrokeColorChanged));

    public static readonly DependencyProperty CurrentStrokeThicknessProperty = DependencyProperty.Register(
        nameof(CurrentStrokeThickness),
        typeof(double),
        typeof(AnnotationCanvas),
        new PropertyMetadata(3.0, OnCurrentStrokeThicknessChanged));

    public static readonly DependencyProperty CurrentFillColorProperty = DependencyProperty.Register(
        nameof(CurrentFillColor),
        typeof(Color),
        typeof(AnnotationCanvas),
        new PropertyMetadata(Colors.Transparent, OnCurrentFillColorChanged));

    public static readonly DependencyProperty SelectedAnnotationProperty = DependencyProperty.Register(
        nameof(SelectedAnnotation),
        typeof(ShapeAnnotation),
        typeof(AnnotationCanvas),
        new PropertyMetadata(null, OnSelectedAnnotationChanged));

    public static readonly DependencyProperty IsDrawingEnabledProperty = DependencyProperty.Register(
        nameof(IsDrawingEnabled),
        typeof(bool),
        typeof(AnnotationCanvas),
        new PropertyMetadata(true));

    public static readonly DependencyProperty IsEditingEnabledProperty = DependencyProperty.Register(
        nameof(IsEditingEnabled),
        typeof(bool),
        typeof(AnnotationCanvas),
        new PropertyMetadata(true, OnIsEditingEnabledChanged));

    public static readonly DependencyProperty ImageScaleXProperty = DependencyProperty.Register(
        nameof(ImageScaleX),
        typeof(double),
        typeof(AnnotationCanvas),
        new PropertyMetadata(1.0, OnScaleChanged));

    public static readonly DependencyProperty ImageScaleYProperty = DependencyProperty.Register(
        nameof(ImageScaleY),
        typeof(double),
        typeof(AnnotationCanvas),
        new PropertyMetadata(1.0, OnScaleChanged));

    /// <summary>
    /// Collection of shape annotations to display and edit.
    /// </summary>
    public ObservableCollection<ShapeAnnotation>? Annotations
    {
        get => (ObservableCollection<ShapeAnnotation>?)GetValue(AnnotationsProperty);
        set => SetValue(AnnotationsProperty, value);
    }

    /// <summary>
    /// The type of shape to draw when creating new annotations.
    /// </summary>
    public ShapeType CurrentShapeType
    {
        get => (ShapeType)GetValue(CurrentShapeTypeProperty);
        set => SetValue(CurrentShapeTypeProperty, value);
    }

    /// <summary>
    /// The stroke color for new annotations.
    /// </summary>
    public Color CurrentStrokeColor
    {
        get => (Color)GetValue(CurrentStrokeColorProperty);
        set => SetValue(CurrentStrokeColorProperty, value);
    }

    /// <summary>
    /// The stroke thickness for new annotations.
    /// </summary>
    public double CurrentStrokeThickness
    {
        get => (double)GetValue(CurrentStrokeThicknessProperty);
        set => SetValue(CurrentStrokeThicknessProperty, value);
    }

    /// <summary>
    /// The fill color for new annotations.
    /// </summary>
    public Color CurrentFillColor
    {
        get => (Color)GetValue(CurrentFillColorProperty);
        set => SetValue(CurrentFillColorProperty, value);
    }

    /// <summary>
    /// The currently selected annotation, if any.
    /// </summary>
    public ShapeAnnotation? SelectedAnnotation
    {
        get => (ShapeAnnotation?)GetValue(SelectedAnnotationProperty);
        set => SetValue(SelectedAnnotationProperty, value);
    }

    /// <summary>
    /// Whether drawing mode is active. When false, only selection/editing is allowed.
    /// </summary>
    public bool IsDrawingEnabled
    {
        get => (bool)GetValue(IsDrawingEnabledProperty);
        set => SetValue(IsDrawingEnabledProperty, value);
    }

    /// <summary>
    /// Whether any editing (selecting, moving, resizing) is enabled.
    /// When false, the canvas is display-only.
    /// </summary>
    public bool IsEditingEnabled
    {
        get => (bool)GetValue(IsEditingEnabledProperty);
        set => SetValue(IsEditingEnabledProperty, value);
    }

    /// <summary>
    /// Horizontal scale factor for converting between image and canvas coordinates.
    /// </summary>
    public double ImageScaleX
    {
        get => (double)GetValue(ImageScaleXProperty);
        set => SetValue(ImageScaleXProperty, value);
    }

    /// <summary>
    /// Vertical scale factor for converting between image and canvas coordinates.
    /// </summary>
    public double ImageScaleY
    {
        get => (double)GetValue(ImageScaleYProperty);
        set => SetValue(ImageScaleYProperty, value);
    }

    #endregion

    #region Events

    /// <summary>
    /// Fired when a new annotation is added.
    /// </summary>
    public event EventHandler<ShapeAnnotation>? AnnotationAdded;

    /// <summary>
    /// Fired when an annotation is selected.
    /// </summary>
    public event EventHandler<ShapeAnnotation?>? AnnotationSelected;

    /// <summary>
    /// Fired when an annotation is modified (moved or resized).
    /// </summary>
    public event EventHandler<ShapeAnnotation>? AnnotationModified;

    #endregion

    #region Private Fields

    private enum InteractionMode
    {
        None,
        Drawing,
        Moving,
        Resizing
    }

    private InteractionMode _currentMode = InteractionMode.None;
    private Point _dragStartPoint;
    private Point _originalStartPoint;
    private Point _originalEndPoint;
    private string? _resizeHandle;
    private Shape? _previewShape;

    // Maps annotations to their rendered shapes for hit testing
    private readonly Dictionary<ShapeAnnotation, Shape> _annotationShapes = new();

    #endregion

    #region Constructor

    public AnnotationCanvas()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
    }

    #endregion

    #region Event Handlers

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RenderAllAnnotations();
        UpdateSelectionHandles();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        RenderAllAnnotations();
        UpdateSelectionHandles();
    }

    private static void OnAnnotationsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas)
        {
            // Unsubscribe from old collection
            if (e.OldValue is ObservableCollection<ShapeAnnotation> oldCollection)
            {
                oldCollection.CollectionChanged -= canvas.OnAnnotationsCollectionChanged;
            }

            // Subscribe to new collection
            if (e.NewValue is ObservableCollection<ShapeAnnotation> newCollection)
            {
                newCollection.CollectionChanged += canvas.OnAnnotationsCollectionChanged;
            }

            canvas.RenderAllAnnotations();
            canvas.UpdateSelectionHandles();
        }
    }

    private void OnAnnotationsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RenderAllAnnotations();
        UpdateSelectionHandles();
    }

    private static void OnSelectedAnnotationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas)
        {
            // Update IsSelected on annotations
            if (e.OldValue is ShapeAnnotation oldAnnotation)
            {
                oldAnnotation.IsSelected = false;
            }

            if (e.NewValue is ShapeAnnotation newAnnotation)
            {
                newAnnotation.IsSelected = true;
            }

            canvas.UpdateSelectionHandles();
            canvas.AnnotationSelected?.Invoke(canvas, e.NewValue as ShapeAnnotation);
        }
    }

    private static void OnScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas)
        {
            canvas.RenderAllAnnotations();
            canvas.UpdateSelectionHandles();
        }
    }

    private static void OnIsEditingEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas)
        {
            // When editing is disabled, deselect and hide handles
            if (!(bool)e.NewValue)
            {
                canvas.SelectedAnnotation = null;
                canvas.HideAllHandles();
                canvas.Cursor = Cursors.Arrow;
            }
        }
    }
    
    private static void OnCurrentStrokeColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas && canvas.SelectedAnnotation != null)
        {
            // Update the selected annotation's stroke color
            canvas.SelectedAnnotation.StrokeColor = (Color)e.NewValue;
            canvas.RefreshAnnotation(canvas.SelectedAnnotation);
        }
    }
    
    private static void OnCurrentStrokeThicknessChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas && canvas.SelectedAnnotation != null)
        {
            // Update the selected annotation's stroke thickness
            canvas.SelectedAnnotation.StrokeThickness = (double)e.NewValue;
            canvas.RefreshAnnotation(canvas.SelectedAnnotation);
        }
    }
    
    private static void OnCurrentFillColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas && canvas.SelectedAnnotation != null)
        {
            // Update the selected annotation's fill color
            canvas.SelectedAnnotation.FillColor = (Color)e.NewValue;
            canvas.RefreshAnnotation(canvas.SelectedAnnotation);
        }
    }

    #endregion

    #region Mouse Handling

    private void RootGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // If editing is disabled, ignore all mouse interactions
        if (!IsEditingEnabled) return;
        
        var canvasPoint = e.GetPosition(RootGrid);
        var imagePoint = CanvasToImagePoint(canvasPoint);

        // First, check if clicking on a resize handle
        var handle = HitTestHandle(canvasPoint);
        if (handle != null && SelectedAnnotation != null)
        {
            StartResizing(handle);
            _dragStartPoint = canvasPoint;
            _originalStartPoint = SelectedAnnotation.StartPoint;
            _originalEndPoint = SelectedAnnotation.EndPoint;
            RootGrid.CaptureMouse();
            e.Handled = true;
            return;
        }

        // Next, check if clicking on an existing shape
        var hitAnnotation = HitTestAnnotation(canvasPoint);
        if (hitAnnotation != null)
        {
            SelectedAnnotation = hitAnnotation;

            // Start moving if clicking on selected shape
            _currentMode = InteractionMode.Moving;
            _dragStartPoint = canvasPoint;
            _originalStartPoint = hitAnnotation.StartPoint;
            _originalEndPoint = hitAnnotation.EndPoint;
            RootGrid.CaptureMouse();
            e.Handled = true;
            return;
        }

        // Deselect if clicking on empty space
        SelectedAnnotation = null;

        // Start drawing if drawing is enabled
        if (IsDrawingEnabled)
        {
            _currentMode = InteractionMode.Drawing;
            _dragStartPoint = imagePoint;
            CreatePreviewShape(imagePoint);
            RootGrid.CaptureMouse();
            e.Handled = true;
        }
    }

    private void RootGrid_MouseMove(object sender, MouseEventArgs e)
    {
        var canvasPoint = e.GetPosition(RootGrid);
        var imagePoint = CanvasToImagePoint(canvasPoint);

        // Update cursor based on what's under the mouse
        UpdateCursor(canvasPoint);

        switch (_currentMode)
        {
            case InteractionMode.Drawing:
                UpdatePreviewShape(imagePoint);
                break;

            case InteractionMode.Moving:
                if (SelectedAnnotation != null)
                {
                    var delta = new Vector(
                        (canvasPoint.X - _dragStartPoint.X) / ImageScaleX,
                        (canvasPoint.Y - _dragStartPoint.Y) / ImageScaleY);

                    var newStartPoint = new Point(
                        _originalStartPoint.X + delta.X,
                        _originalStartPoint.Y + delta.Y);
                    var newEndPoint = new Point(
                        _originalEndPoint.X + delta.X,
                        _originalEndPoint.Y + delta.Y);
                    
                    // Clamp to keep the shape within image bounds
                    var (clampedStart, clampedEnd) = ClampShapeToBounds(newStartPoint, newEndPoint);
                    SelectedAnnotation.StartPoint = clampedStart;
                    SelectedAnnotation.EndPoint = clampedEnd;

                    RenderAllAnnotations();
                    UpdateSelectionHandles();
                }
                break;

            case InteractionMode.Resizing:
                if (SelectedAnnotation != null && _resizeHandle != null)
                {
                    ResizeAnnotation(imagePoint);
                    RenderAllAnnotations();
                    UpdateSelectionHandles();
                }
                break;
        }
    }

    private void RootGrid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var canvasPoint = e.GetPosition(RootGrid);
        var imagePoint = CanvasToImagePoint(canvasPoint);

        switch (_currentMode)
        {
            case InteractionMode.Drawing:
                CompleteDrawing(imagePoint);
                break;

            case InteractionMode.Moving:
                if (SelectedAnnotation != null)
                {
                    AnnotationModified?.Invoke(this, SelectedAnnotation);
                }
                break;

            case InteractionMode.Resizing:
                if (SelectedAnnotation != null)
                {
                    AnnotationModified?.Invoke(this, SelectedAnnotation);
                }
                break;
        }

        _currentMode = InteractionMode.None;
        _resizeHandle = null;
        RootGrid.ReleaseMouseCapture();
        ClearPreviewShape();
        e.Handled = true;
    }

    #endregion

    #region Drawing

    private void CreatePreviewShape(Point startPoint)
    {
        _previewShape = CreateShapeElement(CurrentShapeType, startPoint, startPoint,
            CurrentStrokeColor, CurrentStrokeThickness, CurrentFillColor);

        if (_previewShape != null)
        {
            _previewShape.Opacity = 0.6;
            PreviewCanvas.Children.Add(_previewShape);
        }
    }

    private void UpdatePreviewShape(Point currentPoint)
    {
        if (_previewShape == null) return;

        UpdateShapeElement(_previewShape, CurrentShapeType, _dragStartPoint, currentPoint);
    }

    private void ClearPreviewShape()
    {
        if (_previewShape != null)
        {
            PreviewCanvas.Children.Remove(_previewShape);
            _previewShape = null;
        }
    }

    private void CompleteDrawing(Point endPoint)
    {
        // Clamp endpoints to stay within image bounds
        var (imageWidth, imageHeight) = GetImageDimensions();
        var clampedStart = new Point(
            Math.Clamp(_dragStartPoint.X, 0, imageWidth),
            Math.Clamp(_dragStartPoint.Y, 0, imageHeight));
        var clampedEnd = new Point(
            Math.Clamp(endPoint.X, 0, imageWidth),
            Math.Clamp(endPoint.Y, 0, imageHeight));
        
        // Check minimum size
        var width = Math.Abs(clampedEnd.X - clampedStart.X);
        var height = Math.Abs(clampedEnd.Y - clampedStart.Y);

        // For lines/arrows, check distance instead
        var isLineType = CurrentShapeType is ShapeType.Line or ShapeType.Arrow;
        var distance = Math.Sqrt(width * width + height * height);

        if ((isLineType && distance < MinShapeSize) ||
            (!isLineType && width < MinShapeSize && height < MinShapeSize))
        {
            return;
        }

        // Create the annotation with clamped coordinates
        var annotation = CreateAnnotation(CurrentShapeType, clampedStart, clampedEnd);
        if (annotation != null)
        {
            annotation.StrokeColor = CurrentStrokeColor;
            annotation.StrokeThickness = CurrentStrokeThickness;
            annotation.FillColor = CurrentFillColor;

            Annotations?.Add(annotation);
            SelectedAnnotation = annotation;
            AnnotationAdded?.Invoke(this, annotation);
        }
    }

    private ShapeAnnotation? CreateAnnotation(ShapeType shapeType, Point start, Point end)
    {
        ShapeAnnotation annotation = shapeType switch
        {
            ShapeType.Rectangle => new RectangleAnnotation(),
            ShapeType.Ellipse => new EllipseAnnotation(),
            ShapeType.Line => new LineAnnotation(),
            ShapeType.Arrow => new ArrowAnnotation(),
            _ => throw new ArgumentOutOfRangeException(nameof(shapeType))
        };

        annotation.StartPoint = start;
        annotation.EndPoint = end;
        return annotation;
    }

    #endregion

    #region Rendering

    private void RenderAllAnnotations()
    {
        ShapesCanvas.Children.Clear();
        _annotationShapes.Clear();

        if (Annotations == null) return;

        foreach (var annotation in Annotations)
        {
            var shape = CreateShapeFromAnnotation(annotation);
            if (shape != null)
            {
                ShapesCanvas.Children.Add(shape);
                _annotationShapes[annotation] = shape;
            }
        }
    }

    private Shape? CreateShapeFromAnnotation(ShapeAnnotation annotation)
    {
        var startCanvas = ImageToCanvasPoint(annotation.StartPoint);
        var endCanvas = ImageToCanvasPoint(annotation.EndPoint);

        Shape? shape = annotation switch
        {
            RectangleAnnotation rect => CreateRectangleElement(startCanvas, endCanvas,
                annotation.StrokeColor, annotation.StrokeThickness, annotation.FillColor, rect.CornerRadius * ImageScaleX),
            EllipseAnnotation => CreateEllipseElement(startCanvas, endCanvas,
                annotation.StrokeColor, annotation.StrokeThickness, annotation.FillColor),
            LineAnnotation => CreateLineElement(startCanvas, endCanvas,
                annotation.StrokeColor, annotation.StrokeThickness),
            ArrowAnnotation arrow => CreateArrowElement(startCanvas, endCanvas,
                annotation.StrokeColor, annotation.StrokeThickness, arrow.ArrowHeadSize * ImageScaleX),
            _ => null
        };

        return shape;
    }

    private Shape CreateShapeElement(ShapeType shapeType, Point start, Point end,
        Color strokeColor, double strokeThickness, Color fillColor)
    {
        var startCanvas = ImageToCanvasPoint(start);
        var endCanvas = ImageToCanvasPoint(end);

        Shape shape = shapeType switch
        {
            ShapeType.Rectangle => CreateRectangleElement(startCanvas, endCanvas, strokeColor, strokeThickness, fillColor, 0),
            ShapeType.Ellipse => CreateEllipseElement(startCanvas, endCanvas, strokeColor, strokeThickness, fillColor),
            ShapeType.Line => CreateLineElement(startCanvas, endCanvas, strokeColor, strokeThickness),
            ShapeType.Arrow => CreateArrowElement(startCanvas, endCanvas, strokeColor, strokeThickness, 10 * ImageScaleX),
            _ => throw new ArgumentOutOfRangeException(nameof(shapeType))
        };

        return shape;
    }

    private void UpdateShapeElement(Shape shape, ShapeType shapeType, Point start, Point end)
    {
        var startCanvas = ImageToCanvasPoint(start);
        var endCanvas = ImageToCanvasPoint(end);

        switch (shapeType)
        {
            case ShapeType.Rectangle:
                if (shape is Rectangle rect)
                {
                    UpdateRectangleElement(rect, startCanvas, endCanvas);
                }
                break;

            case ShapeType.Ellipse:
                if (shape is Ellipse ellipse)
                {
                    UpdateEllipseElement(ellipse, startCanvas, endCanvas);
                }
                break;

            case ShapeType.Line:
                if (shape is Line line)
                {
                    line.X1 = startCanvas.X;
                    line.Y1 = startCanvas.Y;
                    line.X2 = endCanvas.X;
                    line.Y2 = endCanvas.Y;
                }
                break;

            case ShapeType.Arrow:
                if (shape is Path path)
                {
                    UpdateArrowPath(path, startCanvas, endCanvas, 10 * ImageScaleX);
                }
                break;
        }
    }

    private Rectangle CreateRectangleElement(Point start, Point end,
        Color strokeColor, double strokeThickness, Color fillColor, double cornerRadius)
    {
        var rect = new Rectangle
        {
            Stroke = new SolidColorBrush(strokeColor),
            StrokeThickness = strokeThickness * ImageScaleX,
            Fill = fillColor.A > 0 ? new SolidColorBrush(fillColor) : Brushes.Transparent,
            RadiusX = cornerRadius,
            RadiusY = cornerRadius
        };

        UpdateRectangleElement(rect, start, end);
        return rect;
    }

    private void UpdateRectangleElement(Rectangle rect, Point start, Point end)
    {
        var x = Math.Min(start.X, end.X);
        var y = Math.Min(start.Y, end.Y);
        var width = Math.Abs(end.X - start.X);
        var height = Math.Abs(end.Y - start.Y);

        Canvas.SetLeft(rect, x);
        Canvas.SetTop(rect, y);
        rect.Width = width;
        rect.Height = height;
    }

    private Ellipse CreateEllipseElement(Point start, Point end,
        Color strokeColor, double strokeThickness, Color fillColor)
    {
        var ellipse = new Ellipse
        {
            Stroke = new SolidColorBrush(strokeColor),
            StrokeThickness = strokeThickness * ImageScaleX,
            Fill = fillColor.A > 0 ? new SolidColorBrush(fillColor) : Brushes.Transparent
        };

        UpdateEllipseElement(ellipse, start, end);
        return ellipse;
    }

    private void UpdateEllipseElement(Ellipse ellipse, Point start, Point end)
    {
        var x = Math.Min(start.X, end.X);
        var y = Math.Min(start.Y, end.Y);
        var width = Math.Abs(end.X - start.X);
        var height = Math.Abs(end.Y - start.Y);

        Canvas.SetLeft(ellipse, x);
        Canvas.SetTop(ellipse, y);
        ellipse.Width = width;
        ellipse.Height = height;
    }

    private Line CreateLineElement(Point start, Point end, Color strokeColor, double strokeThickness)
    {
        return new Line
        {
            X1 = start.X,
            Y1 = start.Y,
            X2 = end.X,
            Y2 = end.Y,
            Stroke = new SolidColorBrush(strokeColor),
            StrokeThickness = strokeThickness * ImageScaleX,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
    }

    private Path CreateArrowElement(Point start, Point end, Color strokeColor, double strokeThickness, double arrowHeadSize)
    {
        var path = new Path
        {
            Stroke = new SolidColorBrush(strokeColor),
            StrokeThickness = strokeThickness * ImageScaleX,
            Fill = new SolidColorBrush(strokeColor),
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };

        UpdateArrowPath(path, start, end, arrowHeadSize);
        return path;
    }

    private void UpdateArrowPath(Path path, Point start, Point end, double arrowHeadSize)
    {
        var geometry = new PathGeometry();

        // Line segment
        var lineFigure = new PathFigure { StartPoint = start };
        lineFigure.Segments.Add(new LineSegment(end, true));
        geometry.Figures.Add(lineFigure);

        // Arrowhead
        var direction = end - start;
        var length = direction.Length;
        if (length > 0)
        {
            direction.Normalize();

            // Calculate arrowhead points
            var perpendicular = new Vector(-direction.Y, direction.X);
            var arrowBase = end - direction * arrowHeadSize;
            var arrowLeft = arrowBase + perpendicular * (arrowHeadSize / 2);
            var arrowRight = arrowBase - perpendicular * (arrowHeadSize / 2);

            var arrowFigure = new PathFigure { StartPoint = end, IsFilled = true };
            arrowFigure.Segments.Add(new LineSegment(arrowLeft, true));
            arrowFigure.Segments.Add(new LineSegment(arrowRight, true));
            arrowFigure.Segments.Add(new LineSegment(end, true));
            geometry.Figures.Add(arrowFigure);
        }

        path.Data = geometry;
    }

    #endregion

    #region Selection Handles

    private void UpdateSelectionHandles()
    {
        if (SelectedAnnotation == null)
        {
            HideAllHandles();
            return;
        }

        var startCanvas = ImageToCanvasPoint(SelectedAnnotation.StartPoint);
        var endCanvas = ImageToCanvasPoint(SelectedAnnotation.EndPoint);

        // Check if this is a line-type annotation
        var isLineType = SelectedAnnotation is LineAnnotation or ArrowAnnotation;

        if (isLineType)
        {
            // Show line endpoint handles
            ShowLineHandles(startCanvas, endCanvas);
        }
        else
        {
            // Show rectangle handles
            ShowRectangleHandles(startCanvas, endCanvas);
        }
    }

    private void ShowLineHandles(Point start, Point end)
    {
        HideRectangleHandles();

        HandleLineStart.Visibility = Visibility.Visible;
        HandleLineEnd.Visibility = Visibility.Visible;

        PositionHandle(HandleLineStart, start.X, start.Y);
        PositionHandle(HandleLineEnd, end.X, end.Y);
    }

    private void ShowRectangleHandles(Point start, Point end)
    {
        HideLineHandles();

        var x = Math.Min(start.X, end.X);
        var y = Math.Min(start.Y, end.Y);
        var width = Math.Abs(end.X - start.X);
        var height = Math.Abs(end.Y - start.Y);

        // Show selection border
        SelectionBorder.Visibility = Visibility.Visible;
        Canvas.SetLeft(SelectionBorder, x - 2);
        Canvas.SetTop(SelectionBorder, y - 2);
        SelectionBorder.Width = width + 4;
        SelectionBorder.Height = height + 4;

        // Show corner handles
        HandleTopLeft.Visibility = Visibility.Visible;
        HandleTopRight.Visibility = Visibility.Visible;
        HandleBottomLeft.Visibility = Visibility.Visible;
        HandleBottomRight.Visibility = Visibility.Visible;

        // Show edge handles
        HandleTop.Visibility = Visibility.Visible;
        HandleBottom.Visibility = Visibility.Visible;
        HandleLeft.Visibility = Visibility.Visible;
        HandleRight.Visibility = Visibility.Visible;

        // Position handles
        PositionHandle(HandleTopLeft, x, y);
        PositionHandle(HandleTopRight, x + width, y);
        PositionHandle(HandleBottomLeft, x, y + height);
        PositionHandle(HandleBottomRight, x + width, y + height);

        PositionHandle(HandleTop, x + width / 2, y);
        PositionHandle(HandleBottom, x + width / 2, y + height);
        PositionHandle(HandleLeft, x, y + height / 2);
        PositionHandle(HandleRight, x + width, y + height / 2);
    }

    private void PositionHandle(FrameworkElement handle, double centerX, double centerY)
    {
        Canvas.SetLeft(handle, centerX - handle.Width / 2);
        Canvas.SetTop(handle, centerY - handle.Height / 2);
    }

    private void HideAllHandles()
    {
        HideRectangleHandles();
        HideLineHandles();
        SelectionBorder.Visibility = Visibility.Collapsed;
    }

    private void HideRectangleHandles()
    {
        HandleTopLeft.Visibility = Visibility.Collapsed;
        HandleTop.Visibility = Visibility.Collapsed;
        HandleTopRight.Visibility = Visibility.Collapsed;
        HandleRight.Visibility = Visibility.Collapsed;
        HandleBottomRight.Visibility = Visibility.Collapsed;
        HandleBottom.Visibility = Visibility.Collapsed;
        HandleBottomLeft.Visibility = Visibility.Collapsed;
        HandleLeft.Visibility = Visibility.Collapsed;
        SelectionBorder.Visibility = Visibility.Collapsed;
    }

    private void HideLineHandles()
    {
        HandleLineStart.Visibility = Visibility.Collapsed;
        HandleLineEnd.Visibility = Visibility.Collapsed;
    }

    #endregion

    #region Hit Testing

    private string? HitTestHandle(Point canvasPoint)
    {
        if (SelectedAnnotation == null) return null;

        var isLineType = SelectedAnnotation is LineAnnotation or ArrowAnnotation;

        if (isLineType)
        {
            if (IsPointInHandle(canvasPoint, HandleLineStart))
                return "LineStart";
            if (IsPointInHandle(canvasPoint, HandleLineEnd))
                return "LineEnd";
        }
        else
        {
            if (IsPointInHandle(canvasPoint, HandleTopLeft))
                return "TopLeft";
            if (IsPointInHandle(canvasPoint, HandleTop))
                return "Top";
            if (IsPointInHandle(canvasPoint, HandleTopRight))
                return "TopRight";
            if (IsPointInHandle(canvasPoint, HandleRight))
                return "Right";
            if (IsPointInHandle(canvasPoint, HandleBottomRight))
                return "BottomRight";
            if (IsPointInHandle(canvasPoint, HandleBottom))
                return "Bottom";
            if (IsPointInHandle(canvasPoint, HandleBottomLeft))
                return "BottomLeft";
            if (IsPointInHandle(canvasPoint, HandleLeft))
                return "Left";
        }

        return null;
    }

    private bool IsPointInHandle(Point point, FrameworkElement handle)
    {
        if (handle.Visibility != Visibility.Visible) return false;

        var handleX = Canvas.GetLeft(handle);
        var handleY = Canvas.GetTop(handle);
        var handleRect = new Rect(
            handleX - HandleHitTestTolerance / 2,
            handleY - HandleHitTestTolerance / 2,
            handle.Width + HandleHitTestTolerance,
            handle.Height + HandleHitTestTolerance);

        return handleRect.Contains(point);
    }

    private ShapeAnnotation? HitTestAnnotation(Point canvasPoint)
    {
        if (Annotations == null) return null;

        // Test in reverse order (top-most first)
        for (var i = Annotations.Count - 1; i >= 0; i--)
        {
            var annotation = Annotations[i];
            if (IsPointOnAnnotation(canvasPoint, annotation))
            {
                return annotation;
            }
        }

        return null;
    }

    private bool IsPointOnAnnotation(Point canvasPoint, ShapeAnnotation annotation)
    {
        var startCanvas = ImageToCanvasPoint(annotation.StartPoint);
        var endCanvas = ImageToCanvasPoint(annotation.EndPoint);

        if (annotation is LineAnnotation or ArrowAnnotation)
        {
            // Distance from point to line segment
            return DistanceToLineSegment(canvasPoint, startCanvas, endCanvas) <= HitTestTolerance + annotation.StrokeThickness * ImageScaleX / 2;
        }
        else
        {
            // Check if point is within or near the bounding rectangle
            var x = Math.Min(startCanvas.X, endCanvas.X);
            var y = Math.Min(startCanvas.Y, endCanvas.Y);
            var width = Math.Abs(endCanvas.X - startCanvas.X);
            var height = Math.Abs(endCanvas.Y - startCanvas.Y);

            var inflatedRect = new Rect(
                x - HitTestTolerance,
                y - HitTestTolerance,
                width + HitTestTolerance * 2,
                height + HitTestTolerance * 2);

            if (!inflatedRect.Contains(canvasPoint)) return false;

            // For filled shapes, any point inside is a hit
            if (annotation.FillColor.A > 0)
            {
                var innerRect = new Rect(x, y, width, height);
                return innerRect.Contains(canvasPoint);
            }

            // For unfilled shapes, check if near the stroke
            var strokeThickness = annotation.StrokeThickness * ImageScaleX;
            return IsPointNearRectangleStroke(canvasPoint, x, y, width, height, strokeThickness + HitTestTolerance);
        }
    }

    private static double DistanceToLineSegment(Point point, Point lineStart, Point lineEnd)
    {
        var dx = lineEnd.X - lineStart.X;
        var dy = lineEnd.Y - lineStart.Y;
        var lengthSquared = dx * dx + dy * dy;

        if (lengthSquared == 0)
        {
            // Line segment is a point
            return Math.Sqrt(Math.Pow(point.X - lineStart.X, 2) + Math.Pow(point.Y - lineStart.Y, 2));
        }

        // Calculate projection
        var t = Math.Max(0, Math.Min(1, ((point.X - lineStart.X) * dx + (point.Y - lineStart.Y) * dy) / lengthSquared));
        var projectionX = lineStart.X + t * dx;
        var projectionY = lineStart.Y + t * dy;

        return Math.Sqrt(Math.Pow(point.X - projectionX, 2) + Math.Pow(point.Y - projectionY, 2));
    }

    private static bool IsPointNearRectangleStroke(Point point, double x, double y, double width, double height, double tolerance)
    {
        // Check if point is near any of the four edges
        var nearTop = Math.Abs(point.Y - y) <= tolerance && point.X >= x - tolerance && point.X <= x + width + tolerance;
        var nearBottom = Math.Abs(point.Y - (y + height)) <= tolerance && point.X >= x - tolerance && point.X <= x + width + tolerance;
        var nearLeft = Math.Abs(point.X - x) <= tolerance && point.Y >= y - tolerance && point.Y <= y + height + tolerance;
        var nearRight = Math.Abs(point.X - (x + width)) <= tolerance && point.Y >= y - tolerance && point.Y <= y + height + tolerance;

        return nearTop || nearBottom || nearLeft || nearRight;
    }

    #endregion

    #region Resizing

    private void StartResizing(string handle)
    {
        _currentMode = InteractionMode.Resizing;
        _resizeHandle = handle;
    }

    private void ResizeAnnotation(Point currentImagePoint)
    {
        if (SelectedAnnotation == null || _resizeHandle == null) return;

        // Clamp the current image point to stay within image bounds
        var (imageWidth, imageHeight) = GetImageDimensions();
        var clampedPoint = new Point(
            Math.Clamp(currentImagePoint.X, 0, imageWidth),
            Math.Clamp(currentImagePoint.Y, 0, imageHeight));

        var newStart = SelectedAnnotation.StartPoint;
        var newEnd = SelectedAnnotation.EndPoint;

        // For line-type annotations
        if (SelectedAnnotation is LineAnnotation or ArrowAnnotation)
        {
            switch (_resizeHandle)
            {
                case "LineStart":
                    newStart = clampedPoint;
                    break;
                case "LineEnd":
                    newEnd = clampedPoint;
                    break;
            }
        }
        else
        {
            // For rectangle/ellipse annotations
            var minX = Math.Min(_originalStartPoint.X, _originalEndPoint.X);
            var maxX = Math.Max(_originalStartPoint.X, _originalEndPoint.X);
            var minY = Math.Min(_originalStartPoint.Y, _originalEndPoint.Y);
            var maxY = Math.Max(_originalStartPoint.Y, _originalEndPoint.Y);

            switch (_resizeHandle)
            {
                case "TopLeft":
                    minX = clampedPoint.X;
                    minY = clampedPoint.Y;
                    break;
                case "Top":
                    minY = clampedPoint.Y;
                    break;
                case "TopRight":
                    maxX = clampedPoint.X;
                    minY = clampedPoint.Y;
                    break;
                case "Right":
                    maxX = clampedPoint.X;
                    break;
                case "BottomRight":
                    maxX = clampedPoint.X;
                    maxY = clampedPoint.Y;
                    break;
                case "Bottom":
                    maxY = clampedPoint.Y;
                    break;
                case "BottomLeft":
                    minX = clampedPoint.X;
                    maxY = clampedPoint.Y;
                    break;
                case "Left":
                    minX = clampedPoint.X;
                    break;
            }

            newStart = new Point(minX, minY);
            newEnd = new Point(maxX, maxY);
        }

        SelectedAnnotation.StartPoint = newStart;
        SelectedAnnotation.EndPoint = newEnd;
    }

    #endregion

    #region Cursor

    private void UpdateCursor(Point canvasPoint)
    {
        if (_currentMode != InteractionMode.None)
        {
            return; // Don't change cursor during interaction
        }

        // Check handles first
        var handle = HitTestHandle(canvasPoint);
        if (handle != null)
        {
            Cursor = GetCursorForHandle(handle);
            return;
        }

        // Check annotations
        var hitAnnotation = HitTestAnnotation(canvasPoint);
        if (hitAnnotation != null)
        {
            Cursor = Cursors.SizeAll;
            return;
        }

        // Default cursor
        Cursor = IsDrawingEnabled ? Cursors.Cross : Cursors.Arrow;
    }

    private static Cursor GetCursorForHandle(string handle)
    {
        return handle switch
        {
            "TopLeft" or "BottomRight" => Cursors.SizeNWSE,
            "TopRight" or "BottomLeft" => Cursors.SizeNESW,
            "Top" or "Bottom" => Cursors.SizeNS,
            "Left" or "Right" => Cursors.SizeWE,
            "LineStart" or "LineEnd" => Cursors.SizeAll,
            _ => Cursors.Arrow
        };
    }

    #endregion

    #region Coordinate Transformation

    /// <summary>
    /// Convert a point from image coordinates to canvas coordinates.
    /// </summary>
    private Point ImageToCanvasPoint(Point imagePoint)
    {
        return new Point(imagePoint.X * ImageScaleX, imagePoint.Y * ImageScaleY);
    }

    /// <summary>
    /// Convert a point from canvas coordinates to image coordinates.
    /// </summary>
    private Point CanvasToImagePoint(Point canvasPoint)
    {
        return new Point(canvasPoint.X / ImageScaleX, canvasPoint.Y / ImageScaleY);
    }
    
    /// <summary>
    /// Gets the image dimensions in pixels based on canvas size and scale factors.
    /// </summary>
    private (double width, double height) GetImageDimensions()
    {
        if (ImageScaleX <= 0 || ImageScaleY <= 0)
            return (ActualWidth, ActualHeight);
        return (ActualWidth / ImageScaleX, ActualHeight / ImageScaleY);
    }
    
    /// <summary>
    /// Clamps a shape's start and end points to stay within the image bounds.
    /// Maintains the shape's size by shifting both points together if needed.
    /// </summary>
    private (Point start, Point end) ClampShapeToBounds(Point start, Point end)
    {
        var (imageWidth, imageHeight) = GetImageDimensions();
        
        // Calculate the bounding box of the shape
        var minX = Math.Min(start.X, end.X);
        var maxX = Math.Max(start.X, end.X);
        var minY = Math.Min(start.Y, end.Y);
        var maxY = Math.Max(start.Y, end.Y);
        var shapeWidth = maxX - minX;
        var shapeHeight = maxY - minY;
        
        // Calculate how much to shift to keep within bounds
        double shiftX = 0, shiftY = 0;
        
        if (minX < 0)
            shiftX = -minX;
        else if (maxX > imageWidth)
            shiftX = imageWidth - maxX;
        
        if (minY < 0)
            shiftY = -minY;
        else if (maxY > imageHeight)
            shiftY = imageHeight - maxY;
        
        // Apply the shift to both points
        return (
            new Point(start.X + shiftX, start.Y + shiftY),
            new Point(end.X + shiftX, end.Y + shiftY)
        );
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// Delete the currently selected annotation.
    /// </summary>
    public void DeleteSelectedAnnotation()
    {
        if (SelectedAnnotation != null && Annotations != null)
        {
            Annotations.Remove(SelectedAnnotation);
            SelectedAnnotation = null;
        }
    }

    /// <summary>
    /// Clear all annotations.
    /// </summary>
    public void ClearAnnotations()
    {
        Annotations?.Clear();
        SelectedAnnotation = null;
    }

    /// <summary>
    /// Deselect the current annotation.
    /// </summary>
    public void DeselectAnnotation()
    {
        SelectedAnnotation = null;
    }

    /// <summary>
    /// Force a re-render of all annotations.
    /// </summary>
    public void RefreshAnnotations()
    {
        // Ensure we're on the UI thread
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(RefreshAnnotations);
            return;
        }
        
        RenderAllAnnotations();
        UpdateSelectionHandles();
    }
    
    /// <summary>
    /// Updates the visual for a specific annotation without rebuilding the entire canvas.
    /// </summary>
    public void RefreshAnnotation(ShapeAnnotation annotation)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => RefreshAnnotation(annotation));
            return;
        }
        
        if (annotation == null || !_annotationShapes.TryGetValue(annotation, out var oldShape))
        {
            // Annotation not found, do a full refresh
            RefreshAnnotations();
            return;
        }
        
        // Remove the old shape and create a new one with updated properties
        ShapesCanvas.Children.Remove(oldShape);
        _annotationShapes.Remove(annotation);
        
        var newShape = CreateShapeFromAnnotation(annotation);
        if (newShape != null)
        {
            ShapesCanvas.Children.Add(newShape);
            _annotationShapes[annotation] = newShape;
        }
        
        UpdateSelectionHandles();
    }

    #endregion
}
