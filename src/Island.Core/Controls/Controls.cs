namespace Island.Core.Controls;

/// <summary>Volume and mute of the default output.</summary>
public sealed record AudioState(int Volume, bool Muted);

public static class Percent
{
    public static int From(double value) => double.IsNaN(value) ? 0 : (int)Math.Round(Math.Clamp(value, 0, 100));
}

/// <summary>One send at a time; of the values asked for meanwhile only the last is sent.</summary>
public sealed class LatestSender(Func<int, Task> send)
{
    private int? _wanted;

    public async Task Send(int value)
    {
        bool busy = _wanted is not null;
        _wanted = value;
        if (busy)
            return;

        try
        {
            int sent;
            do
            {
                sent = _wanted.Value;
                await send(sent);
            }
            while (_wanted != sent);
        }
        finally
        {
            _wanted = null;
        }
    }
}
