namespace Island.Platform.Windows.Windowing;

/// <summary>Held for the life of the first copy of the app in this Windows session.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <summary>Returns null if another copy is already running.</summary>
    public static SingleInstance? TryAcquire(string name)
    {
        var mutex = new Mutex(initiallyOwned: false, $@"Local\{name}", out bool createdNew);
        if (createdNew)
            return new SingleInstance(mutex);

        mutex.Dispose();
        return null;
    }

    // Closing the last handle destroys the named object, so no release is needed.
    public void Dispose() => _mutex.Dispose();
}
