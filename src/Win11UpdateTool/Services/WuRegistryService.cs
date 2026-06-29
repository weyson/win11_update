using Microsoft.Win32;
using Win11UpdateTool.Models;

namespace Win11UpdateTool.Services;

public sealed class WuRegistryService
{
    private const string PolicyPath = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";

    public WuRegistryBackup ReadCurrentBackup()
    {
        using var key = Registry.LocalMachine.OpenSubKey(PolicyPath);
        if (key == null)
            return new WuRegistryBackup { HadKeys = false };

        return new WuRegistryBackup
        {
            HadKeys = true,
            UseWuServer = key.GetValue("UseWUServer") as int?,
            WuServer = key.GetValue("WUServer") as string,
            WuStatusServer = key.GetValue("WUStatusServer") as string
        };
    }

    public void ApplyWsusUrl(string url, AppSettings settings, LogService log)
    {
        if (settings.WuRegistryBackup == null)
        {
            settings.WuRegistryBackup = ReadCurrentBackup();
            log.Info("已备份当前 Windows Update 注册表策略。");
        }

        using var key = Registry.LocalMachine.CreateSubKey(PolicyPath, true)
                        ?? throw new InvalidOperationException("无法写入 Windows Update 策略注册表。");

        key.SetValue("UseWUServer", 1, RegistryValueKind.DWord);
        key.SetValue("WUServer", url.Trim(), RegistryValueKind.String);
        key.SetValue("WUStatusServer", url.Trim(), RegistryValueKind.String);
        log.Info($"已应用 WSUS 服务器：{url}");
    }

    public void RestoreDefault(AppSettings settings, LogService log)
    {
        using var key = Registry.LocalMachine.OpenSubKey(PolicyPath, true);
        if (key == null)
        {
            log.Info("无需恢复 Windows Update 注册表策略。");
            return;
        }

        var backup = settings.WuRegistryBackup;
        if (backup == null || !backup.HadKeys)
        {
            key.DeleteValue("UseWUServer", false);
            key.DeleteValue("WUServer", false);
            key.DeleteValue("WUStatusServer", false);
            log.Info("已清除 WSUS 配置，恢复默认 Windows Update 源。");
        }
        else
        {
            if (backup.UseWuServer.HasValue)
                key.SetValue("UseWUServer", backup.UseWuServer.Value, RegistryValueKind.DWord);
            else
                key.DeleteValue("UseWUServer", false);

            if (backup.WuServer != null)
                key.SetValue("WUServer", backup.WuServer, RegistryValueKind.String);
            else
                key.DeleteValue("WUServer", false);

            if (backup.WuStatusServer != null)
                key.SetValue("WUStatusServer", backup.WuStatusServer, RegistryValueKind.String);
            else
                key.DeleteValue("WUStatusServer", false);

            log.Info("已恢复备份的 Windows Update 注册表策略。");
        }

        settings.WuRegistryBackup = null;
    }

    public void SyncWsusConfiguration(AppSettings settings, LogService log)
    {
        if (string.IsNullOrWhiteSpace(settings.WsusServerUrl))
        {
            RestoreDefault(settings, log);
            return;
        }

        if (!EnvironmentChecker.IsRunningAsAdministrator())
            throw new InvalidOperationException("配置 WSUS 需要管理员权限。");

        ApplyWsusUrl(settings.WsusServerUrl, settings, log);
    }
}
