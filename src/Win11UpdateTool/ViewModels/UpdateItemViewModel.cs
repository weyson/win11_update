using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;
using Win11UpdateTool.Services;

namespace Win11UpdateTool.ViewModels;

public sealed class UpdateItemViewModel : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _featureUpdateConfirmed;

    public UpdateItemViewModel(UpdateInfo info)
    {
        Info = info;
    }

    public UpdateInfo Info { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;

            if (value && Info.Category == UpdateCategory.Feature && !_featureUpdateConfirmed)
            {
                var size = Info.FormattedSize;
                var result = MessageBox.Show(
                    L.Format("Fmt_FeatureWarning", Info.Title, size),
                    L.Get("Msg_FeatureWarning"),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result != MessageBoxResult.Yes)
                    return;

                _featureUpdateConfirmed = true;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public string Title => Info.Title;
    public string? KbArticleIds => Info.KbArticleIds;
    public string Category => Info.Category.ToDisplayName();
    public string Size => Info.FormattedSize;
    public string ReleaseDate => Info.ReleaseDate?.ToString("yyyy-MM-dd") ?? "—";
    public string RequiresReboot => Info.RequiresReboot ? L.Get("Yes") : L.Get("No");
    public string Severity => Info.Severity;
    public string Description => Info.Description;

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(Category));
        OnPropertyChanged(nameof(RequiresReboot));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
