using System.Text;

namespace GenXExcel.Studio.Generation;

/// <summary>
/// Deriva identificadores C#/SQL seguros a partir de encabezados de Excel arbitrarios.
/// Es la whitelist que evita que un header hostil ("Nombre&quot;; DROP TABLE...") llegue
/// a una sentencia SQL: solo letras/dígitos/guión bajo sobreviven la sanitización.
/// </summary>
public static class Identifiers
{
    public static string ToSqlIdentifier(string raw)
    {
        var sb = new StringBuilder();
        foreach (var c in raw)
            sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');

        var result = sb.ToString().Trim('_');
        if (result.Length == 0) result = "columna";
        if (char.IsDigit(result[0])) result = "_" + result;
        return result;
    }

    public static string ToPascalCaseIdentifier(string raw)
    {
        var words = raw
            .Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string(w.Where(char.IsLetterOrDigit).ToArray()))
            .Where(w => w.Length > 0)
            .Select(w => char.ToUpperInvariant(w[0]) + w[1..]);

        var pascal = string.Concat(words);
        if (pascal.Length == 0) pascal = "Columna";
        if (char.IsDigit(pascal[0])) pascal = "Col" + pascal;
        return pascal;
    }
}
