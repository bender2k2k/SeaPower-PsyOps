using System;
using System.Collections.Generic;
using Noesis;
using SeaPower;
using SeapowerUI;

namespace PsyOps
{
    /// <summary>
    /// Native windows: the game's own Window control (Noesis), hosted like the air group or damage control windows,
    /// so they have the game's look, take the mouse and the keyboard like the game's windows and stop the game's
    /// hotkeys while a text field has the focus. Controls are built in code with the game's styles.
    /// From our earlier Staff Commands, cut to what this mod needs.
    /// </summary>
    internal static class NUi
    {
        static WindowHost Host => Singleton<WindowHostManager>.InstanceExists() ? Singleton<WindowHostManager>.Instance.CurrentHost : null;

        /// <summary>The game's window layer is there (main menu, editor or mission).</summary>
        public static bool Available => Host != null;

        public static SeapowerUI.Window Window(string title, double width, double height, float x, float y)
        {
            var w = new SeapowerUI.Window();
            w.Header = title;
            w.Width = (float)width; w.Height = (float)height;
            w.X = x; w.Y = y;
            w.Draggable = true;
            w.CanResize = true;
            // a local value wins over the style: the window can always be made narrow (texts wrap) and short
            w.MinWidth = 280; w.MinHeight = 160;
            w.Closable = true;
            w.CloseAction = new DelegateCommand((object _) => Close(w));
            return w;
        }

        public static bool IsOpen(SeapowerUI.Window w) { var h = Host; return w != null && h != null && h.Windows.Contains(w); }

        public static bool Open(SeapowerUI.Window w)
        {
            var h = Host;
            if (h == null || w == null) return false;
            if (!Hooked.Contains(w)) { Hooked.Add(w); w.Loaded += (s, e) => { ApplyChrome(w); FitWindow(w); }; w.Resized += (s, e) => FitWindow(w); }
            if (!h.Windows.Contains(w)) h.Windows.Add(w);
            FitWindow(w);
            return true;
        }

        // ------------------------------------------------------------------ text wrapping
        // The game's window host measures its content with unlimited width, so a TextBlock never wraps by itself:
        // every text gets the width of the window as its MaxWidth (again when the window is resized), and check
        // boxes get a wrapping text as their content.

        static int _sizeLogs;
        static void LogSize(SeapowerUI.Window w, string what)
        {
            if (_sizeLogs++ > 40) return;
            try
            {
                var c = w.Content as FrameworkElement;
                Plugin.Log($"UI: window '{w.Header}' {what}: width {w.Width:0} actual {w.ActualWidth:0} min {w.MinWidth:0} max {w.MaxWidth:0}, content desired {(c != null ? c.DesiredSize.Width.ToString("0") : "?")} actual {(c != null ? c.ActualWidth.ToString("0") : "?")}");
            }
            catch { }
        }

        /// <summary>Make every text in the window wrap at the window's width.</summary>
        public static void FitWindow(SeapowerUI.Window w)
        {
            if (w == null) return;
            try
            {
                // the width set by us or by the resize handle (the actual width can lag behind the content)
                double width = !float.IsNaN(w.Width) && w.Width > 0 ? w.Width : w.ActualWidth;
                if (double.IsNaN(width) || width <= 0) return;
                if (w.Content is UIElement u) u.ClipToBounds = true;
                Fit(w.Content as UIElement, width - RightRoom);
            }
            catch { }
        }

        /// <summary>Make every text under e wrap at maxW (a tab of the mission editor, for instance).</summary>
        /// <summary>Room kept free on the right of the texts: frame, margins, the vertical scroll bar and button padding.</summary>
        public const double RightRoom = 80;

        public static void Fit(UIElement e, double maxW)
        {
            if (e == null || maxW < 60) return;
            switch (e)
            {
                case TextBlock t:
                    t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = (float)maxW; break;
                case TextBox tb:
                    tb.MaxWidth = (float)maxW; break;
                case ComboBox cb:
                    cb.MaxWidth = (float)maxW; break;
                case StackPanel sp when sp.Orientation == Orientation.Horizontal && sp.Children.Count > 1:
                    // a row: the texts share the width with the controls next to them
                    {
                        int others = 0;
                        foreach (var c in sp.Children) if (!(c is TextBlock)) others++;
                        double tw = Math.Max(100, maxW - 120 * others);
                        foreach (var c in sp.Children) Fit(c as UIElement, c is TextBlock ? tw : Math.Max(100, maxW - 60));
                    }
                    break;
                case Panel p:
                    foreach (var c in p.Children) Fit(c as UIElement, maxW);
                    break;
                case Decorator d:
                    Fit(d.Child, maxW - 12); break;
                case ContentControl cc:
                    if (cc.Content is string str && cc is CheckBox)
                        cc.Content = new TextBlock { Text = str, TextWrapping = TextWrapping.Wrap, MaxWidth = (float)(maxW - 28) };
                    else if (cc.Content is TextBlock ct && cc is CheckBox) ct.MaxWidth = (float)(maxW - 28);
                    else if (cc.Content is string bs && cc is Button)
                        cc.Content = new TextBlock { Text = bs, TextWrapping = TextWrapping.Wrap, MaxWidth = (float)(maxW - 20) };
                    else if (cc.Content is TextBlock bt && cc is Button) bt.MaxWidth = (float)(maxW - 20);
                    else Fit(cc.Content as UIElement, maxW - 8);
                    break;
            }
        }

        // ------------------------------------------------------------------ window look in the mission editor
        // The mission editor's interface does not have the style of the game's windows: there a window would have no
        // frame, background or title bar. The template is taken from a window of the main menu or of a battle
        // (a hidden probe window at start-up) and given to the windows opened in the editor.

        static readonly HashSet<SeapowerUI.Window> Hooked = new HashSet<SeapowerUI.Window>();
        static ControlTemplate _template;
        static SeapowerUI.Window _probe;

        static bool InEditor()
        {
            try
            {
                var t = HarmonyLib.AccessTools.TypeByName("SeapowerUI.ViewModels.MissionEditorViewModel");
                var inst = t != null ? HarmonyLib.AccessTools.Field(t, "Instance")?.GetValue(null) : null;
                if (inst == null) return false;
                // the field is static: it stays set after leaving the editor; the editor is open only if its view is in the scene
                var v = HarmonyLib.AccessTools.TypeByName("SeapowerUI.MissionEditorView");
                var vi = v != null ? HarmonyLib.AccessTools.Property(v, "Instance")?.GetValue(null) ?? HarmonyLib.AccessTools.Field(v, "Instance")?.GetValue(null) : null;
                return vi is FrameworkElement fe && fe.IsLoaded;
            }
            catch { return false; }
        }

        static void ApplyChrome(SeapowerUI.Window w)
        {
            try
            {
                if (InEditor())
                {
                    if (_template != null && w.Template != _template) { w.Template = _template; Plugin.Log("UI: window style of the game applied in the mission editor"); }
                    else if (_template == null && w.Content is UIElement c && !(c is Border bd && bd.Tag as string == "nui-bg"))
                        // style not captured yet: at least a dark background, so that the text is readable
                        w.Content = new Border { Tag = "nui-bg", Child = c, Background = new SolidColorBrush(Color.FromArgb(240, 38, 40, 44)), Padding = new Thickness(6, 6, 6, 6) };
                }
                else if (_template == null && w.Template != null) { _template = w.Template; Plugin.Log("UI: window style of the game captured"); }
            }
            catch (Exception e) { Plugin.Log("UI chrome: " + e.Message); }
        }

        /// <summary>Called until it succeeds: opens an invisible window outside the editor to capture the game's window style.</summary>
        public static void Prime()
        {
            if (_template != null || _probe != null || !Available || InEditor()) return;
            try
            {
                _probe = Window("probe", 10, 10, -5000f, -5000f);
                _probe.Opacity = 0f; _probe.IsHitTestVisible = false;
                _probe.Loaded += (s, e) =>
                {
                    try { if (_template == null && _probe.Template != null) { _template = _probe.Template; Plugin.Log("UI: window style of the game captured"); } } catch { }
                    var p = _probe; _probe = null;
                    try { Host?.Windows.Remove(p); } catch { }
                };
                Host.Windows.Add(_probe);
            }
            catch (Exception e) { Plugin.Log("UI probe: " + e.Message); _probe = null; }
        }

        public static bool Primed => _template != null;

        public static void Close(SeapowerUI.Window w)
        {
            var h = Host;
            if (h != null && w != null && h.Windows.Contains(w)) h.Windows.Remove(w);
            Typing(false);
        }

        public static void Toggle(SeapowerUI.Window w) { if (IsOpen(w)) Close(w); else Open(w); }

        // ------------------------------------------------------------------ controls

        static readonly Thickness Gap = new Thickness(2, 2, 2, 2);

        public static TextBlock Text(string text, bool bold = false, double size = 0, bool wrap = true)
        {
            var t = new TextBlock { Text = text ?? "", Margin = Gap, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
            if (bold) t.FontWeight = FontWeight.Bold;
            if (size > 0) t.FontSize = (float)size;
            return t;
        }

        public static TextBlock Header(string text)
        {
            var t = Text(text, true);
            t.Margin = new Thickness(2, 10, 2, 2);
            return t;
        }

        public static Button Button(string text, Action click)
        {
            var b = new Button { Content = text, Margin = Gap, Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (s, e) => { try { click?.Invoke(); } catch (Exception ex) { Plugin.Log("UI: " + ex.Message); } };
            return b;
        }

        /// <summary>Text field: while it has the focus the game's hotkeys are off (like the game's own fields).</summary>
        public static TextBox Field(string value, double width, Action<string> changed, bool multiline = false, double height = 0)
        {
            var t = new TextBox { Text = value ?? "", Width = (float)width, Margin = Gap };
            if (multiline)
            {
                t.AcceptsReturn = true;
                t.TextWrapping = TextWrapping.Wrap;
                t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                if (height > 0) t.Height = (float)height;
            }
            t.TextChanged += (s, e) => { try { changed?.Invoke(t.Text); } catch { } };
            t.GotFocus += (s, e) => Typing(true, t);
            t.LostFocus += (s, e) => Typing(false);
            return t;
        }

        /// <summary>Masked field (API keys).</summary>
        public static PasswordBox Password(string value, double width, Action<string> changed)
        {
            var t = new PasswordBox { Password = value ?? "", Width = (float)width, Margin = Gap };
            t.PasswordChanged += (s, e) => { try { changed?.Invoke(t.Password); } catch { } };
            t.GotFocus += (s, e) => Typing(true, t);
            t.LostFocus += (s, e) => Typing(false);
            return t;
        }

        /// <summary>Read-only text area that can be selected and copied (reports, logs). Fills the space it gets.</summary>
        public static TextBox ReadOnly(string text, double fontSize = 0)
        {
            var t = new TextBox { Text = text ?? "", IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Margin = Gap };
            t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            if (fontSize > 0) t.FontSize = (float)fontSize;
            return t;
        }

        public static CheckBox Check(string text, bool value, Action<bool> changed)
        {
            var c = new CheckBox { Content = text, IsChecked = value, Margin = Gap };
            c.Checked += (s, e) => changed?.Invoke(true);
            c.Unchecked += (s, e) => changed?.Invoke(false);
            return c;
        }

        public static ComboBox Combo(IList<string> items, int selected, Action<int> changed, double width = 0)
        {
            var c = new ComboBox { Margin = Gap };
            if (width > 0) c.Width = (float)width;
            foreach (var i in items) c.Items.Add(i);
            if (items.Count > 0) c.SelectedIndex = Math.Max(0, Math.Min(items.Count - 1, selected));
            // the event also fires when the control is loaded or its items are set: only real changes count, never re-entrantly
            int last = c.SelectedIndex; bool inside = false;
            c.SelectionChanged += (s, e) =>
            {
                int now = c.SelectedIndex;
                if (inside || now == last || now < 0) return;
                last = now; inside = true;
                try { changed?.Invoke(now); } catch (Exception ex) { Plugin.Log("UI: " + ex.Message); }
                finally { inside = false; }
            };
            return c;
        }

        /// <summary>Label followed by a control on one line.</summary>
        public static StackPanel Labeled(string label, UIElement control)
        {
            var p = Row();
            var t = Text(label, wrap: false); t.VerticalAlignment = VerticalAlignment.Center;
            p.Children.Add(t); p.Children.Add(control);
            return p;
        }

        public static StackPanel Row(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) if (i != null) p.Children.Add(i);
            return p;
        }

        public static WrapPanel Wrap(params UIElement[] items)
        {
            var p = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) if (i != null) p.Children.Add(i);
            return p;
        }

        public static StackPanel Column(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(4, 4, 4, 4) };
            foreach (var i in items) if (i != null) p.Children.Add(i);
            return p;
        }

        public static ScrollViewer Scroll(UIElement content)
        {
            return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        }

        /// <summary>A row of buttons acting as tabs; the selected one is marked.</summary>
        public static StackPanel Tabs(string[] labels, int selected, Action<int> choose)
        {
            var p = Row();
            for (int i = 0; i < labels.Length; i++)
            {
                int k = i;
                var b = Button(i == selected ? "[ " + labels[i] + " ]" : labels[i], () => choose(k));
                p.Children.Add(b);
            }
            return p;
        }

        // ------------------------------------------------------------------ keyboard

        static bool _typing;
        public static bool IsTyping => _typing;

        /// <summary>The game's hotkeys stop while one of our fields has the focus (InputHandler.typingActive, as the game does).</summary>
        static void Typing(bool on, UIElement el = null)
        {
            _typing = on;
            try
            {
                if (!Singleton<InputHandler>.InstanceExists()) return;
                var ih = Singleton<InputHandler>.Instance;
                ih.typingActive = on;
                if (on && el != null) TypingElement?.SetValue(ih, el);
            }
            catch { }
        }

        static readonly System.Reflection.FieldInfo TypingElement = typeof(InputHandler).GetField("typingElement", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
    }
}
