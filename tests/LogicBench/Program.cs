using System;
using PsyOps;

static class Program
{
    static int _bad;

    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok    " : "WRONG ") + what); if (!ok) _bad++; }

    /// <summary>Seconds until the nerves reach a level, or -1 in twenty minutes.</summary>
    static int Until(float level, float dist, float alt, float integrity, float resolve)
    {
        float n = 0f;
        for (int t = 1; t <= 1200; t++) { n = Logic.Nerves(n, 1f, dist, 3000f, alt, integrity, t, resolve, 1f); if (n >= level) return t; }
        return -1;
    }

    static float Ride(float metres, float sea)
    {
        float t = 0f;
        while (metres > 2f && t < 7200f) { metres -= Logic.SurfSpeed(t, metres, sea, 0f, out _); t++; }
        return t / 60f;
    }

    static int Main()
    {
        Check("address without https", Logic.Address("youtu.be/x") == "https://youtu.be/x");
        Check("words are no address", Logic.Address("hello world") == null && Logic.Address("") == null);
        Check("video page opens in the browser", Logic.Kind("https://www.youtube.com/watch?v=abc") == SongKind.Page);
        Check("a lookalike host is no video page", Logic.Kind("https://notyoutube.com/a.ogg") == SongKind.Stream);
        Check("radio plays from the helicopter", Logic.Kind("http://radio.example.com:8000/stream.mp3") == SongKind.Stream);
        Check("file of the computer", Logic.Kind(@"C:\Music\Song.mp3") == SongKind.File && Logic.Title(@"C:\Music\Song.mp3") == "Song");
        Check("pls playlist", Logic.FromPlaylist("[playlist]\nFile1=http://x.y/z\n") == "http://x.y/z");
        Check("m3u playlist", Logic.FromPlaylist("#EXTM3U\nhttps://q.w/e") == "https://q.w/e");
        Check("a web page is no playlist", Logic.FromPlaylist("<html>") == null);
        Check("recent songs, no doubles", string.Join("|", Logic.Remember("a|b|c", "B", 3)) == "B|a|c");

        int close = Until(Logic.Broken, 300f, 20f, 1f, 1f), far = Until(Logic.Broken, 1500f, 150f, 1f, 1f), hit = Until(Logic.Broken, 1500f, 150f, 0.6f, 1f);
        Console.WriteLine($"      broken: 300 m {close} s, 1500 m {far} s, 1500 m and hit {hit} s");
        Check("close and low breaks an ordinary crew", close > 30 && close < 120);
        Check("from afar the music alone only rattles", far < 0 && Until(Logic.Rattled, 1500f, 150f, 1f, 1f) > 0);
        Check("a crew already hit breaks", hit > 0);
        Check("a hard crew stands", Until(Logic.Broken, 300f, 20f, 1f, 1.6f) < 0);
        Check("out of range nothing happens", Until(0.01f, 3500f, 20f, 1f, 1f) < 0);

        bool shore = Logic.Shore((x, z) => z * 0.02f + x * 0.005f - 20f, 5500f, 60f, out _, out _, out float d);
        Check($"nearest shore ({d:0} m, 970 expected)", shore && Math.Abs(d - 970f) < 5f);
        Check("terrain not loaded is no shore", !Logic.Shore((x, z) => -10000f, 5500f, 60f, out _, out _, out _));

        float calm = Ride(1500f, 0f), swell = Ride(1500f, 2f);
        Console.WriteLine($"      1500 m to the beach: {calm:0.0} min calm, {swell:0.0} min sea state 2");
        Check("waves help", swell < calm * 0.7f && calm < 20f);
        Console.WriteLine(_bad == 0 ? "All right." : _bad + " wrong."); return _bad;
    }
}
