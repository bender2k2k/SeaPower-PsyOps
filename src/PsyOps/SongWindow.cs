using System;
using System.Collections.Generic;
using System.IO;
using Noesis;
using SeaPower;

namespace PsyOps
{
    /// <summary>"Choose song...": a window of the game, with the folders of the computer and a field for a web address.</summary>
    internal static class SongWindow
    {
        static SeapowerUI.Window _w;
        static ObjectBase _for;
        static string _dir, _web = "", _msg = "";

        public static void Open(ObjectBase o)
        {
            _for = o; _msg = "";
            if (string.IsNullOrEmpty(_dir)) _dir = Directory.Exists(Plugin.LastFolder.Value) ? Plugin.LastFolder.Value : Folder(System.Environment.SpecialFolder.MyMusic);
            if (_w == null) _w = NUi.Window("Choose song", 640, 640, 220f, 120f);
            Build(); if (!NUi.IsOpen(_w)) NUi.Open(_w);
        }

        public static void Close() { if (_w != null && NUi.IsOpen(_w)) NUi.Close(_w); _for = null; }

        /// <summary>The helicopter is gone: so is the window.</summary>
        public static void Tick() { if (_w != null && NUi.IsOpen(_w) && !U.Alive(_for)) Close(); }

        static string Folder(System.Environment.SpecialFolder f) { try { return System.Environment.GetFolderPath(f); } catch { return ""; } }

        static void Go(string dir) { _dir = dir; _msg = ""; Build(); }

        static void Play(string song) { if (U.Alive(_for)) Air.Play(_for, song); Close(); }

        static void Build()
        {
            var places = NUi.Wrap();
            void Place(string name, string dir) { if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) places.Children.Add(NUi.Button(name, () => Go(dir))); }
            Place("Music", Folder(System.Environment.SpecialFolder.MyMusic));
            Place("Desktop", Folder(System.Environment.SpecialFolder.DesktopDirectory));
            string home = Folder(System.Environment.SpecialFolder.UserProfile); if (home.Length > 0) Place("Downloads", System.IO.Path.Combine(home, "Downloads"));
            Place("Songs of the mod", System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(SongWindow).Assembly.Location) ?? "", "songs"));
            try { foreach (string d in Directory.GetLogicalDrives()) Place(d, d); } catch { }

            var list = NUi.Column();
            try
            {
                DirectoryInfo up = Directory.GetParent(_dir.TrimEnd('\\', '/').Length < 3 ? _dir : _dir.TrimEnd('\\', '/'));
                if (up != null) list.Children.Add(NUi.Button(".. (up)", () => Go(up.FullName)));
                var dirs = new List<string>(Directory.GetDirectories(_dir)); dirs.Sort(StringComparer.CurrentCultureIgnoreCase);
                int n = 0;
                foreach (string d in dirs)
                {
                    try { if ((File.GetAttributes(d) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; } catch { continue; }
                    if (n++ >= 250) break; string k = d; list.Children.Add(NUi.Button("[ " + System.IO.Path.GetFileName(d) + " ]", () => Go(k)));
                }
                var files = new List<string>(Directory.GetFiles(_dir)); files.Sort(StringComparer.CurrentCultureIgnoreCase); int m = 0;
                foreach (string f in files)
                {
                    if (!Logic.IsAudio(f)) continue;
                    if (m++ >= 400) { list.Children.Add(NUi.Text("More files than can be shown here.")); break; }
                    string k = f; list.Children.Add(NUi.Button(System.IO.Path.GetFileName(f), () => Play(k)));
                }
                if (m == 0) list.Children.Add(NUi.Text("No songs in this folder (ogg, mp3, wav, flac, m4a, aac, wma)."));
                Plugin.LastFolder.Value = _dir;
            }
            catch (Exception e) { list.Children.Add(NUi.Text("This folder cannot be opened: " + e.Message)); if (home.Length > 0) list.Children.Add(NUi.Button("Back to my files", () => Go(home))); }
            ScrollViewer scroll = NUi.Scroll(list); scroll.Height = 300; scroll.Width = 600; scroll.HorizontalAlignment = HorizontalAlignment.Left;

            TextBox field = NUi.Field(_web, 440, s => _web = s);
            var page = NUi.Column(
                NUi.Button("Ride of the Valkyries", () => Play(Music.Ride)),
                NUi.Header("From this computer"), places, NUi.Text(_dir), scroll,
                NUi.Header("From the web"),
                NUi.Text("Web radio or audio file: it plays from the helicopter. YouTube, Spotify and the like: their page opens in the Steam browser."),
                NUi.Row(field, NUi.Button("Play", Web)),
                NUi.Text(_msg),
                NUi.Row(NUi.Text("Volume", false, 0, false), NUi.Button("-", () => Turn(-0.1f)), NUi.Text((Plugin.Volume.Value * 100f).ToString("0") + "%", false, 0, false), NUi.Button("+", () => Turn(0.1f))));
            _w.Content = page; NUi.FitWindow(_w);
        }

        static void Turn(float by) { Plugin.Volume.Value = (float)Math.Round(Math.Min(1f, Math.Max(0f, Plugin.Volume.Value + by)), 1); Build(); }

        static void Web()
        {
            string a = Logic.Address(_web);
            if (a == null) { _msg = "This is not a web address."; Build(); return; }
            Play(a);
        }
    }
}
