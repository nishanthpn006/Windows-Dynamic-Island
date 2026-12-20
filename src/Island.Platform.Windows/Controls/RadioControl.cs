using System.Runtime.InteropServices;
using Windows.Devices.Radios;

namespace Island.Platform.Windows.Controls;

public enum RadioResult { Done, Denied, Failed }

/// <summary>
/// The Wi-Fi and Bluetooth radios, through the same API Windows offers any app. Changes made elsewhere are
/// reported by the radios themselves, so nothing is polled.
/// </summary>
public sealed class RadioControl
{
    private IReadOnlyList<Radio> _radios = [];
    private int _watch;

    /// <summary>Raised on a background thread.</summary>
    public event Action? Changed;

    /// <summary>Null where there is no such radio, or Windows will not say.</summary>
    public bool? IsOn(RadioKind kind)
    {
        var found = _radios.Where(r => r.Kind == kind).ToList();
        return found.Count == 0 ? null : found.Any(r => r.State == RadioState.On);
    }

    public async Task StartAsync()
    {
        int watch = ++_watch;
        IReadOnlyList<Radio> radios = [];
        try
        {
            radios = await Radio.GetRadiosAsync();
        }
        catch (Exception e) when (e is UnauthorizedAccessException or COMException)
        {
        }
        if (watch != _watch) // stopped, or started again, meanwhile
            return;
        Unhook();
        _radios = radios;
        foreach (var radio in _radios)
            radio.StateChanged += OnStateChanged;
        Changed?.Invoke();
    }

    public void Stop()
    {
        _watch++;
        Unhook();
    }

    public async Task<RadioResult> SetAsync(RadioKind kind, bool on)
    {
        try
        {
            if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
                return RadioResult.Denied;
            var radios = (await Radio.GetRadiosAsync()).Where(r => r.Kind == kind).ToList();
            foreach (var radio in radios)
            {
                var answer = await radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
                if (answer != RadioAccessStatus.Allowed)
                    return RadioResult.Denied;
            }
            return radios.Count > 0 ? RadioResult.Done : RadioResult.Failed;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or COMException)
        {
            return RadioResult.Failed;
        }
    }

    private void Unhook()
    {
        foreach (var radio in _radios)
            radio.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged(Radio sender, object args) => Changed?.Invoke();
}
