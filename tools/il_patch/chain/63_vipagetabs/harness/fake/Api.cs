// A stand-in for ViExtras.HudOptionsApi v1 (same member signatures), counting calls.
namespace ViExtras
{
    public static class HudOptionsApi
    {
        public static int Version => 1;
        public static int Rev;
        public static int Revision => Rev;
        public static int RowsCalls, ValueCalls, NoteCalls;
        public static string LastSetKey;
        public static string[] PageNames() => new[] { "HUD", "MENUS", "MAP", "PHONE", "GAMEPLAY", "KEYS", "BRANDING", "PACKS" };
        public static string[][] PageRows(int page)
        {
            RowsCalls++;
            if (page != 0) return new string[0][];
            return new[] {
                new[] { "CROSSHAIR", "CROSSHAIR", "", "change" },
                new[] { "G6:Hud/StatusBars", "STATUS BARS", "", "change" },
                new[] { "G6:Hud/Money", "MONEY", "(restart)", "change" },
                new[] { "KEY:ViExtras.ini/HudOptions/PagePrev|Q", "HUD OPTIONS: PAGE LEFT", "", "key" },
                new[] { "INFO:x", "ABOUT", "", "none" },
                new[] { "THROW", "BAD ROW", "", "change" } };
        }
        public static string Value(string key) { ValueCalls++; if (key == "THROW") throw new System.InvalidOperationException("boom"); return key == "CROSSHAIR" ? "ON" : "VI"; }
        public static int Tone(string v) => 0;
        public static string Note(string key) { NoteCalls++; return "note " + key; }
        public static int Activate(string key) => key.StartsWith("KEY:") ? 1 : key.StartsWith("INFO:") ? 2 : 0;
        public static bool SetKey(string key, string keyName) { LastSetKey = key + "=" + keyName; return true; }
        public static string[] PageKeys() => new[] { "Q", "E, Shift" };
    }
}
