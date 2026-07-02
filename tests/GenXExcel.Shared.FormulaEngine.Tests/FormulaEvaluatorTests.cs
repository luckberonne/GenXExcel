using Xunit;

namespace GenXExcel.Shared.FormulaEngine.Tests;

public class FormulaEvaluatorTests
{
    // fila de prueba: A=2, B=3, C="hola", D=TRUE, E=fecha
    private static readonly Dictionary<string, object?> Row = new()
    {
        ["A1"] = 2.0,
        ["B1"] = 3.0,
        ["C1"] = "hola",
        ["D1"] = true,
        ["E1"] = new DateTime(2026, 3, 15),
        ["F1"] = 0.0,
    };

    private static object? Eval(string formula) => FormulaEvaluator.Evaluate(formula, cell => Row[cell]);

    [Theory]
    [InlineData("=A1+B1", 5.0)]
    [InlineData("=A1-B1", -1.0)]
    [InlineData("=A1*B1", 6.0)]
    [InlineData("=B1/A1", 1.5)]
    [InlineData("=A1^B1", 8.0)]
    [InlineData("=-A1", -2.0)]
    [InlineData("=50%", 0.5)]
    [InlineData("=A1*(B1+1)", 8.0)]
    public void Aritmetica_Basica(string formula, double expected) =>
        Assert.Equal(expected, (double)Eval(formula)!, precision: 10);

    [Fact]
    public void Division_Por_Cero_Lanza_NoSoportada() =>
        Assert.Throws<UnsupportedFormulaException>(() => Eval("=A1/F1"));

    [Theory]
    [InlineData("=A1>B1", false)]
    [InlineData("=A1<B1", true)]
    [InlineData("=A1=2", true)]
    [InlineData("=A1<>B1", true)]
    [InlineData("=B1>=3", true)]
    public void Comparaciones(string formula, bool expected) =>
        Assert.Equal(expected, Eval(formula));

    [Fact]
    public void SI_Rama_Verdadera() => Assert.Equal(1.0, Eval("=SI(A1<B1,1,0)"));

    [Fact]
    public void SI_Rama_Falsa() => Assert.Equal(0.0, Eval("=SI(A1>B1,1,0)"));

    [Fact]
    public void SI_Evita_Division_Por_Cero_En_Rama_No_Elegida() =>
        Assert.Equal(0.0, Eval("=SI(F1=0,0,A1/F1)"));

    [Fact]
    public void SI_ERROR_Devuelve_Fallback_Ante_Error() =>
        Assert.Equal(-1.0, Eval("=SI.ERROR(A1/F1,-1)"));

    [Fact]
    public void SI_ERROR_Devuelve_Valor_Original_Sin_Error() =>
        Assert.Equal(1.5, Eval("=SI.ERROR(B1/A1,-1)"));

    [Fact]
    public void Y_TodosVerdaderos() => Assert.Equal(true, Eval("=Y(A1<B1,D1)"));

    [Fact]
    public void Y_UnoFalso() => Assert.Equal(false, Eval("=Y(A1>B1,D1)"));

    [Fact]
    public void O_AlMenosUnoVerdadero() => Assert.Equal(true, Eval("=O(A1>B1,D1)"));

    [Fact]
    public void Suma_De_Rango_Horizontal() => Assert.Equal(5.0, Eval("=SUMA(A1:B1)"));

    [Fact]
    public void Promedio_De_Rango_Horizontal() => Assert.Equal(2.5, Eval("=PROMEDIO(A1:B1)"));

    [Fact]
    public void Min_Y_Max_De_Argumentos()
    {
        Assert.Equal(2.0, Eval("=MIN(A1,B1)"));
        Assert.Equal(3.0, Eval("=MAX(A1,B1)"));
    }

    [Fact]
    public void Contar_Cuenta_Solo_Numeros() => Assert.Equal(2.0, Eval("=CONTAR(A1,B1,C1)"));

    [Fact]
    public void ContarA_Cuenta_No_Vacios() => Assert.Equal(3.0, Eval("=CONTARA(A1,B1,C1)"));

    [Fact]
    public void Concatenar_Con_Funcion() => Assert.Equal("hola2", Eval("=CONCATENAR(C1,A1)"));

    [Fact]
    public void Concatenar_Con_Operador_Ampersand() => Assert.Equal("hola-2", Eval("=C1&\"-\"&A1"));

    [Fact]
    public void MayuscMinusc()
    {
        Assert.Equal("HOLA", Eval("=MAYUSC(C1)"));
        Assert.Equal("hola", Eval("=MINUSC(\"HOLA\")"));
    }

    [Fact]
    public void Espacios_Recorta() => Assert.Equal("hola", Eval("=ESPACIOS(\"  hola  \")"));

    [Fact]
    public void Fecha_AnioMesDia()
    {
        Assert.Equal(2026.0, Eval("=AÑO(E1)"));
        Assert.Equal(3.0, Eval("=MES(E1)"));
        Assert.Equal(15.0, Eval("=DIA(E1)"));
    }

    [Fact]
    public void Hoy_DevuelveFechaActual() =>
        Assert.Equal(DateTime.Today, Eval("=HOY()"));

    [Theory]
    [InlineData("=BUSCARV(A1,A1:B1,2,FALSO)")]
    [InlineData("=SUMAR.SI(A1:B1,\">1\",A1:B1)")]
    [InlineData("=CONTAR.SI(A1:B1,\">1\")")]
    public void Funciones_CrossRow_Degradan_Visiblemente(string formula) =>
        Assert.Throws<UnsupportedFormulaException>(() => Eval(formula));

    [Fact]
    public void Rango_Vertical_Degrada_Visiblemente()
    {
        var rowWithTwoRows = new Dictionary<string, object?>(Row) { ["A2"] = 10.0 };
        Assert.Throws<UnsupportedFormulaException>(() =>
            FormulaEvaluator.Evaluate("=SUMA(A1:A2)", cell => rowWithTwoRows[cell]));
    }

    [Fact]
    public void Funcion_Desconocida_Degrada_Visiblemente() =>
        Assert.Throws<UnsupportedFormulaException>(() => Eval("=FUNCIONINVENTADA(A1)"));
}
