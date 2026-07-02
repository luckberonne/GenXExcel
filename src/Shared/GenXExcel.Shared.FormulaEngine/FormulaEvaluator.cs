using System.Globalization;
using Irony.Parsing;
using XLParser;

namespace GenXExcel.Shared.FormulaEngine;

/// <summary>
/// Evalúa una fórmula de Excel sobre el subconjunto soportado (ver plan: SI/Y/O/SI.ERROR,
/// SUMA/PROMEDIO/CONTAR/CONTARA/MIN/MAX, BUSCARV, fecha básica, texto, aritmética).
///
/// ponytail: el modelo de evaluación es "una fila a la vez" -- <paramref name="cellResolver"/>
/// solo necesita resolver celdas de la MISMA fila que se está calculando (columnas distintas,
/// mismo número de fila). Rangos verticales (varias filas) y BUSCARV/SUMAR.SI/CONTAR.SI
/// (que necesitan buscar en toda una tabla, no solo la fila actual) tiran
/// <see cref="UnsupportedFormulaException"/> en vez de una implementación a medias: acceder
/// a "toda la tabla" desde acá es una pieza de diseño más grande (qué tabla, qué filas están
/// cargadas) que no corresponde resolver apurado. Se documenta como límite conocido de v1.
/// </summary>
public static class FormulaEvaluator
{
    public static object? Evaluate(string formula, Func<string, object?> cellResolver)
    {
        var tree = ExcelFormulaParser.Parse(formula);
        if (tree is null)
            throw new UnsupportedFormulaException($"No se pudo interpretar la fórmula: {formula}");

        return EvaluateNode(tree, cellResolver);
    }

    private static object? EvaluateNode(ParseTreeNode node, Func<string, object?> cellResolver)
    {
        switch (node.Term.Name)
        {
            case "FormulaWithEq":
                return EvaluateNode(node.ChildNodes[1], cellResolver);
            case "CellToken":
                return cellResolver(node.FindTokenAndGetText());
            case "NumberToken":
                return double.Parse(node.FindTokenAndGetText(), CultureInfo.InvariantCulture);
            case "TextToken":
                return UnquoteText(node.FindTokenAndGetText());
            case "BoolToken":
                return IsTrueLiteral(node.FindTokenAndGetText());
        }

        // "FunctionCall"/"UDFunctionCall" son ambos invocaciones de función reales SOLO
        // cuando el segundo hijo es "Arguments"; XLParser también usa esos mismos nombres
        // de nodo como wrapper de paso (1 hijo) en otros lugares del árbol -- por eso se
        // distingue por forma, no por nombre de nodo.
        if (node.ChildNodes.Count == 2 && node.ChildNodes[1].Term.Name == "Arguments")
            return EvaluateFunctionCall(node, cellResolver);

        // Nodos "wrapper" de la gramática (Formula -> Reference -> Cell -> CellToken, etc.):
        // un solo hijo no terminal, se pasa derecho sin lógica propia.
        if (node.ChildNodes.Count == 1)
            return EvaluateNode(node.ChildNodes[0], cellResolver);

        if (node.ChildNodes.Count == 3 && IsOperatorToken(node.ChildNodes[1]))
            return EvaluateBinary(node.ChildNodes[0], node.ChildNodes[1].Term.Name, node.ChildNodes[2], cellResolver);

        if (node.ChildNodes.Count == 2 && IsOperatorToken(node.ChildNodes[0]))
            return EvaluateUnaryPrefix(node.ChildNodes[0].Term.Name, node.ChildNodes[1], cellResolver);

        if (node.ChildNodes.Count == 2 && IsOperatorToken(node.ChildNodes[1]))
            return EvaluateUnarySuffix(node.ChildNodes[0], node.ChildNodes[1].Term.Name, cellResolver);

        throw new UnsupportedFormulaException($"Estructura de fórmula no soportada ('{node.Term.Name}').");
    }

    private static bool IsOperatorToken(ParseTreeNode node) =>
        node.Term.Name is "+" or "-" or "*" or "/" or "^" or "%" or "&"
            or "=" or "<>" or ">" or "<" or ">=" or "<=";

    private static object? EvaluateUnaryPrefix(string op, ParseTreeNode operand, Func<string, object?> cellResolver)
    {
        var value = ToNumber(EvaluateNode(operand, cellResolver));
        return op == "-" ? -value : value;
    }

    private static object? EvaluateUnarySuffix(ParseTreeNode operand, string op, Func<string, object?> cellResolver)
    {
        var value = ToNumber(EvaluateNode(operand, cellResolver));
        return op == "%" ? value / 100.0 : value;
    }

    private static object? EvaluateBinary(ParseTreeNode left, string op, ParseTreeNode right, Func<string, object?> cellResolver)
    {
        var leftValue = EvaluateNode(left, cellResolver);
        var rightValue = EvaluateNode(right, cellResolver);

        if (op == "&")
            return ToText(leftValue) + ToText(rightValue);

        if (op is "=" or "<>" or ">" or "<" or ">=" or "<=")
            return Compare(leftValue, rightValue, op);

        var a = ToNumber(leftValue);
        var b = ToNumber(rightValue);
        return op switch
        {
            "+" => a + b,
            "-" => a - b,
            "*" => a * b,
            "/" => b == 0 ? throw new UnsupportedFormulaException("División por cero.") : a / b,
            "^" => Math.Pow(a, b),
            _ => throw new UnsupportedFormulaException($"Operador no soportado: {op}"),
        };
    }

    private static bool Compare(object? left, object? right, string op)
    {
        int cmp;
        if (left is double || right is double)
            cmp = ToNumber(left).CompareTo(ToNumber(right));
        else if (left is DateTime || right is DateTime)
            cmp = ToDate(left).CompareTo(ToDate(right));
        else
            cmp = string.Compare(ToText(left), ToText(right), StringComparison.OrdinalIgnoreCase);

        return op switch
        {
            "=" => cmp == 0,
            "<>" => cmp != 0,
            ">" => cmp > 0,
            "<" => cmp < 0,
            ">=" => cmp >= 0,
            "<=" => cmp <= 0,
            _ => throw new UnsupportedFormulaException($"Comparador no soportado: {op}"),
        };
    }

    private static object? EvaluateFunctionCall(ParseTreeNode node, Func<string, object?> cellResolver)
    {
        var functionName = ExtractFunctionName(node.ChildNodes[0]);
        var argumentsNode = node.ChildNodes[1];

        // SI necesita evaluación perezosa de sus dos ramas: un patrón tan común como
        // SI(B2=0,0,A2/B2) rompería con eager-eval (A2/B2 tira antes de mirar la condición).
        if (functionName is "SI" or "IF")
        {
            if (argumentsNode.ChildNodes.Count != 3)
                throw new UnsupportedFormulaException("SI requiere exactamente 3 argumentos.");
            var condition = FormulaEvaluator.ToBool(EvaluateNode(argumentsNode.ChildNodes[0].ChildNodes[0], cellResolver));
            return condition
                ? EvaluateNode(argumentsNode.ChildNodes[1].ChildNodes[0], cellResolver)
                : EvaluateNode(argumentsNode.ChildNodes[2].ChildNodes[0], cellResolver);
        }

        // SI.ERROR necesita evaluación perezosa: si evaluar el primer argumento tira,
        // el resultado es el segundo argumento. El resto de las funciones son puras y
        // evalúan todos sus argumentos por adelantado sin problema (ver más abajo).
        if (functionName is "SI.ERROR" or "IFERROR")
        {
            if (argumentsNode.ChildNodes.Count != 2)
                throw new UnsupportedFormulaException("SI.ERROR requiere exactamente 2 argumentos.");
            try
            {
                return EvaluateNode(argumentsNode.ChildNodes[0].ChildNodes[0], cellResolver);
            }
            catch (UnsupportedFormulaException)
            {
                return EvaluateNode(argumentsNode.ChildNodes[1].ChildNodes[0], cellResolver);
            }
        }

        var argValues = new List<object?>();
        foreach (var argumentWrapper in argumentsNode.ChildNodes)
        {
            var argumentInner = argumentWrapper.ChildNodes[0];
            if (TryGetHorizontalRangeCells(argumentInner, out var cellRefs))
            {
                foreach (var cellRef in cellRefs)
                    argValues.Add(cellResolver(cellRef));
            }
            else
            {
                argValues.Add(EvaluateNode(argumentInner, cellResolver));
            }
        }

        return FormulaFunctions.Call(functionName, argValues);
    }

    private static string ExtractFunctionName(ParseTreeNode udfNameNode)
    {
        var text = udfNameNode.FindTokenAndGetText();
        return text.TrimEnd('(').Trim().ToUpperInvariant();
    }

    // Solo rangos horizontales (misma fila, columnas distintas): B2:D2. Un rango vertical
    // (B2:B10) requeriría leer varias filas de la tabla, fuera del modelo "una fila" de v1.
    private static bool TryGetHorizontalRangeCells(ParseTreeNode node, out List<string> cellRefs)
    {
        cellRefs = [];
        var rangeNode = FindReferenceFunctionCall(node);
        if (rangeNode is null) return false;

        var startCell = CellAddress.Parse(FindCellToken(rangeNode.ChildNodes[0]));
        var endCell = CellAddress.Parse(FindCellToken(rangeNode.ChildNodes[2]));

        if (startCell.Row != endCell.Row)
            throw new UnsupportedFormulaException(
                "Los rangos verticales (varias filas) no están soportados todavía; solo rangos dentro de la misma fila.");

        var (from, to) = startCell.Column <= endCell.Column
            ? (startCell.Column, endCell.Column)
            : (endCell.Column, startCell.Column);

        for (var col = from; col <= to; col++)
            cellRefs.Add(CellAddress.ToReference(col, startCell.Row));

        return true;
    }

    private static ParseTreeNode? FindReferenceFunctionCall(ParseTreeNode node)
    {
        if (node.Term.Name == "ReferenceFunctionCall" && node.ChildNodes.Count == 3 && node.ChildNodes[1].Term.Name == ":")
            return node;
        return node.ChildNodes.Count == 1 ? FindReferenceFunctionCall(node.ChildNodes[0]) : null;
    }

    private static string FindCellToken(ParseTreeNode node) =>
        node.Term.Name == "CellToken" ? node.FindTokenAndGetText()
        : node.ChildNodes.Count == 1 ? FindCellToken(node.ChildNodes[0])
        : throw new UnsupportedFormulaException("Referencia de rango no reconocida.");

    private static string UnquoteText(string raw) =>
        raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"'
            ? raw[1..^1].Replace("\"\"", "\"")
            : raw;

    private static bool IsTrueLiteral(string text) =>
        string.Equals(text, "TRUE", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(text, "VERDADERO", StringComparison.OrdinalIgnoreCase);

    internal static double ToNumber(object? value) => value switch
    {
        null => 0,
        double d => d,
        bool b => b ? 1 : 0,
        DateTime dt => dt.ToOADate(),
        string s when double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => throw new UnsupportedFormulaException($"No se pudo interpretar '{value}' como número."),
    };

    internal static string ToText(object? value) => value switch
    {
        null => "",
        string s => s,
        double d => d.ToString(CultureInfo.InvariantCulture),
        bool b => b ? "VERDADERO" : "FALSO",
        DateTime dt => dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    internal static DateTime ToDate(object? value) => value switch
    {
        DateTime dt => dt,
        double d => DateTime.FromOADate(d),
        string s when DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) => parsed,
        _ => throw new UnsupportedFormulaException($"No se pudo interpretar '{value}' como fecha."),
    };

    internal static bool ToBool(object? value) => value switch
    {
        null => false,
        bool b => b,
        double d => d != 0,
        string s => IsTrueLiteral(s),
        _ => true,
    };
}
