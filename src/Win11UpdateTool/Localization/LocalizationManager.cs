using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows;

namespace Win11UpdateTool.Localization;

public static class LocalizationManager
{
    public static event EventHandler? LanguageChanged;

    public static IReadOnlyList<LanguageOption> SupportedLanguages { get; } =
    [
        new("zh-CN", "Lang_zhCN"),
        new("zh-TW", "Lang_zhTW"),
        new("en", "Lang_en"),
        new("ja", "Lang_ja"),
        new("ko", "Lang_ko"),
        new("fr", "Lang_fr"),
        new("ru", "Lang_ru"),
        new("pt-BR", "Lang_pt")
    ];

    private static readonly Dictionary<string, Dictionary<string, string>> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static string _current = "zh-CN";

    public static string CurrentLanguage => _current;

    public static void Initialize(string? languageCode)
    {
        var code = NormalizeLanguageCode(languageCode);
        _current = code;
        EnsureLoaded(code);
        EnsureLoaded(FallbackLanguage);
    }

    public static bool SetLanguage(string? languageCode)
    {
        var code = NormalizeLanguageCode(languageCode);
        if (string.Equals(_current, code, StringComparison.OrdinalIgnoreCase))
            return false;

        _current = code;
        EnsureLoaded(code);
        LanguageChanged?.Invoke(null, EventArgs.Empty);
        return true;
    }

    public static string Get(string key) => Get(key, _current);

    public static string Get(string key, string languageCode)
    {
        EnsureLoaded(languageCode);
        if (Cache.TryGetValue(languageCode, out var dict) && dict.TryGetValue(key, out var value))
            return value;

        if (!string.Equals(languageCode, FallbackLanguage, StringComparison.OrdinalIgnoreCase))
        {
            EnsureLoaded(FallbackLanguage);
            if (Cache.TryGetValue(FallbackLanguage, out dict) && dict.TryGetValue(key, out value))
                return value;
        }

        return key;
    }

    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    public static string GetLanguageDisplayName(string languageCode) =>
        Get(SupportedLanguages.FirstOrDefault(l => l.Code.Equals(languageCode, StringComparison.OrdinalIgnoreCase))?.NameKey ?? "Lang_en", languageCode);

    private const string FallbackLanguage = "en";

    private static string NormalizeLanguageCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return "zh-CN";

        var normalized = code.Trim();
        if (SupportedLanguages.Any(l => l.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
            return SupportedLanguages.First(l => l.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase)).Code;

        return normalized switch
        {
            "zh-Hans" or "zh" => "zh-CN",
            "zh-Hant" => "zh-TW",
            "pt" or "pt-PT" => "pt-BR",
            _ => FallbackLanguage
        };
    }

    private static void EnsureLoaded(string languageCode)
    {
        if (Cache.ContainsKey(languageCode))
            return;

        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"Win11UpdateTool.Resources.Localization.{languageCode}.json";
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            Cache[languageCode] = new Dictionary<string, string>(StringComparer.Ordinal);
            return;
        }

        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                   ?? new Dictionary<string, string>(StringComparer.Ordinal);
        Cache[languageCode] = new Dictionary<string, string>(dict, StringComparer.Ordinal);
    }

    public static void ReloadOpenWindows()
    {
        foreach (Window window in Application.Current.Windows)
        {
            if (window is ILocalizable localizable)
                localizable.ApplyLocalization();
        }
    }
}

public sealed record LanguageOption(string Code, string NameKey);

public interface ILocalizable
{
    void ApplyLocalization();
}

public static class L
{
    public static string Get(string key) => LocalizationManager.Get(key);
    public static string Format(string key, params object[] args) => LocalizationManager.Format(key, args);
}
