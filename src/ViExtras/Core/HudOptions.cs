// HUD OPTIONS, drawn by ViExtras: every switch in one menu, opened on its own key (3.0 toggles).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// The one in-game menu for every switch (HudMenu.Rows(): this mod's, GTA6Hud's and the packs'), in pages: Hud,
    /// Menus, Map, Phone, Gameplay, Keys, Branding, Packs. ViExtras draws it, so it opens even with GTA6Hud's hold-V menu
    /// turned off ([SettingsMenu] Enabled = False there), and nobody is locked out of the switches.
    ///
    /// Opens and closes on [HudOptions] Key (F9: no GTA V key, and not V, M or F10, which GTA6Hud uses; read on each
    /// press, so a new one from the KEYS page takes at once), or when
    /// GTA6Hud's hold-Back menu asks (its "All options" row calls HudMenu.OpenOptions() by reflection): that is the pad
    /// way in. [HudOptions] PadCombo = DpadLeft adds d-pad Left held 1 s, on foot only (in a car it is the radio); off by
    /// default. L3 + R3 is not used: it is GTA V's special ability. In the menu: up / down picks a row, left / right, Q / E ([HudOptions] PagePrev / PageNext) or LB / RB the page,
    /// Enter (A) changes the row, Backspace / Esc (B) closes. The player can still walk, drive and look; every other
    /// control waits while it's open.
    ///
    /// KEYS: Enter (A) on a row, then the next key pressed is written to that row's line (a modifier alone, such as
    /// Left Ctrl, when it is let go with no other key; Shift / Ctrl / Alt held with a key make "N, Shift"). Esc (B)
    /// cancels.
    ///
    /// Each row shows its value and how it takes: at once, "(restart)" (the scripts reloaded or the game restarted),
    /// or "(install)" (ViSetup, game closed). GTA6Hud's rows go into GTA6Hud.ini, which it re-reads on change (step 54;
    /// until then F10).
    /// </summary>
    public sealed class HudOptions : Script
    {
        // layout, canvas px at 1080p
        private const float X = 96f, Top = 118f, Wd = 700f, RowH = 40f, TitleSize = 38f, TabSize = 19f, RowSize = 22f, SmallSize = 16f;
        private const int Visible = 14;
        private const int HoldOpenMs = 1000, RepeatFirstMs = 380, RepeatMs = 85, ValuesMs = 500;
        private static readonly Color Panel = Color.FromArgb(214, 10, 8, 16);
        private static readonly Color Pink = Color.FromArgb(255, 244, 122, 190);
        private static readonly Color White = Color.FromArgb(255, 246, 240, 246);
        private static readonly Color Grey = Color.FromArgb(255, 150, 144, 156);
        private static readonly Color Orange = Color.FromArgb(255, 255, 178, 96);

        // controls (GTA's frontend set: the same on keyboard and pad)
        private const int CUp = 188, CDown = 187, CLeft = 189, CRight = 190, CAccept = 201, CCancel = 202, CLb = 205, CRb = 206,
            CPause = 199, CPauseAlt = 200;
        private static readonly int[] Keep = { 1, 2, 30, 31, 32, 33, 34, 35, 59, 60, 71, 72, 76 };   // look, move, steer, throttle, brake, handbrake

        private readonly bool _padCombo;
        // KEYS: the row waiting for its new key; armed once Enter / A that chose it is let go
        private string _capture;
        private bool _armed, _cancel;
        private Keys _got = Keys.None, _mod = Keys.None;
        private long _capturedAt;   // the menu ignores its own controls a moment after (the Esc or Enter just bound)
        private bool _open, _keyHit, _comboUsed, _broken;
        private bool _prevHit, _nextHit;   // [HudOptions] PagePrev / PageNext pressed (keyboard)
        private long _comboSince = -1, _valuesAt;
        private int _page, _row, _scroll;
        private int _held = -1;
        private long _heldAt, _repeatAt;
        private string[][] _all;
        private readonly List<string[]> _shown = new List<string[]>();
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        /// <summary>HUD OPTIONS is open (other ViExtras parts can stand back; GTA6Hud reads HudOptionsBridge.IsOpen).</summary>
        internal static bool IsOpen
        {
            get => HudOptionsBridge.IsOpen;
            private set => HudOptionsBridge.IsOpen = value;
        }

        private readonly bool _respectTyping;

        public HudOptions()
        {
            Paths.Init(this);
            // False (default) or DpadLeft; an older True (L3 + R3) reads as False
            _padCombo = string.Equals(Config.Get("HudOptions", "PadCombo", "False").Trim(), "DpadLeft", StringComparison.OrdinalIgnoreCase);
            _respectTyping = Config.Get("HudOptions", "RespectTyping", true);
            KeyDown += OnKeyDown;
            KeyUp += OnKeyUp;
            Tick += OnTick;
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (_capture != null)
            {
                if (!_armed) return;
                if (e.KeyCode == Keys.Escape) { _cancel = true; return; }
                if (IsModifier(e.KeyCode)) { _mod = Side(e.KeyCode); return; }
                _mod = Keys.None;
                _got = e.KeyData;
                return;
            }
            Keys k = KeyBinds.Parse(Config.Get("HudOptions", "Key", "F9"), Keys.F9);
            if (Hit(k, e)) _keyHit = true;
            else if (_open && Hit(HudOptionsApi.PagePrev, e)) _prevHit = true;
            else if (_open && Hit(HudOptionsApi.PageNext, e)) _nextHit = true;
        }

        private static bool Hit(Keys k, KeyEventArgs e)
        {
            Keys code = k & Keys.KeyCode, mods = k & Keys.Modifiers;
            return k != Keys.None && e.KeyCode == code && (e.Modifiers & mods) == mods;
        }

        // a modifier let go with no other key: that modifier is the key (Left Ctrl for crouch)
        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (_capture == null || !_armed || _mod == Keys.None || !IsModifier(e.KeyCode)) return;
            _got = _mod;
            _mod = Keys.None;
        }

        private static bool IsModifier(Keys c) =>
            c == Keys.ShiftKey || c == Keys.ControlKey || c == Keys.Menu || c == Keys.LShiftKey || c == Keys.RShiftKey
            || c == Keys.LControlKey || c == Keys.RControlKey || c == Keys.LMenu || c == Keys.RMenu;

        // the event says ShiftKey / ControlKey / Menu: which side is down
        private static Keys Side(Keys c)
        {
            switch (c)
            {
                case Keys.ShiftKey: return Game.IsKeyPressed(Keys.RShiftKey) ? Keys.RShiftKey : Keys.LShiftKey;
                case Keys.ControlKey: return Game.IsKeyPressed(Keys.RControlKey) ? Keys.RControlKey : Keys.LControlKey;
                case Keys.Menu: return Game.IsKeyPressed(Keys.RMenu) ? Keys.RMenu : Keys.LMenu;
                default: return c;
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_broken) return;
            try
            {
                bool can = GameReady.Now && !Game.IsPaused && !Game.IsLoading;
                // GTA6Hud's "All options" row: kept until the menu can open (a pause or loading screen in between)
                bool asked = can && HudOptionsBridge.OpenRequested;
                if (asked) HudOptionsBridge.OpenRequested = false;
                bool toggle = _keyHit || (asked && !_open);
                _keyHit = false;
                if (_padCombo && Combo() && !_open) toggle = true;   // opens only: held Left in the menu turns pages
                if (can && _respectTyping && (toggle || _open) && Function.Call<int>(Hash.UPDATE_ONSCREEN_KEYBOARD) == 0)
                {
                    _prevHit = _nextHit = false;
                    can = false;
                }
                if (!can) { if (_open) Close(); return; }
                if (toggle) { if (_open) Close(); else Open(); }
                if (!_open) return;
                Controls();
                if (!_open) return;
                Draw();
            }
            catch (Exception ex)
            {
                _broken = true;
                IsOpen = false;
                Log.Write("HudOptions", "stopped: " + ex);
            }
        }

        // d-pad Left held HoldOpenMs on a pad, on foot: once per hold.
        private bool Combo()
        {
            Ped me = Game.Player.Character;
            if (Game.LastInputMethod != InputMethod.GamePad || me == null || !me.Exists() || me.IsInVehicle()) { _comboSince = -1; _comboUsed = false; return false; }
            bool both = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, CLeft);
            if (!both) { _comboSince = -1; _comboUsed = false; return false; }
            long now = RealTime.Ms;
            if (_comboSince < 0) _comboSince = now;
            if (_comboUsed || now - _comboSince < HoldOpenMs) return false;
            _comboUsed = true;
            return true;
        }

        private void Open()
        {
            _prevHit = _nextHit = false;
            _all = HudMenu.Rows();
            _open = IsOpen = true;
            Page(_page);
            Log.Write("HudOptions", "open");
        }

        private void Close()
        {
            _open = IsOpen = false;
            _held = -1;
            _capture = null;
        }

        private void Capture(string row)
        {
            _capture = row;
            _armed = _cancel = false;
            _got = _mod = Keys.None;
        }

        // KEYS: waiting for the key; nothing else in the menu moves meanwhile
        private void CaptureTick()
        {
            if (!_armed)
            {
                if (!Game.IsKeyPressed(Keys.Return) && !Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, CAccept)) _armed = true;
                return;
            }
            if (_cancel || (Game.LastInputMethod == InputMethod.GamePad && Just(CCancel))) { _capture = null; _valuesAt = 0; _capturedAt = RealTime.Ms; return; }
            if (_got == Keys.None) return;
            HudMenu.SetKey(_capture, _got.ToString());
            _capture = null;
            _capturedAt = RealTime.Ms;
            _valuesAt = 0;
        }

        private void Page(int page)
        {
            int n = HudMenu.Pages.Length;
            _page = ((page % n) + n) % n;
            _shown.Clear();
            foreach (string[] r in _all) if (r[1] == HudMenu.Pages[_page]) _shown.Add(r);
            _row = 0;
            _scroll = 0;
            _valuesAt = 0;
        }

        private void Controls()
        {
            Game.DisableAllControlsThisFrame();
            foreach (int c in Keep) Function.Call(Hash.ENABLE_CONTROL_ACTION, 0, c, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, CPause, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, CPauseAlt, true);

            bool prev = _prevHit, next = _nextHit;
            _prevHit = _nextHit = false;
            if (_capture != null) { CaptureTick(); return; }
            if (RealTime.Ms - _capturedAt < 300) return;
            if (Just(CCancel)) { Close(); return; }
            // pages: the keyboard's PagePrev / PageNext (Q / E unless rebound), the pad's LB / RB, or left / right.
            // LB / RB only on a pad: on the keyboard GTA puts them on Q / E, which would undo a rebind.
            bool pad = Game.LastInputMethod == InputMethod.GamePad;
            if (prev || (pad && Just(CLb)) || Repeat(CLeft)) Page(_page - 1);
            else if (next || (pad && Just(CRb)) || Repeat(CRight)) Page(_page + 1);
            if (_shown.Count == 0) return;
            if (Repeat(CUp)) _row = (_row + _shown.Count - 1) % _shown.Count;
            else if (Repeat(CDown)) _row = (_row + 1) % _shown.Count;
            if (Just(CAccept))
            {
                if (HudMenu.IsKeyRow(_shown[_row][0])) Capture(_shown[_row][0]);
                else HudMenu.Toggle(_shown[_row][0]);
                _valuesAt = 0;
            }
            if (_row < _scroll) _scroll = _row;
            if (_row >= _scroll + Visible) _scroll = _row - Visible + 1;
        }

        private static bool Just(int c) => Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, c);

        // A press, then again while it's held (RepeatFirstMs, then every RepeatMs)
        private bool Repeat(int c)
        {
            long now = RealTime.Ms;
            if (Just(c)) { _held = c; _heldAt = now; _repeatAt = now + RepeatFirstMs; return true; }
            if (_held != c) return false;
            if (!Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, c)) { _held = -1; return false; }
            if (now < _repeatAt) return false;
            _repeatAt = now + RepeatMs;
            return true;
        }

        private void Draw()
        {
            long now = RealTime.Ms;
            if (now - _valuesAt > ValuesMs)
            {
                _valuesAt = now;
                _values.Clear();
                for (int i = _scroll; i < Math.Min(_shown.Count, _scroll + Visible); i++) _values[_shown[i][0]] = HudMenu.Value(_shown[i][0]);
            }

            int rows = Math.Min(Visible, _shown.Count);
            float tabsY = Top + 58f, listY = tabsY + 44f, footY = listY + Math.Max(rows, 1) * RowH + 12f;
            float h = footY + 74f - Top;
            Canvas.Rect(X, Top, Wd, h, Panel);
            Canvas.Rect(X, Top, 4f, h, Pink);

            Say("HUD OPTIONS", X + 28f, Top + 12f, TitleSize, White, TextFace.Display, TextAlign.Left, 0.04f);

            // the page tabs
            float tx = X + 28f;
            for (int i = 0; i < HudMenu.Pages.Length; i++)
            {
                string name = HudMenu.Pages[i].ToUpperInvariant();
                float w = Width(name, TabSize, TextFace.Display, 0.06f);
                bool on = i == _page;
                if (on) Canvas.Rect(tx - 6f, tabsY + 30f, w + 12f, 3f, Pink);
                Say(name, tx, tabsY, TabSize, on ? White : Grey, TextFace.Display, TextAlign.Left, 0.06f);
                tx += w + 16f;
            }

            // the rows
            for (int i = 0; i < rows; i++)
            {
                int at = _scroll + i;
                string[] r = _shown[at];
                float y = listY + i * RowH;
                bool sel = at == _row;
                if (sel) { Canvas.Rect(X + 12f, y, Wd - 24f, RowH - 4f, Color.FromArgb(70, Pink)); Canvas.Rect(X + 12f, y, 3f, RowH - 4f, Pink); }
                float ty = y + (RowH - 4f - TextKit.LineHeightNormal(TextFace.Body, RowSize)) * 0.5f;
                Say(r[2], X + 28f, ty, RowSize, sel ? White : Color.FromArgb(230, White), TextFace.Body, TextAlign.Left, 0.02f);
                string tag = Tag(r[3]);
                if (tag != null)
                {
                    float lw = Width(r[2], RowSize, TextFace.Body, 0.02f);
                    Say(tag, X + 36f + lw, ty + 4f, SmallSize, Grey, TextFace.Body, TextAlign.Left, 0f);
                }
                _values.TryGetValue(r[0], out string v);
                if (r[0] == _capture) v = "PRESS A KEY";
                if (!string.IsNullOrEmpty(v)) Say(v, X + Wd - 28f, ty, RowSize, ValueColour(v), TextFace.Body, TextAlign.Right, 0.02f);
            }
            if (_shown.Count > Visible)
            {
                float bar = Visible * RowH, th = bar * Visible / _shown.Count, tyy = listY + bar * _scroll / _shown.Count;
                Canvas.Rect(X + Wd - 10f, listY, 3f, bar, Color.FromArgb(60, White));
                Canvas.Rect(X + Wd - 10f, tyy, 3f, th, Pink);
            }

            // the selected row's note, then the keys
            string note = _shown.Count > 0 ? HudMenu.Note(_shown[_row][0]) : null;
            if (note != null) Say(note, X + 28f, footY, SmallSize, Orange, TextFace.Body, TextAlign.Left, 0.04f);
            bool pad = Game.LastInputMethod == InputMethod.GamePad;
            string keys = _capture != null ? (pad ? "PRESS THE NEW KEY ON THE KEYBOARD    B  CANCEL" : "PRESS THE NEW KEY    ESC  CANCEL")
                        : pad ? "D-PAD  ROW    LB / RB  PAGE    A  CHANGE    B  CLOSE"
                              : "UP / DOWN  ROW    " + KeyBinds.Show(HudOptionsApi.PagePrev) + " / " + KeyBinds.Show(HudOptionsApi.PageNext) + "  PAGE    ENTER  CHANGE    ESC  CLOSE";
            Say(keys, X + 28f, footY + 30f, SmallSize, Grey, TextFace.Body, TextAlign.Left, 0.04f);
        }

        private static void Say(string s, float x, float top, float size, Color color, TextFace face, TextAlign align, float spacingEm)
        {
            TextKit.Draw(s, face, size, x, top + (TextKit.LineHeightNormal(face, size) - size) * 0.5f, color, align, false, spacingEm);
        }

        private static float Width(string s, float size, TextFace face, float spacingEm) => TextKit.Measure(s, face, size, spacingEm);

        private static string Tag(string kind)
        {
            switch (kind)
            {
                case "restart": return "(restart)";
                case "install": return "(install)";
                default: return null;
            }
        }

        private static Color ValueColour(string v) =>
            v == "PRESS A KEY" ? Orange : v == "OFF" || v.StartsWith("GTA V") ? Grey : v == "ON" || v == "VI" ? Pink : White;
    }
}
