using System.Runtime.InteropServices;

namespace Island.Platform.Windows.Windowing;

/// <summary>
/// Gives one window its own taskbar identity, so the taskbar draws the window's icon. Under the
/// package's identity it draws the package logo on an accent-coloured square instead.
/// </summary>
public static class WindowAppId
{
    public static void Set(nint hwnd, string appId)
    {
        SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var store);
        var key = new PropertyKey { Format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; // System.AppUserModel.ID
        var value = new PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(appId) }; // VT_LPWSTR
        try
        {
            store.SetValue(in key, in value);
        }
        finally
        {
            Marshal.FreeCoTaskMem(value.Pointer);
            Marshal.ReleaseComObject(store);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public int Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public nint Pointer, Padding;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out PropVariant value);
        void SetValue(in PropertyKey key, in PropVariant value);
        void Commit();
    }

    [DllImport("shell32.dll", PreserveSig = false)]
    private static extern void SHGetPropertyStoreForWindow(nint hwnd, in Guid iid, out IPropertyStore store);
}
