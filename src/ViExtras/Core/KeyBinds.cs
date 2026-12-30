
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;

namespace ViExtras
{
    /// <summary>
    /// ViExtras.ini [Keys]: the keyboard keys that were fixed in the code, each one rebindable (any Keys name, a
    /// modifier as "N, Shift"; None = no key). A pad keeps GTA's own buttons (the context button, the d-pad, A / B).
    /// HUD OPTIONS > KEYS changes them in game (Config.SetLine, then Reload), and they take at once: every read goes
    /// through here.
    ///   Interact          E        sit, pet a dog, the stash bag's and the trunk's USE in their lists (the prompts
    ///                              GTA6Hud draws and reads, pick up / fuel / bag, follow GTA6Hud [KeyRemap] E)
    ///   ListUp / ListDown Up/Down  the stash bag's and the trunk's lists
    ///   ListAccept        Return   the same lists' USE, as well as Interact
    ///   ListBack          Back     the stash bag's list: close
    ///   TrunkSwap         R        the trunk's second action
    ///   HotwireUp / HotwireDown             W / S    the hotwire's left wire
    ///   HotwireRightUp / HotwireRightDown   Up / Down   the right wire on keys (used when HotwireMouse = False, and
    ///                                                   as well as the mouse when it's True)
    ///   HotwireMouse      True     the mouse (up / down) turns the right wire
    /// </summary>
    internal static class KeyBinds
    {
        public const string S = "Keys";

        // name -> default
        public static readonly Dictionary<string, Keys> Defaults = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
        {
            ["Interact"] = Keys.E,
            ["ListUp"] = Keys.Up,
            ["ListDown"] = Keys.Down,
            ["ListAccept"] = Keys.Return,
            ["ListBack"] = Keys.Back,
            ["TrunkSwap"] = Keys.R,
            ["HotwireUp"] = Keys.W,
            ["HotwireDown"] = Keys.S,
            ["HotwireRightUp"] = Keys.Up,
            ["HotwireRightDown"] = Keys.Down,
        };

        private static readonly Dictionary<string, Keys> Cache = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);
        private static int _mouse = -1;

        /// <summary>The key bound to name in [Keys] (its default when the line isn't there or doesn't parse).</summary>
        public static Keys Get(string name)
        {
            if (Cache.TryGetValue(name, out Keys k)) return k;
            Keys def = Defaults.TryGetValue(name, out Keys d) ? d : Keys.None;
            k = Parse(Config.Get(S, name, def.ToString()), def);
            Cache[name] = k;
            return k;
        }

        /// <summary>The Interact key as the prompts show it ("E" by default).</summary>
        public static string InteractLabel => Show(Get("Interact"));

        /// <summary>HotwireMouse: the mouse turns the hotwire's right wire.</summary>
        public static bool HotwireMouse
        {
            get
            {
                if (_mouse < 0) _mouse = Config.Get(S, "HotwireMouse", true) ? 1 : 0;
                return _mouse == 1;
            }
        }

        /// <summary>Read again from the file (after HUD OPTIONS > KEYS wrote one).</summary>
        public static void Reload()
        {
            Cache.Clear();
            _mouse = -1;
        }

        public static Keys Parse(string text, Keys fallback) => TryParse(text, out Keys k) ? k : fallback;

        /// <summary>A key name: any Keys name ("E", "Return", "N, Shift"); a bare digit is that digit key (GTA6Hud writes
        /// "5"), and any other number is refused (Enum.TryParse would take it as a raw code, 1 = the left mouse button).</summary>
        public static bool TryParse(string text, out Keys k)
        {
            k = Keys.None;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim();
            if (t.Length == 1 && char.IsDigit(t[0])) { k = Keys.D0 + (t[0] - '0'); return true; }
            bool number = true;
            foreach (char c in t) if (!char.IsDigit(c) && c != '-' && c != '+' && c != ' ') { number = false; break; }
            return !number && Enum.TryParse(t, true, out k);
        }

        /// <summary>The bound key held now (its modifiers too, when it has any). None is never down, and nothing is
        /// while HUD OPTIONS is open (a key being bound there doesn't also sit the player down).</summary>
        public static bool Down(string name) => !HudOptionsBridge.IsOpen && IsDown(Get(name));

        public static bool IsDown(Keys k)
        {
            if (k == Keys.None) return false;
            Keys code = k & Keys.KeyCode, mods = k & Keys.Modifiers;
            if (!KeyDown(code)) return false;
            if ((mods & Keys.Shift) != 0 && !KeyDown(Keys.ShiftKey)) return false;
            if ((mods & Keys.Control) != 0 && !KeyDown(Keys.ControlKey)) return false;
            if ((mods & Keys.Alt) != 0 && !KeyDown(Keys.Menu)) return false;
            return true;
        }

        // the generic modifier keys also match their left / right ones
        private static bool KeyDown(Keys code)
        {
            switch (code)
            {
                case Keys.ShiftKey: return Game.IsKeyPressed(Keys.ShiftKey) || Game.IsKeyPressed(Keys.LShiftKey) || Game.IsKeyPressed(Keys.RShiftKey);
                case Keys.ControlKey: return Game.IsKeyPressed(Keys.ControlKey) || Game.IsKeyPressed(Keys.LControlKey) || Game.IsKeyPressed(Keys.RControlKey);
                case Keys.Menu: return Game.IsKeyPressed(Keys.Menu) || Game.IsKeyPressed(Keys.LMenu) || Game.IsKeyPressed(Keys.RMenu);
                default: return Game.IsKeyPressed(code);
            }
        }

        /// <summary>A key as the menu shows it: "E", "N + SHIFT", "LCONTROL", "NONE".</summary>
        public static string Show(Keys k)
        {
            if (k == Keys.None) return "NONE";
            Keys code = k & Keys.KeyCode, mods = k & Keys.Modifiers;
            string s;
            if (code >= Keys.D0 && code <= Keys.D9) s = ((int)(code - Keys.D0)).ToString();
            else if (code >= Keys.NumPad0 && code <= Keys.NumPad9) s = "NUM " + (int)(code - Keys.NumPad0);
            else
            {
                switch (code)
                {
                    case Keys.Return: s = "ENTER"; break;
                    case Keys.Back: s = "BACKSPACE"; break;
                    case Keys.Escape: s = "ESC"; break;
                    case Keys.ShiftKey: s = "SHIFT"; break;
                    case Keys.ControlKey: s = "CTRL"; break;
                    case Keys.Menu: s = "ALT"; break;
                    case Keys.LShiftKey: s = "LEFT SHIFT"; break;
                    case Keys.RShiftKey: s = "RIGHT SHIFT"; break;
                    case Keys.LControlKey: s = "LEFT CTRL"; break;
                    case Keys.RControlKey: s = "RIGHT CTRL"; break;
                    case Keys.LMenu: s = "LEFT ALT"; break;
                    case Keys.RMenu: s = "RIGHT ALT"; break;
                    case Keys.Next: s = "PAGE DOWN"; break;
                    case Keys.Prior: s = "PAGE UP"; break;
                    case Keys.Capital: s = "CAPS LOCK"; break;
                    case Keys.Oemtilde: s = "`"; break;
                    case Keys.OemMinus: s = "-"; break;
                    case Keys.Oemplus: s = "="; break;
                    case Keys.OemOpenBrackets: s = "["; break;
                    case Keys.OemCloseBrackets: s = "]"; break;
                    case Keys.OemSemicolon: s = ";"; break;
                    case Keys.OemQuotes: s = "'"; break;
                    case Keys.Oemcomma: s = ","; break;
                    case Keys.OemPeriod: s = "."; break;
                    case Keys.OemQuestion: s = "/"; break;
                    case Keys.OemPipe: case Keys.OemBackslash: s = "\\"; break;
                    default: s = code.ToString().ToUpperInvariant(); break;
                }
            }
            if ((mods & Keys.Shift) != 0) s += " + SHIFT";
            if ((mods & Keys.Control) != 0) s += " + CTRL";
            if ((mods & Keys.Alt) != 0) s += " + ALT";
            return s;
        }
    }
}
