using System;
using System.Collections.Generic;
using SeaPower;
using Steamworks;
using UnityEngine;

namespace PsyOps
{
    /// <summary>Which helicopters have loudspeakers, what they play, and whether they are playing.</summary>
    internal static class Air
    {
        static readonly Dictionary<ObjectBase, string> Chosen = new Dictionary<ObjectBase, string>(), On = new Dictionary<ObjectBase, string>();
        static float _ai;

        public static IEnumerable<ObjectBase> Broadcasting => On.Keys;
        public static bool IsOn(ObjectBase o) => On.ContainsKey(o);
        public static string Song(ObjectBase o) => Chosen.TryGetValue(o, out string s) ? s : Music.Ride;

        public static void Reset() { Chosen.Clear(); On.Clear(); Music.Reset(); }

        /// <summary>A part of the model that this loadout shows.</summary>
        public static bool Shows(ObjectBase o, string part)
        {
            try { return o._obp._objectsDictionary.TryGetValue(part, out GameObject g) && g != null && g.activeSelf; } catch { return false; }
        }

        public static bool HasSpeakers(ObjectBase o)
        {
            if (!(o is Helicopter) || o._obp == null) return false;
            string l = o._obp._loadoutVariant ?? "";
            return Shows(o, "Speakers") || l.Equals("PsyOps", StringComparison.OrdinalIgnoreCase) || l.Equals("ValkyrieRide", StringComparison.OrdinalIgnoreCase);
        }

        public static void Toggle(ObjectBase o) { if (IsOn(o)) Stop(o); else Play(o, Song(o)); }

        public static void Stop(ObjectBase o)
        {
            if (!On.TryGetValue(o, out string s)) return;
            On.Remove(o);
            U.Alert(o, "PsyOps: loudspeakers off." + (Logic.Kind(s) == SongKind.Page && s != Music.Ride ? " The web page goes on until you close it." : ""));
            Menu.Dirty();
        }

        public static void Play(ObjectBase o, string song)
        {
            Chosen[o] = song;
            if (song != Music.Ride) Plugin.Recent.Value = string.Join("|", Logic.Remember(Plugin.Recent.Value, song, 6));
            bool page = song != Music.Ride && Logic.Kind(song) == SongKind.Page, already = page && On.ContainsValue(song);
            On[o] = song;
            if (page && !already) OpenPage(song);
            U.Alert(o, "PsyOps: " + Music.Title(song) + (page ? " opened in the browser: press play there." : " on the loudspeakers."));
            Plugin.Log($"On: {U.Name(o)}, {Music.Title(song)}");
            Menu.Dirty();
        }

        /// <summary>YouTube and the like play only in their own page: the Steam overlay's browser, else the system's.</summary>
        static void OpenPage(string url)
        {
            try
            {
                if (SteamUtils.IsOverlayEnabled()) { SteamFriends.ActivateGameOverlayToWebPage(url); return; }
            }
            catch (Exception e) { Plugin.Log("Overlay: " + e.Message); }
            Application.OpenURL(url);
        }

        static void Failed(ObjectBase o, string why)
        {
            _failed.Add(new KeyValuePair<ObjectBase, string>(o, why));
        }
        static readonly List<KeyValuePair<ObjectBase, string>> _failed = new List<KeyValuePair<ObjectBase, string>>();

        public static void Tick()
        {
            List<ObjectBase> off = null;
            foreach (ObjectBase o in On.Keys) if (!U.Alive(o)) (off ??= new List<ObjectBase>()).Add(o);
            if (off != null) foreach (ObjectBase o in off) On.Remove(o);
            Music.Tick(On, Failed);
            foreach (var f in _failed)
            {
                On.Remove(f.Key); U.Alert(f.Key, "PsyOps: " + Music.Title(Song(f.Key)) + ": " + f.Value + ".");
                Chosen.Remove(f.Key); Menu.Dirty();
            }
            _failed.Clear();
        }

        /// <summary>Loudspeaker helicopters flown by the computer: on when an enemy is near, off when none is.</summary>
        public static void Ai(float dt, List<ObjectBase> units)
        {
            if (!Plugin.AiPlays.Value || (_ai += dt) < 5f) return; _ai = 0f;
            foreach (ObjectBase o in units)
            {
                if (!(o is Helicopter h) || o.IsPlayerObject || !h._isInFlight || !U.Alive(o) || !HasSpeakers(o)) continue;
                float d = float.MaxValue;
                foreach (ObjectBase e in units) if ((e is Vessel || e is LandUnit) && U.Hostile(o, e) && U.Alive(e)) d = Mathf.Min(d, U.Dist(o, e));
                if (d < 5000f && !IsOn(o)) { On[o] = Music.Ride; Plugin.Log("On (computer): " + U.Name(o)); }
                else if (d > 7000f && IsOn(o)) On.Remove(o);
            }
        }
    }
}
