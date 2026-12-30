// See il_check.csproj.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Program
{
    static int Main(string[] a)
    {
        if (a.Length >= 2 && a[0] == "access") return Access(a[1], a.Skip(2).ToArray());
        if (a.Length >= 3 && a[0] == "cycles") return Cycles(a[1], a[2]);
        if (a.Length >= 2 && a[0] == "wrappers") return Wrappers(a[1]);
        if (a.Length >= 3 && a[0] == "types") return Types(a[1], a[2], a.Skip(3).ToArray());
        Console.Error.WriteLine("il_check access <dll> [ref dirs] | il_check cycles <patched> <baseline>");
        return -1;
    }

    static ModuleDefinition Read(string path, string[] dirs)
    {
        var r = new DefaultAssemblyResolver();
        foreach (string d in dirs) r.AddSearchDirectory(d);
        r.AddSearchDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)));
        return ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = r });
    }

    static IEnumerable<TypeDefinition> All(ModuleDefinition m)
    {
        var s = new Stack<TypeDefinition>(m.Types);
        while (s.Count > 0) { var t = s.Pop(); yield return t; foreach (var n in t.NestedTypes) s.Push(n); }
    }

    // a type and the types it is nested in
    static bool Within(TypeDefinition inner, TypeDefinition outer)
    {
        for (var t = inner; t != null; t = t.DeclaringType) if (t == outer) return true;
        return false;
    }

    static bool Derives(TypeDefinition t, TypeDefinition b)
    {
        for (var x = t; x != null; x = x.BaseType?.Resolve()) if (x == b) return true;
        return false;
    }

    // may code in "from" use a member of "owner" with this access?
    static bool Allowed(TypeDefinition from, TypeDefinition owner, bool sameModule, bool isPrivate, bool isFamily, bool isAssembly, bool isFamOrAsm, bool isFamAndAsm, bool isPublic)
    {
        if (isPublic) return true;
        if (isPrivate) return Within(from, owner);
        if (isAssembly) return sameModule;
        bool fam = false;
        for (var t = from; t != null; t = t.DeclaringType) if (Derives(t, owner)) fam = true;
        if (isFamily) return fam || Within(from, owner);
        if (isFamOrAsm) return sameModule || fam;
        if (isFamAndAsm) return sameModule && fam;
        return true;
    }

    static int Access(string path, string[] dirs)
    {
        var mod = Read(path, dirs);
        int bad = 0, checkedRefs = 0;
        var seen = new HashSet<string>();
        foreach (var t in All(mod))
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    TypeDefinition owner = null; string what = null; bool ok = true;
                    try
                    {
                        if (i.Operand is FieldReference fr)
                        {
                            var f = fr.Resolve(); if (f == null) { Console.WriteLine("UNRESOLVED field " + fr.FullName + " in " + t.Name + "." + m.Name); bad++; continue; }
                            owner = f.DeclaringType; what = "field " + f.DeclaringType.Name + "." + f.Name;
                            ok = Allowed(t, owner, f.Module == mod, f.IsPrivate, f.IsFamily, f.IsAssembly, f.IsFamilyOrAssembly, f.IsFamilyAndAssembly, f.IsPublic);
                        }
                        else if (i.Operand is MethodReference mr)
                        {
                            if (mr.DeclaringType is ArrayType) continue;   // T[,].Get/Set/Address: runtime methods, always public
                            var d = mr.Resolve(); if (d == null) { Console.WriteLine("UNRESOLVED method " + mr.FullName + " in " + t.Name + "." + m.Name); bad++; continue; }
                            owner = d.DeclaringType; what = "method " + d.DeclaringType.Name + "." + d.Name;
                            ok = Allowed(t, owner, d.Module == mod, d.IsPrivate, d.IsFamily, d.IsAssembly, d.IsFamilyOrAssembly, d.IsFamilyAndAssembly, d.IsPublic);
                        }
                        else continue;
                    }
                    catch (Exception ex) { Console.WriteLine("can't resolve in " + t.Name + "." + m.Name + ": " + ex.Message); bad++; continue; }
                    checkedRefs++;
                    // the type itself must be reachable too (a private nested type from outside)
                    if (ok && owner != null)
                        for (var o = owner; o != null && ok; o = o.DeclaringType)
                            if (o.IsNested && (o.IsNestedPrivate) && !Within(t, o.DeclaringType)) ok = false;
                    if (ok) continue;
                    string key = t.FullName + "." + m.Name + " -> " + what;
                    if (seen.Add(key)) { Console.WriteLine("ACCESS " + key); bad++; }
                }
        Console.WriteLine($"access: {checkedRefs} references checked, {bad} not allowed");
        return bad;
    }

    // every kept original XCore next to a wrapper X (the chain's ViCore__X): X must call XCore, and XCore must not call X
    static int Wrappers(string path)
    {
        var mod = Read(path, new string[0]);
        int ok = 0, bad = 0;
        foreach (var t in All(mod))
            foreach (var core in t.Methods.Where(m => m.Name.EndsWith("Core") && m.Name.Length > 4 && m.HasBody))
            {
                string x = core.Name.Substring(0, core.Name.Length - 4);
                var w = t.Methods.FirstOrDefault(m => m.Name == x && m.HasBody && m.Parameters.Count == core.Parameters.Count);
                if (w == null) continue;
                bool callsCore = w.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == core.Name && r.DeclaringType.Name == t.Name);
                bool coreBack = core.Body.Instructions.Any(i => (i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt) && i.Operand is MethodReference r && r.Name == x && r.DeclaringType.Name == t.Name);
                if (callsCore && !coreBack) { ok++; continue; }
                bad++;
                Console.WriteLine("WRAPPER " + t.Name + "." + x + (callsCore ? "" : " does not call " + core.Name) + (coreBack ? "; " + core.Name + " calls " + x + " back" : ""));
            }
        Console.WriteLine($"wrappers: {ok + bad} wrapper/Core pairs, {ok} call their Core and are not called back, {bad} wrong");
        return bad;
    }

    // ---- types: a call's argument whose producer's type can't be the parameter's (an InputArgument passed as an
    // InputArgument[]: the b8bf24ad AccessViolation). Producers found on straight-line IL; only what can be told is judged.
    // Counted per (method, callee, argument) and compared with the baseline DLL: new ones fail.
    static TypeReference Produced(Instruction p, MethodDefinition m)
    {
        switch (p.OpCode.Code)
        {
            case Code.Call: case Code.Callvirt: return ((MethodReference)p.Operand).ReturnType;
            case Code.Newobj: return ((MethodReference)p.Operand).DeclaringType;
            case Code.Newarr: return new ArrayType((TypeReference)p.Operand);
            case Code.Ldstr: return m.Module.TypeSystem.String;
            case Code.Ldfld: case Code.Ldsfld: return ((FieldReference)p.Operand).FieldType;
            case Code.Castclass: case Code.Isinst: return (TypeReference)p.Operand;
            case Code.Ldloc: case Code.Ldloc_S: return ((VariableDefinition)p.Operand).VariableType;
            case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3:
                return m.Body.Variables[p.OpCode.Code - Code.Ldloc_0].VariableType;
            default: return null;
        }
    }

    static bool Generic(TypeReference t)
    {
        if (t == null) return true;
        if (t.IsGenericParameter) return true;
        if (t is TypeSpecification ts) return Generic(ts.ElementType) || (t is GenericInstanceType g && g.GenericArguments.Any(Generic));
        return false;
    }

    // false only when it surely can't be
    static bool Fits(TypeReference src, TypeReference dst)
    {
        if (Generic(src) || Generic(dst)) return true;
        if (src.IsByReference || dst.IsByReference || src.IsPointer || dst.IsPointer) return true;
        if (dst.FullName == "System.Object" || src.FullName == dst.FullName) return true;
        if (dst.IsArray != src.IsArray)
            return !dst.IsArray && (dst.FullName == "System.Array" || dst.FullName.StartsWith("System.Collections"));
        if (dst.IsArray) return Fits(((ArrayType)src).ElementType, ((ArrayType)dst).ElementType);
        TypeDefinition s, d;
        try { s = src.Resolve(); d = dst.Resolve(); } catch { return true; }
        if (s == null || d == null) return true;
        if (s.IsValueType != d.IsValueType) return d.FullName == "System.ValueType" || d.IsInterface;
        if (s.IsValueType) return true;   // int32 / enum / bool on the IL stack: not judged
        if (d.IsInterface) return true;   // not judged
        for (var x = s; x != null; )
        {
            if (x.FullName == d.FullName) return true;
            try { x = x.BaseType?.Resolve(); } catch { return true; }
        }
        return false;
    }

    static Dictionary<string, int> TypeFaults(string path, string[] dirs, bool print)
    {
        var mod = Read(path, dirs);
        var r = new Dictionary<string, int>();
        foreach (var t in All(mod))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                var targets = StackArgs.Targets(m.Body);
                foreach (var i in m.Body.Instructions)
                {
                    if (!(i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt || i.OpCode.Code == Code.Newobj) || !(i.Operand is MethodReference mr)) continue;
                    bool self = mr.HasThis && i.OpCode.Code != Code.Newobj;
                    int n = mr.Parameters.Count + (self ? 1 : 0);
                    if (n == 0) continue;
                    var prod = StackArgs.Producers(i, n, targets);
                    if (prod == null) continue;
                    for (int a = 0; a < n; a++)
                    {
                        TypeReference want = self ? (a == 0 ? mr.DeclaringType : mr.Parameters[a - 1].ParameterType) : mr.Parameters[a].ParameterType;
                        if (self && a == 0) continue;   // this: value-type receivers etc., not judged
                        var got = Produced(prod[a], m);
                        if (got == null || Fits(got, want)) continue;
                        string k = t.FullName + "." + m.Name + " -> " + mr.DeclaringType.Name + "." + mr.Name + " arg " + a + ": " + got.FullName + " for " + want.FullName;
                        r.TryGetValue(k, out int c); r[k] = c + 1;
                    }
                }
            }
        return r;
    }

    static int Types(string patched, string baseline, string[] dirs)
    {
        var a = TypeFaults(patched, dirs, true);
        var b = TypeFaults(baseline, dirs, false);
        int bad = 0, sites = 0;
        foreach (var kv in a.OrderBy(x => x.Key))
        {
            b.TryGetValue(kv.Key, out int was);
            if (kv.Value <= was) continue;
            bad++; sites += kv.Value - was;
            if (bad <= 25) Console.WriteLine("TYPE " + kv.Key + (kv.Value - was > 1 ? " x" + (kv.Value - was) : ""));
        }
        Console.WriteLine($"types: {a.Values.Sum()} argument mismatches in the patched DLL, {b.Values.Sum()} in the baseline, {sites} new at {bad} places");
        return bad;
    }

    static string Id(MethodReference m) => m.DeclaringType.FullName + "::" + m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")";

    static List<List<string>> Sccs(ModuleDefinition mod)
    {
        var g = new Dictionary<string, HashSet<string>>();
        // a call to another assembly's virtual method can land in this module's override of it (a LemonUI element's Draw):
        // edges to every override here with that name and parameter count
        var overrides = new Dictionary<string, List<string>>();
        foreach (var t in All(mod))
            foreach (var m in t.Methods.Where(x => x.IsVirtual && x.HasBody))
            {
                string k = m.Name.Substring(m.Name.LastIndexOf('.') + 1) + "/" + m.Parameters.Count;
                if (!overrides.TryGetValue(k, out var l)) overrides[k] = l = new List<string>();
                l.Add(Id(m));
            }
        foreach (var t in All(mod))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                var from = Id(m);
                if (!g.TryGetValue(from, out var set)) g[from] = set = new HashSet<string>();
                foreach (var i in m.Body.Instructions)
                {
                    if (!(i.Operand is MethodReference mr)) continue;
                    if (mr is GenericInstanceMethod gm) mr = gm.ElementMethod;
                    var dt = mr.DeclaringType; if (dt is GenericInstanceType gt) dt = gt.ElementType;
                    if (dt.Scope != mod && dt.Module != mod)
                    {
                        if (mr.HasThis && overrides.TryGetValue(mr.Name + "/" + mr.Parameters.Count, out var ov))
                        {
                            MethodDefinition ext = null; try { ext = mr.Resolve(); } catch { }
                            if (ext == null || ext.IsVirtual) foreach (var o in ov) set.Add(o);
                        }
                        continue;
                    }
                    MethodDefinition d = null; try { d = mr.Resolve(); } catch { }
                    if (d != null && d.Module == mod) set.Add(Id(d));
                }
            }
        // Tarjan
        int index = 0; var idx = new Dictionary<string, int>(); var low = new Dictionary<string, int>();
        var st = new Stack<string>(); var on = new HashSet<string>(); var res = new List<List<string>>();
        void Visit(string v)
        {
            idx[v] = low[v] = index++; st.Push(v); on.Add(v);
            if (g.TryGetValue(v, out var outs))
                foreach (var w in outs)
                {
                    if (!idx.ContainsKey(w)) { Visit(w); low[v] = Math.Min(low[v], low[w]); }
                    else if (on.Contains(w)) low[v] = Math.Min(low[v], idx[w]);
                }
            if (low[v] == idx[v])
            {
                var c = new List<string>(); string x;
                do { x = st.Pop(); on.Remove(x); c.Add(x); } while (x != v);
                if (c.Count > 1 || (g.TryGetValue(v, out var o2) && o2.Contains(v))) res.Add(c);
            }
        }
        var t2 = new System.Threading.Thread(() => { foreach (var v in g.Keys.ToList()) if (!idx.ContainsKey(v)) Visit(v); }, 256 * 1024 * 1024);
        t2.Start(); t2.Join();
        return res;
    }

    static int Cycles(string patched, string baseline)
    {
        var a = Sccs(Read(patched, new string[0]));
        var b = Sccs(Read(baseline, new string[0]));
        var known = new HashSet<string>(b.Select(c => string.Join("|", c.OrderBy(x => x))));
        var baseMembers = new HashSet<string>(b.SelectMany(c => c));
        int bad = 0;
        foreach (var c in a)
        {
            string k = string.Join("|", c.OrderBy(x => x));
            if (known.Contains(k)) { Console.WriteLine("known cycle: " + string.Join("  ", c.OrderBy(x => x).Take(6).Select(x => x.Substring(0, x.IndexOf('('))))); continue; }
            // a known cycle that only grew by a wrapper is still news: show it
            bad++;
            Console.WriteLine("NEW CYCLE (" + c.Count + " methods" + (c.Any(baseMembers.Contains) ? ", grown from a baseline one" : "") + "):");
            foreach (var x in c.OrderBy(x => x).Take(12)) Console.WriteLine("    " + x);
        }
        Console.WriteLine($"cycles: {a.Count} in the patched DLL, {b.Count} in the baseline, {bad} new");
        return bad;
    }
}
