namespace Win11UpdateTool.Models;

using Win11UpdateTool.Localization;

public sealed class UpdateInfo
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? KbArticleIds { get; init; }
    public UpdateCategory Category { get; init; }
    public long SizeBytes { get; init; }
    public DateTime? ReleaseDate { get; init; }
    public bool RequiresReboot { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Severity { get; init; } = string.Empty;
    public object? ComUpdate { get; init; }

    public string FormattedSize => FormatBytes(SizeBytes);

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
            return L.Get("Unknown");

        string[] units = ["B", "KB", "MB", "GB"];
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.##} {units[unit]}";
    }
}
