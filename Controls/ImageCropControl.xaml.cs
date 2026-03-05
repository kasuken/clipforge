using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;

namespace ClipForge.Controls;

/// <summary>
/// Interactive crop overlay control. Place over an image to allow cropping.
/// The CropRect property gives normalized coordinates (0-1 range) relative to the control size.
/// Crop region can only shrink, never expand beyond the image bounds.
/// </summary>
public partial class ImageCropControl : UserControl
{
    // Minimum crop size in pixels
    private const double MinCropSize = 20;
    
    // Current crop region in pixel coordinates within this control
    private Rect _cropRect;
    
    // Drag state
    private bool _isDragging;
    private string? _dragHandle; // "Top", "Bottom", "Left", "Right", "TopLeft", etc., or null for move
    private Point _dragStart;
    private Rect _cropAtDragStart;
    
    /// <summary>
    /// Event fired when the crop rectangle changes.
    /// </summary>
    public event EventHandler<Rect>? CropRectChanged;
    
    /// <summary>
    /// Gets or sets the crop rectangle in normalized coordinates (0-1 range).
    /// </summary>
    public Rect NormalizedCropRect
    {
        get
        {
            if (ActualWidth <= 0 || ActualHeight <= 0) return new Rect(0, 0, 1, 1);
            return new Rect(
                _cropRect.X / ActualWidth,
                _cropRect.Y / ActualHeight,
                _cropRect.Width / ActualWidth,
                _cropRect.Height / ActualHeight);
        }
        set
        {
            _cropRect = new Rect(
                value.X * ActualWidth,
                value.Y * ActualHeight,
                value.Width * ActualWidth,
                value.Height * ActualHeight);
            UpdateVisuals();
        }
    }
    
    public ImageCropControl()
    {
        InitializeComponent();
        
        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
        IsVisibleChanged += OnIsVisibleChanged;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Initialize crop rect to full area
        ResetCropRect();
    }
    
    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Reset to full image every time the control becomes visible
        if (e.NewValue is true)
        {
            ResetCropRect();
        }
    }
    
    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // When control resizes, reset crop to full area to avoid stale coordinates
        // This ensures the crop always starts fresh when the image changes
        if (e.PreviousSize.Width > 0 && e.PreviousSize.Height > 0)
        {
            // Size changed means image probably changed - reset to full bounds
            ResetCropRect();
        }
        else
        {
            ResetCropRect();
        }
    }
    
    /// <summary>
    /// Resets the crop rectangle to cover the full image.
    /// </summary>
    public void ResetCropRect()
    {
        _cropRect = new Rect(0, 0, ActualWidth, ActualHeight);
        UpdateVisuals();
        CropRectChanged?.Invoke(this, NormalizedCropRect);
    }
    
    private void UpdateVisuals()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        
        // Clamp crop rect to valid bounds
        _cropRect = new Rect(
            Math.Max(0, _cropRect.X),
            Math.Max(0, _cropRect.Y),
            Math.Min(ActualWidth - _cropRect.X, Math.Max(MinCropSize, _cropRect.Width)),
            Math.Min(ActualHeight - _cropRect.Y, Math.Max(MinCropSize, _cropRect.Height)));
        
        // Position the crop border
        Canvas.SetLeft(CropBorder, _cropRect.X);
        Canvas.SetTop(CropBorder, _cropRect.Y);
        CropBorder.Width = _cropRect.Width;
        CropBorder.Height = _cropRect.Height;
        CropBorder.Margin = new Thickness(_cropRect.X, _cropRect.Y, 0, 0);
        CropBorder.HorizontalAlignment = HorizontalAlignment.Left;
        CropBorder.VerticalAlignment = VerticalAlignment.Top;
        
        // Update mask rectangles
        // Top mask: full width, from top to crop top
        MaskTop.Margin = new Thickness(0, 0, 0, 0);
        MaskTop.Width = ActualWidth;
        MaskTop.Height = _cropRect.Top;
        MaskTop.HorizontalAlignment = HorizontalAlignment.Left;
        MaskTop.VerticalAlignment = VerticalAlignment.Top;
        
        // Bottom mask: full width, from crop bottom to bottom
        MaskBottom.Width = ActualWidth;
        MaskBottom.Height = ActualHeight - _cropRect.Bottom;
        MaskBottom.HorizontalAlignment = HorizontalAlignment.Left;
        MaskBottom.VerticalAlignment = VerticalAlignment.Top;
        MaskBottom.Margin = new Thickness(0, _cropRect.Bottom, 0, 0);
        
        // Left mask: from crop top to crop bottom, left edge to crop left
        MaskLeft.Width = _cropRect.Left;
        MaskLeft.Height = _cropRect.Height;
        MaskLeft.HorizontalAlignment = HorizontalAlignment.Left;
        MaskLeft.VerticalAlignment = VerticalAlignment.Top;
        MaskLeft.Margin = new Thickness(0, _cropRect.Top, 0, 0);
        
        // Right mask: from crop top to crop bottom, crop right to right edge
        MaskRight.Width = ActualWidth - _cropRect.Right;
        MaskRight.Height = _cropRect.Height;
        MaskRight.HorizontalAlignment = HorizontalAlignment.Left;
        MaskRight.VerticalAlignment = VerticalAlignment.Top;
        MaskRight.Margin = new Thickness(_cropRect.Right, _cropRect.Top, 0, 0);
        
        // Position handles
        PositionHandle(HandleTop, _cropRect.Left + _cropRect.Width / 2, _cropRect.Top);
        PositionHandle(HandleBottom, _cropRect.Left + _cropRect.Width / 2, _cropRect.Bottom);
        PositionHandle(HandleLeft, _cropRect.Left, _cropRect.Top + _cropRect.Height / 2);
        PositionHandle(HandleRight, _cropRect.Right, _cropRect.Top + _cropRect.Height / 2);
        PositionHandle(HandleTopLeft, _cropRect.Left, _cropRect.Top);
        PositionHandle(HandleTopRight, _cropRect.Right, _cropRect.Top);
        PositionHandle(HandleBottomLeft, _cropRect.Left, _cropRect.Bottom);
        PositionHandle(HandleBottomRight, _cropRect.Right, _cropRect.Bottom);
    }
    
    private void PositionHandle(Rectangle handle, double centerX, double centerY)
    {
        handle.HorizontalAlignment = HorizontalAlignment.Left;
        handle.VerticalAlignment = VerticalAlignment.Top;
        handle.Margin = new Thickness(
            centerX - handle.Width / 2,
            centerY - handle.Height / 2,
            0, 0);
    }
    
    #region Move Crop Region
    
    private void CropBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _dragHandle = null; // Move mode
        _dragStart = e.GetPosition(RootGrid);
        _cropAtDragStart = _cropRect;
        CropBorder.CaptureMouse();
        e.Handled = true;
    }
    
    private void CropBorder_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _dragHandle != null) return;
        
        var pos = e.GetPosition(RootGrid);
        var delta = pos - _dragStart;
        
        // Move the crop rect
        double newX = _cropAtDragStart.X + delta.X;
        double newY = _cropAtDragStart.Y + delta.Y;
        
        // Clamp to bounds
        newX = Math.Max(0, Math.Min(ActualWidth - _cropRect.Width, newX));
        newY = Math.Max(0, Math.Min(ActualHeight - _cropRect.Height, newY));
        
        _cropRect = new Rect(newX, newY, _cropRect.Width, _cropRect.Height);
        UpdateVisuals();
        CropRectChanged?.Invoke(this, NormalizedCropRect);
        e.Handled = true;
    }
    
    private void CropBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            CropBorder.ReleaseMouseCapture();
            e.Handled = true;
        }
    }
    
    #endregion
    
    #region Resize Handles
    
    private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Rectangle handle && handle.Tag is string handleName)
        {
            _isDragging = true;
            _dragHandle = handleName;
            _dragStart = e.GetPosition(RootGrid);
            _cropAtDragStart = _cropRect;
            handle.CaptureMouse();
            e.Handled = true;
        }
    }
    
    private void Handle_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _dragHandle == null) return;
        
        var pos = e.GetPosition(RootGrid);
        var delta = pos - _dragStart;
        
        var newRect = _cropAtDragStart;
        
        // Apply resize based on which handle is being dragged
        switch (_dragHandle)
        {
            case "Top":
                newRect = ResizeTop(newRect, delta.Y);
                break;
            case "Bottom":
                newRect = ResizeBottom(newRect, delta.Y);
                break;
            case "Left":
                newRect = ResizeLeft(newRect, delta.X);
                break;
            case "Right":
                newRect = ResizeRight(newRect, delta.X);
                break;
            case "TopLeft":
                newRect = ResizeTop(newRect, delta.Y);
                newRect = ResizeLeft(newRect, delta.X);
                break;
            case "TopRight":
                newRect = ResizeTop(newRect, delta.Y);
                newRect = ResizeRight(newRect, delta.X);
                break;
            case "BottomLeft":
                newRect = ResizeBottom(newRect, delta.Y);
                newRect = ResizeLeft(newRect, delta.X);
                break;
            case "BottomRight":
                newRect = ResizeBottom(newRect, delta.Y);
                newRect = ResizeRight(newRect, delta.X);
                break;
        }
        
        _cropRect = newRect;
        UpdateVisuals();
        CropRectChanged?.Invoke(this, NormalizedCropRect);
        e.Handled = true;
    }
    
    private Rect ResizeTop(Rect rect, double deltaY)
    {
        double newTop = Math.Max(0, rect.Top + deltaY);
        double newHeight = rect.Bottom - newTop;
        if (newHeight < MinCropSize)
        {
            newTop = rect.Bottom - MinCropSize;
            newHeight = MinCropSize;
        }
        return new Rect(rect.Left, newTop, rect.Width, newHeight);
    }
    
    private Rect ResizeBottom(Rect rect, double deltaY)
    {
        double newBottom = Math.Min(ActualHeight, rect.Bottom + deltaY);
        double newHeight = newBottom - rect.Top;
        if (newHeight < MinCropSize)
        {
            newHeight = MinCropSize;
        }
        return new Rect(rect.Left, rect.Top, rect.Width, newHeight);
    }
    
    private Rect ResizeLeft(Rect rect, double deltaX)
    {
        double newLeft = Math.Max(0, rect.Left + deltaX);
        double newWidth = rect.Right - newLeft;
        if (newWidth < MinCropSize)
        {
            newLeft = rect.Right - MinCropSize;
            newWidth = MinCropSize;
        }
        return new Rect(newLeft, rect.Top, newWidth, rect.Height);
    }
    
    private Rect ResizeRight(Rect rect, double deltaX)
    {
        double newRight = Math.Min(ActualWidth, rect.Right + deltaX);
        double newWidth = newRight - rect.Left;
        if (newWidth < MinCropSize)
        {
            newWidth = MinCropSize;
        }
        return new Rect(rect.Left, rect.Top, newWidth, rect.Height);
    }
    
    private void Handle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging && sender is Rectangle handle)
        {
            _isDragging = false;
            _dragHandle = null;
            handle.ReleaseMouseCapture();
            e.Handled = true;
        }
    }
    
    #endregion
}
