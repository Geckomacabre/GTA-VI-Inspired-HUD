// HUD OPTIONS for other mods: the pages and rows of ViExtras' menu, ready to draw (GTA6Hud's pause Settings page, step 61).
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ViExtras
{
    /// <summary>
    /// The bridge for GTA6Hud's pause menu (and any other caller), by reflection: BCL types only, every member static.
    /// It wraps HudMenu, so the caller needs to know nothing about row keys, kinds or files. It doesn't open or need
    /// ViExtras' own F9 menu, and it is safe with the game paused.
    ///
    /// Use: Version (missing type = no ViExtras or an older one); PageNames(); PageRows(page) = { key, label, tag, action };
    /// Value(key) / Tone(value) / Note(key) to draw; Activate(key) on Enter / A / a click (1 = capture a key, then
    /// SetKey); PageKeys() = the keyboard page keys. Cache Value per visible row; re-read when Revision changes, the
    /// page changes, or every 500 ms (Value reads the ini files).
    /// </summary>
    public static class HudOptionsApi
    {
        private static int _revision;

        /// <summary>1: the members below.</summary>
        public static int Version => 1;

        /// <summary>Goes up on every change made through this API, HUD OPTIONS (F9) or HudMenu.</summary>
        public static int Revision => _revision;

        /// <summary>Called by HudMenu after each change.</summary>
        public static void Changed() => System.Threading.Interlocked.Increment(ref _revision);

        /// <summary>The page titles, upper case, in order ("HUD", "MENUS", ... "PACKS").</summary>
        public static string[] PageNames()
        {
            var n = new string[HudMenu.Pages.Length];
            for (int i = 0; i < n.Length; i++) n[i] = HudMenu.Pages[i].ToUpperInvariant();
            return n;
        }

        /// <summary>
        /// The page's rows in order, each { key, label, tag, action }: tag "" / "(restart)" / "(install)"; action
        /// "change" (toggle or cycle), "key" (asks for a key) or "none" (info). Empty for a page that doesn't exist.
        /// </summary>
        public static string[][] PageRows(int page)
        {
            if (page < 0 || page >= HudMenu.Pages.Length) return new string[0][];
            string name = HudMenu.Pages[page];
            var list = new List<string[]>();
            foreach (string[] r in HudMenu.Rows())
                if (r[1] == name) list.Add(new[] { r[0], r[2], Tag(r[3]), Action(r[0], r[3]) });
            return list.ToArray();
        }

        /// <summary>The row's value text, upper case ("ON", "OFF", "VI", "GTA V", "120%", "N, SHIFT", ...).</summary>
        public static string Value(string key) => key == null ? "" : HudMenu.Value(key);

        /// <summary>0 normal (white), 1 on (pink: ON, VI), 2 off (grey: OFF, GTA V...). The F9 menu's colours.</summary>
        public static int Tone(string value)
        {
            if (string.IsNullOrEmpty(value)) return 0;
            if (value == "ON" || value == "VI") return 1;
            if (value == "OFF" || value.StartsWith("GTA V")) return 2;
            return 0;
        }

        public static string Note(string key) => key == null ? null : HudMenu.Note(key);

        /// <summary>
        /// Enter / A / a click on the row. 0 = changed (toggled, or cycled to the next value: re-read Value); 1 = a
        /// key row (show "PRESS A KEY", capture the next key, then SetKey; Esc / B cancels); 2 = nothing (info).
        /// </summary>
        public static int Activate(string key)
        {
            if (key == null) return 2;
            if (HudMenu.IsKeyRow(key)) return 1;
            if (IsInfo(key) || NeedsHook(key)) return 2;
            HudMenu.Toggle(key);
            return 0;
        }

        /// <summary>
        /// A key row's new key: keyName = System.Windows.Forms.Keys.ToString() of the key with its modifiers ("N, Shift"),
        /// or "None" for no key. One line written; true when it was.
        /// </summary>
        public static bool SetKey(string key, string keyName)
        {
            if (!HudMenu.IsKeyRow(key) || string.IsNullOrWhiteSpace(keyName)) return false;
            if (!string.Equals(keyName.Trim(), "None", StringComparison.OrdinalIgnoreCase) && !KeyBinds.TryParse(keyName, out Keys _)) return false;
            int before = _revision;
            HudMenu.SetKey(key, keyName.Trim());
            return _revision != before;
        }

        /// <summary>{ previous page, next page }: the keyboard keys in [HudOptions] PagePrev / PageNext ("Q" / "E").</summary>
        public static string[] PageKeys() => new[] { PagePrev.ToString(), PageNext.ToString() };

        // ---- for HUD OPTIONS (F9)

        internal static Keys PagePrev => KeyBinds.Parse(Config.Get("HudOptions", "PagePrev", "Q"), Keys.Q);
        internal static Keys PageNext => KeyBinds.Parse(Config.Get("HudOptions", "PageNext", "E"), Keys.E);

        private static bool IsInfo(string key) => key.StartsWith("INFO:");

        // a G6X row (GTA6Hud's options hook only) while the hook isn't there: nothing to change
        private static bool NeedsHook(string key) => key.StartsWith("G6X:") && !G6Hook.Present;

        private static string Tag(string kind)
        {
            switch (kind)
            {
                case "restart": return "(restart)";
                case "install": return "(install)";
                default: return "";
            }
        }

        private static string Action(string key, string kind)
        {
            if (HudMenu.IsKeyRow(key)) return "key";
            if (kind == "info" || IsInfo(key) || NeedsHook(key)) return "none";
            return "change";
        }
    }
}
