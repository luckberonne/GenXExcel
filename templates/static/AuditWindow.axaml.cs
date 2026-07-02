using Avalonia.Controls;
using GeneratedApp.Infrastructure;

namespace GeneratedApp.Presentation;

public partial class AuditWindow : Window
{
    public AuditWindow() : this([]) { }

    public AuditWindow(IReadOnlyList<AuditEntry> entries)
    {
        InitializeComponent();
        EntriesList.ItemsSource = entries;
    }
}
