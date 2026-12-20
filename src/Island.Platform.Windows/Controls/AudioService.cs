using System.Runtime.InteropServices;
using Island.Core.Controls;
using Microsoft.UI.Dispatching;

namespace Island.Platform.Windows.Controls;

/// <summary>
/// The default output's volume, through Core Audio. Listens only while live. Create and use on a UI
/// thread; <see cref="Changed"/> arrives there too.
/// </summary>
public sealed class AudioService : IDisposable
{
    private const int Render = 0, Multimedia = 1;
    private static readonly Guid VolumeInterface = typeof(IAudioEndpointVolume).GUID;

    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private readonly Callbacks _callbacks;
    private IMMDeviceEnumerator? _devices;
    private IAudioEndpointVolume? _endpoint;
    private bool _live;

    public AudioService() => _callbacks = new(this);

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
            _devices!.GetDefaultAudioEndpoint(Render, Multimedia, out var device);
            var id = VolumeInterface;
            device.Activate(ref id, 23 /* CLSCTX_ALL */, 0, out var volume);
            _endpoint = (IAudioEndpointVolume)volume;
            _endpoint.RegisterControlChangeNotify(_callbacks);
        }
        catch (COMException) // no output device
        {
            _endpoint = null;
        }
        Refresh();
    }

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
            if (flow == Render && role == Multimedia)
                owner.Later(owner.Attach);
        }

        public void OnDeviceStateChanged(string id, int state) { }
        public void OnDeviceAdded(string id) { }
        public void OnDeviceRemoved(string id) { }
        public void OnPropertyValueChanged(string id, PropertyKey key) { }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public int Id;
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out nint devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        void RegisterEndpointNotificationCallback(IMMNotificationClient client);
        void UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid id, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMNotificationClient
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
