using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GenXExcel.Studio.Generation;

public sealed record GenerationDiagnostic(string FilePath, string Message);

/// <summary>
/// Parsea y formatea los archivos .cs generados, devolviendo errores de sintaxis
/// (llaves desbalanceadas, tokens inválidos: la clase de bug que produce una
/// plantilla Scriban rota) antes de escribirlos a disco.
///
/// ponytail: chequea sintaxis, no semántica contra las dependencias reales
/// (Avalonia/CommunityToolkit.Mvvm/Dapper) -- eso lo valida el `dotnet build` real
/// sobre el proyecto en disco (siguiente paso del pipeline), que ya sabe resolver
/// paquetes NuGet y correr generadores de código. Reimplementar esa resolución acá
/// duplicaría MSBuild para poco beneficio sobre lo que ya cubre este chequeo rápido.
/// </summary>
public static class RoslynValidator
{
    public static (IReadOnlyDictionary<string, string> Formatted, IReadOnlyList<GenerationDiagnostic> Errors)
        ValidateAndFormat(IReadOnlyDictionary<string, string> files)
    {
        var formatted = new Dictionary<string, string>();
        var errors = new List<GenerationDiagnostic>();

        foreach (var (path, content) in files)
        {
            if (!path.EndsWith(".cs", StringComparison.Ordinal))
            {
                formatted[path] = content;
                continue;
            }

            var tree = CSharpSyntaxTree.ParseText(content, path: path);

            errors.AddRange(tree.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => new GenerationDiagnostic(path, d.ToString())));

            formatted[path] = tree.GetRoot().NormalizeWhitespace().ToFullString();
        }

        return (formatted, errors);
    }
}
