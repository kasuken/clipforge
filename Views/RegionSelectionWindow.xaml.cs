using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using ClipForge.Models;

namespace ClipForge.Views;

public partial class RegionSelectionWindow : Window
{
    private Point _startPoint;
    private bool _isSelecting;
    
    // Fixed-size mode
    private readonly bool _isFixedSize;
    private readonly int _fixedWidth;
    private readonly int _fixedHeight;
    private bool _isDragging;
    private Point _dragOffset;
    
    public Rect SelectedRegion { get; private set; }
    public bool RegionSelected { get; private set; }
    
    /// <summary>
    /// Creates a region selection window in freeform mode.
    /// </summary>
    public RegionSelectionWindow()
    {
        InitializeComponent();
        
        _isFixedSize = false;
        
        Loaded += OnLoaded;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseDoubleClick += OnMouseDoubleClick;
        KeyDown += OnKeyDown;
    }
    
    /// <summary>
    /// Creates a region selection window with a fixed size that can be dragged around.
    /// </summary>
    public RegionSelectionWindow(RegionPreset preset) : this()
    {
        _isFixedSize = true;
        _fixedWidth = preset.Width;
        _fixedHeight = preset.Height;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Cover all screens
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight
        );
        
        Left = virtualScreen.Left;
        Top = virtualScreen.Top;
        Width = virtualScreen.Width;
        Height = virtualScreen.Height;
        WindowState = WindowState.Normal;
        
        FullScreenRect.Rect = new Rect(0, 0, virtualScreen.Width, virtualScreen.Height);
        
        if (_isFixedSize)
        {
            // Show fixed-size rectangle centered on screen
            double centerX = (virtualScreen.Width - _fixedWidth) / 2;
            double centerY = (virtualScreen.Height - _fixedHeight) / 2;
            
            ShowFixedSelection(centerX, centerY);
            
            // Update instructions
            InstructionText.Text = $"Drag to position the {_fixedWidth} × {_fixedHeight} region. Double-click or press Enter to confirm. Escape to cancel.";
        }
        else
        {
            SelectionRect.Rect = new Rect(0, 0, 0, 0);
        }
    }
    
    private void ShowFixedSelection(double x, double y)
    {
        // Clamp to screen bounds
        var maxX = Width - _fixedWidth;
        var maxY = Height - _fixedHeight;
        x = Math.Clamp(x, 0, maxX);
        y = Math.Clamp(y, 0, maxY);
        
        Canvas.SetLeft(SelectionBorder, x);
        Canvas.SetTop(SelectionBorder, y);
        SelectionBorder.Width = _fixedWidth;
        SelectionBorder.Height = _fixedHeight;
        SelectionBorder.Visibility = Visibility.Visible;
        
        SelectionRect.Rect = new Rect(x, y, _fixedWidth, _fixedHeight);
        
        // Update size indicator
        SizeText.Text = $"{_fixedWidth} × {_fixedHeight}";
        Canvas.SetLeft(SizeIndicator, x);
        Canvas.SetTop(SizeIndicator, y - 30);
        SizeIndicator.Visibility = Visibility.Visible;
        
        SelectedRegion = new Rect(
            Left + x,
            Top + y,
            _fixedWidth,
            _fixedHeight
        );
    }
    
    private void OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_isFixedSize)
        {
            // Double-click confirms the selection
            if (SelectedRegion.Width > 10 && SelectedRegion.Height > 10)
            {
                RegionSelected = true;
                Close();
            }
        }
    }
    
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            RegionSelected = false;
            Close();
        }
        else if (e.Key == Key.Enter && _isFixedSize)
        {
            // Enter key confirms the fixed-size selection
            if (SelectedRegion.Width > 10 && SelectedRegion.Height > 10)
            {
                RegionSelected = true;
                Close();
            }
        }
    }
    
    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var currentPoint = e.GetPosition(SelectionCanvas);
        
        if (_isFixedSize)
        {
            // Check if clicking inside the selection to start dragging
            var selectionLeft = Canvas.GetLeft(SelectionBorder);
            var selectionTop = Canvas.GetTop(SelectionBorder);
            var selectionBounds = new Rect(selectionLeft, selectionTop, _fixedWidth, _fixedHeight);
            
            if (selectionBounds.Contains(currentPoint))
            {
                // Click inside = start dragging from current position
                _isDragging = true;
                _dragOffset = new Point(currentPoint.X - selectionLeft, currentPoint.Y - selectionTop);
                Mouse.Capture(this);
            }
            else
            {
                // Click outside = move selection to this position and start dragging
                _isDragging = true;
                _dragOffset = new Point(_fixedWidth / 2, _fixedHeight / 2);
                ShowFixedSelection(currentPoint.X - _dragOffset.X, currentPoint.Y - _dragOffset.Y);
                Mouse.Capture(this);
            }
        }
        else
        {
            // Freeform mode - start drawing
            _startPoint = currentPoint;
            _isSelecting = true;
            
            SelectionBorder.Visibility = Visibility.Visible;
            SizeIndicator.Visibility = Visibility.Visible;
            
            Mouse.Capture(this);
        }
    }
    
    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var currentPoint = e.GetPosition(SelectionCanvas);
        
        if (_isFixedSize && _isDragging)
        {
            // Move the fixed-size selection
            ShowFixedSelection(currentPoint.X - _dragOffset.X, currentPoint.Y - _dragOffset.Y);
        }
        else if (!_isFixedSize && _isSelecting)
        {
            // Freeform mode - update selection rectangle
            UpdateSelection(currentPoint);
        }
    }
    
    private void UpdateSelection(Point currentPoint)
    {
        var x = Math.Min(_startPoint.X, currentPoint.X);
        var y = Math.Min(_startPoint.Y, currentPoint.Y);
        var width = Math.Abs(currentPoint.X - _startPoint.X);
        var height = Math.Abs(currentPoint.Y - _startPoint.Y);
        
        // Update selection rectangle
        Canvas.SetLeft(SelectionBorder, x);
        Canvas.SetTop(SelectionBorder, y);
        SelectionBorder.Width = width;
        SelectionBorder.Height = height;
        
        // Update the cutout
        SelectionRect.Rect = new Rect(x, y, width, height);
        
        // Update size indicator
        SizeText.Text = $"{(int)width} × {(int)height}";
        Canvas.SetLeft(SizeIndicator, x);
        Canvas.SetTop(SizeIndicator, y - 30);
        
        SelectedRegion = new Rect(
            Left + x,  // Convert to screen coordinates
            Top + y,
            width,
            height
        );
    }
    
    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isFixedSize && _isDragging)
        {
            _isDragging = false;
            Mouse.Capture(null);
            // Don't close - user needs to click inside to confirm
        }
        else if (!_isFixedSize && _isSelecting)
        {
            _isSelecting = false;
            Mouse.Capture(null);
            
            if (SelectedRegion.Width > 10 && SelectedRegion.Height > 10)
            {
                RegionSelected = true;
                Close();
            }
            else
            {
                // Reset if too small
                SelectionBorder.Visibility = Visibility.Collapsed;
                SizeIndicator.Visibility = Visibility.Collapsed;
                SelectionRect.Rect = new Rect(0, 0, 0, 0);
            }
        }
    }
}
