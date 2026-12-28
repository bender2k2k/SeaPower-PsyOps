using System;
using System.Collections.Generic;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace PsyOps
{
    /// <summary>
    /// Two men and their boards. On the order the helicopter brakes, comes down to six metres over the water and holds; they go in one after the
    /// other, and make for the nearest beach: paddling, on a wave when one comes, and riding the last one in.
    /// </summary>
    internal static class Surfers
    {
        const float DropAltM = 6.5f, MaxShoreM = 5500f;
        public const int Load = 2;

        sealed class Drop
        {
            public Helicopter H; public float Clock, Next = -1f, Speed, Turn, Pitch, Alt; public int Left; public bool Over; public GeoPosition Beach; public float Shore;
        }

        sealed class Man
        {
            public Figures.Figure F; public GeoPosition Anchor, Goal; public Vector3 P, V; public float T, Phase, Heading, Check, Y = float.NaN, Pitch, Roll, Off; public int State; public string Side; public ObjectBase From;
        }

        static readonly Dictionary<ObjectBase, int> Gone = new Dictionary<ObjectBase, int>();
        static readonly List<Drop> Drops = new List<Drop>();
        static readonly List<Man> Men = new List<Man>();
        static float _slow;

        public static void Install(Harmony h)
        {
            try { h.Patch(AccessTools.Method(typeof(Helicopter), "OnFixedUpdate"), postfix: new HarmonyMethod(typeof(Surfers), nameof(FlyPost))); }
            catch (Exception e) { Plugin.Log("Surfers: " + e.Message); }
        }

        public static void Reset() { foreach (Man m in Men) m.F?.Kill(); Men.Clear(); Drops.Clear(); Gone.Clear(); Figures.Reset(); }

        /// <summary>Only the colonel's helicopter: loadout ValkyrieRide of the UH-1H.</summary>
        public static int Aboard(ObjectBase o)
        {
            if (!(o is Helicopter) || o._obp == null || !string.Equals(o._obp._loadoutVariant, "ValkyrieRide", StringComparison.OrdinalIgnoreCase)) return 0;
            return Math.Max(0, Load - (Gone.TryGetValue(o, out int g) ? g : 0));
        }

        static Drop Of(ObjectBase o) { foreach (Drop d in Drops) if (d.H == o) return d; return null; }
        public static bool Under(ObjectBase o) => Of(o) != null;

        static bool Beach(Vector3 from, out Vector3 at, out float dist)
        {
            from.y = 0f; bool ok = Logic.Shore((x, z) => U.Ground(from + new Vector3(x, 0f, z) * U.M), MaxShoreM, 60f, out float bx, out float bz, out dist);
            at = from + new Vector3(bx, 0f, bz) * U.M; return ok;
        }

        public static void Click(ObjectBase o)
        {
            Drop d = Of(o);
            if (d != null) { End(d); U.Alert(o, "Surfers: called off."); return; }
            var h = (Helicopter)o;
            if (!h._isInFlight || !h.HasControl) { U.Alert(o, "Surfers: the helicopter must be in the air."); return; }
            if (Aboard(o) <= 0) return;
            float g = U.Ground(o.transform.position);
            if (g > -1f) { U.Alert(o, "Surfers: over land. They need water under the board."); return; }
            if (!Beach(o.transform.position, out Vector3 b, out float m)) { U.Alert(o, "Surfers: no beach within 3 miles."); return; }
            if (m < 150f) { U.Alert(o, "Surfers: too close to the beach, take them farther out."); return; }
            Drops.Add(new Drop { H = h, Left = Aboard(o), Speed = Mathf.Max(0f, h._velocityInKnots * U.Kn), Beach = U.Geo(b), Shore = m, Alt = h.transform.position.y * U.Metres });
            U.Alert(o, $"Surfers: going down to {DropAltM * 3.28f:0} feet. Beach at {m:0} metres, sea state {U.SeaState}." + (U.SeaState < 1 ? " No waves: they will have to paddle." : ""));
            Plugin.Log($"Surfers: {U.Name(o)}, beach {m:0} m, depth {-g:0} m, sea state {U.SeaState}"); Menu.Dirty();
        }

        static void End(Drop d) { Drops.Remove(d); Menu.Dirty(); }

        static void FlyPost(Helicopter __instance)
        {
            if (Drops.Count == 0) return;
            try { if (!GameTime.IsPaused()) { Drop d = Of(__instance); if (d != null) Fly(d, GameTime.fixedDeltaTime); } } catch (Exception e) { Plugin.Log("Fly: " + e); Drops.Clear(); }
        }

        /// <summary>After the game's own step: speed and height are the mod's until the men are in the water.</summary>
        static void Fly(Drop d, float dt)
        {
            if (dt <= 0f) return;
            Transform t = d.H.transform; Vector3 p = t.position, f = t.forward; f.y = 0f; f.Normalize();
            if (float.IsNaN(d.Turn) || d.Clock == 0f) { d.Turn = t.eulerAngles.y; _last[d] = p; }
            else if ((p - _last[d]).sqrMagnitude > 4f) _last[d] = p;                  // the game has moved the origin of its world
            d.Clock += dt;
            float want = 2.5f, was = d.Speed; d.Speed = Mathf.MoveTowards(d.Speed, want, 3.2f * dt);
            f = Quaternion.Euler(0f, d.Turn, 0f) * Vector3.forward;
            Vector3 q = _last[d] + f * (d.Speed * U.M * dt);
            float rate = Mathf.Clamp((d.Alt - DropAltM) * 0.45f, -4f, 9f); d.Alt -= rate * dt;
            float ground = Mathf.Max(0f, U.Ground(q)); q.y = Mathf.Max(d.Alt, ground + 5f) * U.M;
            d.Pitch = Mathf.MoveTowards(d.Pitch, d.Speed < was - 0.001f ? -9f : 0f, 8f * dt);
            t.position = q; t.eulerAngles = new Vector3(d.Pitch, d.Turn, 0f); _last[d] = q;
            d.H._velocityInKnots = d.Speed / U.Kn;
        }

        static readonly Dictionary<Drop, Vector3> _last = new Dictionary<Drop, Vector3>();

        public static void Tick(float dt)
        {
            for (int i = Drops.Count - 1; i >= 0; i--) Work(Drops[i], dt);
            if (Drops.Count == 0 && _last.Count > 0) _last.Clear();
            for (int i = Men.Count - 1; i >= 0; i--)
                try { if (!Go(Men[i], dt)) { Men[i].F?.Kill(); Men.RemoveAt(i); } }
                catch (Exception e) { Plugin.Log("Surfer: " + e); Men[i].F?.Kill(); Men.RemoveAt(i); }
            if ((_slow += dt) > 5f)
            {
                _slow = 0f; List<ObjectBase> back = null;
                foreach (ObjectBase o in Gone.Keys) if (o == null || o is Helicopter h && !h._isInFlight) (back ??= new List<ObjectBase>()).Add(o);
                if (back != null) foreach (ObjectBase o in back) { Gone.Remove(o); if (o != null) { Part(o, "Surfboard_L", true); Part(o, "Surfboard_R", true); } }
            }
        }

        static void Part(ObjectBase o, string name, bool on) { try { if (o._obp._objectsDictionary.TryGetValue(name, out GameObject g) && g != null) g.SetActive(on); } catch { } }

        static void Work(Drop d, float dt)
        {
            if (d.H == null || !U.Alive(d.H) || !d.H._isInFlight) { End(d); return; }
            if (U.Ground(d.H.transform.position) > -0.5f) { U.Alert(d.H, "Surfers: called off, no water below."); End(d); return; }
            if (d.Clock > 180f) { U.Alert(d.H, "Surfers: called off."); End(d); return; }
            if (d.Next < 0f) { if (d.Alt < DropAltM + 1.5f && d.Speed < 5f) d.Next = d.Clock + 2f; return; }
            if (d.Clock < d.Next) return;
            if (d.Left > 0) { Jump(d, d.Left % 2 == 0 ? -1f : 1f); d.Left--; d.Next = d.Clock + 4f; return; }
            U.Alert(d.H, "Surfers away."); End(d);
        }

        static void Jump(Drop d, float side)
        {
            Transform t = d.H.transform;
            Gone.TryGetValue(d.H, out int g); Gone[d.H] = g + 1; Menu.Dirty(); Part(d.H, side < 0f ? "Surfboard_L" : "Surfboard_R", false);
            Vector3 at = t.position + t.right * (side * 2.2f * U.M) - Vector3.up * (0.4f * U.M);
            var m = new Man { Anchor = U.Geo(new Vector3(at.x, 0f, at.z)), Goal = d.Beach, From = d.H, Side = side < 0f ? "left" : "right", Phase = side < 0f ? 0f : 31f, Heading = t.eulerAngles.y, Off = side * 14f };
            m.P = new Vector3(0f, at.y * U.Metres, 0f); m.V = Quaternion.Euler(0f, t.eulerAngles.y, 0f) * new Vector3(side * 1.8f, 0.8f, d.Speed);
            m.F = Figures.New(side < 0f ? 0 : 1, d.H); Men.Add(m);
            Plugin.Log("Surfer in the air, " + m.Side + " side");
        }

        /// <summary>P: metres from the anchor (x, height, z).</summary>
        static bool Go(Man m, float dt)
        {
            if (m.F == null) return false;
            m.T += dt; Vector3 o = m.Anchor.ToUnity(); o.y = 0f;
            if (m.State == 0)
            {
                m.V.y -= 9.81f * dt; m.P += m.V * dt; float sea = U.Sea(o.x + m.P.x * U.M, o.z + m.P.z * U.M) * U.Metres;
                m.F.Pose("jump"); m.F.Put(o + m.P * U.M, 0f, m.Heading, 0f);
                if (m.P.y <= sea - 0.3f) { m.State = 1; m.T = 0f; m.F.Show(false); Figures.Splash(o + new Vector3(m.P.x, sea, m.P.z) * U.M); }
                return true;
            }
            if (m.State == 3) { m.F.Put(o + m.P * U.M, 0f, m.Heading, 0f); return true; }
            Vector3 goal = (m.Goal.ToUnity() - o) * U.Metres; goal.y = 0f; Vector3 to = goal - new Vector3(m.P.x, 0f, m.P.z); float dist = to.magnitude;
            if (m.State == 1)
            {
                // under, then up beside the board
                if (m.T < 3f) return true;
                m.State = 2; m.T = 0f; m.F.Show(true);
            }
            if ((m.Check -= dt) <= 0f)
            {
                m.Check = 20f;
                if (Beach(o + new Vector3(m.P.x, 0f, m.P.z) * U.M, out Vector3 b, out _)) m.Goal = U.Geo(b);
            }
            int ss = U.SeaState; float v = Logic.SurfSpeed(m.T, dist, ss, m.Phase, out bool stands);
            m.V.x = Mathf.MoveTowards(m.V.x, v, 1.6f * dt);                              // V.x: way through the water
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + (stands ? 22f * Mathf.Sin(m.T * 0.55f + m.Phase) : 0f) + (dist > 120f ? Mathf.Clamp(m.Off, -10f, 10f) : 0f);
            float turn = Mathf.DeltaAngle(m.Heading, want), step = Mathf.Clamp(turn, -40f * dt, 40f * dt); m.Heading += step;
            Vector3 f = Quaternion.Euler(0f, m.Heading, 0f) * Vector3.forward; m.P += f * (m.V.x * dt);
            Vector3 w = o + new Vector3(m.P.x, 0f, m.P.z) * U.M; float g = U.Ground(w);
            if (g > 0.15f || dist < 2f && g > -1.2f)
            {
                m.State = 3; m.P.y = Mathf.Max(g, 0f); m.F.Pose("beach"); m.F.Put(o + m.P * U.M, 0f, m.Heading, 0f);
                if (m.From != null && m.From.IsPlayerObject) U.Alert(m.From, "Surfer ashore. Charlie don't surf!");
                Plugin.Log("Surfer ashore after " + m.T.ToString("0") + " s"); return true;
            }
            float half = 1.0f * U.M, bow = U.Sea(w.x + f.x * half, w.z + f.z * half), aft = U.Sea(w.x - f.x * half, w.z - f.z * half), y = (bow + aft) / 2f;
            float k = float.IsNaN(m.Y) ? 1f : 1f - Mathf.Exp(-7f * dt);
            m.Y = float.IsNaN(m.Y) ? y : Mathf.Lerp(m.Y, y, k); m.Pitch = Mathf.Lerp(m.Pitch, Mathf.Clamp(-Mathf.Atan2(bow - aft, 2f * half) * Mathf.Rad2Deg, -25f, 25f) + (stands ? -4f : 0f), k);
            m.Roll = Mathf.Lerp(m.Roll, stands && dt > 0f ? Mathf.Clamp(-step / dt * 0.6f, -18f, 18f) : 0f, k);
            m.F.Pose(stands ? "ride" : (int)(m.T * 1.6f) % 2 == 0 ? "paddle1" : "paddle2");
            m.F.Put(new Vector3(w.x, m.Y, w.z), m.Pitch, m.Heading, m.Roll);
            return true;
        }
    }
}
