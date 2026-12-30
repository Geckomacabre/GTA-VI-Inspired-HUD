using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
// tabstest <dir with GTA6Hud.dll + SHVDN> <fake ViExtras.dll or "none">
static class P
{
    static Type hud; static Type api; static int fails;
    const BindingFlags BF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static object F(string n) => hud.GetField(n, BF).GetValue(null);
    static void SetF(string n, object v) => hud.GetField(n, BF).SetValue(null, v);
    static object M(string n, params object[] a) => hud.GetMethod(n, BF).Invoke(null, a);
    static int A(string n) => (int)api.GetField(n, BF).GetValue(null);
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }
    static int Main(string[] a)
    {
        string dir = a[0];
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string f = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(f) ? Assembly.LoadFrom(f) : null;
        };
        try
        {
            hud = Assembly.LoadFrom(Path.Combine(dir, "GTA6Hud.dll")).GetType("GTA6Hud.GTA6Hud", true);
            if (a[1] == "none")
            {
                Check(!(bool)M("VtResolve", new object[] { null }), "no ViExtras: resolve false");
                Check((int)F("_vtState") == -1, "no ViExtras: state -1 (ON SCREEN only)");
                Check(!(bool)M("VtResolve", new object[] { null }), "no ViExtras: second resolve still false, no retry");
                return fails;
            }
            api = Assembly.LoadFrom(a[1]).GetType("ViExtras.HudOptionsApi", true);
            Check((bool)M("VtResolve", new object[] { null }), "resolve true");
            var tabs = (string[])F("_vtTabs");
            Check(tabs.Length == 9 && tabs[0] == "ON SCREEN" && tabs[1] == "HUD" && tabs[8] == "PACKS", "tabs = ON SCREEN + 8 pages: " + string.Join(",", tabs));
            SetF("_vtTab", 1);
            M("VtRefresh", new object[] { null });
            var rows = (string[][])F("_vtRows");
            Check(rows.Length == 6 && A("RowsCalls") == 1, "rows read once (hud null: no G6 filter): " + rows.Length);
            M("VtRefresh", new object[] { null });
            Check(A("RowsCalls") == 1, "cached: no re-read within 500 ms");
            api.GetField("Rev", BF).SetValue(null, 5);
            M("VtRefresh", new object[] { null });
            Check(A("RowsCalls") == 2, "Revision change re-reads");
            Thread.Sleep(550);
            M("VtRefresh", new object[] { null });
            Check(A("RowsCalls") == 3, "500 ms re-reads");
            SetF("_vtTab", 2); M("VtRefresh", new object[] { null });
            Check(A("RowsCalls") == 4 && ((string[][])F("_vtRows")).Length == 0, "tab change re-reads (empty page)");
            SetF("_vtTab", 1); M("VtRefresh", new object[] { null });
            Check((string)M("VtValue", null, 0) == "ON" && A("ValueCalls") == 1, "value read");
            Check((string)M("VtValue", null, 0) == "ON" && A("ValueCalls") == 1, "value cached");
            Check((string)M("VtValue", null, 99) == "", "value out of range = empty");
            var act = (MethodInfo)F("_vtActivateM");
            Check((int)M("VtCall", null, act, new object[] { "KEY:x" }) == 1 && (int)M("VtCall", null, act, new object[] { "INFO:x" }) == 2 && (int)M("VtCall", null, act, new object[] { "CROSSHAIR" }) == 0, "Activate 1 / 2 / 0 through VtCall");
            var sk = (MethodInfo)F("_vtSetKeyM");
            Check((bool)M("VtCall", null, sk, new object[] { "KEY:x", (Keys.N | Keys.Shift).ToString() }) && (string)api.GetField("LastSetKey", BF).GetValue(null) == "KEY:x=N, Shift", "SetKey gets 'N, Shift'");
            Check((Keys)M("VtParse", "E, Shift", Keys.E) == (Keys.E | Keys.Shift), "parse 'E, Shift'");
            Check((Keys)M("VtParse", "nonsense", Keys.Q) == Keys.Q && (Keys)M("VtParse", "", Keys.Q) == Keys.Q, "parse fallback");
            M("VtPageKeys", new object[] { null });
            Check((Keys)F("_vtPrevKey") == Keys.Q && (Keys)F("_vtNextKey") == (Keys.E | Keys.Shift), "PageKeys read");
            Check((int)M("ViTone", "ON") == 1 && (int)M("ViTone", "VI") == 1 && (int)M("ViTone", "OFF") == 2 && (int)M("ViTone", "GTA V LOOK") == 2 && (int)M("ViTone", "120%") == 0 && (int)M("ViTone", (string)null) == 0, "tone");
            // G6 filter: ON SCREEN has STATUS BARS
            Type rowT = hud.GetNestedType("PmRow", BF);
            var list = (IList)Activator.CreateInstance(typeof(System.Collections.Generic.List<>).MakeGenericType(rowT));
            object r1 = Activator.CreateInstance(rowT, true); rowT.GetField("Label").SetValue(r1, "Status Bars "); list.Add(r1);
            Check((bool)M("VtOnScreenHas", list, "STATUS BARS") && !(bool)M("VtOnScreenHas", list, "MONEY"), "G6 duplicate found by label (case / space), others kept");
            // a throwing call: off for the session, back to ON SCREEN
            Check((string)M("VtValue", null, 5) == "" && (int)F("_vtState") == -1 && (int)F("_vtTab") == 0, "throw -> state -1, tab 0");
            Check(!(bool)M("VtResolve", new object[] { null }), "after a failure resolve stays false");
            return fails;
        }
        catch (Exception ex) { Console.WriteLine("ERR " + ex); return 99; }
    }
}
