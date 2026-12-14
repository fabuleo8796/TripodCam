using System;
using System.IO;
using UnityEngine;

namespace TripodCam;

/// For other mods (FlippyOS's Camera and Photos apps). They find this class by name at runtime, so neither mod
/// needs the other to load. Call from the game's main thread.
public static class Api
{
    public const int Version = 1;

    static TripodDriver D => TripodDriver.Instance;

    /// In a level, with a player: the tripod can be placed and can film.
    public static bool InLevel => EHS.PlayerRef.LocalPlayer != null && TripodDriver.FindManager()?.cam != null;

    public static bool Planted => D != null && D.Planted;
    public static bool Recording => D != null && D.Recorder.Active;
    public static double RecordingSeconds => D != null ? D.Recorder.Seconds : 0;

    /// The tripod's live picture while this keeps being called every frame (16:9 at the video size), or null when
    /// there's no planted tripod in a level.
    public static RenderTexture LiveView()
    {
        if (D == null || !D.Planted) return null;
        var manager = TripodDriver.FindManager();
        if (manager == null || manager.cam == null) return null;
        return D.Recorder.LiveView(manager);
    }

    /// Takes a photo from the tripod (needs LiveView called this frame, or a recording). PhotoCount goes up once it's saved.
    public static bool TakePhoto() => D != null && D.Planted && D.Recorder.TakePhoto();

    public static void ToggleRecording() => D?.ToggleRecording();

    /// Starts placing the tripod, like pressing the tripod key (call once the phone is closed).
    public static void StartPlacing() => D?.StartPlacing();

    public static int PhotoCount => Stills.PhotoCount;
    public static string LastPhoto => Stills.LastPhoto;
    public static string LastVideo => D?.Recorder.LastVideo;
    public static string PhotoFolder => Stills.PhotoFolder;
    public static string VideoFolder => Plugin.VideoFolder;

    /// The thumbnail of a video recorded by Tripod Cam (its first frame), or null.
    public static string ThumbnailFor(string video)
    {
        var t = Stills.ThumbFor(video);
        return File.Exists(t) ? t : null;
    }
}
