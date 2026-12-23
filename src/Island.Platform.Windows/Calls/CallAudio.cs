using System.Diagnostics;
using System.Runtime.InteropServices;
using Island.Core.Calls;
using Island.Platform.Windows.Controls;

namespace Island.Platform.Windows.Calls;

/// <summary>
/// Which calling apps have a sound stream running, through Core Audio's session list. Reads only; no
/// sound is captured. Call from a thread-pool thread.
/// </summary>
public static class CallAudio
{
    private const int Render = 0, Capture = 1, ActiveDevices = 1, ActiveSession = 1;

    public static IReadOnlyList<AudioUse> Read()
    {
        List<AudioUse> uses = [];
        try
        {
            var enumerator = (AudioService.IMMDeviceEnumerator)new AudioService.MMDeviceEnumerator();
            foreach (int flow in new[] { Capture, Render })
            {
                enumerator.EnumAudioEndpoints(flow, ActiveDevices, out var devices);
                devices.GetCount(out int count);
                for (int n = 0; n < count; n++)
                {
                    devices.Item(n, out var device);
                    foreach (int process in Running(device))
                    {
                        if (CallingProcess(process) is { } name)
                            uses.Add(new(name, flow == Capture));
                    }
                    Marshal.ReleaseComObject(device);
                }
                Marshal.ReleaseComObject(devices);
            }
            Marshal.ReleaseComObject(enumerator);
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
        }
        return uses;
    }

    private static List<int> Running(AudioService.IMMDevice device)
    {
        List<int> processes = [];
        try
        {
            var id = typeof(IAudioSessionManager2).GUID;
            device.Activate(ref id, 23 /* CLSCTX_ALL */, 0, out var instance);
            var manager = (IAudioSessionManager2)instance;
            manager.GetSessionEnumerator(out var sessions);
            sessions.GetCount(out int count);
            for (int n = 0; n < count; n++)
            {
                sessions.GetSession(n, out var session);
                session.GetState(out int state);
                if (state == ActiveSession && session.GetProcessId(out int process) >= 0 && process > 0)
                    processes.Add(process);
                Marshal.ReleaseComObject(session);
            }
            Marshal.ReleaseComObject(sessions);
            Marshal.ReleaseComObject(manager);
        }
        catch (COMException) // the device has gone
        {
        }
        return processes;
    }

    /// <summary>
    /// The calling app a process belongs to, or null. Apps built on a web view (WhatsApp, Teams) play
    /// their sound from a child process, so the parents are looked at too.
    /// </summary>
    private static string? CallingProcess(int id)
    {
        for (int step = 0; step < 5 && id > 0; step++)
        {
            try
            {
                using var process = Process.GetProcessById(id);
                if (CallTracker.IsCallingApp(process.ProcessName))
                    return process.ProcessName;
                id = ParentOf(id);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return null; // it has ended, or is not ours to look at
            }
        }
        return null;
    }

    private static int ParentOf(int id)
    {
        nint snapshot = CreateToolhelp32Snapshot(2 /* processes */, 0);
        if (snapshot == -1)
            return 0;
        try
        {
            var entry = new ProcessEntry { Size = Marshal.SizeOf<ProcessEntry>() };
            for (bool more = Process32First(snapshot, ref entry); more; more = Process32Next(snapshot, ref entry))
            {
                if (entry.Id == id)
                    return entry.Parent;
            }
            return 0;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public int Size, Usage, Id;
        public nint Heap;
        public int Module, Threads, Parent, Priority, Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
    }

    [DllImport("kernel32.dll")] private static extern nint CreateToolhelp32Snapshot(uint flags, int process);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")]
    private static extern bool Process32First(nint snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")]
    private static extern bool Process32Next(nint snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        void Unused1(); // GetAudioSessionControl
        void Unused2(); // GetSimpleAudioVolume
        void GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        void GetCount(out int count);
        void GetSession(int index, out IAudioSessionControl2 session);
    }

    // The order is the vtable's; the unused members must stay.
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        void GetState(out int state);
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        void Unused8();
        void Unused9();
        void Unused10();
        void Unused11();
        [PreserveSig] int GetProcessId(out int process);
    }
}
