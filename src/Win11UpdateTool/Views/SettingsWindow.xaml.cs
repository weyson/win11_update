using System.Windows;
using Microsoft.Win32;
using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;
using Win11UpdateTool.Services;
using Win11UpdateTool.ViewModels;

namespace Win11UpdateTool.Views;

public partial class SettingsWindow : Window, ILocalizable
{
    private readonly AppSettings _settings;
    private readonly SettingsService _settingsService;
    private readonly WuRegistryService _wuRegistry;
    private readonly LogService _log;
    private string _initialLanguage = string.Empty;

    public SettingsWindow(
        AppSettings settings,
        SettingsService settingsService,
        WuRegistryService wuRegistry,
        LogService log)
    {
        InitializeComponent();
        _settings = settings;
        _settingsService = settingsService;
        _wuRegistry = wuRegistry;
        _log = log;

        LanguageComboBox.ItemsSource = LocalizationManager.SupportedLanguages
            .Select(l => new LanguageDisplayOption(l.Code, l.NameKey))
            .ToList();

        LocalizationManager.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => LocalizationManager.LanguageChanged -= OnLanguageChanged;

        LoadFields();
        ApplyLocalization();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLocalization();

    public void ApplyLocalization()
    {
        Title = L.Get("Settings_Title");
        HeaderText.Text = L.Get("Settings_Header");
        LanguageLabel.Text = L.Get("Settings_Language");
        IncludeDriversCheckBox.Content = L.Get("Settings_IncludeDrivers");
        ScanProductsCheckBox.Content = L.Get("Settings_ScanProducts");
        WsusLabel.Text = L.Get("Settings_WsusUrl");
        WsusUrlTextBox.ToolTip = L.Get("Settings_WsusTooltip");
        LogDirLabel.Text = L.Get("Settings_LogDir");
        BrowseButton.Content = L.Get("Settings_Browse");
        TimeoutLabel.Text = L.Get("Settings_ScanTimeout");
        SaveButton.Content = L.Get("Btn_Save");
        CancelButton.Content = L.Get("Btn_Cancel");

        LanguageComboBox.ItemsSource = LocalizationManager.SupportedLanguages
            .Select(l => new LanguageDisplayOption(l.Code, l.NameKey))
            .ToList();
        LanguageComboBox.SelectedValue = _settings.Language;
    }

    private void LoadFields()
    {
        _initialLanguage = _settings.Language;
        LanguageComboBox.SelectedValue = _settings.Language;
        IncludeDriversCheckBox.IsChecked = _settings.IncludeDriverUpdates;
        ScanProductsCheckBox.IsChecked = _settings.ScanMicrosoftProducts;
        WsusUrlTextBox.Text = _settings.WsusServerUrl ?? string.Empty;
        LogDirTextBox.Text = string.IsNullOrWhiteSpace(_settings.LogDirectory)
            ? SettingsService.GetDefaultLogDirectory()
            : _settings.LogDirectory;
        TimeoutTextBox.Text = _settings.ScanTimeoutMinutes.ToString();
    }

    private void BrowseLogDir_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = L.Get("Settings_BrowseLogTitle")
        };
        if (dialog.ShowDialog() == true)
            LogDirTextBox.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TimeoutTextBox.Text, out var timeout) || timeout < 1 || timeout > 120)
        {
            MessageBox.Show(L.Get("Settings_TimeoutInvalid"), L.Get("Settings_Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var previousWsus = _settings.WsusServerUrl;
        var newLanguage = LanguageComboBox.SelectedValue as string ?? _settings.Language;

        _settings.IncludeDriverUpdates = IncludeDriversCheckBox.IsChecked == true;
        _settings.ScanMicrosoftProducts = ScanProductsCheckBox.IsChecked == true;
        _settings.WsusServerUrl = string.IsNullOrWhiteSpace(WsusUrlTextBox.Text)
            ? null
            : WsusUrlTextBox.Text.Trim();
        _settings.LogDirectory = LogDirTextBox.Text.Trim();
        _settings.ScanTimeoutMinutes = timeout;
        _settings.Language = newLanguage;

        try
        {
            if (string.IsNullOrWhiteSpace(_settings.WsusServerUrl))
            {
                if (!string.IsNullOrWhiteSpace(previousWsus) && EnvironmentChecker.IsRunningAsAdministrator())
                    _wuRegistry.RestoreDefault(_settings, _log);
            }
            else if (EnvironmentChecker.IsRunningAsAdministrator())
            {
                _wuRegistry.SyncWsusConfiguration(_settings, _log);
            }
            else
            {
                MessageBox.Show(
                    L.Get("Settings_WsusSavedNeedAdmin"),
                    L.Get("Settings_Title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            _settingsService.Save(_settings);

            if (!string.Equals(_initialLanguage, newLanguage, StringComparison.OrdinalIgnoreCase))
            {
                LocalizationManager.SetLanguage(newLanguage);
                MessageBox.Show(
                    L.Get("Settings_LanguageChanged"),
                    L.Get("Settings_Title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, L.Get("Settings_SaveFailed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
