# Windows 11 手动更新助手

在 Windows 11 自动更新不可用或不可靠时，通过本工具扫描可安装更新，并由用户勾选安装。

## 功能概览

- 调用 Windows Update Agent（WUA）扫描待安装更新
- 分类展示：安全更新、质量更新、功能更新、驱动程序、其他
- 多选安装、安装前确认、进度与结果反馈
- 功能更新默认折叠，勾选前二次确认
- 环境检查（系统版本、管理员权限、WU/BITS 服务、网络、磁盘）
- WSUS / 内网更新服务器 URL 配置
- 操作日志与导出
- 更新历史（只读）

## 系统要求

- Windows 11（内部版本 ≥ 22000）
- x64 架构
- 安装更新需**管理员权限**
- 可访问 Windows Update 或已配置的 WSUS 服务器

## 快速开始

1. 运行 `publish\Win11UpdateTool.exe`（建议右键 **以管理员身份运行**）
   - 单文件版首次启动需解压运行时，可能需要 **3–8 秒** 才会出现窗口，请稍候
2. 点击 **检查更新** 扫描列表
3. 勾选需要的更新，点击 **安装所选**
4. 按提示确认并完成安装；若需重启，可选择立即重启

## 构建单文件 exe

需安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```powershell
.\scripts\publish.ps1
```

输出目录：`publish\Win11UpdateTool.exe`

## 配置与日志

| 项目 | 默认位置 |
|------|----------|
| 应用设置 | `%AppData%\Win11UpdateTool\settings.json` |
| 日志 | `%AppData%\Win11UpdateTool\logs\` |

可在 **设置** 中修改日志目录、WSUS 地址、是否包含驱动更新、扫描超时、**界面语言**等。

### 支持语言

简体中文、繁体中文、English、日本語、한국어、Français、Русский、Português（巴西）

在 **设置 → 语言** 中选择，保存后主界面立即刷新。

## 文档

- [需求文档](docs/requirements.md)
- [常见问题](docs/FAQ.md)

## 技术说明

- 语言：C# / WPF (.NET 8)
- 更新 API：WUA COM（`Microsoft.Update.Session`）
- WSUS：通过策略注册表项 `UseWUServer` / `WUServer` 配置；清空后恢复备份或默认源

## 免责声明

本工具通过 Microsoft 官方 Windows Update 机制工作，不修改系统激活或绕过策略。安装更新存在重启与兼容性风险，请自行评估并在重要数据备份后操作。
