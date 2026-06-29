using System.ComponentModel;
using System.Runtime.CompilerServices;
using Win11UpdateTool.Localization;

namespace Win11UpdateTool.ViewModels;

public sealed class UiStrings : INotifyPropertyChanged
{
    public UiStrings()
    {
        LocalizationManager.LanguageChanged += (_, _) => Refresh();
    }

    public string AppTitle => L.Get("AppTitle");
    public string BtnCheckUpdates => L.Get("Btn_CheckUpdates");
    public string BtnInstallSelected => L.Get("Btn_InstallSelected");
    public string BtnSelectAll => L.Get("Btn_SelectAll");
    public string BtnDeselectAll => L.Get("Btn_DeselectAll");
    public string BtnSelectByCategory => L.Get("Btn_SelectByCategory");
    public string BtnSettings => L.Get("Btn_Settings");
    public string BtnHistory => L.Get("Btn_History");
    public string BtnExportLog => L.Get("Btn_ExportLog");
    public string LblCategoryFilter => L.Get("Lbl_CategoryFilter");
    public string BtnRestartAdmin => L.Get("Btn_RestartAdmin");
    public string BtnStartWuService => L.Get("Btn_StartWuService");
    public string ColSelect => L.Get("Col_Select");
    public string ColTitle => L.Get("Col_Title");
    public string ColCategory => L.Get("Col_Category");
    public string ColKb => L.Get("Col_Kb");
    public string ColSize => L.Get("Col_Size");
    public string ColSeverity => L.Get("Col_Severity");
    public string ColReleaseDate => L.Get("Col_ReleaseDate");
    public string ColReboot => L.Get("Col_Reboot");

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
