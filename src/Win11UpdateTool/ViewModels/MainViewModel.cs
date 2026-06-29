using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using Win11UpdateTool.Helpers;
using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;
using Win11UpdateTool.Services;
using Win11UpdateTool.Views;

namespace Win11UpdateTool.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly SettingsService _settingsService = new();
    private readonly WuRegistryService _wuRegistry = new();
    private readonly EnvironmentChecker _environmentChecker = new();
    private WuaUpdateService _wuaService = null!;
    private LogService _logService = null!;
    private AppSettings _settings = null!;
    private EnvironmentCheckResult _environment = null!;

    private string _statusText = string.Empty;
    private string _progressText = string.Empty;
    private int _progressValue;
    private bool _isBusy;
    private DateTime? _lastScanTime;
    private CategoryFilter _selectedCategoryFilter = CategoryFilter.All;
    private UpdateItemViewModel? _selectedUpdate;
    private bool _featureSectionExpanded;
    private CancellationTokenSource? _operationCts;

    public MainViewModel()
    {
        Ui = new UiStrings();
        ReloadSettings();
        Environment = _environmentChecker.CheckQuick();
        StatusText = L.Get("Status_Initializing");
        RebuildCategoryFilters();

        UpdatesView = CollectionViewSource.GetDefaultView(AllUpdates);
        UpdatesView.Filter = FilterUpdate;

        FeatureUpdatesView = CollectionViewSource.GetDefaultView(FeatureUpdates);
        OtherUpdatesView = CollectionViewSource.GetDefaultView(OtherUpdates);

        CheckUpdatesCommand = new RelayCommand(async () => await ScanUpdatesAsync(), () => !IsBusy);
        InstallSelectedCommand = new RelayCommand(async () => await InstallSelectedAsync(), () => !IsBusy && CanInstall);
        SelectAllCommand = new RelayCommand(SelectAllVisible, () => !IsBusy);
        DeselectAllCommand = new RelayCommand(DeselectAll, () => !IsBusy);
        SelectByCategoryCommand = new RelayCommand(SelectByCategory, () => !IsBusy);
        OpenSettingsCommand = new RelayCommand(OpenSettings, () => !IsBusy);
        OpenHistoryCommand = new RelayCommand(async () => await OpenHistoryAsync(), () => !IsBusy);
        ExportLogCommand = new RelayCommand(ExportLog, () => !IsBusy);
        RestartElevatedCommand = new RelayCommand(() => AdminHelper.TryRestartElevated());
        StartWuServiceCommand = new RelayCommand(StartWuService, () => !IsBusy);

        LocalizationManager.LanguageChanged += (_, _) => OnLanguageChanged();
    }

    public UiStrings Ui { get; }

    public ObservableCollection<UpdateItemViewModel> AllUpdates { get; } = [];
    public ObservableCollection<UpdateItemViewModel> FeatureUpdates { get; } = [];
    public ObservableCollection<UpdateItemViewModel> OtherUpdates { get; } = [];
    public ObservableCollection<CategoryFilterOption> CategoryFilterOptions { get; } = [];

    public ICollectionView UpdatesView { get; }
    public ICollectionView FeatureUpdatesView { get; }
    public ICollectionView OtherUpdatesView { get; }

    public ICommand CheckUpdatesCommand { get; }
    public ICommand InstallSelectedCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand DeselectAllCommand { get; }
    public ICommand SelectByCategoryCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand OpenHistoryCommand { get; }
    public ICommand ExportLogCommand { get; }
    public ICommand RestartElevatedCommand { get; }
    public ICommand StartWuServiceCommand { get; }

    public EnvironmentCheckResult Environment
    {
        get => _environment;
        private set
        {
            _environment = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanInstall));
            OnPropertyChanged(nameof(EnvironmentSummary));
            OnPropertyChanged(nameof(EnvironmentDisplay));
        }
    }

    public string EnvironmentSummary
    {
        get
        {
            var parts = new List<string>();
            if (!Environment.IsAdministrator)
                parts.Add(L.Get("Env_NotAdmin"));
            if (!Environment.WuServiceRunning)
                parts.Add(L.Get("Env_WuStopped"));
            if (!Environment.NetworkReachable)
                parts.Add(L.Get("Env_NetworkDown"));
            return parts.Count == 0 ? L.Get("Env_Ok") : string.Join("; ", parts);
        }
    }

    public string EnvironmentDisplay => L.Format("Fmt_Environment", EnvironmentSummary);

    public bool CanInstall => Environment.CanInstall && !IsBusy;

    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; OnPropertyChanged(); }
    }

    public string ProgressText
    {
        get => _progressText;
        set { _progressText = value; OnPropertyChanged(); }
    }

    public int ProgressValue
    {
        get => _progressValue;
        set { _progressValue = value; OnPropertyChanged(); }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanInstall));
            RelayCommand.RaiseCanExecuteChanged();
        }
    }

    public DateTime? LastScanTime
    {
        get => _lastScanTime;
        set
        {
            _lastScanTime = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LastScanDisplay));
            OnPropertyChanged(nameof(LastScanLabel));
        }
    }

    public string LastScanDisplay => LastScanTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? L.Get("LastScan_Never");

    public string LastScanLabel => L.Format("Fmt_LastScan", LastScanDisplay);

    public int PendingCount => AllUpdates.Count;

    public string PendingCountLabel => L.Format("Fmt_PendingCount", PendingCount);

    public CategoryFilter SelectedCategoryFilter
    {
        get => _selectedCategoryFilter;
        set
        {
            _selectedCategoryFilter = value;
            if (value == CategoryFilter.Feature)
                FeatureSectionExpanded = true;
            OnPropertyChanged();
            UpdatesView.Refresh();
        }
    }

    public CategoryFilterOption? SelectedCategoryFilterOption
    {
        get => CategoryFilterOptions.FirstOrDefault(o => o.Filter == SelectedCategoryFilter);
        set
        {
            if (value != null)
                SelectedCategoryFilter = value.Filter;
        }
    }

    public UpdateItemViewModel? SelectedUpdate
    {
        get => _selectedUpdate;
        set
        {
            _selectedUpdate = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedDescription));
        }
    }

    public string SelectedDescription => SelectedUpdate?.Description ?? L.Get("Desc_SelectUpdate");

    public bool FeatureSectionExpanded
    {
        get => _featureSectionExpanded;
        set { _featureSectionExpanded = value; OnPropertyChanged(); }
    }

    public string FeatureSectionHeader => L.Format("Fmt_FeatureSection", FeatureUpdates.Count);

    public async Task InitializeAsync()
    {
        try
        {
            Environment = await _environmentChecker.CheckAsync();
            _logService.Info("Application started.");
            StatusText = L.Get("Status_Ready");
        }
        catch (Exception ex)
        {
            _logService.Error("Environment init failed", ex);
            StatusText = L.Get("Status_InitFailed");
            MessageBox.Show(
                L.Format("Fmt_InitFailed", ex.Message),
                L.Get("Msg_StartupError"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (!Environment.IsWindows11)
        {
            MessageBox.Show(
                L.Format("Fmt_NotWin11", Environment.OsBuild),
                L.Get("Msg_UnsupportedOs"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Application.Current.Shutdown();
            return;
        }

        if (Environment.Errors.Count > 0)
        {
            MessageBox.Show(
                string.Join("\n", Environment.Errors),
                L.Get("Msg_EnvCheck"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            if (Environment.WuPolicyBlocked)
                Application.Current.Shutdown();
        }
        else if (Environment.Warnings.Count > 0)
        {
            MessageBox.Show(
                string.Join("\n\n", Environment.Warnings),
                L.Get("Msg_EnvWarning"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnLanguageChanged()
    {
        Ui.Refresh();
        RebuildCategoryFilters();
        OnPropertyChanged(nameof(EnvironmentSummary));
        OnPropertyChanged(nameof(EnvironmentDisplay));
        OnPropertyChanged(nameof(LastScanDisplay));
        OnPropertyChanged(nameof(LastScanLabel));
        OnPropertyChanged(nameof(PendingCountLabel));
        OnPropertyChanged(nameof(FeatureSectionHeader));
        OnPropertyChanged(nameof(SelectedDescription));
        OnPropertyChanged(nameof(SelectedCategoryFilterOption));

        if (StatusText is var s && (s == L.Get("Status_Ready") || string.IsNullOrEmpty(s)))
            StatusText = L.Get("Status_Ready");

        foreach (var update in AllUpdates)
        {
            update.RefreshLocalization();
        }

        Application.Current?.MainWindow?.SetValue(Window.TitleProperty, Ui.AppTitle);
    }

    private void RebuildCategoryFilters()
    {
        CategoryFilterOptions.Clear();
        foreach (CategoryFilter filter in Enum.GetValues<CategoryFilter>())
            CategoryFilterOptions.Add(new CategoryFilterOption(filter));
        OnPropertyChanged(nameof(SelectedCategoryFilterOption));
    }

    private void ReloadSettings()
    {
        _settings = _settingsService.Load();
        _logService = new LogService(_settings.LogDirectory);
        _wuaService = new WuaUpdateService(_logService);
    }

    private bool FilterUpdate(object obj)
    {
        if (obj is not UpdateItemViewModel item)
            return false;

        if (item.Info.Category == UpdateCategory.Feature)
            return false;

        var cat = SelectedCategoryFilter.ToUpdateCategory();
        return cat == null || item.Info.Category == cat;
    }

    private async Task ScanUpdatesAsync()
    {
        _operationCts = new CancellationTokenSource(TimeSpan.FromMinutes(_settings.ScanTimeoutMinutes));
        IsBusy = true;
        StatusText = L.Get("Status_Scanning");
        ProgressValue = 0;

        try
        {
            try
            {
                _wuRegistry.SyncWsusConfiguration(_settings, _logService);
            }
            catch (Exception ex)
            {
                _logService.Warn($"WSUS sync failed: {ex.Message}");
                if (!string.IsNullOrWhiteSpace(_settings.WsusServerUrl))
                {
                    MessageBox.Show(
                        L.Format("Fmt_WsusApplyFailed", ex.Message),
                        L.Get("Msg_WsusConfig"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }

            var progress = new Progress<ScanProgress>(p =>
            {
                ProgressText = p.Phase;
                ProgressValue = p.Percent;
            });

            var updates = await _wuaService.SearchUpdatesAsync(_settings, progress, _operationCts.Token);
            ApplyUpdates(updates);
            LastScanTime = DateTime.Now;
            StatusText = L.Format("Fmt_ScanComplete", updates.Count);
            _logService.Info(StatusText);
        }
        catch (OperationCanceledException)
        {
            StatusText = L.Get("Status_ScanTimeout");
            _logService.Warn(StatusText);
            MessageBox.Show(
                L.Format("Fmt_ScanTimeoutDetail", _settings.ScanTimeoutMinutes),
                L.Get("Msg_ScanTimeout"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            StatusText = L.Get("Status_ScanFailed");
            _logService.Error("Scan failed", ex);
            MessageBox.Show(
                ErrorCodeMapper.Describe(ex.HResult) + "\n\n" + ex.Message,
                L.Get("Msg_ScanFailed"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
            ProgressValue = 0;
            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(PendingCountLabel));
        }
    }

    private void ApplyUpdates(IReadOnlyList<UpdateInfo> updates)
    {
        AllUpdates.Clear();
        FeatureUpdates.Clear();
        OtherUpdates.Clear();

        foreach (var info in updates)
        {
            var vm = new UpdateItemViewModel(info);
            AllUpdates.Add(vm);
            if (info.Category == UpdateCategory.Feature)
                FeatureUpdates.Add(vm);
            else
                OtherUpdates.Add(vm);
        }

        UpdatesView.Refresh();
        FeatureUpdatesView.Refresh();
        OtherUpdatesView.Refresh();
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(PendingCountLabel));
        OnPropertyChanged(nameof(FeatureSectionHeader));
    }

    private async Task InstallSelectedAsync()
    {
        var selected = AllUpdates.Where(u => u.IsSelected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(L.Get("Msg_SelectUpdates"), L.Get("Msg_Tip"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!Environment.IsAdministrator)
        {
            MessageBox.Show(L.Get("Msg_NoAdminDetail"), L.Get("Msg_NoAdmin"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var totalBytes = selected.Sum(s => s.Info.SizeBytes);
        if (Environment.FreeDiskBytes < totalBytes + 512L * 1024 * 1024)
        {
            var result = MessageBox.Show(
                L.Format("Fmt_DiskWarning", UpdateInfo.FormatBytes(totalBytes), UpdateInfo.FormatBytes(Environment.FreeDiskBytes)),
                L.Get("Msg_DiskWarning"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
                return;
        }

        if (Environment.OnBatteryPower)
        {
            var result = MessageBox.Show(
                L.Get("Msg_PowerWarningDetail"),
                L.Get("Msg_PowerWarning"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
                return;
        }

        var listText = string.Join("\n", selected.Select(s => $"• {s.Title} ({s.Size})"));
        var confirm = MessageBox.Show(
            L.Format("Fmt_ConfirmInstall", selected.Count, UpdateInfo.FormatBytes(totalBytes), listText),
            L.Get("Msg_ConfirmInstall"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;

        IsBusy = true;
        StatusText = L.Get("Status_Installing");
        _operationCts = new CancellationTokenSource();

        try
        {
            var progress = new Progress<InstallProgress>(p =>
            {
                ProgressText = string.IsNullOrEmpty(p.CurrentUpdate)
                    ? p.Phase
                    : $"{p.Phase} - {p.CurrentUpdate}";
                ProgressValue = p.Percent;
            });

            var result = await _wuaService.InstallUpdatesAsync(
                selected.Select(s => s.Info).ToList(),
                progress,
                _operationCts.Token);

            ShowInstallResult(result);
            await ScanUpdatesAsync();
        }
        catch (Exception ex)
        {
            _logService.Error("Install failed", ex);
            MessageBox.Show(
                ErrorCodeMapper.Describe(ex.HResult) + "\n\n" + ex.Message,
                L.Get("Msg_InstallFailed"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
            ProgressValue = 0;
            StatusText = L.Get("Status_Ready");
        }
    }

    private void ShowInstallResult(InstallResult result)
    {
        var lines = result.Items.Select(i =>
            i.Succeeded
                ? $"✓ {i.Title}"
                : $"✗ {i.Title}\n   {i.ErrorDescription}").ToList();

        var summary = result.AllSucceeded
            ? L.Get("Install_AllSuccess")
            : result.PartialSuccess
                ? L.Get("Install_PartialSuccess")
                : L.Get("Install_NotComplete");

        if (!string.IsNullOrEmpty(result.ErrorMessage))
            summary += "\n" + result.ErrorMessage;

        _logService.Info($"Install result: {summary.Replace("\n", " ")}");

        MessageBox.Show(
            summary + "\n\n" + string.Join("\n", lines),
            L.Get("Msg_InstallResult"),
            MessageBoxButton.OK,
            result.AllSucceeded ? MessageBoxImage.Information : MessageBoxImage.Warning);

        if (result.RebootRequired)
        {
            var reboot = MessageBox.Show(
                L.Get("Msg_RebootDetail"),
                L.Get("Msg_RebootRequired"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (reboot == MessageBoxResult.Yes)
                RestartHelper.RestartComputer();
        }
    }

    private void SelectAllVisible()
    {
        foreach (UpdateItemViewModel item in UpdatesView)
            item.IsSelected = true;
        foreach (var item in FeatureUpdates)
            item.IsSelected = true;
    }

    private void DeselectAll()
    {
        foreach (var item in AllUpdates)
            item.IsSelected = false;
    }

    private void SelectByCategory()
    {
        if (SelectedCategoryFilter == CategoryFilter.All)
        {
            SelectAllVisible();
            return;
        }

        if (SelectedCategoryFilter == CategoryFilter.Feature)
        {
            DeselectAll();
            FeatureSectionExpanded = true;
            foreach (var item in FeatureUpdates)
                item.IsSelected = true;
            return;
        }

        DeselectAll();
        foreach (UpdateItemViewModel item in UpdatesView)
            item.IsSelected = true;
    }

    private void OpenSettings()
    {
        ReloadSettings();
        var window = new SettingsWindow(_settings, _settingsService, _wuRegistry, _logService)
        {
            Owner = Application.Current.MainWindow
        };
        if (window.ShowDialog() == true)
        {
            ReloadSettings();
            _ = RefreshEnvironmentAsync();
        }
    }

    private async Task OpenHistoryAsync()
    {
        try
        {
            IsBusy = true;
            var history = await _wuaService.GetInstalledHistoryAsync(CancellationToken.None);
            var window = new UpdateHistoryWindow(history)
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            _logService.Error("History load failed", ex);
            MessageBox.Show(ex.Message, L.Get("Msg_HistoryFailed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ExportLog()
    {
        var dialog = new SaveFileDialog
        {
            FileName = $"win11update_log_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
            Filter = L.Get("Dlg_TextFileFilter")
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            _logService.ExportAllLogs(dialog.FileName);
            MessageBox.Show(
                L.Format("Fmt_ExportSuccess", dialog.FileName),
                L.Get("Msg_ExportSuccess"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, L.Get("Msg_ExportFailed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RefreshEnvironmentAsync()
    {
        Environment = await _environmentChecker.CheckAsync();
    }

    private void StartWuService()
    {
        if (_environmentChecker.TryStartService("wuauserv", out var msg))
        {
            MessageBox.Show(L.Get("Msg_WuStarted"), L.Get("Msg_Service"), MessageBoxButton.OK, MessageBoxImage.Information);
            _ = RefreshEnvironmentAsync();
        }
        else
        {
            MessageBox.Show(
                L.Format("Fmt_WuStartFailed", msg),
                L.Get("Msg_Service"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public RelayCommand(Func<Task> executeAsync, Func<bool>? canExecute = null)
    {
        _execute = () => _ = executeAsync();
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();

    public static void RaiseCanExecuteChanged() =>
        CommandManager.InvalidateRequerySuggested();
}
