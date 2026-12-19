namespace Island.Core.Diagnostics;

/// <summary>Appends lines to island.log, keeping a few size-limited files. Never throws on I/O errors.</summary>
public sealed class RollingFileLog(string directory, long maxBytes = 1024 * 1024, int maxFiles = 3)
{
    private readonly object _gate = new();

    public void Write(string line)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var current = new FileInfo(PathFor(0));
                if (current.Exists && current.Length + line.Length + Environment.NewLine.Length > maxBytes)
                    Roll();
                File.AppendAllText(PathFor(0), line + Environment.NewLine);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Losing a diagnostic line must never take the app down.
            }
        }
    }

    private string PathFor(int index) =>
        Path.Combine(directory, index == 0 ? "island.log" : $"island.{index}.log");

    private void Roll()
    {
        for (int i = maxFiles - 1; i > 0; i--)
        {
            if (File.Exists(PathFor(i - 1)))
                File.Move(PathFor(i - 1), PathFor(i), overwrite: true);
        }
    }
}
