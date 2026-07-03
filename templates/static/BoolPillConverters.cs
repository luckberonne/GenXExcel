using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace GeneratedApp.Presentation;

/// <summary>Fondo del badge para una columna booleana en la grilla: azul si es verdadero,
/// gris si es falso (mismo lenguaje visual que un estado "activo/inactivo").</summary>
public sealed class BoolPillBackgroundConverter : IValueConverter
{
    public static readonly BoolPillBackgroundConverter Instance = new();

    private static readonly IBrush True = new SolidColorBrush(Color.Parse("#2952CC"));
    private static readonly IBrush False = new SolidColorBrush(Color.Parse("#6B7280"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? True : False;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BoolPillTextConverter : IValueConverter
{
    public static readonly BoolPillTextConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? "Sí" : "No";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
