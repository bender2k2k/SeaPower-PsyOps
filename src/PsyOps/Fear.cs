using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;

namespace PsyOps
{
    /// <summary>
    /// What the music does: crews in the open lose their nerve. First they fire by fits and starts, then small craft run and gunners ashore
    /// leave their guns, until it is quiet again. Warships, submarines and aircraft do not care.
    /// </summary>
    internal static class Fear
    {
        sealed class Crew { public float N, Heard, Resolve, Until; public bool Held, Broken; public ObjectBase.WeaponStatus Was; }

        static readonly Dictionary<ObjectBase, Crew> Crews = new Dictionary<ObjectBase, Crew>();
        static readonly System.Random Rnd = new System.Random();
        static float _clock, _now;

        public static void Reset() { Crews.Clear(); _clock = _now = 0f; }

        static bool Exposed(ObjectBase o)
        {
            try
            {
                var r = o._obp._unitRoles;
                bool Is(ObjectBaseParameters.UnitRoles x) => r != null && r.Contains(x);
                if (Is(ObjectBaseParameters.UnitRoles.Deco) || Is(ObjectBaseParameters.UnitRoles.LifeRaft) || Is(ObjectBaseParameters.UnitRoles.SeaMine)) return false;
                if (o is Vessel v) return v.VP != null && v.VP._displacement < 150f;
                return o is LandUnit && (o._obp._gunWeapons.Count > 0 || o._obp._ciwsWeapons.Count > 0) && !Is(ObjectBaseParameters.UnitRoles.Airfield) && !Is(ObjectBaseParameters.UnitRoles.Port);
            }
            catch { return false; }
        }

        static float Integrity(ObjectBase o) { try { return o.Compartments != null ? Mathf.Clamp01(o.Compartments.IntegrityPercentage / 100f) : 1f; } catch { return 1f; } }

        public static void Tick(float dt, List<ObjectBase> units)
        {
            _now += dt; _clock += dt; if (_clock < 1f) return; dt = _clock; _clock = 0f;
            if (!Plugin.FearOn.Value) return;
            float range = Mathf.Max(100f, Plugin.FearRangeM.Value);
            foreach (ObjectBase o in units)
            {
                if (o == null || !(o is Vessel || o is LandUnit) || !U.Alive(o)) continue;
                ObjectBase near = null; float d = float.MaxValue;
                foreach (ObjectBase b in Air.Broadcasting)
                {
                    if (b == null || !U.Hostile(b, o)) continue; float e = U.Dist(b, o); if (e < d) { d = e; near = b; }
                }
                bool known = Crews.TryGetValue(o, out Crew c);
                if (!known)
                {
                    if (d > range || !Exposed(o)) continue;
                    Crews[o] = c = new Crew { Resolve = (float)Math.Exp(0.3 * Gauss()) };
                }
                if (d < range) c.Heard += dt;
                float alt = near != null ? near.AltitudeOverSurface * U.Metres : 500f;
                c.N = Logic.Nerves(c.N, dt, d, range, alt, Integrity(o), c.Heard, c.Resolve, Plugin.FearPower.Value);
                if (!c.Broken && c.N >= Logic.Broken) Break(o, near, c);
                else if (c.Broken && c.N < Logic.Recovered) { c.Broken = false; Release(o, c); Plugin.Log("Recovered: " + U.Name(o)); }
                if (c.Broken) { if (o._weaponStatus != ObjectBase.WeaponStatus.Hold) Hold(o, c); }
                else if (_now >= c.Until)
                {
                    // rattled: silent for a while, then firing again; the more the nerves are gone the longer the silences
                    if (c.Held) { Release(o, c); c.Until = _now + 6f + 14f * (float)Rnd.NextDouble(); }
                    else if (c.N > Logic.Rattled && Rnd.NextDouble() < 0.15 + 0.5 * (c.N - Logic.Rattled)) { Hold(o, c); c.Until = _now + 5f + 30f * c.N * (float)Rnd.NextDouble(); }
                }
            }
        }

        static double Gauss() => Math.Sqrt(-2.0 * Math.Log(1.0 - Rnd.NextDouble())) * Math.Cos(2.0 * Math.PI * Rnd.NextDouble());

        static void Hold(ObjectBase o, Crew c)
        {
            if (o.IsPlayerObject && !c.Broken) return;               // the player's own guns stay his, unless the crew has run
            if (!c.Held) c.Was = o._weaponStatus;
            c.Held = true; o._weaponStatus = ObjectBase.WeaponStatus.Hold;
            try { o.CeaseFire(report: false, clearOrder: true, formationCheck: false, stopJamming: false, airFormationCheck: false); } catch { }
        }

        static void Release(ObjectBase o, Crew c)
        {
            if (c.Held && o._weaponStatus == ObjectBase.WeaponStatus.Hold) o._weaponStatus = c.Was;
            c.Held = false;
        }

        static void Break(ObjectBase o, ObjectBase by, Crew c)
        {
            c.Broken = true; Hold(o, c); bool runs = false;
            if (o is Vessel && !o.IsPlayerObject) try { runs = Morale.Instance.AssignRetreatWaypoint(o, "WP_MoraleRetreat"); } catch (Exception e) { Plugin.Log("Retreat: " + e.Message); }
            Plugin.Log($"Broken: {U.Name(o)} after {c.Heard:0} s of music, resolve {c.Resolve:0.00}, runs {runs}");
            if (o.IsPlayerObject) U.Alert(o, "The crew of " + U.Name(o) + " has had enough of that music: they do not answer.");
            else if (by != null && by.IsPlayerObject) U.Alert(by, U.Name(o) + (o is Vessel ? " is running from the music." : ": the gunners have left their guns."));
        }
    }
}
