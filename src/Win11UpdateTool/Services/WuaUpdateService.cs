using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;

namespace Win11UpdateTool.Services;

public sealed class WuaUpdateService
{
    private const string WindowsUpdateServiceId = "7971f918-a847-4430-9279-4a52d1efe18d";
    private const string MicrosoftUpdateServiceId = "7971f918-a847-4430-9279-4a52d1efe18d";

    private readonly LogService _log;

    public WuaUpdateService(LogService log)
    {
        _log = log;
    }

    public async Task<IReadOnlyList<UpdateInfo>> SearchUpdatesAsync(
        AppSettings settings,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        return await Task.Run(() => SearchUpdates(settings, progress, cancellationToken), cancellationToken);
    }

    private IReadOnlyList<UpdateInfo> SearchUpdates(
        AppSettings settings,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        progress?.Report(new ScanProgress { Phase = L.Get("Scan_Connecting"), Percent = 5 });

        dynamic session = CreateSession();
        dynamic searcher = session.CreateUpdateSearcher();

        if (settings.ScanMicrosoftProducts)
        {
            searcher.ServerSelection = 1; // ssOthers
            searcher.ServiceID = MicrosoftUpdateServiceId;
        }
        else
        {
            searcher.ServerSelection = 2; // ssWindowsUpdate
            searcher.ServiceID = WindowsUpdateServiceId;
        }

        searcher.IncludePotentiallySupersededUpdates = false;

        var criteria = "IsInstalled=0 and IsHidden=0";
        if (!settings.IncludeDriverUpdates)
            criteria += " and Type!='Driver' and Type!='Universal'";

        progress?.Report(new ScanProgress { Phase = L.Get("Scan_Searching"), Percent = 20 });
        cancellationToken.ThrowIfCancellationRequested();

        dynamic result = searcher.Search(criteria);
        var count = (int)result.Updates.Count;
        _log.Info($"扫描完成，发现 {count} 个待安装更新。");

        progress?.Report(new ScanProgress { Phase = L.Get("Scan_Parsing"), Percent = 80 });

        var list = new List<UpdateInfo>();
        for (var i = 0; i < count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            dynamic update = result.Updates.Item(i);
            list.Add(MapUpdate(update));
        }

        progress?.Report(new ScanProgress { Phase = L.Get("Scan_Done"), Percent = 100 });
        return list.OrderByDescending(u => u.ReleaseDate ?? DateTime.MinValue).ToList();
    }

    public async Task<InstallResult> InstallUpdatesAsync(
        IReadOnlyList<UpdateInfo> updates,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        return await Task.Run(() => InstallUpdates(updates, progress, cancellationToken), cancellationToken);
    }

    private InstallResult InstallUpdates(
        IReadOnlyList<UpdateInfo> updates,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (updates.Count == 0)
            return new InstallResult { ResultCode = 0, Items = [] };

        dynamic session = CreateSession();
        dynamic collection = Activator.CreateInstance(GetComType("Microsoft.Update.UpdateColl")!)
                            ?? throw new InvalidOperationException("无法创建更新集合。");

        foreach (var update in updates)
        {
            if (update.ComUpdate == null)
                throw new InvalidOperationException($"更新缺少 COM 对象：{update.Title}");
            collection.Add(update.ComUpdate);
        }

        progress?.Report(new InstallProgress { Phase = L.Get("Install_Downloading"), Percent = 10 });
        cancellationToken.ThrowIfCancellationRequested();

        dynamic downloader = session.CreateUpdateDownloader();
        downloader.Updates = collection;
        dynamic downloadResult = downloader.Download();
        var downloadCode = (int)downloadResult.ResultCode;
        _log.Info($"下载结果码：{downloadCode}");

        if (downloadCode is 2 or 3)
        {
            // partial or full download success - continue
        }
        else if (downloadCode != 0 && downloadCode != 1)
        {
            return BuildInstallResult(downloadResult, collection, downloadCode, true);
        }

        progress?.Report(new InstallProgress { Phase = L.Get("Install_Installing"), Percent = 50 });
        cancellationToken.ThrowIfCancellationRequested();

        dynamic installer = session.CreateUpdateInstaller();
        installer.Updates = collection;
        installer.ForceQuiet = false;
        installer.AllowSourcePrompts = false;

        dynamic installResult = installer.Install();
        var resultCode = (int)installResult.ResultCode;
        var reboot = (bool)installResult.RebootRequired;
        _log.Info($"安装结果码：{resultCode}，需要重启：{reboot}");

        progress?.Report(new InstallProgress { Phase = L.Get("Install_Done"), Percent = 100 });

        var result = BuildInstallResult(installResult, collection, resultCode, false);
        return new InstallResult
        {
            ResultCode = result.ResultCode,
            RebootRequired = reboot,
            Items = result.Items,
            ErrorMessage = result.ErrorMessage
        };
    }

    private InstallResult BuildInstallResult(dynamic operationResult, dynamic collection, int resultCode, bool downloadPhase)
    {
        var items = new List<InstallItemResult>();
        try
        {
            dynamic details = operationResult.GetUpdateResult;
            var count = (int)collection.Count;
            for (var i = 0; i < count; i++)
            {
                dynamic update = collection.Item(i);
                dynamic detail = details.Item(i);
                var hResult = (int)detail.HResult;
                items.Add(new InstallItemResult
                {
                    Title = (string)update.Title,
                    HResult = hResult,
                    ErrorDescription = hResult == 0
                        ? null
                        : ErrorCodeMapper.Describe(hResult)
                });
            }
        }
        catch (Exception ex)
        {
            _log.Error(downloadPhase ? "解析下载结果失败" : "解析安装结果失败", ex);
        }

        var phase = downloadPhase ? L.Get("Phase_Download") : L.Get("Phase_Install");
        return new InstallResult
        {
            ResultCode = resultCode,
            Items = items,
            ErrorMessage = resultCode is 0 or 1 or 2 or 3
                ? null
                : L.Format("Fmt_PhaseFailed", phase, ErrorCodeMapper.DescribeForResultCode(resultCode))
        };
    }

    public async Task<IReadOnlyList<UpdateHistoryEntry>> GetInstalledHistoryAsync(CancellationToken cancellationToken)
    {
        return await Task.Run(() =>
        {
            dynamic session = CreateSession();
            dynamic searcher = session.CreateUpdateSearcher();
            dynamic result = searcher.Search("IsInstalled=1");
            var count = (int)result.Updates.Count;
            var entries = new List<UpdateHistoryEntry>();

            for (var i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                dynamic update = result.Updates.Item(i);
                DateTime date = update.LastDeploymentChangeTime;
                entries.Add(new UpdateHistoryEntry
                {
                    Date = date,
                    Title = update.Title,
                    KbArticleIds = GetKbIds(update),
                    Succeeded = true
                });
            }

            return (IReadOnlyList<UpdateHistoryEntry>)entries
                .OrderByDescending(e => e.Date)
                .Take(100)
                .ToList();
        }, cancellationToken);
    }

    private static UpdateInfo MapUpdate(dynamic update)
    {
        var categories = new List<string>();
        try
        {
            dynamic cats = update.Categories;
            for (var i = 0; i < (int)cats.Count; i++)
                categories.Add((string)cats.Item(i).Name);
        }
        catch
        {
            // ignored
        }

        var type = SafeString(() => (string)update.Type);
        var title = SafeString(() => (string)update.Title);
        var category = ClassifyUpdate(categories, type, title);

        long size = 0;
        try
        {
            dynamic files = update.Files;
            for (var i = 0; i < (int)files.Count; i++)
                size += (long)files.Item(i).Size;
        }
        catch
        {
            // ignored
        }

        DateTime? releaseDate = null;
        try
        {
            releaseDate = update.LastDeploymentChangeTime;
        }
        catch
        {
            // ignored
        }

        var reboot = false;
        try
        {
            reboot = (bool)update.RebootRequired;
            var behavior = (int)update.InstallationBehavior.RebootBehavior;
            if (behavior is 1 or 2)
                reboot = true;
        }
        catch
        {
            // ignored
        }

        return new UpdateInfo
        {
            Id = SafeString(() => (string)update.Identity.UpdateID) ?? Guid.NewGuid().ToString(),
            Title = title,
            KbArticleIds = GetKbIds(update),
            Category = category,
            SizeBytes = size,
            ReleaseDate = releaseDate,
            RequiresReboot = reboot,
            Description = SafeString(() => (string)update.Description) ?? string.Empty,
            Severity = GetSeverity(update, categories),
            ComUpdate = update
        };
    }

    private static UpdateCategory ClassifyUpdate(IReadOnlyList<string> categories, string type, string title)
    {
        if (type.Equals("Driver", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Universal", StringComparison.OrdinalIgnoreCase)
            || categories.Any(c => c.Contains("Driver", StringComparison.OrdinalIgnoreCase)))
            return UpdateCategory.Driver;

        if (categories.Any(c => c.Contains("Upgrade", StringComparison.OrdinalIgnoreCase))
            || title.Contains("Feature update", StringComparison.OrdinalIgnoreCase)
            || title.Contains("功能更新", StringComparison.OrdinalIgnoreCase))
            return UpdateCategory.Feature;

        if (categories.Any(c => c.Contains("Security", StringComparison.OrdinalIgnoreCase)))
            return UpdateCategory.Security;

        if (categories.Any(c => c.Contains("Update Rollup", StringComparison.OrdinalIgnoreCase)
                                 || c.Contains("Cumulative", StringComparison.OrdinalIgnoreCase))
            || title.Contains("Cumulative", StringComparison.OrdinalIgnoreCase)
            || title.Contains("累积", StringComparison.OrdinalIgnoreCase))
            return UpdateCategory.Quality;

        return UpdateCategory.Other;
    }

    private static string GetSeverity(dynamic update, IReadOnlyList<string> categories)
    {
        try
        {
            var severity = (string)update.MsrcSeverity;
            if (!string.IsNullOrWhiteSpace(severity))
                return severity;
        }
        catch
        {
            // ignored
        }

        if (categories.Any(c => c.Contains("Critical", StringComparison.OrdinalIgnoreCase)))
            return L.Get("Severity_Important");
        if (categories.Any(c => c.Contains("Security", StringComparison.OrdinalIgnoreCase)))
            return L.Get("Severity_Security");
        return L.Get("Severity_Optional");
    }

    private static string? GetKbIds(dynamic update)
    {
        try
        {
            dynamic ids = update.KBArticleIDs;
            if ((int)ids.Count == 0)
                return null;
            var parts = new List<string>();
            for (var i = 0; i < (int)ids.Count; i++)
                parts.Add("KB" + (string)ids.Item(i));
            return string.Join(", ", parts);
        }
        catch
        {
            return null;
        }
    }

    private static string SafeString(Func<string> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return string.Empty;
        }
    }

    private static dynamic CreateSession()
    {
        var type = GetComType("Microsoft.Update.Session")
                   ?? throw new InvalidOperationException("无法创建 Windows Update 会话。请确认 Windows Update 组件正常。");
        return Activator.CreateInstance(type)
               ?? throw new InvalidOperationException("无法实例化 Windows Update 会话。");
    }

    private static Type? GetComType(string progId) => Type.GetTypeFromProgID(progId);
}
