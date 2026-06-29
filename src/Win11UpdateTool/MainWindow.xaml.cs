using System.Windows;
using Win11UpdateTool.Localization;
using Win11UpdateTool.ViewModels;

namespace Win11UpdateTool;

public partial class MainWindow : Window, ILocalizable
{
    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainViewModel();
        DataContext = vm;
        Loaded += OnLoadedAsync;
    }

    private async void OnLoadedAsync(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoadedAsync;
        if (DataContext is MainViewModel vm)
            await vm.InitializeAsync();
    }

    public void ApplyLocalization()
    {
        if (DataContext is MainViewModel vm)
        {
            Title = vm.Ui.AppTitle;
        }
    }
}
