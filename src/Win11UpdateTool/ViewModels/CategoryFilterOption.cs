using Win11UpdateTool.Localization;
using Win11UpdateTool.Models;

namespace Win11UpdateTool.ViewModels;

public sealed class CategoryFilterOption
{
    public CategoryFilter Filter { get; }

    public CategoryFilterOption(CategoryFilter filter) => Filter = filter;

    public string Name => L.Get(Filter.ToResourceKey());
}

public sealed class LanguageDisplayOption(string code, string nameKey)
{
    public string Code { get; } = code;
    public string DisplayName => L.Get(nameKey);
}
