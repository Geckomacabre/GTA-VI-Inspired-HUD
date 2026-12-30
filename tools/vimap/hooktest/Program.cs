// Runs the patched ViMinimap.dll's own Renderer.Render outside the game, by reflection: the same code the game runs for
// the map picture, the route, the wanted colour, the opacity, the marker and the north badge. No presenter, no blips.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;

static class Program
{
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static int Main(string[] args)
    {
        if (args.Length < 9) { Console.WriteLine("hooktest <ViMinimap.dll> <ViMap3D.dll> <settings folder> <out.png> x y heading unit hour [route.txt|-] [s:static=value] [t:stateField=value] ..."); return 2; }
        string dir = Path.GetDirectoryName(Path.GetFullPath(args[0]));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string p = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Assembly mm = Assembly.LoadFrom(args[0]);
        if (args[1] != "-") Assembly.LoadFrom(args[1]);
        Type M = mm.GetType("MiniMap", true), R = mm.GetType("MiniMap+Renderer", true), S = mm.GetType("MiniMap+State", true), D = mm.GetType("MiniMap+MapData", true), RT = mm.GetType("MiniMap+Route", true);
        float F(int i) { return float.Parse(args[i], CultureInfo.InvariantCulture); }
        float x = F(4), y = F(5), head = F(6), unit = F(7); int hour = (int)F(8);

        M.GetMethod("InitLog", Any).Invoke(null, new object[] { args[2] });
        M.GetMethod("InitSettings", Any).Invoke(null, new object[] { args[2] });
        object data;
        using (Stream st = (Stream)M.GetMethod("OpenResource", Any).Invoke(null, new object[] { "MiniMap.Data" }))
        {
            if (st == null) { Console.WriteLine("no MiniMap.Data resource"); return 1; }
            data = D.GetMethod("Load", Any).Invoke(null, new object[] { st });
        }
        Bitmap marker = null;
        using (Stream st = (Stream)M.GetMethod("OpenResource", Any).Invoke(null, new object[] { "Pointer.png" }))
            if (st != null) using (Image src = Image.FromStream(st)) marker = (Bitmap)R.GetMethod("PrepareMarker", Any).Invoke(null, new object[] { src });
        object r = R.GetConstructor(Any, null, new Type[] { D, typeof(Bitmap), typeof(Bitmap), typeof(Bitmap) }, null).Invoke(new object[] { data, marker, null, null });

        object state = Activator.CreateInstance(S);
        void Set(string f, object v) { FieldInfo fi = S.GetField(f, Any); if (fi == null) throw new Exception("no State." + f); fi.SetValue(state, v); }
        Set("Enabled", true); Set("Visible", true); Set("X", (double)x); Set("Y", (double)y); Set("CamHeading", head); Set("EntHeading", head); Set("Rotate", true);
        Set("Hour", hour); Set("Minute", 0); Set("Night", hour >= 20 || hour < 6); Set("RouteRemaining", -1f);
        if (args.Length > 9 && args[9] != "-")
        {
            string[] pts = File.ReadAllText(args[9]).Trim().Split(new char[] { ';', '\n', '\r', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float[] p = new float[pts.Length * 2];
            for (int i = 0; i < pts.Length; i++) { string[] c = pts[i].Split(','); p[i * 2] = float.Parse(c[0], CultureInfo.InvariantCulture); p[i * 2 + 1] = float.Parse(c[1], CultureInfo.InvariantCulture); }
            object route = Activator.CreateInstance(RT); RT.GetField("Pts", Any).SetValue(route, p);
            Array arr = Array.CreateInstance(RT, 1); arr.SetValue(route, 0);
            Set("ShowRoute", true); Set("Routes", arr);
        }
        // further arguments: s:<static field of MiniMap>=<value> and t:<State field>=<value>
        for (int i = 10; i < args.Length; i++)
        {
            if (args[i].StartsWith("p:")) continue;
            string[] kv = args[i].Substring(2).Split('=');
            bool isState = args[i].StartsWith("t:");
            FieldInfo fi = (isState ? S : M).GetField(kv[0], Any) ?? (isState ? null : R.GetField(kv[0], Any));
            if (fi == null) { Console.WriteLine("no field " + kv[0]); return 1; }
            object v = fi.FieldType == typeof(bool) ? (object)(kv[1] != "0") : fi.FieldType == typeof(int) ? (object)int.Parse(kv[1]) : fi.FieldType == typeof(double) ? (object)double.Parse(kv[1], CultureInfo.InvariantCulture) : (object)float.Parse(kv[1], CultureInfo.InvariantCulture);
            fi.SetValue(isState ? state : null, v);
        }

        object[] lay = { unit, 0, 0, 0 };
        M.GetMethod("ViLayout", Any).Invoke(null, lay);
        int pw = (int)lay[1], ph = (int)lay[2], m = (int)lay[3];
        MethodInfo render = R.GetMethod("Render", Any);
        using (Bitmap dest = new Bitmap(pw + 2 * m, ph + 2 * m, PixelFormat.Format32bppPArgb))
        {
            object[] a = { dest, state, 2.58f, unit };
            Stopwatch sw = Stopwatch.StartNew();
            render.Invoke(r, a);
            long first = sw.ElapsedMilliseconds; sw.Restart();
            int n = 40; for (int i = 0; i < n; i++) { a[1] = state; render.Invoke(r, a); }
            Console.WriteLine(pw + " x " + ph + " (+" + m + "): first " + first + " ms, then " + (sw.ElapsedMilliseconds / (double)n).ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame (whole Render)");
            dest.Save(args[3], ImageFormat.Png);
        }
        for (int i = 10; i < args.Length; i++)
        {
            if (!args[i].StartsWith("p:")) continue;        // p:<static field>: print it after the run
            FieldInfo pf = M.GetField(args[i].Substring(2), Any) ?? R.GetField(args[i].Substring(2), Any);
            Console.WriteLine(args[i].Substring(2) + " = " + (pf == null ? "(no such field)" : Convert.ToString(pf.GetValue(null), CultureInfo.InvariantCulture)));
        }
        FieldInfo fn = M.GetField("_viCityFn", Any);
        Console.WriteLine("city map bound: " + (fn != null && fn.GetValue(null) != null) + ", CityMap=" + (M.GetField("_viCityOn", Any) != null ? M.GetField("_viCityOn", Any).GetValue(null) : "n/a"));
        return 0;
    }
}
