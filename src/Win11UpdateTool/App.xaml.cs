using System.Windows;
using Win11UpdateTool.Localization;
using Win11UpdateTool.Services;

namespace Win11UpdateTool;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var settings = new SettingsService().Load();
        LocalizationManager.Initialize(settings.Language);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogFatal("UnobservedTaskException", args.Exception);
            args.SetObserved();
        };

        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        LogFatal("DispatcherUnhandledException", e.Exception);
        MessageBox.Show(
            L.Format("Fmt_AppError", e.Exception.Message),
            L.Get("Msg_AppError"),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            LogFatal("UnhandledException", ex);
    }

    private static void LogFatal(string context, Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Win11UpdateTool",
                "logs");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "crash.log");
            File.AppendAllText(path,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\n\n");
        }
        catch
        {
            // ignored
        }
    }
}
