namespace Win11UpdateTool.Models;

public sealed class EnvironmentCheckResult
{
    public bool IsWindows11 { get; init; }
    public int OsBuild { get; init; }
    public bool IsAdministrator { get; init; }
    public bool WuServiceRunning { get; init; }
    public bool BitsServiceRunning { get; init; }
    public bool NetworkReachable { get; init; }
    public long FreeDiskBytes { get; init; }
    public bool OnBatteryPower { get; init; }
    public bool WuPolicyBlocked { get; init; }
    public List<string> Warnings { get; init; } = [];
    public List<string> Errors { get; init; } = [];

    public bool CanScan => IsWindows11 && Errors.Count == 0;
    public bool CanInstall => CanScan && IsAdministrator && WuServiceRunning;
}
