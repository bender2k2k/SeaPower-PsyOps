using System;
using SeaPower;
using UnityEngine;

namespace PsyOps
{
    internal sealed class Runner : MonoBehaviour
    {
        object _mission; bool _live; float _err;

        void Awake() { Music.Host = this; }

        void Update()
        {
            if (!Plugin.Enabled.Value) return;
            try
            {
                ObjectsManager om = Singleton<ObjectsManager>.InstanceExists() ? Singleton<ObjectsManager>.Instance : null;
                bool live = om != null && om._listOfAllUnits != null && om._listOfAllUnits.Count > 0 && Globals._mainGameViewModel != null;
                if (!live || Globals._playerTaskforce != _mission)
                {
                    if (_live) { SongWindow.Close(); Air.Reset(); Fear.Reset(); Surfers.Reset(); }
                    _live = live; _mission = live ? Globals._playerTaskforce : null; if (!live) return;
                    Plugin.Log("Mission started, song of the mod: " + (Music.RideFile() ?? "missing"));
                }
                SongWindow.Tick(); Menu.Refresh(); Air.Tick();
                float dt = GameTime.deltaTime; if (dt <= 0f || GameTime.IsPaused()) return;
                Air.Ai(dt, om._listOfAllUnits); Fear.Tick(dt, om._listOfAllUnits); Surfers.Tick(dt);
            }
            catch (Exception e) { if (Time.unscaledTime > _err) { _err = Time.unscaledTime + 10f; Plugin.Log("Runner: " + e); } }
        }
    }
}
