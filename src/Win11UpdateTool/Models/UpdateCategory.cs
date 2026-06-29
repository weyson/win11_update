using Win11UpdateTool.Localization;

namespace Win11UpdateTool.Models;

public enum UpdateCategory
{
    Security,
    Quality,
    Feature,
    Driver,
    Other
}

public static class UpdateCategoryExtensions
{
    public static string ToDisplayName(this UpdateCategory category) => L.Get(category switch
    {
        UpdateCategory.Security => "Cat_Security_Short",
        UpdateCategory.Quality => "Cat_Quality_Short",
        UpdateCategory.Feature => "Cat_Feature_Short",
        UpdateCategory.Driver => "Cat_Driver_Short",
        _ => "Cat_Other_Short"
    });
}
