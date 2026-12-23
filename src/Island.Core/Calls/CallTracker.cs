using System.Globalization;
using Island.Core.Notifications;

namespace Island.Core.Calls;

/// <summary>A program that has a sound stream running: on the microphone, or else on the speakers.</summary>
public sealed record AudioUse(string Process, bool Microphone);

/// <summary>An app's open call window, and the name or number it shows.</summary>
public sealed record CallScreen(string App, string? Caller, bool Ringing = false);

/// <summary>The call in progress. <see cref="Caller"/> is null when nothing told who it is.</summary>
public sealed record ActiveCall(string App, string? Caller, DateTimeOffset Started, bool CanEnd = false, bool Ringing = false);

/// <summary>
/// Windows does not tell one app about another's calls. A calling app that is using the microphone and the
/// speakers at once is taken to be in one; a voice note or a ringtone uses only one of them. An open call window
/// tells of one by itself, which Phone Link needs: its call audio is not its own.
/// </summary>
public sealed class CallTracker(TimeProvider? time = null)
{
    public static readonly TimeSpan Confirm = TimeSpan.FromSeconds(2), Grace = TimeSpan.FromSeconds(3),
        RingTime = TimeSpan.FromSeconds(90);

    private static readonly Dictionary<string, string> Apps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WhatsApp"] = "WhatsApp",
        ["WhatsApp.Root"] = "WhatsApp",
        ["ms-teams"] = "Teams",
        ["Teams"] = "Teams",
        ["Discord"] = "Discord",
        ["Telegram"] = "Telegram",
        ["Zoom"] = "Zoom",
        ["PhoneExperienceHost"] = PhoneLink,
    };

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private (string App, DateTimeOffset Since)? _starting;
    private (string App, string Caller, DateTimeOffset At)? _ring;
    private DateTimeOffset _heard;

    public ActiveCall? Current { get; private set; }

    public static bool IsCallingApp(string process) => Apps.ContainsKey(process);

    public static string Duration(TimeSpan length) =>
        length.ToString(length < TimeSpan.FromHours(1) ? @"mm\:ss" : @"h\:mm\:ss", CultureInfo.InvariantCulture);

    /// <summary>Up to two letters for the avatar; empty when the name has none.</summary>
    public static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(word => char.IsLetter(word[0])).Take(2).Select(word => char.ToUpperInvariant(word[0])));

    /// <summary>Remembers who an incoming-call notification named. English notifications only.</summary>
    public void Announce(NotificationItem item)
    {
        if (item.Body.Contains("incoming", StringComparison.OrdinalIgnoreCase)
            && item.Body.Contains("call", StringComparison.OrdinalIgnoreCase))
            _ring = (item.AppName, item.Title, _time.GetUtcNow());
    }

    public const string PhoneLink = "Phone Link";

    /// <summary>Takes what is running now. True when a call began or ended.</summary>
    public bool Observe(IEnumerable<AudioUse> uses, CallScreen? screen = null)
    {
        var now = _time.GetUtcNow();
        var talking = uses.Where(u => Apps.ContainsKey(u.Process))
            .GroupBy(u => Apps[u.Process])
            .Where(g => g.Any(u => u.Microphone) && g.Any(u => !u.Microphone))
            .Select(g => g.Key)
            .ToList();
        if (screen is not null)
            talking.Insert(0, screen.App);

        if (Current is { } call)
        {
            if (talking.Contains(call.App))
            {
                _heard = now;
                if (screen?.App == call.App)
                    Current = call with
                    {
                        Caller = screen.Caller ?? call.Caller,
                        CanEnd = true,
                        Ringing = screen.Ringing,
                        Started = call.Ringing && !screen.Ringing ? now : call.Started,
                    };
                return Current != call;
            }
            else if (now - _heard >= Grace)
            {
                (Current, _starting, _ring) = (null, null, null);
                return true;
            }
            return false;
        }

        if (talking.Count == 0)
        {
            _starting = null;
            return false;
        }
        if (_starting?.App != talking[0])
            _starting = (talking[0], now);
        var (app, since) = _starting!.Value;
        if (now - since < Confirm && screen?.App != app) // a call window needs no confirming
            return false;

        var shown = screen?.App == app ? screen : null;
        string? caller = shown?.Caller is { } named ? named
            : _ring is { } ring && ring.App.Contains(app, StringComparison.OrdinalIgnoreCase)
            && since - ring.At <= RingTime ? ring.Caller : null;
        (Current, _heard) = (new(app, caller, since, shown is not null, shown?.Ringing == true), now);
        return true;
    }
}
