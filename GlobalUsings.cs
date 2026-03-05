// Explicit global usings to resolve conflicts between WPF and Windows Forms
global using Point = System.Windows.Point;
global using Rect = System.Windows.Rect;
global using Size = System.Windows.Size;
global using Color = System.Windows.Media.Color;
global using Brush = System.Windows.Media.Brush;
global using Brushes = System.Windows.Media.Brushes;
global using Pen = System.Windows.Media.Pen;
global using Application = System.Windows.Application;
global using Clipboard = System.Windows.Clipboard;
global using MessageBox = System.Windows.MessageBox;
global using KeyEventArgs = System.Windows.Input.KeyEventArgs;
global using MouseEventArgs = System.Windows.Input.MouseEventArgs;
global using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
global using UserControl = System.Windows.Controls.UserControl;
global using Cursor = System.Windows.Input.Cursor;
global using Cursors = System.Windows.Input.Cursors;
global using ColorConverter = System.Windows.Media.ColorConverter;
global using Binding = System.Windows.Data.Binding;
global using HorizontalAlignment = System.Windows.HorizontalAlignment;
global using VerticalAlignment = System.Windows.VerticalAlignment;
global using Rectangle = System.Windows.Shapes.Rectangle;

// Note: System.Drawing.Rectangle has a 4-arg constructor, System.Windows.Shapes.Rectangle does not
// Use System.Drawing.Rectangle explicitly where needed for GDI+ operations
