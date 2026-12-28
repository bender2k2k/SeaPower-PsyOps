using System;
using System.Collections.Generic;

namespace PsyOps
{
    internal enum SongKind { File, Stream, Page }

    /// <summary>What can be reckoned without the game: shared with the bench.</summary>
    internal static class Logic
    {
        static readonly string[] Pages = { "youtube.com", "youtu.be", "spotify.com", "soundcloud.com", "vimeo.com", "music.apple.com", "deezer.com", "tidal.com", "twitch.tv", "dailymotion.com", "facebook.com", "bandcamp.com" };
        public static readonly string[] Unity = { ".ogg", ".wav", ".mp3" };
        public static readonly string[] Windows = { ".flac", ".m4a", ".aac", ".wma" };

        public static bool IsWeb(string s) => s != null && (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        /// <summary>Adds https:// to an address typed without it; null when it is no web address.</summary>
        public static string Address(string typed)
        {
            string s = (typed ?? "").Trim().Trim('"');
            if (s.Length == 0 || s.IndexOf(' ') >= 0) return null;
            if (s.IndexOf("://", StringComparison.Ordinal) < 0) s = "https://" + s;
            return IsWeb(s) && Uri.TryCreate(s, UriKind.Absolute, out Uri u) && (u.Host.IndexOf('.') > 0 || u.Host == "localhost") ? s : null;
        }

        /// <summary>File on the disk, audio on the web, or a web page with its own player.</summary>
        public static SongKind Kind(string s)
        {
            if (!IsWeb(s)) return SongKind.File;
            if (!Uri.TryCreate(s, UriKind.Absolute, out Uri u)) return SongKind.Stream;
            string h = u.Host.ToLowerInvariant();
            foreach (string p in Pages) if (h == p || h.EndsWith("." + p)) return SongKind.Page;
            return SongKind.Stream;
        }

        public static bool IsAudio(string file)
        {
            string e = Ext(file);
            return Array.IndexOf(Unity, e) >= 0 || Array.IndexOf(Windows, e) >= 0;
        }

        public static string Ext(string path)
        {
            int i = path.LastIndexOf('.'); return i < 0 || path.IndexOfAny(new[] { '/', '\\' }, i) >= 0 ? "" : path.Substring(i).ToLowerInvariant();
        }

        /// <summary>Name shown in the menu.</summary>
        public static string Title(string s)
        {
            string t;
            if (IsWeb(s) && Uri.TryCreate(s, UriKind.Absolute, out Uri u))
            {
                string last = u.AbsolutePath.Trim('/'); int k = last.LastIndexOf('/'); if (k >= 0) last = last.Substring(k + 1);
                string host = u.Host.StartsWith("www.") ? u.Host.Substring(4) : u.Host;
                t = Kind(s) == SongKind.Page || last.Length == 0 ? host + (u.Query.Length > 1 ? " " + u.Query.Substring(1) : last.Length > 0 ? " " + last : "") : host + ": " + Uri.UnescapeDataString(last);
            }
            else
            {
                int k = s.LastIndexOfAny(new[] { '/', '\\' }); t = k >= 0 ? s.Substring(k + 1) : s;
                if (IsAudio(t)) t = t.Substring(0, t.LastIndexOf('.'));
            }
            return t.Length > 42 ? t.Substring(0, 40) + "..." : t;
        }

        /// <summary>First address in a playlist (.m3u, .pls), or null.</summary>
        public static string FromPlaylist(string text)
        {
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string l = raw.Trim(); if (l.Length == 0 || l[0] == '#' || l[0] == '[') continue;
                int eq = l.IndexOf('='); if (l.StartsWith("File", StringComparison.OrdinalIgnoreCase) && eq > 0) l = l.Substring(eq + 1).Trim();
                if (IsWeb(l)) return l;
            }
            return null;
        }

        public static List<string> Remember(string list, string song, int max)
        {
            var l = new List<string> { song };
            foreach (string s in (list ?? "").Split('|')) if (s.Length > 0 && !string.Equals(s, song, StringComparison.OrdinalIgnoreCase) && l.Count < max) l.Add(s);
            return l;
        }

        // ------------------------------------------------------------------ nerves

        public const float Rattled = 0.35f, Broken = 0.8f, Recovered = 0.25f;

        /// <summary>
        /// Nerves of a crew, 0 calm to 1: up with the music (near, low, first time), quicker if they are hit; back down in silence.
        /// resolve: 1 = ordinary crew, more = harder. heard: seconds of music they have already had (they get used to it).
        /// </summary>
        public static float Nerves(float now, float dt, float distM, float rangeM, float altM, float integrity, float heard, float resolve, float power)
        {
            float near = distM < rangeM ? 1f - distM / rangeM : 0f;
            if (near <= 0f) return Math.Max(0f, now - dt / 240f);
            float low = altM < 60f ? 1.5f : altM > 300f ? 0.6f : 1.5f - 0.9f * (altM - 60f) / 240f;
            float hurt = 1f + 2.5f * (1f - Math.Min(1f, Math.Max(0f, integrity)));
            float used = 0.25f + 0.75f * (float)Math.Exp(-heard / 420f);
            float up = 0.011f * near * low * hurt * used * power / Math.Max(0.2f, resolve);
            // alone, the music unsettles; it breaks them only if they are hard pressed (close, low, hit)
            float ceiling = Math.Min(1f, (0.45f + 0.55f * near) * (0.72f + 0.12f * low) * hurt / Math.Max(0.5f, resolve));
            if (now >= ceiling) return Math.Max(ceiling, now - dt / 240f);
            return Math.Min(ceiling, now + up * dt);
        }

        // ------------------------------------------------------------------ surf

        /// <summary>Nearest shore: first land met on each ray. height(x, z) in metres over the sea, x and z in metres from here.</summary>
        public static bool Shore(Func<float, float, float> height, float maxM, float stepM, out float x, out float z, out float dist)
        {
            x = z = 0; dist = maxM; bool found = false;
            for (float r = stepM; r <= maxM && !found; r += stepM)
                for (int k = 0; k < 48; k++)
                {
                    float a = (float)(k * Math.PI / 24), px = r * (float)Math.Sin(a), pz = r * (float)Math.Cos(a), h = height(px, pz);
                    if (h <= 0f || h < -9000f) continue;
                    // the exact waterline on this ray
                    float lo = r - stepM, hi = r;
                    for (int i = 0; i < 8; i++) { float m = (lo + hi) / 2; if (height(m * (float)Math.Sin(a), m * (float)Math.Cos(a)) > 0f) hi = m; else lo = m; }
                    if (!found || hi < dist) { found = true; dist = hi; x = hi * (float)Math.Sin(a); z = hi * (float)Math.Cos(a); }
                }
            return found;
        }

        /// <summary>Speed of a surfer (m/s): he paddles, catches a wave now and then, and rides the last one in.</summary>
        public static float SurfSpeed(float t, float toShoreM, float seaState, float phase, out bool stands)
        {
            float cycle = (t + phase) % 75f;
            bool swell = seaState >= 1f && cycle > 45f;
            stands = toShoreM < 260f && toShoreM > 12f || swell && toShoreM > 12f;
            if (!stands) return toShoreM <= 12f ? 1f : 1.7f;
            return 5.5f + 0.45f * Math.Min(6f, seaState);
        }
    }
}
