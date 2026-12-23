using System.Runtime.InteropServices;
using Island.Core.Controls;
using Microsoft.UI.Dispatching;

namespace Island.Platform.Windows.Controls;

/// <summary>A device that can be made the default. <see cref="InUse"/> marks the one being followed.</summary>
public sealed record AudioDevice(string Id, string Name, bool InUse);

/// <summary>
/// The level of the default output, or of the default microphone for calls, through Core Audio. Listens
/// only while live. Create and use on a UI thread; <see cref="Changed"/> arrives there too.
/// </summary>
public sealed class AudioService : IDisposable
{
    private const int Render = 0, Capture = 1, Multimedia = 1, Communications = 2;
    private readonly int _flow, _role;
    private static readonly Guid VolumeInterface = typeof(IAudioEndpointVolume).GUID;

    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private readonly Callbacks _callbacks;
    private IMMDeviceEnumerator? _devices;
    private IAudioEndpointVolume? _endpoint;
    private bool _live;

    public AudioService(bool microphone = false)
    {
        (_flow, _role) = microphone ? (Capture, Communications) : (Render, Multimedia);
        _callbacks = new(this);
    }

    /// <summary>The device's name as Windows shows it, or null when there is none.</summary>
    public string? DeviceName { get; private set; }

    /// <summary>Null when there is no output device.</summary>
    public AudioState? Current { get; private set; }

    public event Action? Changed;

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        try
        {
            if (live)
            {
                _devices ??= (IMMDeviceEnumerator)new MMDeviceEnumerator();
                _devices.RegisterEndpointNotificationCallback(_callbacks);
                Attach();
            }
            else
            {
                _devices?.UnregisterEndpointNotificationCallback(_callbacks);
                Detach();
            }
        }
        catch (COMException)
        {
            Current = null;
        }
    }

    /// <summary>The devices that are plugged in and enabled.</summary>
    public IReadOnlyList<AudioDevice> Devices()
    {
        List<AudioDevice> devices = [];
        if (_devices is null)
            return devices;
        try
        {
            string? current = null;
            try
            {
                _devices.GetDefaultAudioEndpoint(_flow, _role, out var used);
                used.GetId(out current);
                Marshal.ReleaseComObject(used);
            }
            catch (COMException) // no default
            {
            }
            _devices.EnumAudioEndpoints(_flow, 1 /* active */, out var found);
            found.GetCount(out int count);
            for (int n = 0; n < count; n++)
            {
                found.Item(n, out var device);
                device.GetId(out string id);
                devices.Add(new(id, NameOf(device) ?? "Audio device", id == current));
                Marshal.ReleaseComObject(device);
            }
            Marshal.ReleaseComObject(found);
        }
        catch (COMException)
        {
        }
        return devices;
    }

    /// <summary>
    /// Makes a device the Windows default, for sound and for calls. Windows has no documented way to do
    /// this; it is the interface its own sound settings use, so it may stop working in a later Windows.
    /// </summary>
    /// <returns>False if Windows refused.</returns>
    public bool Use(string id)
    {
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                bool done = true;
                for (int role = 0; role <= Communications; role++)
                    done &= policy.SetDefaultEndpoint(id, role) >= 0;
                return done;
            }
            finally
            {
                Marshal.ReleaseComObject(policy);
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            return false;
        }
    }

    public void SetVolume(int percent) => Try(e => e.SetMasterVolumeLevelScalar(Percent.From(percent) / 100f, default));

    public void SetMuted(bool muted) => Try(e => e.SetMute(muted, default));

    private void Try(Action<IAudioEndpointVolume> change)
    {
        if (_endpoint is null)
            return;
        try
        {
            change(_endpoint);
        }
        catch (COMException)
        {
            Refresh(); // the device has gone
        }
    }

    private void Attach()
    {
        Detach();
        try
        {
            _devices!.GetDefaultAudioEndpoint(_flow, _role, out var device);
            DeviceName = NameOf(device);
            var id = VolumeInterface;
            device.Activate(ref id, 23 /* CLSCTX_ALL */, 0, out var volume);
            _endpoint = (IAudioEndpointVolume)volume;
            _endpoint.RegisterControlChangeNotify(_callbacks);
        }
        catch (COMException) // no such device
        {
            _endpoint = null;
            DeviceName = null;
        }
        Refresh();
    }

    private static string? NameOf(IMMDevice device)
    {
        try
        {
            device.OpenPropertyStore(0 /* read */, out var store);
            var key = new PropertyKey { Format = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 }; // friendly name
            store.GetValue(in key, out var value);
            try
            {
                return value.Type == 31 /* text */ ? Marshal.PtrToStringUni(value.Value) : null;
            }
            finally
            {
                PropVariantClear(ref value);
                Marshal.ReleaseComObject(store);
            }
        }
        catch (COMException)
        {
            return null;
        }
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    private void Detach()
    {
        if (_endpoint is null)
            return;
        try
        {
            _endpoint.UnregisterControlChangeNotify(_callbacks);
        }
        catch (COMException)
        {
        }
        Marshal.ReleaseComObject(_endpoint);
        _endpoint = null;
    }

    private void Refresh()
    {
        AudioState? state = null;
        try
        {
            if (_endpoint is not null)
            {
                _endpoint.GetMasterVolumeLevelScalar(out float level);
                _endpoint.GetMute(out bool muted);
                state = new(Percent.From(level * 100), muted);
            }
        }
        catch (COMException)
        {
        }
        Current = state;
        Changed?.Invoke();
    }

    // Callbacks arrive on Windows' own threads.
    private void Later(Action action) => _queue.TryEnqueue(() =>
    {
        if (_live)
            action();
    });

    public void Dispose()
    {
        SetLive(false);
        if (_devices is not null)
            Marshal.ReleaseComObject(_devices);
        _devices = null;
    }

    private sealed class Callbacks(AudioService owner) : IAudioEndpointVolumeCallback, IMMNotificationClient
    {
        public void OnNotify(nint data) => owner.Later(owner.Refresh);

        public void OnDefaultDeviceChanged(int flow, int role, string? id)
        {
            if (flow == owner._flow && role == owner._role)
                owner.Later(owner.Attach);
        }

        // The list of devices has changed; whoever shows it reads it again.
        public void OnDeviceStateChanged(string id, int state) => owner.Later(owner.Refresh);
        public void OnDeviceAdded(string id) => owner.Later(owner.Refresh);
        public void OnDeviceRemoved(string id) => owner.Later(owner.Refresh);
        public void OnPropertyValueChanged(string id, PropertyKey key) { }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumerator;

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey
    {
        public Guid Format;
        public int Id;
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        void RegisterEndpointNotificationCallback(IMMNotificationClient client);
        void UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        void Activate(ref Guid id, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(int access, out IPropertyStore properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        void GetCount(out int count);
        void Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClient;

    // Undocumented. The members before SetDefaultEndpoint only hold their places in the vtable.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        void Unused8();
        void Unused9();
        void Unused10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        void GetCount(out int count);
        void GetAt(int index, out PropertyKey key);
        void GetValue(in PropertyKey key, out PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropVariant
    {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public nint Value, Extra;
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolumeCallback
    {
        void OnNotify(nint data);
    }

    // The order is the vtable's; the unused members must stay.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        void UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        void GetChannelCount(out int count);
        void SetMasterVolumeLevel(float decibels, in Guid context);
        void SetMasterVolumeLevelScalar(float level, in Guid context);
        void GetMasterVolumeLevel(out float decibels);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(int channel, float decibels, in Guid context);
        void SetChannelVolumeLevelScalar(int channel, float level, in Guid context);
        void GetChannelVolumeLevel(int channel, out float decibels);
        void GetChannelVolumeLevelScalar(int channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, in Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
