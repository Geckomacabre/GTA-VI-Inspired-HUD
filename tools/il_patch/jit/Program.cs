// JIT-compiles every method of the named types in a patched GTA6Hud.dll, outside the game, so a broken IL body shows
// up before the game tries it. The DLL's folder needs ScriptHookVDotNet3.dll and LemonUI.SHVDN3.dll beside it.
//   jit <GTA6Hud.dll> <type> [type...]
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

static class Program
{
    static int Main(string[] args)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(args[0]));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string p = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Assembly asm = Assembly.LoadFrom(args[0]);
        int ok = 0, bad = 0;
        foreach (string name in args.Skip(1))
        {
            Type t = asm.GetType(name, true);
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (m.IsAbstract || m.ContainsGenericParameters) continue;
                try { RuntimeHelpers.PrepareMethod(m.MethodHandle); ok++; }
                catch (Exception ex) { bad++; Console.WriteLine("FAIL " + name + "." + m.Name + ": " + ex.GetType().Name + ": " + ex.Message); }
            }
        }
        Console.WriteLine(ok + " compiled, " + bad + " failed");
        return bad == 0 ? 0 : 1;
    }
}
