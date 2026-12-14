using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

namespace TripodCam;

/// Still pictures from the tripod: photos (full size, for FlippyOS's Camera app) and a small thumbnail of each video
/// (for FlippyOS's Photos app). Pixels arrive from the GPU readback as BGRA, bottom row first; they're written as PNG
/// on a background thread (a tiny PNG writer: no image library in this game).
internal static class Stills
{
    public static string PhotoFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Flipping is Hard");
    public static string ThumbFolder => Path.Combine(Plugin.ConfigFolder, "thumbs");

    /// Where a video's thumbnail goes: thumbs\<video file name>.png
    public static string ThumbFor(string video) => Path.Combine(ThumbFolder, Path.GetFileName(video) + ".png");

    static int photoCount;
    static string lastPhoto;
    public static int PhotoCount => Volatile.Read(ref photoCount);
    public static string LastPhoto => Volatile.Read(ref lastPhoto);
    static volatile string toast;

    /// Main thread: shows "Photo saved" once the background save is done.
    public static void Tick()
    {
        var t = toast;
        if (t == null) return;
        toast = null;
        Overlay.Toast(t);
    }

    /// Saves BGRA pixels (bottom row first) as a PNG, shrunk to at most maxWidth wide (0 = full size).
    public static void Save(byte[] bgra, int width, int height, string path, int maxWidth, bool isPhoto)
    {
        Task.Run(() =>
        {
            try
            {
                int step = maxWidth > 0 && width > maxWidth ? (int)Math.Ceiling(width / (double)maxWidth) : 1;
                int w = width / step, h = height / step;
                var rgb = new byte[h * (w * 3 + 1)];
                for (int y = 0; y < h; y++)
                {
                    int row = y * (w * 3 + 1);
                    rgb[row] = 0; // PNG filter: none
                    int srcRow = (height - 1 - y * step) * width; // bottom row first -> top row first
                    for (int x = 0; x < w; x++)
                    {
                        int s = (srcRow + x * step) * 4, d = row + 1 + x * 3;
                        rgb[d] = bgra[s + 2]; rgb[d + 1] = bgra[s + 1]; rgb[d + 2] = bgra[s];
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + ".part";
                File.WriteAllBytes(tmp, Png(w, h, rgb));
                File.Move(tmp, path, true);
                if (isPhoto)
                {
                    Volatile.Write(ref lastPhoto, path);
                    Interlocked.Increment(ref photoCount);
                    toast = "Photo saved to Pictures\\Flipping is Hard";
                    Plugin.Logger.LogInfo($"Photo saved: {path} ({w}x{h})");
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Couldn't save {path}: {e.Message}");
                if (isPhoto) toast = "Couldn't save the photo (see the BepInEx log)";
            }
        });
    }

    static byte[] Png(int w, int h, byte[] filtered)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        Be(ihdr, 0, w); Be(ihdr, 4, h);
        ihdr[8] = 8; ihdr[9] = 2; // 8-bit RGB
        Chunk(ms, "IHDR", ihdr);
        using (var z = new MemoryStream())
        {
            using (var zl = new ZLibStream(z, CompressionLevel.Fastest, true)) zl.Write(filtered, 0, filtered.Length);
            Chunk(ms, "IDAT", z.ToArray());
        }
        Chunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        Be(len, 0, data.Length);
        s.Write(len);
        var t = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(t);
        s.Write(data);
        uint crc = Crc(Crc(0xFFFFFFFFu, t), data) ^ 0xFFFFFFFFu;
        var c = new byte[4];
        Be(c, 0, unchecked((int)crc));
        s.Write(c);
    }

    static void Be(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }

    static uint[] table;
    static uint Crc(uint crc, byte[] data)
    {
        if (table == null)
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            table = t;
        }
        foreach (var b in data) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }
}
