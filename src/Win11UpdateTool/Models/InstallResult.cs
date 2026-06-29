namespace Win11UpdateTool.Models;

public sealed class InstallResult
{
    public int ResultCode { get; init; }
    public bool RebootRequired { get; init; }
    public List<InstallItemResult> Items { get; init; } = [];
    public string? ErrorMessage { get; init; }

    public bool AllSucceeded => Items.Count > 0 && Items.All(i => i.Succeeded);
    public bool PartialSuccess => Items.Any(i => i.Succeeded) && Items.Any(i => !i.Succeeded);
}

public sealed class InstallItemResult
{
    public required string Title { get; init; }
    public int HResult { get; init; }
    public bool Succeeded => HResult == 0;
    public string? ErrorDescription { get; init; }
}

public sealed class ScanProgress
{
    public string Phase { get; init; } = string.Empty;
    public int Percent { get; init; }
}

public sealed class InstallProgress
{
    public string Phase { get; init; } = string.Empty;
    public int Percent { get; init; }
    public string? CurrentUpdate { get; init; }
}

public sealed class UpdateHistoryEntry
{
    public DateTime Date { get; init; }
    public required string Title { get; init; }
    public string? KbArticleIds { get; init; }
    public bool Succeeded { get; init; }
}
