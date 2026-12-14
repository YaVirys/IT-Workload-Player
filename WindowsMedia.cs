using Windows.Media.Control;
using Windows.Storage.Streams;

namespace ITWorkload.MediaAgent;

public sealed class WindowsMedia
{
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? current;
    private string fingerprint = "";
    private string id = Guid.NewGuid().ToString();
    private string? artwork;
    private DateTimeOffset artworkRead;

    public async Task<MediaSnapshot?> Read()
    {
        manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var session = manager.GetCurrentSession();
        if (session is null)
        {
            current = null;
            fingerprint = "";
            artwork = null;
            return null;
        }
        var properties = await session.TryGetMediaPropertiesAsync();
        var info = session.GetPlaybackInfo();
        var timeline = session.GetTimelineProperties();
        var identity = string.Join("\n", session.SourceAppUserModelId, properties.Title, properties.Artist, properties.AlbumTitle, properties.TrackNumber);
        if (!Equals(current, session) || fingerprint != identity)
        {
            current = session;
            fingerprint = identity;
            id = Guid.NewGuid().ToString();
            artworkRead = DateTimeOffset.MinValue;
        }
        // Covers may arrive after title/artist, so retry periodically. Never fetch network URLs.
        if (DateTimeOffset.UtcNow - artworkRead > TimeSpan.FromSeconds(15))
        {
            artwork = await ReadArtwork(properties.Thumbnail);
            artworkRead = DateTimeOffset.UtcNow;
        }
        var playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var duration = Math.Max(0, (timeline.EndTime - timeline.StartTime).TotalSeconds);
        var rate = info.PlaybackRate ?? 1;
        if (!double.IsFinite(rate) || rate < 0 || rate > 16) rate = 1;
        var elapsed = playing ? Math.Max(0, (DateTimeOffset.UtcNow - timeline.LastUpdatedTime).TotalSeconds) * rate : 0;
        var position = Math.Clamp((timeline.Position - timeline.StartTime).TotalSeconds + elapsed, 0, duration);
        var controls = info.Controls;
        return new MediaSnapshot(id, session.SourceAppUserModelId, properties.Title, properties.Artist, artwork,
            playing, position, duration, rate,
            new MediaControls(controls.IsPreviousEnabled, controls.IsPlayPauseToggleEnabled || (playing ? controls.IsPauseEnabled : controls.IsPlayEnabled), controls.IsNextEnabled));
    }

    public async Task<bool> Command(MediaCommand command)
    {
        var snapshot = await Read();
        if (!CommandPolicy.Allowed(command, snapshot) || current is null) return false;
        // Recheck the OS-selected session immediately before dispatch.
        if (!Equals(manager!.GetCurrentSession(), current)) return false;
        return command.Action switch
        {
            "previous" => await current.TrySkipPreviousAsync(),
            "toggle" => current.GetPlaybackInfo().Controls.IsPlayPauseToggleEnabled ? await current.TryTogglePlayPauseAsync()
                : snapshot!.Playing ? await current.TryPauseAsync() : await current.TryPlayAsync(),
            "next" => await current.TrySkipNextAsync(),
            _ => false
        };
    }

    private static async Task<string?> ReadArtwork(IRandomAccessStreamReference? reference)
    {
        if (reference is null) return null;
        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size is 0 or > 524288) return null;
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            var length = (uint)stream.Size;
            if (await reader.LoadAsync(length) != length) return null;
            var bytes = new byte[length];
            reader.ReadBytes(bytes);
            // Only raster formats. Do not trust a source-supplied MIME type.
            var type = bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "png"
                : bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) ? "jpeg"
                : bytes.AsSpan().StartsWith("GIF8"u8) ? "gif"
                : bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) ? "webp" : null;
            return type is null ? null : "data:image/" + type + ";base64," + Convert.ToBase64String(bytes);
        }
        catch { return null; } // A missing/unreadable cover must not hide transport controls.
    }
}

