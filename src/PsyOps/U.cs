using System;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace PsyOps
{
    internal static class U
    {
        /// <summary>game units in a metre, metres in a game unit</summary>
        public const float M = 0.0148809375f, Metres = 67.200066f, Kn = 0.514444f;

        public static string Name(ObjectBase o)
        {
            try { string s = o.Name.Value; return string.IsNullOrEmpty(s) ? o.getUIDAndName() : s; } catch { return "?"; }
        }

        public static bool Alive(ObjectBase o)
        {
            try { return o != null && !o.IsDestroyed && !(o.Compartments != null && o.Compartments._isSinking); } catch { return o != null; }
        }

        public static float Dist(ObjectBase a, ObjectBase b)
        {
            Vector3 d = a.transform.position - b.transform.position; d.y = 0f; return d.magnitude * Metres;
        }

        public static void Alert(ObjectBase o, string text) { try { Globals._mainGameViewModel?.RaiseAlert(o, text); } catch { } }

        public static bool Hostile(ObjectBase a, ObjectBase b)
        {
            try { return a._taskforce != null && b._taskforce != null && a._taskforce != b._taskforce && a._taskforce.RelationshipTo(b._taskforce) == RelationsState.Hostile; } catch { return false; }
        }

        public static GeoPosition Geo(Vector3 p) => Utils.worldPositionFromUnityToLongLat(p, Globals._currentCenterTile);

        /// <summary>Ground over the sea in metres (negative: water); -10000 where the terrain is not loaded.</summary>
        public static float Ground(Vector3 p)
        {
            try { float h = TerrainUtils.GetHeightAt(Geo(p)); return h < -5000f ? h : h * Metres; } catch { return -10000f; }
        }

        public static int SeaState { get { try { return Singleton<SeaPower.Environment>.Instance.SeaState; } catch { return 1; } } }

        static bool _looked; static Func<float, float, float> _waves;

        /// <summary>Height of the sea (game units).</summary>
        public static float Sea(float x, float z)
        {
            if (!_looked)
            {
                _looked = true;
                try
                {
                    Type ocean = AccessTools.TypeByName("Ceto.Ocean");
                    MethodInfo ask = ocean?.GetMethod("QueryWaves", new[] { typeof(float), typeof(float), typeof(bool) }), get = AccessTools.PropertyGetter(ocean, "Instance");
                    if (ask != null && get != null)
                    {
                        var a = new object[3];
                        _waves = (u, w) => { object o = get.Invoke(null, null); if (o == null) return 0f; a[0] = u; a[1] = w; a[2] = true; return Convert.ToSingle(ask.Invoke(o, a)); };
                    }
                }
                catch { }
            }
            try { return _waves != null ? _waves(x, z) : 0f; } catch { return 0f; }
        }
    }
}
