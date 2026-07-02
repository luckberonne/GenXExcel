using Avalonia;
using GeneratedApp.Infrastructure;
using Serilog;

namespace GeneratedApp;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ErrorReporting.Configure();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error(e.ExceptionObject as Exception, "Excepción no manejada");

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error fatal al iniciar la aplicación");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .LogToTrace();
}
