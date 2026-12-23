using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Island.Core.Calls;

namespace Island.Platform.Windows.Calls;

/// <summary>
/// The call windows of Phone Link and WhatsApp, seen through UI Automation, the accessibility interface screen
/// readers use: whether one is open, who it shows, and pressing its own End button. Call from the thread pool.
/// </summary>
public static class CallScreens
{
    // Buttons as seen on real calls; WhatsApp's ringing ones have no id, so they are found by their English names.
    // shortcut: Phone Link's "EndButton", for its full window, is a guess, and its ringing window is not known.
    // Only windows whose title contains Title are read: WhatsApp's main window can take 20 seconds to answer.
    private static readonly (string App, string[] Processes, string Title, string[] EndButtons, string? Accept, string? Decline)[] Apps =
    [
        (CallTracker.PhoneLink, ["PhoneExperienceHost"], "Phone Link", ["MiniEndButton", "EndButton"], null, null),
        ("WhatsApp", ["WhatsApp.Root", "WhatsApp"], " call", ["NewEndCallButton"], "Accept call", "Decline call"),
    ];

    private const int AutomationId = 30011, InvokePatternId = 10000, Descendants = 4;
    private const int ControlType = 30003, Name = 30005, Text = 50020;
    private static IUIAutomation? _automation;

    public static CallScreen? Read()
    {
        if (Find() is not { } call)
            return null;
        string? caller = null;
        try
        {
            if (call.App != CallTracker.PhoneLink)
            {
                var name = ById(call.Root, "ConvoName") ?? ById(call.Root, "CallerTextBlock"); // full view, small view
                caller = (name?.GetCurrentPropertyValue(Name) as string)?.Trim();
            }
            else
            {
                // Phone Link's compact window lists the caller first, then "0:05 - Call on PC".
                var text = call.Root.FindFirst(Descendants, _automation!.CreatePropertyCondition(AutomationId, "MiniScrollViewer"))
                    ?.FindFirst(Descendants, _automation.CreatePropertyCondition(ControlType, Text));
                caller = (text?.GetCurrentPropertyValue(Name) as string)?.Trim();
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            // The name is a nicety: the call is still there.
        }
        return new(call.App, string.IsNullOrEmpty(caller) || Regex.IsMatch(caller, @"\d:\d\d") ? null : caller, call.Ringing);
    }

    /// <summary>
    /// Presses a button of <paramref name="app"/>'s call window and says how that went, for the log:
    /// <paramref name="accept"/> answers a ringing call, otherwise the call is ended or declined.
    /// </summary>
    public static string Press(string app, bool accept = false)
    {
        try
        {
            if (Find(app) is not { } call)
                return "no call window";
            if (call.Small)
            {
                // The small floating view has no End button; its Maximize brings back the view that does.
                if (!Invoke(call.End))
                    return "small view cannot be expanded";
                for (int tries = 0; tries < 15; tries++)
                {
                    Thread.Sleep(200);
                    if (Find(app) is { Small: false, Ringing: false } full)
                        return Invoke(full.End) ? "expanded and pressed" : "button cannot be pressed";
                }
                return "no End button after expanding";
            }
            var target = !accept ? call.End
                : call.Ringing ? Named(call.Root, Apps.First(a => a.App == app).Accept!)
                : null;
            return target is not null && Invoke(target) ? "pressed" : "button cannot be pressed";
        }
        catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            return $"failed: {e.GetType().Name} 0x{e.HResult:X8}";
        }
    }

    private static bool Invoke(IUIAutomationElement element)
    {
        if (element.GetCurrentPattern(InvokePatternId) is not IUIAutomationInvokePattern button)
            return false;
        button.Invoke();
        return true;
    }

    private static IUIAutomationElement? ById(IUIAutomationElement root, string id) =>
        root.FindFirst(Descendants, _automation!.CreatePropertyCondition(AutomationId, id));

    // WhatsApp writes "Decline call" with a non-breaking space.
    private static IUIAutomationElement? Named(IUIAutomationElement root, string name) =>
        root.FindFirst(Descendants, _automation!.CreatePropertyCondition(Name, name))
        ?? root.FindFirst(Descendants, _automation.CreatePropertyCondition(Name, name.Replace(' ', '\u00A0')));

    private static (string App, IUIAutomationElement Root, IUIAutomationElement End, bool Ringing, bool Small)? Find(string? only = null)
    {
        foreach (var (app, names, title, buttons, _, decline) in Apps)
        {
            if (only is not null && app != only)
                continue;
            var ids = new HashSet<uint>();
            foreach (var process in names.SelectMany(Process.GetProcessesByName))
                using (process)
                    ids.Add((uint)process.Id);
            if (ids.Count == 0)
                continue;

            for (nint window = 0; (window = FindWindowEx(0, window, null, null)) != 0;)
            {
                _ = GetWindowThreadProcessId(window, out uint owner);
                if (!ids.Contains(owner) || !IsWindowVisible(window) || !TitleOf(window).Contains(title, StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    _automation ??= (IUIAutomation)new CUIAutomation();
                    var root = _automation.ElementFromHandle(window);
                    foreach (string button in buttons)
                        if (root.FindFirst(Descendants, _automation.CreatePropertyCondition(AutomationId, button)) is { } found)
                            return (app, root, found, false, false);
                    if (decline is not null && Named(root, decline) is { } refuse)
                        return (app, root, refuse, true, false);
                    // A minimised WhatsApp call: a small view with the caller's name and no End button.
                    if (app == "WhatsApp" && ById(root, "CallerTextBlock") is not null && ById(root, "Maximize") is { } expand)
                        return (app, root, expand, false, true);
                }
                catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException)
                {
                    // A window that closed while being read.
                }
            }
        }
        return null;
    }

    private static string TitleOf(nint window)
    {
        var text = new char[256];
        return new string(text, 0, Math.Max(0, GetWindowText(window, text, text.Length)));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, [Out] char[] text, int length);

    [DllImport("user32.dll", EntryPoint = "FindWindowExW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string? className, string? title);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
    private class CUIAutomation;

    // The numbered members only hold their place in the COM vtable.
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation
    {
        void _0(); void _1(); void _2();
        IUIAutomationElement ElementFromHandle(nint window);
        void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12();
        void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object CreatePropertyCondition(int property, [MarshalAs(UnmanagedType.Struct)] object value);
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement
    {
        void _0(); void _1();
        IUIAutomationElement? FindFirst(int scope, [MarshalAs(UnmanagedType.IUnknown)] object condition);
        void _3(); void _4(); void _5(); void _6();
        [return: MarshalAs(UnmanagedType.Struct)]
        object? GetCurrentPropertyValue(int property);
        void _8(); void _9(); void _10(); void _11(); void _12();
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object? GetCurrentPattern(int pattern);
    }

    [ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationInvokePattern
    {
        void Invoke();
    }
}
