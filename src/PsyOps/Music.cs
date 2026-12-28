using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SeaPower;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;

namespace PsyOps
{
    /// <summary>
    /// One voice for each song on the air. Helicopters that play the same song play it together: the voice stays with the nearest one
    /// (no echoes, no sum of volumes), and one web stream serves them all.
    /// </summary>
    internal static class Music
    {
        internal sealed class Voice
        {
            public string Song; public SongKind Kind;
            public GameObject G; public AudioSource A; public AudioLowPassFilter Low;
            public AudioClip Clip; public MediaReader Media; public UnityWebRequest Req;
            public bool Loading, Playing, Failed; public string Why; public float Fade, Idle, Started;
            public readonly List<ObjectBase> On = new List<ObjectBase>();
        }

        static readonly Dictionary<string, Voice> Voices = new Dictionary<string, Voice>(StringComparer.OrdinalIgnoreCase);
        static AudioMixerGroup _sfx;
        public static MonoBehaviour Host;

        /// <summary>The song that comes with the mod.</summary>
        public const string Ride = "*ride";
        static string _ride;

        public static string RideFile()
        {
            if (_ride != null) return _ride;
            string dir = Path.GetDirectoryName(typeof(Music).Assembly.Location) ?? "";
            foreach (string n in new[] { "ride_of_the_valkyries.ogg", "ride_of_the_valkyries.mp3", "ride_of_the_valkyries_motif.ogg" })
            {
                string p = Path.Combine(dir, "songs", n); if (File.Exists(p)) return _ride = p;
            }
            return null;
        }

        public static string Title(string song) => song == Ride ? "Ride of the Valkyries" : Logic.Title(song);

        public static void Reset()
        {
            foreach (Voice v in Voices.Values) Drop(v);
            Voices.Clear();
        }

        static void Drop(Voice v)
        {
            try { v.Media?.Dispose(); v.Media = null; } catch { }
            try { if (v.A != null) v.A.Stop(); if (v.G != null) UnityEngine.Object.Destroy(v.G); if (v.Clip != null) UnityEngine.Object.Destroy(v.Clip); } catch { }
            try { v.Req?.Dispose(); v.Req = null; } catch { }
            v.G = null; v.A = null; v.Clip = null;
        }

        static AudioMixerGroup Sfx()
        {
            if (_sfx == null) try { _sfx = Singleton<EnvironmentAudioManager>.Instance.getMixer().FindMatchingGroups("Sfx")[0]; } catch { }
            return _sfx;
        }

        static Voice Make(string song)
        {
            var v = new Voice { Song = song, Kind = song == Ride ? SongKind.File : Logic.Kind(song), Started = Time.unscaledTime };
            if (v.Kind == SongKind.Page) { v.Playing = true; return v; }      // it plays in the browser, not here
            v.G = new GameObject("PsyOps_voice"); UnityEngine.Object.DontDestroyOnLoad(v.G);
            AudioSource a = v.A = v.G.AddComponent<AudioSource>();
            a.playOnAwake = false; a.loop = true; a.spatialBlend = 1f; a.dopplerLevel = 0f; a.spread = 40f; a.priority = 8; a.volume = 0f;
            a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = Plugin.LoudM.Value * U.M; a.maxDistance = Plugin.HeardM.Value * U.M;
            if (Sfx() != null) a.outputAudioMixerGroup = Sfx();
            if (Plugin.Horns.Value) { v.G.AddComponent<AudioHighPassFilter>().cutoffFrequency = 170f; v.Low = v.G.AddComponent<AudioLowPassFilter>(); v.Low.cutoffFrequency = 16000f; }
            v.Loading = true; Host.StartCoroutine(Load(v));
            return v;
        }

        static IEnumerator Load(Voice v)
        {
            string path = v.Song == Ride ? RideFile() : v.Song;
            if (path == null || v.Kind == SongKind.File && !File.Exists(path)) { Fail(v, "file not found"); yield break; }
            string ext = Logic.Ext(path);
            if (v.Kind == SongKind.Stream && (ext == ".m3u" || ext == ".pls"))
            {
                using (var r = UnityWebRequest.Get(path))
                {
                    r.timeout = 20; yield return r.SendWebRequest();
                    string first = r.result == UnityWebRequest.Result.Success ? Logic.FromPlaylist(r.downloadHandler.text) : null;
                    if (first == null) { Fail(v, "the playlist cannot be read"); yield break; }
                    path = first; ext = Logic.Ext(path);
                }
            }
            bool unity = v.Kind == SongKind.File && Array.IndexOf(Logic.Unity, ext) >= 0;
            if (!unity)
            {
                v.Media = new MediaReader(path);
                float until = Time.unscaledTime + 30f;
                while (!v.Media.Ready && !v.Media.Failed && !v.Media.Ended && Time.unscaledTime < until) { yield return null; if (v.G == null) yield break; }
                if (v.Media.Ready)
                {
                    MediaReader m = v.Media;
                    v.Clip = AudioClip.Create("psyops", m.Rate * 10, m.Channels, m.Rate, true, m.Read);
                    Start(v); yield break;
                }
                string why = v.Media.Error ?? "no answer"; v.Media.Dispose(); v.Media = null;
                if (v.Kind == SongKind.File || Array.IndexOf(Logic.Unity, ext) < 0) { Fail(v, v.Kind == SongKind.File ? "Windows cannot read this file (" + why + ")" : "no music at this address (" + why + ")"); yield break; }
            }
            AudioType type = ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".wav" ? AudioType.WAV : AudioType.MPEG;
            string url = v.Kind == SongKind.File ? new Uri(path).AbsoluteUri : path;
            v.Req = UnityWebRequestMultimedia.GetAudioClip(url, type);
            ((DownloadHandlerAudioClip)v.Req.downloadHandler).streamAudio = v.Kind == SongKind.File;
            yield return v.Req.SendWebRequest();
            if (v.G == null) yield break;
            if (v.Req == null || v.Req.result != UnityWebRequest.Result.Success) { Fail(v, v.Req?.error ?? "not read"); yield break; }
            v.Clip = DownloadHandlerAudioClip.GetContent(v.Req);
            if (v.Clip == null || v.Clip.length < 0.05f) { Fail(v, "not an audio file"); yield break; }
            Start(v);
        }

        static void Start(Voice v)
        {
            v.Loading = false; v.Playing = true; v.A.clip = v.Clip; v.A.Play();
            Plugin.Log($"Music: {Title(v.Song)} on the air ({(v.Media != null ? "Windows decoder" : "game decoder")}, {v.Clip.frequency} Hz, {v.Clip.channels} ch, {v.Clip.length:0} s)");
        }

        static void Fail(Voice v, string why)
        {
            v.Loading = false; v.Failed = true; v.Why = why; Plugin.Log("Music: " + Title(v.Song) + ": " + why);
        }

        public static bool Playing(string song) => Voices.TryGetValue(song, out Voice v) && v.Playing;

        /// <summary>Each frame: who is on the air with what.</summary>
        public static void Tick(IEnumerable<KeyValuePair<ObjectBase, string>> air, Action<ObjectBase, string> failed)
        {
            foreach (Voice v in Voices.Values) v.On.Clear();
            foreach (var k in air)
            {
                if (!Voices.TryGetValue(k.Value, out Voice v)) Voices[k.Value] = v = Make(k.Value);
                v.On.Add(k.Key);
            }
            float dt = Time.unscaledDeltaTime; List<string> gone = null;
            Camera cam = Camera.main; Vector3 ear = cam != null ? cam.transform.position : Vector3.zero;
            foreach (Voice v in Voices.Values)
            {
                if (v.Failed) { foreach (ObjectBase o in v.On) failed(o, v.Why); (gone ??= new List<string>()).Add(v.Song); continue; }
                if (v.On.Count == 0) { v.Idle += dt; if (v.Idle > 1.5f) { (gone ??= new List<string>()).Add(v.Song); continue; } }
                else v.Idle = 0f;
                if (v.A == null) continue;
                ObjectBase best = null; float d = float.MaxValue;
                foreach (ObjectBase o in v.On) { float e = (o.transform.position - ear).sqrMagnitude; if (e < d) { d = e; best = o; } }
                if (best != null) v.G.transform.position = best.transform.position;
                v.Fade = Mathf.MoveTowards(v.Fade, v.On.Count > 0 && v.Playing ? 1f : 0f, dt / 1.2f);
                v.A.volume = v.Fade * Mathf.Clamp01(Plugin.Volume.Value);
                if (v.Low != null && best != null) v.Low.cutoffFrequency = Mathf.Lerp(16000f, 2500f, Mathf.Clamp01(Mathf.Sqrt(d) * U.Metres / 5000f));
                if (v.Media != null && v.Media.Ended && v.Media.Buffered == 0 && v.Playing) Fail(v, "the stream has ended");
                else if (v.Media != null && v.Media.Failed && v.Media.Buffered == 0) Fail(v, "the stream was lost");
            }
            if (gone != null) foreach (string s in gone) { Drop(Voices[s]); Voices.Remove(s); }
        }
    }
}
