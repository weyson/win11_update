using System.Diagnostics;
using System.Windows;

namespace Win11UpdateTool.Helpers;

public static class AdminHelper
{
    public static bool TryRestartElevated()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exe))
                return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(startInfo);
            Application.Current.Shutdown();
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public static class RestartHelper
{
    public static void RestartComputer()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "shutdown.exe",
            Arguments = "/r /t 0",
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }
}
