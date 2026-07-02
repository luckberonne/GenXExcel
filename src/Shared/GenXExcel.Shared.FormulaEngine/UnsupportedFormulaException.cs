namespace GenXExcel.Shared.FormulaEngine;

/// <summary>
/// Fórmula fuera del subconjunto soportado (función no implementada, referencia a otra
/// fila/hoja, sintaxis no reconocida). El llamador debe degradar visiblemente, nunca
/// mostrar un resultado calculado incorrecto.
/// </summary>
public sealed class UnsupportedFormulaException : Exception
{
    public UnsupportedFormulaException(string message) : base(message) { }
}
