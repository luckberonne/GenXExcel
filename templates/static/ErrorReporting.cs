using Serilog;

namespace GeneratedApp.Infrastructure;

public static class ErrorReporting
{
    public static void Configure()
    {
        Log.Logger = new LoggerConfiguration()
            .WriteTo.File("logs/app-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();
    }

    public static string FormatReport(Exception ex) =>
        $"""
         Ocurrió un error inesperado.

         Fecha: {DateTime.Now:yyyy-MM-dd HH:mm:ss}
         Mensaje: {ex.Message}

         Detalle técnico:
         {ex}
         """;
}
