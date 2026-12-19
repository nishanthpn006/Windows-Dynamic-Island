using Island.Core.Settings;
using Color = global::Windows.UI.Color;

namespace Island.App.Island;

internal static class IslandThemes
{
    public static Color Background(IslandTheme theme) => theme switch
    {
        IslandTheme.Graphite => Color.FromArgb(0xFF, 0x1C, 0x1C, 0x1E),
        _ => Color.FromArgb(0xFF, 0x00, 0x00, 0x00),
    };
}
