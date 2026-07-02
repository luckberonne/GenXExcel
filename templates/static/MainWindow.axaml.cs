using Avalonia.Controls;
using Avalonia.Interactivity;

namespace GeneratedApp.Presentation;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainWindowViewModel();
        vm.ErrorOccurred += OnViewModelError;
        DataContext = vm;
    }

    private void OnShowAuditClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        new AuditWindow(vm.GetAuditTrail()).ShowDialog(this);
    }

    private void OnViewModelError(string report) => new ErrorDialog(report).ShowDialog(this);
}
