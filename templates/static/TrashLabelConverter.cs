using System.Globalization;
using Avalonia.Data.Converters;

namespace GeneratedApp.Presentation;

public sealed class TrashLabelConverter : IValueConverter
{
    public static readonly TrashLabelConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? "Volver a la lista" : "Ver papelera";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
