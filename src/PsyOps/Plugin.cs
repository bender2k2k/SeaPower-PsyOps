using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace PsyOps
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.silvio.seapower.psyops", Name = "PsyOps - Ride of the Valkyries", Version = "1.0.0";

        internal static ConfigEntry<bool> Enabled, Horns, FearOn, AiPlays;
        internal static ConfigEntry<float> Volume, LoudM, HeardM, FearRangeM, FearPower;
        internal static ConfigEntry<string> Recent, LastFolder;
        private static StreamWriter _file;

        private void Awake()
        {
            Enabled = Config.Bind("General", "Enabled", true, "Master switch.");
            Volume = Config.Bind("Music", "Volume", 1f, "Volume of the loudspeakers, 0 to 1 (also in the Choose song window).");
            LoudM = Config.Bind("Music", "FullVolumeMeters", 250f, "Within this distance of the helicopter the music is at full volume; beyond, it falls with distance.");
            HeardM = Config.Bind("Music", "HeardMeters", 9000f, "Beyond this distance nothing is heard.");
            Horns = Config.Bind("Music", "HornSound", true, "Loudspeaker horns: no deep bass, and the highs fade with distance.");
            FearOn = Config.Bind("Effect", "Enabled", true, "The music unsettles exposed enemy crews: small craft and guns ashore. Warships do not care.");
            FearRangeM = Config.Bind("Effect", "RangeMeters", 3000f, "Crews farther than this are not affected.");
            FearPower = Config.Bind("Effect", "Power", 1f, "Strength of the effect (0.5 = half as quick).");
            AiPlays = Config.Bind("Effect", "AiPlays", true, "Helicopters with loudspeakers that the player does not command turn them on by themselves near the enemy.");
            Recent = Config.Bind("Music", "Recent", "", "Songs chosen lately, separated by |.");
            LastFolder = Config.Bind("Music", "LastFolder", "", "Folder last opened in the Choose song window.");
            try
            {
                string dir = Path.Combine(Paths.BepInExRootPath, "PsyOps"); Directory.CreateDirectory(dir);
                _file = new StreamWriter(Path.Combine(dir, "PsyOps.log"), false) { AutoFlush = true };
            }
            catch { }
            var h = new Harmony(Guid);
            Menu.Install(h); Surfers.Install(h);
            var go = new GameObject("PsyOps_Runner") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go); go.AddComponent<Runner>();
            Log(Name + " " + Version + " loaded"); Logger.LogWarning(Name + " " + Version + " loaded");
        }

        internal static void Log(string m)
        {
            try { lock (Guid) _file?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + m); } catch { }
        }
    }
}
