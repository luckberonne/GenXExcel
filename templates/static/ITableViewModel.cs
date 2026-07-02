using GeneratedApp.Infrastructure;

namespace GeneratedApp.Presentation;

/// <summary>Contrato común de los ViewModels por tabla, para que el código-behind de la
/// vista (genérico salvo por el nombre de clase) no necesite conocer el tipo concreto.</summary>
public interface ITableViewModel
{
    event Action<string>? ErrorOccurred;
    IReadOnlyList<AuditEntry> GetAuditTrail();
    string TableDisplayName { get; }
    IReadOnlyList<object> GetExportableItems();
}
