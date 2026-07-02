using Avalonia.Controls;
using Avalonia.Platform.Storage;
using GenXExcel.Studio.App.ViewModels;

namespace GenXExcel.Studio.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnPickExcelClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Elegir Excel",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Excel (*.xlsx)") { Patterns = ["*.xlsx"] }],
        });

        var file = files.Count > 0 ? files[0] : null;
        if (file is null) return;

        if (DataContext is MainWindowViewModel vm)
            vm.LoadExcel(file.Path.LocalPath);
    }
}
