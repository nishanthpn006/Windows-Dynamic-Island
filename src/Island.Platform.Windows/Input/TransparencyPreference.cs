namespace Island.Platform.Windows.Input;

/// <summary>Windows' "Transparency effects" setting.</summary>
public static class TransparencyPreference
{
    /// <summary>Read on demand, like <see cref="MotionPreference"/>.</summary>
    public static bool Enabled => new global::Windows.UI.ViewManagement.UISettings().AdvancedEffectsEnabled;
}
