using System.Globalization;
using System.Windows;
using System.Windows.Data;
using ClipForge.Models;

namespace ClipForge.Converters;

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool invert = parameter?.ToString() == "Invert";
        bool boolValue = value is bool b && b;
        
        if (invert) boolValue = !boolValue;
        
        return boolValue ? Visibility.Visible : Visibility.Collapsed;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class RecordingStateToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not RecordingState state || parameter is not string targetState)
            return Visibility.Collapsed;
        
        var states = targetState.Split(',').Select(s => Enum.Parse<RecordingState>(s.Trim()));
        return states.Contains(state) ? Visibility.Visible : Visibility.Collapsed;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class RecordingStateToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not RecordingState state || parameter is not string targetState)
            return false;
        
        var states = targetState.Split(',').Select(s => Enum.Parse<RecordingState>(s.Trim()));
        return states.Contains(state);
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class EnumToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (parameter is not string paramString)
            return false;
            
        return value?.ToString() == paramString;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is true && parameter is string paramString)
        {
            return Enum.Parse(targetType, paramString);
        }
        return Binding.DoNothing;
    }
}

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is bool b && !b;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is bool b && !b;
    }
}

/// <summary>
/// Converts shape type to bool, but only when not in select mode.
/// Used for shape tool toggle buttons that should deselect when in select mode.
/// Bindings should be: CurrentShapeType, IsSelectMode with ConverterParameter=ShapeType
/// </summary>
public class ShapeTypeToBoolConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values == null || values.Length < 2 || parameter is not string targetShape)
            return false;
        
        var currentShape = values[0]?.ToString();
        var isSelectMode = values[1] is bool b && b;
        
        // If in select mode, no shape button should be selected
        if (isSelectMode)
            return false;
        
        return currentShape == targetShape;
    }
    
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        // We use click handlers to set values, so no need to convert back
        return new object[] { Binding.DoNothing, Binding.DoNothing };
    }
}

/// <summary>
/// Converts multiple boolean values to Visibility. All values must be true for Visible.
/// </summary>
public class MultiBoolToVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values == null) return Visibility.Collapsed;
        
        bool allTrue = values.All(v => v is bool b && b);
        return allTrue ? Visibility.Visible : Visibility.Collapsed;
    }
    
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Inverts a boolean and converts to Visibility. True -> Collapsed, False -> Visible.
/// </summary>
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool boolValue = value is bool b && b;
        return boolValue ? Visibility.Collapsed : Visibility.Visible;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
