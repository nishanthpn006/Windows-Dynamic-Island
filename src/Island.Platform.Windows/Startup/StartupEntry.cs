using System.Security;
using Microsoft.Win32;

namespace Island.Platform.Windows.Startup;

/// <summary>
/// Starting with Windows, through the current user's Run key: the entry Task Manager lists under Startup
/// apps. The key is the only record, so there is nothing to fall out of step with it.
/// </summary>
public static class StartupEntry
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "WindowsDynamicIsland";

    public static bool IsOn
    {
        get
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(Key);
                return run?.GetValue(Name) is string;
            }
            catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
            {
                return false;
            }
        }
    }

    /// <returns>False if Windows refused.</returns>
    public static bool Set(bool on)
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(Key);
            if (on)
                run.SetValue(Name, $"\"{Environment.ProcessPath}\"");
            else
                run.DeleteValue(Name, throwOnMissingValue: false);
            return true;
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
