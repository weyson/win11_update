using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;

namespace Win11UpdateTool.Services;

public sealed class EnvironmentChecker
{
    private static readonly string[] RequiredServices = ["wuauserv", "BITS"];

    public EnvironmentCheckResult CheckQuick()
    {
        var build = GetOsBuild();
        var isAdmin = IsRunningAsAdministrator();
        var policyBlocked = IsWuPolicyFullyBlocked();
        var errors = new List<string>();

        if (build < 22000)
            errors.Add(L.Format("Err_NotWin11", build));
        if (policyBlocked)
            errors.Add(L.Get("Err_WuPolicyBlocked"));

        return new EnvironmentCheckResult
        {
            IsWindows11 = build >= 22000,
            OsBuild = build,
            IsAdministrator = isAdmin,
            WuPolicyBlocked = policyBlocked,
            Errors = errors
        };
    }

    public async Task<EnvironmentCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        var build = GetOsBuild();
        var warnings = new List<string>();
        var errors = new List<string>();

        if (build < 22000)
            errors.Add(L.Format("Err_NotWin11", build));

        var isAdmin = IsRunningAsAdministrator();
        if (!isAdmin)
            warnings.Add(L.Get("Warn_NotAdmin"));

        var wuTask = Task.Run(() => IsServiceRunning("wuauserv"), cancellationToken);
        var bitsTask = Task.Run(() => IsServiceRunning("BITS"), cancellationToken);
        var networkTask = CheckNetworkAsync(cancellationToken);
        await Task.WhenAll(wuTask, bitsTask, networkTask).ConfigureAwait(false);

        var wuRunning = await wuTask.ConfigureAwait(false);
        var bitsRunning = await bitsTask.ConfigureAwait(false);
        var networkOk = await networkTask.ConfigureAwait(false);

        if (!wuRunning)
            warnings.Add(L.Get("Warn_WuStopped"));
        if (!bitsRunning)
            warnings.Add(L.Get("Warn_BitsStopped"));
        if (!networkOk)
            warnings.Add(L.Get("Warn_Network"));

        var freeDisk = GetSystemDriveFreeBytes();
        if (freeDisk < 2L * 1024 * 1024 * 1024)
            warnings.Add(L.Format("Fmt_LowDisk", UpdateInfo.FormatBytes(freeDisk)));

        if (SystemInformationPowerStatus())
            warnings.Add(L.Get("Warn_Battery"));

        var policyBlocked = IsWuPolicyFullyBlocked();
        if (policyBlocked)
            errors.Add(L.Get("Err_WuPolicyBlocked"));

        return new EnvironmentCheckResult
        {
            IsWindows11 = build >= 22000,
            OsBuild = build,
            IsAdministrator = isAdmin,
            WuServiceRunning = wuRunning,
            BitsServiceRunning = bitsRunning,
            NetworkReachable = networkOk,
            FreeDiskBytes = freeDisk,
            OnBatteryPower = SystemInformationPowerStatus(),
            WuPolicyBlocked = policyBlocked,
            Warnings = warnings,
            Errors = errors
        };
    }

    [Obsolete("Use CheckAsync to avoid blocking the UI thread.")]
    public EnvironmentCheckResult Check() => CheckAsync().GetAwaiter().GetResult();

    public bool TryStartService(string serviceName, out string message)
    {
        try
        {
            using var sc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = $"start {serviceName}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            sc.Start();
            sc.WaitForExit(15000);
            var output = sc.StandardOutput.ReadToEnd() + sc.StandardError.ReadToEnd();
            message = output.Trim();
            return IsServiceRunning(serviceName);
        }
        catch (Exception ex)
        {
            message = ex.Message;
            return false;
        }
    }

    public static bool IsRunningAsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static int GetOsBuild()
    {
        var version = Environment.OSVersion.Version;
        if (version.Build >= 22000)
            return version.Build;

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var buildStr = key?.GetValue("CurrentBuildNumber")?.ToString();
            if (int.TryParse(buildStr, out var build))
                return build;
        }
        catch
        {
            // ignored
        }

        return version.Build;
    }

    private static bool IsServiceRunning(string serviceName)
    {
        try
        {
            using var sc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = $"query {serviceName}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                }
            };
            sc.Start();
            var output = sc.StandardOutput.ReadToEnd();
            sc.WaitForExit(3000);
            return output.Contains("RUNNING", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> CheckNetworkAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var response = await client.GetAsync(
                "https://www.microsoft.com",
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static long GetSystemDriveFreeBytes()
    {
        try
        {
            var systemDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(systemDrive);
            return drive.AvailableFreeSpace;
        }
        catch
        {
            return long.MaxValue;
        }
    }

    private static bool SystemInformationPowerStatus()
    {
        try
        {
            var status = new SYSTEM_POWER_STATUS();
            if (!GetSystemPowerStatus(ref status))
                return false;

            return status.ACLineStatus == 0 && status.BatteryFlag != 255;
        }
        catch
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(ref SYSTEM_POWER_STATUS lpSystemPowerStatus);

    private static bool IsWuPolicyFullyBlocked()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate");
            if (key == null)
                return false;

            var disable = key.GetValue("DisableWindowsUpdateAccess");
            return disable is int i && i == 1;
        }
        catch
        {
            return false;
        }
    }
}
