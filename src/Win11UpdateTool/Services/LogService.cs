namespace Win11UpdateTool.Services;

public sealed class LogService
{
    private readonly object _lock = new();
    private readonly string _logDirectory;

    public LogService(string logDirectory)
    {
        _logDirectory = logDirectory;
        Directory.CreateDirectory(_logDirectory);
    }

    public string LogFilePath => Path.Combine(_logDirectory, $"win11update_{DateTime.Now:yyyyMMdd}.log");

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message, Exception? ex = null)
    {
        var text = ex == null ? message : $"{message} | {ex.Message}";
        Write("ERROR", text);
    }

    private void Write(string level, string message)
    {
        var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}";
        lock (_lock)
        {
            File.AppendAllText(LogFilePath, line + Environment.NewLine);
        }
    }

    public string ExportAllLogs(string destinationPath)
    {
        var files = Directory.GetFiles(_logDirectory, "win11update_*.log")
            .OrderBy(f => f)
            .ToList();

        using var writer = new StreamWriter(destinationPath, false);
        foreach (var file in files)
        {
            writer.WriteLine($"========== {Path.GetFileName(file)} ==========");
            writer.WriteLine(File.ReadAllText(file));
            writer.WriteLine();
        }

        return destinationPath;
    }
}
