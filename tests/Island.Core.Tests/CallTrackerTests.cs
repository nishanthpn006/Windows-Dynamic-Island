using Island.Core.Calls;
using Island.Core.Notifications;
using Xunit;

namespace Island.Core.Tests;

public sealed class CallTrackerTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly AudioUse[] Talking = [new("WhatsApp.Root", true), new("WhatsApp.Root", false)];
    private readonly Clock _clock = new();
    private readonly CallTracker _tracker;

    public CallTrackerTests() => _tracker = new(_clock);

    private bool After(double seconds, params AudioUse[] uses)
    {
        _clock.Now += TimeSpan.FromSeconds(seconds);
        return _tracker.Observe(uses);
    }

    private static NotificationItem Toast(string title, string body) => new(1, "WhatsApp", title, body);

    [Fact]
    public void A_call_needs_microphone_and_speaker_for_a_moment()
    {
        var start = _clock.Now;
        Assert.False(After(0, Talking));
        Assert.Null(_tracker.Current);
        Assert.True(After(2, Talking));
        Assert.Equal("WhatsApp", _tracker.Current!.App);
        Assert.Equal(start, _tracker.Current.Started); // timed from when the sound began
    }

    [Theory]
    [InlineData("WhatsApp.Root", true)] // recording a voice note
    [InlineData("WhatsApp.Root", false)] // ringing, or playing something
    public void One_direction_alone_is_not_a_call(string process, bool microphone)
    {
        After(0, new AudioUse(process, microphone));
        After(10, new AudioUse(process, microphone));
        Assert.Null(_tracker.Current);
    }

    [Fact]
    public void Other_programs_are_ignored()
    {
        AudioUse[] recorder = [new("audacity", true), new("audacity", false)];
        After(0, recorder);
        After(10, recorder);
        Assert.Null(_tracker.Current);
    }

    [Fact]
    public void A_short_gap_keeps_the_call_and_a_long_one_ends_it()
    {
        After(0, Talking);
        After(2, Talking);
        Assert.False(After(1));
        Assert.False(After(1, Talking));
        Assert.False(After(2));
        Assert.True(After(1));
        Assert.Null(_tracker.Current);
    }

    [Fact]
    public void The_caller_comes_from_the_incoming_call_notification()
    {
        _tracker.Announce(Toast("Asha", "Incoming voice call"));
        After(5, Talking);
        After(2, Talking);
        Assert.Equal("Asha", _tracker.Current!.Caller);
    }

    [Theory]
    [InlineData("call me later", 5)] // an ordinary message
    [InlineData("Incoming video call", 200)] // too long ago to be this call
    public void Otherwise_no_caller_is_guessed(string body, int secondsBefore)
    {
        _tracker.Announce(Toast("Asha", body));
        After(secondsBefore, Talking);
        After(2, Talking);
        Assert.Null(_tracker.Current!.Caller);
    }

    [Fact]
    public void A_Phone_Link_call_window_is_a_call_at_once_and_its_closing_ends_it()
    {
        Assert.True(_tracker.Observe([], new CallScreen("Phone Link", null)));
        Assert.Equal("Phone Link", _tracker.Current!.App);
        _clock.Now += CallTracker.Grace;
        Assert.True(_tracker.Observe([]));
        Assert.Null(_tracker.Current);
    }

    [Fact]
    public void The_caller_is_what_the_Phone_Link_window_shows_even_when_it_shows_it_late()
    {
        _tracker.Observe([], new CallScreen("Phone Link", null));
        Assert.True(_tracker.Observe([], new CallScreen("Phone Link", "Asha")));
        Assert.Equal("Asha", _tracker.Current!.Caller);
        Assert.False(_tracker.Observe([], new CallScreen("Phone Link", null)));
        Assert.Equal("Asha", _tracker.Current!.Caller);
    }

    [Fact]
    public void A_call_window_opening_during_a_call_makes_it_one_that_can_be_ended()
    {
        After(0, Talking);
        After(2, Talking);
        Assert.False(_tracker.Current!.CanEnd);
        var started = _tracker.Current.Started;
        Assert.True(_tracker.Observe(Talking, new CallScreen("WhatsApp", null)));
        Assert.True(_tracker.Current!.CanEnd);
        Assert.Equal(started, _tracker.Current.Started);
    }

    [Fact]
    public void A_ringing_call_shows_at_once_and_its_clock_starts_when_answered()
    {
        Assert.True(_tracker.Observe([], new CallScreen("WhatsApp", null, Ringing: true)));
        Assert.True(_tracker.Current!.Ringing);
        _clock.Now += TimeSpan.FromSeconds(10);
        Assert.True(_tracker.Observe([], new CallScreen("WhatsApp", null)));
        Assert.False(_tracker.Current!.Ringing);
        Assert.Equal(_clock.Now, _tracker.Current.Started);
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(65.9, "01:05")]
    [InlineData(3661, "1:01:01")]
    public void Duration_reads_as_a_clock(double seconds, string text) =>
        Assert.Equal(text, CallTracker.Duration(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData("Varshu ty \U0001F618\U0001F618", "VT")]
    [InlineData("asha", "A")]
    [InlineData("+91 98765", "")]
    public void The_avatar_shows_initials(string name, string initials) => Assert.Equal(initials, CallTracker.Initials(name));
}
