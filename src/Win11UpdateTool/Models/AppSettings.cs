namespace Win11UpdateTool.Models;

public sealed class AppSettings
{
    public bool IncludeDriverUpdates { get; set; } = true;
    public bool ScanMicrosoftProducts { get; set; }
    public string? WsusServerUrl { get; set; }
    public string Language { get; set; } = "zh-CN";
    public string LogDirectory { get; set; } = string.Empty;
    public int ScanTimeoutMinutes { get; set; } = 10;
    public string? ProxyUrl { get; set; }
    public bool CrashReportOptIn { get; set; }

    public WuRegistryBackup? WuRegistryBackup { get; set; }
}

public sealed class WuRegistryBackup
{
    public int? UseWuServer { get; init; }
    public string? WuServer { get; init; }
    public string? WuStatusServer { get; init; }
    public bool HadKeys { get; init; }
}
