namespace GenXExcel.Shared.FormulaEngine;

/// <summary>
/// Funciones del subconjunto soportado (SI/SI.ERROR se manejan aparte en FormulaEvaluator
/// por necesitar evaluación perezosa). BUSCARV/SUMAR.SI/CONTAR.SI están en la lista del
/// contrato pero necesitan una fuente de datos de toda la tabla (no solo la fila actual);
/// ver el comentario de clase en FormulaEvaluator. Se listan acá con su nombre para que
/// el mensaje de "no soportada" sea específico, no un genérico "función desconocida".
/// </summary>
internal static class FormulaFunctions
{
    private static readonly HashSet<string> DeferredCrossRowFunctions =
        new(StringComparer.OrdinalIgnoreCase) { "BUSCARV", "VLOOKUP", "SUMAR.SI", "SUMIF", "CONTAR.SI", "COUNTIF" };

    public static object? Call(string name, IReadOnlyList<object?> args)
    {
        if (DeferredCrossRowFunctions.Contains(name))
            throw new UnsupportedFormulaException(
                $"{name} todavía no está soportada: necesita buscar en toda la tabla, no solo en la fila actual.");

        return name switch
        {
            "Y" or "AND" => args.All(FormulaEvaluator.ToBool),
            "O" or "OR" => args.Any(FormulaEvaluator.ToBool),

            "SUMA" or "SUM" => args.Sum(FormulaEvaluator.ToNumber),
            "PROMEDIO" or "AVERAGE" => args.Count == 0 ? 0 : args.Average(FormulaEvaluator.ToNumber),
            "CONTAR" or "COUNT" => (double)args.Count(v => v is double or DateTime),
            "CONTARA" or "COUNTA" => (double)args.Count(v => v is not null && v is not string { Length: 0 }),
            "MIN" => args.Count == 0 ? 0 : args.Min(FormulaEvaluator.ToNumber),
            "MAX" => args.Count == 0 ? 0 : args.Max(FormulaEvaluator.ToNumber),

            "HOY" or "TODAY" => DateTime.Today,
            "AHORA" or "NOW" => DateTime.Now,
            "AÑO" or "YEAR" => (double)FormulaEvaluator.ToDate(Single(args, name)).Year,
            "MES" or "MONTH" => (double)FormulaEvaluator.ToDate(Single(args, name)).Month,
            "DIA" or "DAY" => (double)FormulaEvaluator.ToDate(Single(args, name)).Day,

            "CONCATENAR" or "CONCATENATE" => string.Concat(args.Select(FormulaEvaluator.ToText)),
            "MAYUSC" or "UPPER" => FormulaEvaluator.ToText(Single(args, name)).ToUpperInvariant(),
            "MINUSC" or "LOWER" => FormulaEvaluator.ToText(Single(args, name)).ToLowerInvariant(),
            "ESPACIOS" or "TRIM" => FormulaEvaluator.ToText(Single(args, name)).Trim(),

            _ => throw new UnsupportedFormulaException($"Función no soportada: {name}"),
        };
    }

    private static object? Single(IReadOnlyList<object?> args, string functionName) => args.Count switch
    {
        1 => args[0],
        _ => throw new UnsupportedFormulaException($"{functionName} requiere exactamente 1 argumento."),
    };
}
