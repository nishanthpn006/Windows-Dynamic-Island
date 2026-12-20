using Island.Core.Settings;

namespace Island.Core.Clipboard;

/// <summary>Decides whether a copy may be remembered, and as what.</summary>
public static class ClipboardRules
{
    /// <summary>A lone web address, which the list shows as a link.</summary>
    public static bool IsLink(string? text)
    {
        var trimmed = text.AsSpan().Trim();
        if (trimmed.IsEmpty || trimmed.Length > 2048 || trimmed.IndexOfAny(" \t\r\n") >= 0)
            return false;
        if (trimmed.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            return trimmed.Length > 4;
        return Uri.TryCreate(trimmed.ToString(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public const int MaxTextLength = 100_000;
    public const int MaxImageBytes = 32 * 1024 * 1024;

    public static ClipboardKind? Accept(ClipboardCapture capture, IslandSettings settings)
    {
        // Set by password managers and others to ask history tools to look away.
        if (capture.CanInclude == 0 || capture.Formats.Any(f =>
                f is "ExcludeClipboardContentFromMonitorProcessing" or "Clipboard Viewer Ignore"))
            return null;
        if (capture.SourceApp is { } app && settings.ClipboardExcludedApps?.Any(e => Name(e) == Name(app)) == true)
            return null;

        if (settings.ClipboardText && !string.IsNullOrEmpty(capture.Text))
        {
            if (capture.Text.Length > MaxTextLength || (settings.ClipboardExcludeSensitive && LooksSensitive(capture.Text)))
                return null;
            return ClipboardKind.Text;
        }
        return settings.ClipboardImages && capture.Png is { Length: > 0 and <= MaxImageBytes }
            ? ClipboardKind.Image
            : null;
    }

    private static string Name(string program)
    {
        string name = program.Trim().ToLowerInvariant();
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name[..^4] : name;
    }

    /// <summary>A private key, or nothing but a valid card number. Deliberately narrow.</summary>
    private static bool LooksSensitive(string text)
    {
        if (text.Contains("-----BEGIN", StringComparison.Ordinal) && text.Contains("PRIVATE KEY", StringComparison.Ordinal))
            return true;

        var trimmed = text.AsSpan().Trim();
        if (trimmed.Length > 30)
            return false;
        int digits = 0, sum = 0;
        for (int i = trimmed.Length - 1; i >= 0; i--)
        {
            char c = trimmed[i];
            if (c is ' ' or '-')
                continue;
            if (!char.IsAsciiDigit(c))
                return false;
            int value = c - '0';
            if (digits++ % 2 == 1) // Luhn: double every second digit from the right
                value = value * 2 > 9 ? value * 2 - 9 : value * 2;
            sum += value;
        }
        return digits is >= 13 and <= 19 && sum % 10 == 0;
    }
}
