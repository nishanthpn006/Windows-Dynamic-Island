using Island.Platform.Windows.Windowing;

namespace Island.Platform.Windows.Input;

/// <summary>Windows' "Animation effects" accessibility setting.</summary>
public static class MotionPreference
{
    /// <summary>Read on demand, so a change applies to the next transition without any watching.</summary>
    public static bool AnimationsEnabled =>
        !Native.SystemParametersInfo(Native.SPI_GETCLIENTAREAANIMATION, 0, out int enabled, 0) || enabled != 0;
}
