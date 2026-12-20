namespace Island.Core.Clipboard;

public enum ClipboardKind { Text, Image }

/// <summary>One remembered copy. Exactly one of <see cref="Text"/> and <see cref="Png"/> is set. Never logged.</summary>
public sealed record ClipboardEntry(
    Guid Id, ClipboardKind Kind, string? Text, byte[]? Png, DateTimeOffset CopiedAt, bool Pinned);

/// <summary>What another program just put on the clipboard.</summary>
/// <param name="Formats">Names of the formats offered.</param>
/// <param name="CanInclude">The "CanIncludeInClipboardHistory" flag, when the program set it.</param>
public sealed record ClipboardCapture(
    string? Text, byte[]? Png, IReadOnlyCollection<string> Formats, int? CanInclude, string? SourceApp = null);

/// <summary>The Windows clipboard. Events arrive on the UI thread.</summary>
public interface IClipboardSource : IDisposable
{
    event Action<ClipboardCapture>? Copied;

    /// <summary>Off means not listening at all.</summary>
    void SetEnabled(bool enabled);

    /// <summary>Puts an entry back. False if the clipboard stayed busy.</summary>
    Task<bool> SetAsync(ClipboardEntry entry);
}
