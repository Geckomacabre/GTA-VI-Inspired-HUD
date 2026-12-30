// GTA6Hud chain step 93 (2026-12-08, on step 92): WAiNK only scans (N21), the settings reload key from the ini (N59), and
// ViPromptFrame for ViExtras' surrender (N55): ViWainkScan.cs. Bodies replaced: UpdateWaink; DrawViBadge (kept as
// DrawViBadgeCore). ReloadKey: the KeyDown lambda's "ldc.i4.s 121" (Keys.F10) becomes "call ViReloadKeyCode()".
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Program
{
    const string Helper = "ViWainkScan";
    const string HomeType = "GTA6Hud.GTA6Hud";
    const string Marker = "_viWainkScanDone";   // a field of the helper's: there once patched
    const string CorePrefix = "ViCore__";

    static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "publicize") return Publicize(args[1], args[2], args.Skip(3).ToArray());
        if (args.Length >= 4 && args[0] == "patch") return Patch(args[1], args[2], args[3], args.Skip(4).ToArray());
        Console.Error.WriteLine("usage: patcher publicize <in> <out> | patcher patch <in> <" + Helper + ".dll> <out> [ref dirs]");
        return 2;
    }

    // The helper's VoFile/VoLoad/VoWrite/VoSync/VoStore/VoApply land in GTA6Hud and use private Clothing members
    // (_hudDir, _savedOutfit, _otherOutfit, _wearingSaved, OutfitComponents, OutfitProps, ParseList, Join): from another
    // type that is a FieldAccessException / MethodAccessException at run time. Step 26's pass: every private member used
    // from a type that may not use it becomes internal (assembly). Checked by tools\il_check access.
    static void Widen(ModuleDefinition mod)
    {
        var all = new List<TypeDefinition>(); var st = new Stack<TypeDefinition>(mod.Types);
        while (st.Count > 0) { var t = st.Pop(); all.Add(t); foreach (var n in t.NestedTypes) st.Push(n); }
        var done = new List<string>();
        foreach (var t in all)
            foreach (var m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    TypeDefinition owner = null;
                    if (i.Operand is FieldReference fr && fr.Resolve() is FieldDefinition f && f.Module == mod)
                    {
                        if (!f.IsPrivate) continue;
                        owner = f.DeclaringType;
                        if (Inside(t, owner)) continue;
                        f.Attributes = (f.Attributes & ~FieldAttributes.FieldAccessMask) | FieldAttributes.Assembly;
                        done.Add(owner.Name + "." + f.Name);
                    }
                    else if (i.Operand is MethodReference mr && !(mr.DeclaringType is ArrayType) && mr.Resolve() is MethodDefinition d && d.Module == mod)
                    {
                        if (!d.IsPrivate || d.IsVirtual) continue;
                        owner = d.DeclaringType;
                        if (Inside(t, owner)) continue;
                        d.Attributes = (d.Attributes & ~MethodAttributes.MemberAccessMask) | MethodAttributes.Assembly;
                        done.Add(owner.Name + "." + d.Name);
                    }
                }
        Console.WriteLine("made internal (used from another type): " + (done.Count == 0 ? "none" : string.Join(", ", done.Distinct())));
    }

    static bool Inside(TypeDefinition inner, TypeDefinition outer)
    {
        for (var t = inner; t != null; t = t.DeclaringType) if (t == outer) return true;
        return false;
    }

    static ReaderParameters Reader(string input, IEnumerable<string> dirs)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (string d in dirs) resolver.AddSearchDirectory(d);
        resolver.AddSearchDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(input)));
        return new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate };
    }

    static void Sizes(string method, float from, float to, int expected)
    {
        MethodDefinition m = _home.Methods.Single(x => x.Name == method);
        var hits = m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == from).ToList();
        if (hits.Count != expected) throw new Exception(method + ": " + hits.Count + " x " + from + "f, expected " + expected);
        foreach (Instruction i in hits) i.Operand = to;
        Console.WriteLine("size " + method + ": " + from + " -> " + to + " (" + hits.Count + ")");
    }

    static int Publicize(string input, string output, string[] dirs)
    {
        using (var asm = AssemblyDefinition.ReadAssembly(input, Reader(input, dirs)))
        {
            foreach (TypeDefinition t in AllTypes(asm.MainModule))
            {
                t.Attributes = (t.Attributes & ~TypeAttributes.VisibilityMask) | (t.IsNested ? TypeAttributes.NestedPublic : TypeAttributes.Public);
                foreach (FieldDefinition f in t.Fields) f.Attributes = (f.Attributes & ~FieldAttributes.FieldAccessMask) | FieldAttributes.Public;
                foreach (MethodDefinition m in t.Methods) m.Attributes = (m.Attributes & ~MethodAttributes.MemberAccessMask) | MethodAttributes.Public;
            }
            asm.Write(output);
        }
        Console.WriteLine("publicized " + input + " -> " + output);
        return 0;
    }

    static ModuleDefinition _mod;
    static TypeDefinition _home, _helper;
    static string _hudAssembly;
    static readonly Dictionary<string, MethodDefinition> _methods = new Dictionary<string, MethodDefinition>();
    static readonly Dictionary<string, FieldDefinition> _fields = new Dictionary<string, FieldDefinition>();

    static int Patch(string input, string helperPath, string output, string[] dirs)
    {
        var rp = Reader(input, dirs);
        using (var target = AssemblyDefinition.ReadAssembly(input, rp))
        using (var helperAsm = AssemblyDefinition.ReadAssembly(helperPath, rp))
        {
            _mod = target.MainModule;
            _hudAssembly = target.Name.Name;
            _home = _mod.Types.Single(t => t.FullName == HomeType);
            _helper = helperAsm.MainModule.Types.Single(t => t.FullName == Helper);
            if (_home.Fields.Any(f => f.Name == Marker)) throw new Exception("already patched");
            if (_helper.Methods.Any(m => m.Name == ".cctor")) throw new Exception("the helper has a static constructor (a field initializer?): it would be lost");
            var others = helperAsm.MainModule.Types.Where(t => t.FullName != Helper && t.FullName != "<Module>"
                && t.Namespace != "Microsoft.CodeAnalysis" && t.Namespace != "System.Runtime.CompilerServices").Concat(_helper.NestedTypes).ToList();
            if (others.Count > 0)
                throw new Exception("the helper has other types (a lambda's closure?): " + string.Join(", ", others.Select(t => t.FullName)));

            foreach (FieldDefinition f in _helper.Fields)
            {
                if (f.HasConstant) continue;
                if (_home.Fields.Any(x => x.Name == f.Name)) throw new Exception("field name taken: " + f.Name);
                var nf = new FieldDefinition(f.Name, (f.IsPublic ? FieldAttributes.Public : FieldAttributes.Private) | FieldAttributes.Static, Type(f.FieldType));
                _home.Fields.Add(nf);
                _fields[f.Name] = nf;
            }

            // ViCore__Method: keep GTA6Hud's own Method as MethodCore, before anything replaces Method's body
            var cores = new List<string>();
            foreach (MethodDefinition m in _helper.Methods.Where(x => x.Name.StartsWith(CorePrefix, StringComparison.Ordinal)))
            {
                string name = m.Name.Substring(CorePrefix.Length);
                var candidates = _home.Methods.Where(x => x.Name == name).ToList();
                if (candidates.Count != 1) throw new Exception("GTA6Hud." + name + " found " + candidates.Count + " times - check by hand");
                MethodDefinition old = candidates[0];
                if (_home.Methods.Any(x => x.Name == name + "Core")) throw new Exception("method name taken: " + name + "Core");
                var mine = m.Parameters.Select(p => Type(p.ParameterType).FullName).ToList();
                if (!old.IsStatic)
                {
                    if (mine.Count < 1 || mine[0] != _home.FullName) throw new Exception(m.Name + ": the first parameter isn't a " + _home.FullName);
                    mine.RemoveAt(0);
                }
                if (!old.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(mine)) throw new Exception(m.Name + ": parameters differ");
                if (old.ReturnType.FullName != Type(m.ReturnType).FullName) throw new Exception(m.Name + ": returns " + old.ReturnType.FullName);
                var core = new MethodDefinition(name + "Core", (old.Attributes & ~MethodAttributes.MemberAccessMask & ~MethodAttributes.Virtual & ~MethodAttributes.NewSlot) | MethodAttributes.Private, old.ReturnType);
                foreach (ParameterDefinition p in old.Parameters) core.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, p.ParameterType));
                MoveBody(old, core);
                _home.Methods.Add(core);
                _methods[m.Name] = core;
                cores.Add(name + "Core");
            }

            var pairs = new List<(MethodDefinition src, MethodDefinition dst)>();
            var replaced = new List<string>();
            foreach (MethodDefinition m in _helper.Methods.Where(x => !x.IsConstructor && !x.Name.StartsWith(CorePrefix, StringComparison.Ordinal)))
            {
                int split = m.Name.IndexOf("__", StringComparison.Ordinal);
                if (split > 0)
                {
                    TypeDefinition owner = _mod.Types.Single(t => t.FullName == "GTA6Hud." + m.Name.Substring(0, split));
                    string name = m.Name.Substring(split + 2);
                    var candidates = owner.Methods.Where(x => x.Name == name).ToList();
                    if (candidates.Count != 1) throw new Exception(owner.Name + "." + name + " found " + candidates.Count + " times - check by hand");
                    MethodDefinition old = candidates[0];
                    var mine = m.Parameters.Select(p => Type(p.ParameterType).FullName).ToList();
                    if (!old.IsStatic)
                    {
                        if (mine.Count < 1 || mine[0] != owner.FullName) throw new Exception(m.Name + ": the first parameter isn't a " + owner.FullName);
                        mine.RemoveAt(0);
                    }
                    if (!old.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(mine)) throw new Exception(m.Name + ": parameters differ");
                    if (old.ReturnType.FullName != Type(m.ReturnType).FullName) throw new Exception(m.Name + ": returns " + old.ReturnType.FullName);
                    _methods[m.Name] = old;
                    pairs.Add((m, old));
                    replaced.Add(owner.Name + "." + name);
                    continue;
                }
                if (_home.Methods.Any(x => x.Name == m.Name)) throw new Exception("method name taken: " + m.Name);
                // internal: RadioUi.DisplayName (copied from the helper) calls them
                var nm = new MethodDefinition(m.Name, MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig, Type(m.ReturnType));
                foreach (ParameterDefinition p in m.Parameters) nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, Type(p.ParameterType)));
                _home.Methods.Add(nm);
                _methods[m.Name] = nm;
                pairs.Add((m, nm));
            }
            foreach (var (src, dst) in pairs) CopyBody(src, dst);
            var ownBodies = new HashSet<MethodDefinition>(pairs.Select(q => q.dst));
            var all = AllTypes(_mod).SelectMany(ty => ty.Methods).Where(m => m.HasBody && !ownBodies.Contains(m)).ToList();


            ReloadKey();

            Widen(_mod);
            target.Write(output);
            Console.WriteLine("bodies replaced: " + string.Join(", ", replaced));
            Console.WriteLine("originals kept as: " + string.Join(", ", cores));
            Console.WriteLine("added to GTA6Hud: " + string.Join(", ", pairs.Where(p => !replaced.Contains("GTA6Hud." + p.dst.Name)).Select(p => p.dst.Name))
                + "; fields " + string.Join(", ", _fields.Keys));
        }
        return 0;
    }

    // In <methods>: the calls to <owner>.<name> (with <argc> parameters if given, and <pick> true for the call
    // instruction) go to the helper's static <to>, whose parameters must be exactly the call's stack: exactly <expect>.
    static void Redirect(List<MethodDefinition> methods, string owner, string name, Func<Instruction, bool> pick, int? argc, string to, int expect)
    {
        MethodDefinition dst = _methods[to];
        int n = 0;
        foreach (MethodDefinition m in methods)
            foreach (Instruction i in m.Body.Instructions.ToList())
            {
                if ((i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt) || !(i.Operand is MethodReference r)) continue;
                if (r.Name != name || r.DeclaringType.FullName != owner || r is GenericInstanceMethod) continue;
                if (argc.HasValue && r.Parameters.Count != argc.Value) continue;
                if (pick != null && !pick(i)) continue;
                var stack = new List<string>();
                if (r.HasThis) stack.Add(r.DeclaringType.FullName);
                stack.AddRange(r.Parameters.Select(q => q.ParameterType.FullName));
                var mine = dst.Parameters.Select(q => q.ParameterType.FullName).ToList();
                if (!stack.SequenceEqual(mine) || r.ReturnType.FullName != dst.ReturnType.FullName)
                    throw new Exception(to + ": (" + string.Join(", ", mine) + ") is not the stack of " + r.FullName);
                i.OpCode = OpCodes.Call;
                i.Operand = dst;
                n++;
            }
        if (expect >= 0 ? n != expect : n == 0) throw new Exception(to + ": " + n + " calls redirected, expected " + (expect >= 0 ? expect.ToString() : "some"));
        dst.Attributes = (dst.Attributes & ~MethodAttributes.MemberAccessMask) | MethodAttributes.Assembly;
        Console.WriteLine(to + ": " + n + " calls");
    }

    // step 93: the one method that compares KeyEventArgs.KeyCode with 121 (Keys.F10) and reloads the settings (calls
    // ViUsLoad): that constant becomes "call ViReloadKeyCode()" (an int; -1 = None, never equal).
    static void ReloadKey()
    {
        MethodDefinition to = _methods["ViReloadKeyCode"];
        var hits = new List<Instruction>();
        foreach (MethodDefinition m in AllTypes(_mod).SelectMany(t => t.Methods).Where(m => m.HasBody))
        {
            bool reloads = m.Body.Instructions.Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference r && r.Name == "ViUsLoad");
            if (!reloads) continue;
            foreach (Instruction i in m.Body.Instructions)
                if (i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference r && r.Name == "get_KeyCode"
                    && i.Next != null && i.Next.OpCode == OpCodes.Ldc_I4_S && (sbyte)i.Next.Operand == 121)
                    hits.Add(i.Next);
        }
        if (hits.Count != 1) throw new Exception("ReloadKey: KeyCode == F10 found " + hits.Count + " times, expected 1");
        hits[0].OpCode = OpCodes.Call;
        hits[0].Operand = to;
        Console.WriteLine("ReloadKey: " + hits[0]);
    }

    // step 92: in the one method that calls ViPinBlip, "call Color::get_White" just before that call (the colour argument
    // A(Color.White, a)) becomes "<the MapBlip local>.Tint": the loader of the "ldfld MapBlip::Sprite" before it, then
    // "ldfld MapBlip::Tint". Exactly one place.
    static void TintToPin()
    {
        MethodDefinition pin = _home.Methods.Single(m => m.Name == "ViPinBlip");
        var hits = new List<(MethodDefinition m, Instruction call)>();
        foreach (MethodDefinition m in AllTypes(_mod).SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (Instruction i in m.Body.Instructions)
                if (i.OpCode == OpCodes.Call && i.Operand is MethodReference r && r.Name == "ViPinBlip" && r.DeclaringType.FullName == HomeType
                    && !m.Name.StartsWith("ViPinBlip"))
                    hits.Add((m, i));
        if (hits.Count != 1) throw new Exception("ViPinBlip called from " + hits.Count + " places, expected 1");
        var (meth, call) = hits[0];
        Instruction white = null, sprite = null;
        Instruction k = call.Previous;
        for (int j = 0; j < 40 && k != null; j++, k = k.Previous)
        {
            if (white == null && k.OpCode == OpCodes.Call && k.Operand is MethodReference w && w.Name == "get_White" && w.DeclaringType.FullName == "System.Drawing.Color") { white = k; continue; }
            if (white != null && (k.OpCode == OpCodes.Ldfld || k.OpCode == OpCodes.Ldflda) && k.Operand is FieldReference f && f.Name == "Sprite" && f.DeclaringType.Name == "MapBlip") { sprite = k; break; }
        }
        if (white == null || sprite == null) throw new Exception("TintToPin: Color.White / MapBlip.Sprite not found before the ViPinBlip call in " + meth.Name);
        // the MapBlip local: "ldloca.s V" (ldflda Sprite, then Int32.ToString) in this build; the Tint is read as the
        // disc path reads it: "ldloc V; ldfld Tint"
        Instruction loader = sprite.Previous;
        if (!(loader.OpCode == OpCodes.Ldloca || loader.OpCode == OpCodes.Ldloca_S || loader.OpCode == OpCodes.Ldloc || loader.OpCode == OpCodes.Ldloc_S)
            || !(loader.Operand is VariableDefinition vd) || vd.VariableType.Name != "MapBlip")
            throw new Exception("TintToPin: the MapBlip isn't loaded from a named local (" + loader + ")");
        FieldDefinition tint = ((FieldReference)sprite.Operand).Resolve().DeclaringType.Fields.Single(f => f.Name == "Tint");
        var il = meth.Body.GetILProcessor();
        Instruction load = il.Create(OpCodes.Ldloc, vd);
        il.InsertBefore(white, load);
        white.OpCode = OpCodes.Ldfld;
        white.Operand = _mod.ImportReference(tint);
        Console.WriteLine("TintToPin: " + meth.Name + ": " + load + " / " + white + " in place of Color.White, before " + call);
    }

    // step 91: in <methods>, "newobj <ctorOwner>::.ctor" with <argc> parameters becomes "call <to>", a static helper whose
    // parameters are the ctor's and which returns the type: the stack is the same before and after. Exactly <expect>.
    static void RedirectNew(List<MethodDefinition> methods, string ctorOwner, int argc, string to, int expect)
    {
        MethodDefinition dst = _methods[to];
        int n = 0;
        foreach (MethodDefinition m in methods)
            foreach (Instruction i in m.Body.Instructions.ToList())
            {
                if (i.OpCode != OpCodes.Newobj || !(i.Operand is MethodReference r)) continue;
                if (r.DeclaringType.FullName != ctorOwner || r.Parameters.Count != argc) continue;
                var mine = dst.Parameters.Select(q => q.ParameterType.FullName).ToList();
                if (!r.Parameters.Select(q => q.ParameterType.FullName).SequenceEqual(mine) || dst.ReturnType.FullName != ctorOwner)
                    throw new Exception(to + ": (" + string.Join(", ", mine) + ") is not the stack of " + r.FullName);
                i.OpCode = OpCodes.Call;
                i.Operand = dst;
                n++;
            }
        if (n != expect) throw new Exception(to + ": " + n + " newobj redirected, expected " + expect);
        Console.WriteLine(to + ": " + n + " newobj");
    }

    // the native hash pushed for this Function.Call (the first ldc.i8 walking back, within 12 instructions)
    static bool HashBefore(Instruction call, ulong hash)
    {
        Instruction k = call.Previous;
        for (int j = 0; j < 12 && k != null; j++, k = k.Previous)
            if (k.OpCode == OpCodes.Ldc_I8) return unchecked((ulong)(long)k.Operand) == hash;
        return false;
    }

    // the int pushed just before this call (Control.Context = 51)
    static bool IntBefore(Instruction call, int v)
    {
        Instruction k = call.Previous;
        if (k == null) return false;
        if (k.OpCode == OpCodes.Ldc_I4_S) return (sbyte)k.Operand == v;
        if (k.OpCode == OpCodes.Ldc_I4) return (int)k.Operand == v;
        return false;
    }

    // the string literal pushed just before this call is one of these
    static bool StrBefore(Instruction call, params string[] names)
    {
        Instruction k = call.Previous;
        return k != null && k.OpCode == OpCodes.Ldstr && Array.IndexOf(names, (string)k.Operand) >= 0;
    }

    static bool FloatBefore(Instruction call, float v)
    {
        Instruction k = call.Previous;
        for (int j = 0; j < 4 && k != null; j++, k = k.Previous)
            if (k.OpCode == OpCodes.Ldc_R4) return (float)k.Operand == v;
        return false;
    }

    // The original's body, as it is, into a new method of the same type with the same parameters: only its own
    // parameters (and this) are re-pointed; every other operand is already this module's.
    static void MoveBody(MethodDefinition from, MethodDefinition to)
    {
        var src = from.Body;
        var body = new MethodBody(to) { InitLocals = src.InitLocals, MaxStackSize = src.MaxStackSize };
        var vars = new Dictionary<VariableDefinition, VariableDefinition>();
        foreach (VariableDefinition v in src.Variables) { var nv = new VariableDefinition(v.VariableType); body.Variables.Add(nv); vars[v] = nv; }
        var map = new Dictionary<Instruction, Instruction>();
        var list = new List<Instruction>();
        foreach (Instruction ins in src.Instructions)
        {
            object op = ins.Operand;
            if (op is VariableDefinition vd) op = vars[vd];
            else if (op is ParameterDefinition pd) op = pd == src.ThisParameter ? body.ThisParameter : to.Parameters[pd.Index];
            var ni = Instruction.Create(OpCodes.Nop);
            ni.OpCode = ins.OpCode;
            ni.Operand = op;
            map[ins] = ni;
            list.Add(ni);
        }
        foreach (Instruction ni in list)
        {
            if (ni.Operand is Instruction t) ni.Operand = map[t];
            else if (ni.Operand is Instruction[] ts) ni.Operand = ts.Select(x => map[x]).ToArray();
            body.Instructions.Add(ni);
        }
        foreach (ExceptionHandler h in src.ExceptionHandlers)
            body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType)
            {
                TryStart = map[h.TryStart], TryEnd = h.TryEnd == null ? null : map[h.TryEnd],
                HandlerStart = map[h.HandlerStart], HandlerEnd = h.HandlerEnd == null ? null : map[h.HandlerEnd],
                FilterStart = h.FilterStart == null ? null : map[h.FilterStart],
                CatchType = h.CatchType,
            });
        to.Body = body;
    }

    static void CopyBody(MethodDefinition src, MethodDefinition dst)
    {
        // a static helper going into an instance method: its parameter 0 is the method's this
        bool shift = src.IsStatic && !dst.IsStatic;
        var body = new MethodBody(dst) { InitLocals = src.Body.InitLocals };
        var vars = new Dictionary<VariableDefinition, VariableDefinition>();
        foreach (VariableDefinition v in src.Body.Variables) { var nv = new VariableDefinition(Type(v.VariableType)); body.Variables.Add(nv); vars[v] = nv; }
        var map = new Dictionary<Instruction, Instruction>();
        var list = new List<Instruction>();
        foreach (Instruction ins in src.Body.Instructions)
        {
            object op = ins.Operand;
            OpCode code = ins.OpCode;
            if (op is MethodReference mr)
            {
                op = Method(mr);
                // a ViCore__ stand-in is a static call (this first); the kept original is an instance method
                if (mr.DeclaringType.FullName == Helper && mr.Name.StartsWith(CorePrefix, StringComparison.Ordinal) && !((MethodDefinition)op).IsStatic)
                    code = OpCodes.Call;
            }
            else if (op is FieldReference fr) op = Field(fr);
            else if (op is TypeReference tr) op = Type(tr);
            else if (op is VariableDefinition vd) op = vars[vd];
            else if (op is ParameterDefinition pd)
                op = !shift ? dst.Parameters[pd.Index] : pd.Index == 0 ? body.ThisParameter : dst.Parameters[pd.Index - 1];
            else if (op is CallSite) throw new Exception("calli is not supported");
            var ni = Instruction.Create(OpCodes.Nop);
            ni.OpCode = code;
            ni.Operand = op;
            map[ins] = ni;
            list.Add(ni);
        }
        foreach (Instruction ni in list)
        {
            if (ni.Operand is Instruction t) ni.Operand = map[t];
            else if (ni.Operand is Instruction[] ts) ni.Operand = ts.Select(x => map[x]).ToArray();
            body.Instructions.Add(ni);
        }
        foreach (ExceptionHandler h in src.Body.ExceptionHandlers)
            body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType)
            {
                TryStart = map[h.TryStart], TryEnd = h.TryEnd == null ? null : map[h.TryEnd],
                HandlerStart = map[h.HandlerStart], HandlerEnd = h.HandlerEnd == null ? null : map[h.HandlerEnd],
                FilterStart = h.FilterStart == null ? null : map[h.FilterStart],
                CatchType = h.CatchType == null ? null : Type(h.CatchType),
            });
        dst.Body = body;
    }

    // ---- references: the helper's own become the copies, the publicized GTA6Hud's become GTA6Hud's own ----

    static TypeReference Type(TypeReference t)
    {
        switch (t)
        {
            case ArrayType a: return new ArrayType(Type(a.ElementType), a.Rank);
            case ByReferenceType b: return new ByReferenceType(Type(b.ElementType));
            case GenericInstanceType g:
            {
                var n = new GenericInstanceType(Type(g.ElementType));
                foreach (TypeReference arg in g.GenericArguments) n.GenericArguments.Add(Type(arg));
                return n;
            }
            case GenericParameter _: return t;
        }
        if (t.FullName == Helper) throw new Exception(Helper + " used as a type");
        if (t.Scope is AssemblyNameReference an && an.Name == _hudAssembly)
            return _mod.GetType(t.FullName) ?? FindNested(t) ?? throw new Exception("not in GTA6Hud: " + t.FullName);
        return _mod.ImportReference(t);
    }

    static TypeDefinition FindNested(TypeReference t)
    {
        if (!t.IsNested) return null;
        TypeDefinition outer = (TypeDefinition)Type(t.DeclaringType);
        return outer.NestedTypes.SingleOrDefault(n => n.Name == t.Name);
    }

    static bool Mentions(TypeReference t)
    {
        switch (t)
        {
            case TypeSpecification s when !(t is GenericInstanceType): return Mentions(s.ElementType);
            case GenericInstanceType g: return Mentions(g.ElementType) || g.GenericArguments.Any(Mentions);
            case GenericParameter _: return false;
        }
        return t.FullName == Helper || (t.Scope is AssemblyNameReference an && an.Name == _hudAssembly);
    }

    static FieldReference Field(FieldReference f)
    {
        if (f.DeclaringType.FullName == Helper) return _fields[f.Name];
        if (f.DeclaringType.Scope is AssemblyNameReference an && an.Name == _hudAssembly)
        {
            TypeDefinition owner = (TypeDefinition)Type(f.DeclaringType);
            return owner.Fields.Single(x => x.Name == f.Name);
        }
        if (Mentions(f.FieldType) || Mentions(f.DeclaringType)) throw new Exception("field through a GTA6Hud generic: " + f.FullName);
        return _mod.ImportReference(f);
    }

    static MethodReference Method(MethodReference m)
    {
        if (m.DeclaringType.FullName == Helper) return _methods[m.Name];
        if (m.DeclaringType.Scope is AssemblyNameReference an && an.Name == _hudAssembly && !(m is GenericInstanceMethod))
        {
            TypeDefinition owner = (TypeDefinition)Type(m.DeclaringType);
            var found = owner.Methods.Where(x => x.Name == m.Name && x.Parameters.Count == m.Parameters.Count
                && x.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(m.Parameters.Select(p => p.ParameterType.FullName))).ToList();
            if (found.Count != 1) throw new Exception("GTA6Hud method not found once: " + m.FullName);
            return found[0];
        }
        if (!(m is GenericInstanceMethod) && m.DeclaringType is GenericInstanceType git && !Mentions(git.ElementType)
            && !Mentions(m.ReturnType) && !m.Parameters.Any(p => Mentions(p.ParameterType)))
        {
            var r = new MethodReference(m.Name, Open(m.ReturnType), Type(git))
            { HasThis = m.HasThis, ExplicitThis = m.ExplicitThis, CallingConvention = m.CallingConvention };
            foreach (ParameterDefinition p in m.Parameters) r.Parameters.Add(new ParameterDefinition(Open(p.ParameterType)));
            return r;
        }
        bool hudArgs = m is GenericInstanceMethod gim && gim.GenericArguments.Any(Mentions);
        if (hudArgs || Mentions(m.DeclaringType) || Mentions(m.ReturnType) || m.Parameters.Any(p => Mentions(p.ParameterType)))
            throw new Exception("method through a GTA6Hud generic: " + m.FullName);
        return _mod.ImportReference(m);
    }

    static TypeReference Open(TypeReference t) => t is GenericParameter ? t
        : t is ByReferenceType br && br.ElementType is GenericParameter ? t   // step 51: TryGetValue's out TValue&
        : t is ArrayType at && at.ElementType is GenericParameter ? t        // step 92: List<int>.ToArray's T[]
        : _mod.ImportReference(t);

    static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition m)
    {
        var stack = new Stack<TypeDefinition>(m.Types);
        while (stack.Count > 0) { var t = stack.Pop(); yield return t; foreach (var n in t.NestedTypes) stack.Push(n); }
    }
}

