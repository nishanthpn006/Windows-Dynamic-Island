// Publishes a real Windows media session with no sound.
//   Player <id> [artwork.png]
// Lines on stdin: play, pause, stop, track <n>, blank, quit. Requests from Windows go to stdout.
using System.Runtime.InteropServices;
using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;

[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
static extern int SetCurrentProcessExplicitAppUserModelID(string id);

string id = args.Length > 0 ? args[0] : "TestPlayer";
SetCurrentProcessExplicitAppUserModelID(id);

using var player = new MediaPlayer();
player.CommandManager.IsEnabled = false;
var controls = player.SystemMediaTransportControls;
controls.IsEnabled = controls.IsPlayEnabled = controls.IsPauseEnabled =
    controls.IsNextEnabled = controls.IsPreviousEnabled = true;
var art = args.Length > 1
    ? RandomAccessStreamReference.CreateFromFile(await StorageFile.GetFileFromPathAsync(args[1]))
    : null;

var length = TimeSpan.FromSeconds(200);
var position = TimeSpan.Zero;
int track = 1;

void Timeline() => controls.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties
{
    StartTime = TimeSpan.Zero, MinSeekTime = TimeSpan.Zero, Position = position,
    MaxSeekTime = length, EndTime = length,
});

void Show(bool blank = false)
{
    var display = controls.DisplayUpdater;
    display.ClearAll();
    display.Type = MediaPlaybackType.Music;
    if (!blank)
    {
        display.MusicProperties.Title = $"{id} track {track} with a deliberately long title that cannot possibly fit";
        display.MusicProperties.Artist = $"Artist {track}";
        display.MusicProperties.AlbumTitle = "Test album";
        display.Thumbnail = art;
    }
    display.Update();
    Timeline();
}

void Say(string text)
{
    Console.WriteLine(text);
    if (Environment.GetEnvironmentVariable("PLAYER_LOG") is { } file) File.AppendAllText(file, text + Environment.NewLine);
    Console.Out.Flush();
}

controls.ButtonPressed += (_, e) =>
{
    Say($"button {e.Button}");
    switch (e.Button)
    {
        case SystemMediaTransportControlsButton.Play: controls.PlaybackStatus = MediaPlaybackStatus.Playing; break;
        case SystemMediaTransportControlsButton.Pause: controls.PlaybackStatus = MediaPlaybackStatus.Paused; break;
        case SystemMediaTransportControlsButton.Next: track++; position = TimeSpan.Zero; Show(); break;
        case SystemMediaTransportControlsButton.Previous: track--; position = TimeSpan.Zero; Show(); break;
    }
};
controls.PlaybackPositionChangeRequested += (_, e) =>
{
    position = e.RequestedPlaybackPosition;
    Say($"seek {position.TotalSeconds:F0}");
    Timeline();
};

controls.PlaybackStatus = MediaPlaybackStatus.Playing;
Show();
Say("ready");

while (Console.ReadLine() is { } line && line != "quit")
{
    var parts = line.Split(' ');
    if (parts[0] == "play") controls.PlaybackStatus = MediaPlaybackStatus.Playing;
    else if (parts[0] == "pause") controls.PlaybackStatus = MediaPlaybackStatus.Paused;
    else if (parts[0] == "stop") controls.PlaybackStatus = MediaPlaybackStatus.Stopped;
    else if (parts[0] == "blank") { position = TimeSpan.FromSeconds(1); Show(blank: true); }
    else if (parts[0] == "track") { track = int.Parse(parts[1]); position = TimeSpan.Zero; Show(); }
}
