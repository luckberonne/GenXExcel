using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace GeneratedApp.Presentation;

public partial class ErrorDialog : Window
{
    private readonly string _report;

    public ErrorDialog() : this("") { }

    public ErrorDialog(string report)
    {
        _report = report;
        InitializeComponent();
        ReportBox.Text = report;
    }

    private async void OnCopyClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null)
            await clipboard.SetTextAsync(_report);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
