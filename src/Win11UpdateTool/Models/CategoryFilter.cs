namespace Win11UpdateTool.Models;

public enum CategoryFilter
{
    All,
    Security,
    Quality,
    Feature,
    Driver,
    Other
}

public static class CategoryFilterExtensions
{
    public static string ToResourceKey(this CategoryFilter filter) => filter switch
    {
        CategoryFilter.Security => "Cat_Security",
        CategoryFilter.Quality => "Cat_Quality",
        CategoryFilter.Feature => "Cat_Feature",
        CategoryFilter.Driver => "Cat_Driver",
        CategoryFilter.Other => "Cat_Other",
        _ => "Cat_All"
    };

    public static UpdateCategory? ToUpdateCategory(this CategoryFilter filter) => filter switch
    {
        CategoryFilter.Security => UpdateCategory.Security,
        CategoryFilter.Quality => UpdateCategory.Quality,
        CategoryFilter.Feature => UpdateCategory.Feature,
        CategoryFilter.Driver => UpdateCategory.Driver,
        CategoryFilter.Other => UpdateCategory.Other,
        _ => null
    };
}
