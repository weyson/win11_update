using System.Windows;
using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;

namespace Win11UpdateTool.Views;

public partial class UpdateHistoryWindow : Window, ILocalizable
{
    public UpdateHistoryWindow(IReadOnlyList<UpdateHistoryEntry> entries)
    {
        InitializeComponent();
        HistoryGrid.ItemsSource = entries;

        LocalizationManager.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => LocalizationManager.LanguageChanged -= OnLanguageChanged;
        ApplyLocalization();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLocalization();

    public void ApplyLocalization()
    {
        Title = L.Get("History_Title");
        HeaderText.Text = L.Get("History_Header");
        DateColumn.Header = L.Get("Col_ReleaseDate");
        TitleColumn.Header = L.Get("Col_Title");
        KbColumn.Header = L.Get("Col_Kb");
        CloseButton.Content = L.Get("Btn_Close");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
