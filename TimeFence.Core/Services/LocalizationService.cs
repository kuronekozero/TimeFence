using System.Text.Json;

namespace TimeFence.Core.Services;

public sealed record LanguageOption(string Code, string DisplayName, string LocalizationKey = "");

public sealed class LocalizationService
{
    public static readonly IReadOnlyList<LanguageOption> AvailableLanguages = new[]
    {
        new LanguageOption("en", "English", "language_option_english"),
        new LanguageOption("ru", "Русский (Russian)", "language_option_russian"),
        new LanguageOption("es", "Español (Spanish)", "language_option_spanish"),
        new LanguageOption("fr", "Français (French)", "language_option_french"),
        new LanguageOption("ge", "Deutsch (German)", "language_option_german"),
        new LanguageOption("pt", "Português (Portuguese)", "language_option_portuguese"),
        new LanguageOption("jp", "日本語 (Japanese)", "language_option_japanese"),
        new LanguageOption("zh-CN", "简体中文 (Simplified Chinese)", "language_option_chinese"),
        new LanguageOption("zh-TW", "繁體中文（台灣） (Traditional Chinese, Taiwan)", "language_option_chinese_traditional"),
        new LanguageOption("zh-HK", "繁體中文（香港） (Traditional Chinese, Hong Kong)", "language_option_chinese_hongkong")
    };

    private Dictionary<string, string> _fallbackStrings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _activeStrings = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _languagesDirectory;

    public string CurrentLanguage { get; private set; } = "en";
    public event EventHandler? LanguageChanged;

    public LocalizationService(string? languagesDirectory = null)
    {
        _languagesDirectory = languagesDirectory
            ?? Path.Combine(AppContext.BaseDirectory, "languages");

        LoadDictionary("en", isFallback: true);
        SetLanguage("en");
    }

    public static string NormalizeLanguageCode(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return "en";
        }

        var candidate = languageCode.Trim().Replace('_', '-');
        if (string.Equals(candidate, "ch", StringComparison.OrdinalIgnoreCase))
        {
            return "zh-CN";
        }

        foreach (var option in AvailableLanguages)
        {
            if (string.Equals(option.Code, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return option.Code;
            }
        }

        return "en";
    }

    public IReadOnlyList<string> GetLocalizedLanguageDisplayNames() =>
        AvailableLanguages.Select(GetLanguageDisplayName).ToList();

    public string GetLanguageDisplayName(LanguageOption option) =>
        string.IsNullOrWhiteSpace(option.LocalizationKey)
            ? option.DisplayName
            : GetClean(option.LocalizationKey, option.DisplayName);

    public void SetLanguage(string languageCode)
    {
        var normalized = NormalizeLanguageCode(languageCode);

        CurrentLanguage = normalized;
        if (string.Equals(normalized, "en", StringComparison.OrdinalIgnoreCase))
        {
            _activeStrings = new Dictionary<string, string>(_fallbackStrings, StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            LoadDictionary(normalized, isFallback: false);
        }

        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string Get(string key, string? defaultValue = null)
    {
        if (_activeStrings.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (_fallbackStrings.TryGetValue(key, out var fallback) && !string.IsNullOrEmpty(fallback))
        {
            return fallback;
        }

        return defaultValue ?? key;
    }

    public string GetClean(string key, string? englishDefault = null)
    {
        if (string.Equals(CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrEmpty(englishDefault) &&
            !string.Equals(englishDefault, key, StringComparison.OrdinalIgnoreCase))
        {
            return englishDefault;
        }

        string raw;
        if (_activeStrings.TryGetValue(key, out var activeVal) && !string.IsNullOrWhiteSpace(activeVal))
        {
            raw = activeVal;
        }
        else if (_fallbackStrings.TryGetValue(key, out var fallbackVal) && !string.IsNullOrWhiteSpace(fallbackVal))
        {
            raw = fallbackVal;
        }
        else
        {
            return englishDefault ?? key;
        }

        var cleaned = StripLeadingDecorations(raw);
        return string.IsNullOrWhiteSpace(cleaned) ? (englishDefault ?? raw.Trim()) : cleaned;
    }

    public string Format(string key, params (string Name, object? Value)[] parameters)
    {
        var text = Get(key);
        foreach (var (name, value) in parameters)
        {
            text = text.Replace($"{{{name}}}", value?.ToString() ?? string.Empty, StringComparison.Ordinal);
        }
        return text;
    }

    public string FormatClean(string key, string? englishDefault, params (string Name, object? Value)[] parameters)
    {
        var text = GetClean(key, englishDefault);
        foreach (var (name, value) in parameters)
        {
            text = text.Replace($"{{{name}}}", value?.ToString() ?? string.Empty, StringComparison.Ordinal);
        }
        return text;
    }

    private static string StripLeadingDecorations(string raw)
    {
        var trimmed = raw.Trim();
        var idx = 0;
        while (idx < trimmed.Length)
        {
            var rune = System.Text.Rune.GetRuneAt(trimmed, idx);
            var nextIdx = idx + rune.Utf16SequenceLength;
            var afterNextIdx = nextIdx;
            var hasVs16 = false;

            if (nextIdx < trimmed.Length)
            {
                var nextRune = System.Text.Rune.GetRuneAt(trimmed, nextIdx);
                if (nextRune.Value == 0xFE0F)
                {
                    hasVs16 = true;
                    afterNextIdx = nextIdx + nextRune.Utf16SequenceLength;
                }
            }

            var cat = System.Text.Rune.GetUnicodeCategory(rune);
            var isSymbolOrSpace =
                hasVs16 ||
                rune.Value == 0x2139 || // ℹ INFORMATION SOURCE (OtherLetter)
                (cat == System.Globalization.UnicodeCategory.OtherSymbol && rune.Value != 0x00A9) ||
                cat == System.Globalization.UnicodeCategory.ModifierSymbol ||
                cat == System.Globalization.UnicodeCategory.Format ||
                cat == System.Globalization.UnicodeCategory.NonSpacingMark ||
                cat == System.Globalization.UnicodeCategory.SpaceSeparator ||
                rune.Value == 0xFE0F ||
                rune.Value == 0x200D;

            if (!isSymbolOrSpace)
            {
                break;
            }

            idx = afterNextIdx;
        }

        return idx < trimmed.Length ? trimmed[idx..].Trim() : trimmed;
    }

    private void LoadDictionary(string code, bool isFallback)
    {
        var path = ResolveDictionaryPath(code);
        if (path is null || !File.Exists(path))
        {
            if (!isFallback)
            {
                _activeStrings = new Dictionary<string, string>(_fallbackStrings, StringComparer.OrdinalIgnoreCase);
            }
            return;
        }

        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                ?? new Dictionary<string, string>();
            var dict = new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase);

            if (isFallback)
            {
                _fallbackStrings = dict;
            }
            else
            {
                _activeStrings = dict;
            }
        }
        catch
        {
            if (!isFallback)
            {
                _activeStrings = new Dictionary<string, string>(_fallbackStrings, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    private string? ResolveDictionaryPath(string code)
    {
        var exactPath = Path.Combine(_languagesDirectory, $"{code}.json");
        if (File.Exists(exactPath))
        {
            return exactPath;
        }

        if (!Directory.Exists(_languagesDirectory))
        {
            return null;
        }

        var targetFileName = $"{code}.json";
        foreach (var file in Directory.EnumerateFiles(_languagesDirectory, "*.json"))
        {
            if (string.Equals(Path.GetFileName(file), targetFileName, StringComparison.OrdinalIgnoreCase))
            {
                return file;
            }
        }

        if (string.Equals(code, "zh-CN", StringComparison.OrdinalIgnoreCase))
        {
            var legacyPath = Path.Combine(_languagesDirectory, "ch.json");
            if (File.Exists(legacyPath))
            {
                return legacyPath;
            }
        }

        return null;
    }
}
