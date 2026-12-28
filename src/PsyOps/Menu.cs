using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace PsyOps
{
    /// <summary>
    /// Two more weapons in the list of a helicopter: PsyOps (click: on and off; right button: what to play) and the surfers.
    /// The right button's menu is the one the game opens on a missile's salvo: WeaponEntry.Items.
    /// </summary>
    internal static class Menu
    {
        sealed class Row { public WeakReference<WeaponEntry> E; public ObjectBase O; public bool Surf; }

        static readonly List<Row> Rows = new List<Row>();
        static readonly FieldInfo NameField = AccessTools.Field(typeof(WeaponEntry), "<Name>k__BackingField");
        static bool _dirty;

        public static void Install(Harmony h)
        {
            try { h.Patch(AccessTools.Method(typeof(ObjectEffectorsViewModel), "CreateWeaponsMenuItems"), postfix: new HarmonyMethod(typeof(Menu), nameof(Post))); }
            catch (Exception e) { Plugin.Log("Menu: " + e.Message); }
        }

        public static void Dirty() { _dirty = true; }

        static void Post(ObjectEffectorsViewModel __instance, ObjectBase objectBase, bool isWaypointEdit)
        {
            try
            {
                if (isWaypointEdit || !Plugin.Enabled.Value || objectBase == null || !objectBase.IsPlayerObject || !(objectBase is Helicopter)) return;
                ObjectBase o = objectBase;
                if (Air.HasSpeakers(o)) Add(__instance, o, false, () => Air.Toggle(o));
                if (Surfers.Aboard(o) > 0) Add(__instance, o, true, () => Surfers.Click(o));
            }
            catch (Exception e) { Plugin.Log("Menu: " + e); }
        }

        static void Add(ObjectEffectorsViewModel vm, ObjectBase o, bool surf, Action click)
        {
            var e = new WeaponEntry(o, BaseSystem.SystemType.Generic) { Command = new DelegateCommand((object _) => { try { click(); } catch (Exception x) { Plugin.Log("Click: " + x); } }) };
            var row = new Row { E = new WeakReference<WeaponEntry>(e), O = o, Surf = surf };
            if (!surf) e.Items = new TrulyObservableCollection<ContextMenuItem>();
            Fill(row, e); vm.WeaponEntries.Add(e); Rows.Add(row);
        }

        static void Fill(Row r, WeaponEntry e)
        {
            if (r.Surf)
            {
                e.Label = Surfers.Under(r.O) ? "Surfers: going in" : "Surfers"; NameField?.SetValue(e, "Surfers"); e.AmmoAmount = Surfers.Aboard(r.O); return;
            }
            bool on = Air.IsOn(r.O); string song = Air.Song(r.O);
            e.Label = on ? "PsyOps ON" : "PsyOps"; e.AmmoAmount = 1; NameField?.SetValue(e, "PsyOps: " + Music.Title(song));
            e.Items.Clear();
            void Item(string label, Action a) => e.Items.Add(new ContextMenuItem(label, null, new DelegateCommand((object _) => { try { a(); } catch (Exception x) { Plugin.Log("Item: " + x); } })));
            string Mark(string s, string t) => (string.Equals(s, song, StringComparison.OrdinalIgnoreCase) ? "> " : "") + t;
            ObjectBase o = r.O;
            if (on) Item("Stop", () => Air.Stop(o));
            Item(Mark(Music.Ride, "Ride of the Valkyries"), () => Air.Play(o, Music.Ride));
            foreach (string s in (Plugin.Recent.Value ?? "").Split('|')) if (s.Length > 0) { string pick = s; Item(Mark(s, Music.Title(s)), () => Air.Play(o, pick)); }
            if (Air.Flight().Count > 1) Item("All helicopters play", () => Air.PlayAll(o));
            Item("Choose song...", () => SongWindow.Open(o));
        }

        /// <summary>Not inside a click: the list being clicked would change under the mouse.</summary>
        public static void Refresh()
        {
            if (!_dirty) return; _dirty = false;
            for (int i = Rows.Count - 1; i >= 0; i--)
            {
                if (!Rows[i].E.TryGetTarget(out WeaponEntry e) || Rows[i].O == null) { Rows.RemoveAt(i); continue; }
                try { Fill(Rows[i], e); } catch (Exception x) { Plugin.Log("Refresh: " + x.Message); }
            }
        }
    }
}
