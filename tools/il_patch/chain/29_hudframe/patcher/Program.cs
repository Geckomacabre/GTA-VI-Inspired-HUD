// GTA6Hud chain step 29: the HUD frame (ViHudFrame.cs); the copier from step 25, plus:
//  - methods the helper adds are internal, not private: Lay's and Scene's new bodies call them;
//  - Frame(): the step's global redirects and the screen-x peephole (each prints its count, and stops on a count it
//    doesn't expect), run after the bodies are copied, over every method of GTA6Hud.dll but the helper's own.
// From consumefix_patch: a helper method named ViCore__Method gets no body of its own; it stands for GTA6Hud's original
// Method, which is kept as MethodCore (the same body, moved), so the new Method can run the old one and add to it.
//
//   patcher publicize <GTA6Hud.dll> <out ref.dll> [reference dirs...]
//   patcher patch <GTA6Hud.dll in> <ViHudFrame.dll> <GTA6Hud.dll out> [reference dirs...]
//   patcher survey <GTA6Hud.dll> [reference dirs...]      the outside draw calls (Draw, ScaledDraw) and screen reads, counted
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

static class Program
{
    const string Helper = "ViHudFrame";
    const string HomeType = "GTA6Hud.GTA6Hud";
    const string Marker = "_viHudFrameDone";   // a field of the helper's: there once patched
    const string CorePrefix = "ViCore__";

    static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "publicize") return Publicize(args[1], args[2], args.Skip(3).ToArray());
        if (args.Length >= 4 && args[0] == "patch") return Patch(args[1], args[2], args[3], args.Skip(4).ToArray());
        if (args.Length >= 2 && args[0] == "survey") return Survey(args[1], args.Skip(2).ToArray());
        Console.Error.WriteLine("usage: patcher publicize <in> <out> | patcher patch <in> <" + Helper + ".dll> <out> [ref dirs]");
        return 2;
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
                var nm = new MethodDefinition(m.Name, MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig, Type(m.ReturnType));
                foreach (ParameterDefinition p in m.Parameters) nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, Type(p.ParameterType)));
                _home.Methods.Add(nm);
                _methods[m.Name] = nm;
                pairs.Add((m, nm));
            }
            foreach (var (src, dst) in pairs) CopyBody(src, dst);
            Frame(new HashSet<MethodDefinition>(pairs.Where(p => !replaced.Contains(p.dst.DeclaringType.Name + "." + p.dst.Name)).Select(p => p.dst)));


            target.Write(output);
            Console.WriteLine("bodies replaced: " + string.Join(", ", replaced));
            Console.WriteLine("originals kept as: " + string.Join(", ", cores));
            Console.WriteLine("added to GTA6Hud: " + string.Join(", ", pairs.Where(p => !replaced.Contains("GTA6Hud." + p.dst.Name)).Select(p => p.dst.Name))
                + "; fields " + string.Join(", ", _fields.Keys));
        }
        return 0;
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

    static TypeReference Open(TypeReference t) => t is GenericParameter ? t : _mod.ImportReference(t);

    // ---- step 28 ----

    static int Survey(string input, string[] dirs)
    {
        using (var asm = AssemblyDefinition.ReadAssembly(input, Reader(input, dirs)))
        {
            var counts = new SortedDictionary<string, int>();
            foreach (TypeDefinition t in AllTypes(asm.MainModule))
                foreach (MethodDefinition m in t.Methods.Where(x => x.HasBody))
                    foreach (Instruction i in m.Body.Instructions)
                    {
                        if (!(i.Operand is MethodReference mr) || (i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt)) continue;
                        string dt = mr.DeclaringType.FullName;
                        if (!(dt.StartsWith("GTA.") || dt.StartsWith("LemonUI"))) continue;
                        if (!(mr.Name.Contains("Draw") || mr.Name.Contains("Screen") || mr.Name.Contains("Width") || mr.Name.Contains("AspectRatio") || mr.Name.Contains("Resolution"))) continue;
                        string key = dt + "::" + mr.Name + "(" + string.Join(",", mr.Parameters.Select(p => p.ParameterType.Name)) + ")";
                        counts.TryGetValue(key, out int n);
                        counts[key] = n + 1;
                    }
            foreach (var kv in counts) Console.WriteLine(kv.Value.ToString().PadLeft(5) + "  " + kv.Key);
        }
        return 0;
    }

    static IEnumerable<MethodDefinition> Bodies(HashSet<MethodDefinition> skip) =>
        AllTypes(_mod).SelectMany(t => t.Methods).Where(m => m.HasBody && !skip.Contains(m)).ToList();

    static MethodDefinition Home(string name) => _home.Methods.Single(m => m.Name == name);

    // every call to (declaring type, name, parameter count) in the DLL but the helper's own methods -> target (static)
    static int RedirectAll(HashSet<MethodDefinition> skip, string type, string name, int nParams, string target, int min)
    {
        MethodDefinition to = Home(target);
        int n = 0, skipped = 0;
        var where = new SortedDictionary<string, int>();
        foreach (MethodDefinition m in Bodies(skip))
            foreach (Instruction i in m.Body.Instructions)
            {
                if ((i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt) || !(i.Operand is MethodReference mr)) continue;
                if (mr is GenericInstanceMethod || mr.DeclaringType.FullName != type || mr.Name != name || mr.Parameters.Count != nParams) continue;
                // 2026-12-02 fix: the callee's exact signature must be the target's (this first for an instance method);
                // a match by name and count alone sent SHVDN's fixed-arity Function.Call overloads to ViNative(Hash,
                // InputArgument[]) with a lone InputArgument: AccessViolation in game (b8bf24ad)
                if (!SameSignature(mr, to)) { skipped++; continue; }
                i.OpCode = OpCodes.Call;
                i.Operand = to;
                n++;
                string k = m.DeclaringType.Name + "." + m.Name;
                where.TryGetValue(k, out int c);
                where[k] = c + 1;
            }
        if (n < min) throw new Exception(type + "::" + name + ": " + n + " calls, expected at least " + min);
        Console.WriteLine("redirect " + name + " -> " + target + ": " + n + " calls in " + where.Count + " methods" + (skipped > 0 ? " (" + skipped + " other overloads left)" : ""));
        if (where.Count <= 60) Console.WriteLine("    " + string.Join(", ", where.Select(kv => kv.Key + (kv.Value > 1 ? " x" + kv.Value : ""))));
        return n;
    }

    static bool SameSignature(MethodReference callee, MethodDefinition to)
    {
        var want = new List<string>();
        if (callee.HasThis) want.Add(callee.DeclaringType.FullName);
        foreach (var p in callee.Parameters) want.Add(p.ParameterType.FullName);
        if (want.Count != to.Parameters.Count) return false;
        for (int k = 0; k < want.Count; k++) if (to.Parameters[k].ParameterType.FullName != want[k]) return false;
        return callee.ReturnType.FullName == to.ReturnType.FullName;
    }

    // Function.Call(Hash, ...) -> ViNative / ViNativeN: only SHVDN's non-generic Call, only where the Hash is a constant
    // at the site and one of the four the frame moves, and only to the helper overload of exactly the same signature
    // (ViNative(Hash, InputArgument[]), ViNativeN(Hash, N x InputArgument)). Anything else stays as it was.
    static void RedirectNative(HashSet<MethodDefinition> skip)
    {
        var names = new[] { "DRAW_RECT", "DRAW_SPRITE", "DRAW_SPRITE_ARX_WITH_UV", "SET_CURSOR_POSITION" };
        HashSet<long> moved = null;
        int n = 0, otherHash = 0, unknown = 0;
        var where = new SortedDictionary<string, int>();
        foreach (MethodDefinition m in Bodies(skip))
        {
            HashSet<Instruction> targets = null;
            foreach (Instruction i in m.Body.Instructions.ToList())
            {
                if ((i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt) || !(i.Operand is MethodReference mr)) continue;
                if (mr is GenericInstanceMethod || mr.DeclaringType.FullName != "GTA.Native.Function" || mr.Name != "Call" || mr.Parameters.Count < 1) continue;
                if (mr.Parameters[0].ParameterType.FullName != "GTA.Native.Hash") continue;
                if (moved == null)
                {
                    var hash = mr.Parameters[0].ParameterType.Resolve();
                    moved = new HashSet<long>(hash.Fields.Where(f => names.Contains(f.Name)).Select(f => unchecked((long)Convert.ToUInt64(f.Constant))));
                    if (moved.Count != names.Length) throw new Exception("Hash: found " + moved.Count + " of the 4 draw hashes");
                }
                if (targets == null) targets = StackArgs.Targets(m.Body);
                var prod = StackArgs.Producers(i, mr.Parameters.Count, targets);
                if (prod == null || prod[0].OpCode != OpCodes.Ldc_I8) { unknown++; continue; }
                if (!moved.Contains((long)prod[0].Operand)) { otherHash++; continue; }
                string target = mr.Parameters.Count == 2 && mr.Parameters[1].ParameterType.FullName == "GTA.Native.InputArgument[]" ? "ViNative" : "ViNative" + (mr.Parameters.Count - 1);
                MethodDefinition to = _home.Methods.SingleOrDefault(x => x.Name == target);
                if (to == null || !SameSignature(mr, to)) throw new Exception("no helper overload for " + mr.FullName + " (" + target + ")");
                i.OpCode = OpCodes.Call;
                i.Operand = to;
                n++;
                string k = m.DeclaringType.Name + "." + m.Name + "/" + target;
                where.TryGetValue(k, out int c);
                where[k] = c + 1;
            }
        }
        if (n < 10) throw new Exception("Function.Call draw sites: " + n + ", expected at least 10");
        Console.WriteLine("redirect Function.Call (DRAW_RECT / DRAW_SPRITE / ARX / SET_CURSOR_POSITION, constant hash): " + n + " calls in " + where.Count
            + " places; left alone: " + otherHash + " other natives, " + unknown + " with no constant hash at the site");
        Console.WriteLine("    " + string.Join(", ", where.Select(kv => kv.Key + (kv.Value > 1 ? " x" + kv.Value : ""))));
    }

    // in one method, the calls to Lay.get_CanvasWidth -> target (the screen's own width where the game is told it)
    static void RealWidth(string owner, string method, string target, int expected)
    {
        var ms = AllTypes(_mod).Where(x => owner == null || x.FullName == owner).SelectMany(x => x.Methods).Where(x => x.Name == method).ToList();
        if (ms.Count != 1) throw new Exception(method + " found " + ms.Count + " times");
        MethodDefinition m = ms[0];
        owner = m.DeclaringType.FullName;
        var hits = m.Body.Instructions.Where(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference mr
            && mr.Name == "get_CanvasWidth" && mr.DeclaringType.FullName == "GTA6Hud.Lay").ToList();
        if (hits.Count != expected) throw new Exception(method + ": " + hits.Count + " CanvasWidth reads, expected " + expected);
        foreach (Instruction i in hits) i.Operand = Home(target);
        Console.WriteLine("real width " + owner + "." + method + ": " + hits.Count);
    }

    // a screen x read from the game (a 0..1 cursor or world-to-screen value, Function.Call<float> / GetResult<float>)
    // times Lay.CanvasWidth: the screen's width, then into the frame: x * W - X0 (ViRealW, ViFromScreen)
    static void ScreenX(HashSet<MethodDefinition> skip, int expected, int expectedLocal)
    {
        MethodDefinition realW = Home("ViRealW"), from = Home("ViFromScreen"), fromLay = Home("ViLayToFrame");
        int n = 0, nl = 0;
        var where = new List<string>();
        foreach (MethodDefinition m in Bodies(skip))
        {
            m.Body.SimplifyMacros();   // long branches: the inserted calls can push a target out of a short branch's reach
            var ins = m.Body.Instructions;
            // the locals that hold Lay.CanvasWidth (call get_CanvasWidth; stloc)
            var layLocals = new HashSet<int>();
            for (int k = 0; k + 1 < ins.Count; k++)
                if (IsCanvasW(ins[k]) && LocalIndex(ins[k + 1], true) is int li) layLocals.Add(li);
            for (int k = 1; k + 1 < ins.Count; k++)
            {
                Instruction i = ins[k];
                if (ins[k + 1].OpCode != OpCodes.Mul || !IsFloatRead(ins[k - 1])) continue;
                if (IsCanvasW(i))
                {
                    // x * Lay.CanvasWidth -> ViFromScreen(x * ViRealW())
                    i.Operand = realW;
                    m.Body.GetILProcessor().InsertAfter(ins[k + 1], Instruction.Create(OpCodes.Call, from));
                    n++;
                    where.Add(m.DeclaringType.Name + "." + m.Name);
                }
                else if (LocalIndex(i, false) is int li && layLocals.Contains(li))
                {
                    // x * canvasWidth (a local copy) -> ViLayToFrame(x * canvasWidth)
                    m.Body.GetILProcessor().InsertAfter(ins[k + 1], Instruction.Create(OpCodes.Call, fromLay));
                    nl++;
                    where.Add(m.DeclaringType.Name + "." + m.Name + " (local)");
                }
            }
            m.Body.OptimizeMacros();
        }
        Console.WriteLine("screen x: " + n + " + " + nl + " via a local (" + string.Join(", ", where) + ")");
        if (n != expected || nl != expectedLocal) throw new Exception("screen x: " + n + " + " + nl + ", expected " + expected + " + " + expectedLocal);
    }

    static bool IsCanvasW(Instruction i) => i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "get_CanvasWidth" && mr.DeclaringType.FullName == "GTA6Hud.Lay";

    static bool IsFloatRead(Instruction i) => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is GenericInstanceMethod g
        && (g.Name == "Call" || g.Name == "GetResult") && g.GenericArguments.Count == 1 && g.GenericArguments[0].FullName == "System.Single";

    static int? LocalIndex(Instruction i, bool store)
    {
        if (store)
        {
            if (i.OpCode == OpCodes.Stloc_0) return 0; if (i.OpCode == OpCodes.Stloc_1) return 1;
            if (i.OpCode == OpCodes.Stloc_2) return 2; if (i.OpCode == OpCodes.Stloc_3) return 3;
            if ((i.OpCode == OpCodes.Stloc_S || i.OpCode == OpCodes.Stloc) && i.Operand is VariableDefinition v) return v.Index;
            return null;
        }
        if (i.OpCode == OpCodes.Ldloc_0) return 0; if (i.OpCode == OpCodes.Ldloc_1) return 1;
        if (i.OpCode == OpCodes.Ldloc_2) return 2; if (i.OpCode == OpCodes.Ldloc_3) return 3;
        if ((i.OpCode == OpCodes.Ldloc_S || i.OpCode == OpCodes.Ldloc) && i.Operand is VariableDefinition w) return w.Index;
        return null;
    }

    // "point.X > 0" after a world-to-screen (PointF::get_X; ldc.r4 0; compare) -> "point.X > ViSideLeft()"; only where
    // the Y test is an "and", so an off-screen (0, 0) point still fails
    static void SideLeft(string method, int expected)
    {
        var ms = AllTypes(_mod).SelectMany(t => t.Methods).Where(m => m.Name == method && m.HasBody).ToList();
        if (ms.Count != 1) throw new Exception(method + " found " + ms.Count + " times");
        var ins = ms[0].Body.Instructions;
        int n = 0;
        for (int k = 1; k < ins.Count; k++)
            if (ins[k].OpCode == OpCodes.Ldc_R4 && (float)ins[k].Operand == 0f && ins[k - 1].Operand is MethodReference mr
                && mr.Name == "get_X" && mr.DeclaringType.FullName == "System.Drawing.PointF")
            {
                ins[k].OpCode = OpCodes.Call;
                ins[k].Operand = Home("ViSideLeft");
                n++;
            }
        Console.WriteLine("side left " + method + ": " + n);
        if (n != expected) throw new Exception(method + ": " + n + " x tests, expected " + expected);
    }

    static void Frame(HashSet<MethodDefinition> added)
    {
        // the helper's own methods stay as written; Lay's and Scene's new bodies are in "added" by name below
        var skip = new HashSet<MethodDefinition>(added);
        foreach (string n in new[] { "get_CanvasWidth" }) skip.Add(AllTypes(_mod).Single(t => t.FullName == "GTA6Hud.Lay").Methods.Single(m => m.Name == n));
        // the game told the screen's own width: the HUD's scaleform (SET_SCREEN) and the weapon wheel's (SET_VI_SCREEN)
        RealWidth("GTA6Hud.Scene", "EndFrame", "ViRealW", 1);
        RealWidth(null, "DrawCharSwap", "ViRealW", 1);
        ScreenX(skip, 5, 1);
        // world markers in the side bars: the screen's edges, not the frame's, where these two cull
        SideLeft("RunOpenTrunk", 1);
        SideLeft("DrawFootWaypointCore", 1);
        RealWidth(null, "DrawFootWaypointCore", "ViScreenRight", 1);
        RedirectNative(skip);
        RedirectAll(skip, "GTA.UI.Screen", "WorldToScreen", 2, "ViW2S", 30);
        RedirectAll(skip, "GTA.UI.Screen", "get_ScaledWidth", 0, "ViScaledW", 1);
        RedirectAll(skip, "LemonUI.Elements.BaseElement", "Draw", 0, "ViLemonRect", 1);
        RedirectAll(skip, "LemonUI.Elements.ScaledText", "Draw", 0, "ViLemonText", 1);
        RedirectAll(skip, "GTA.UI.CustomSprite", "ScaledDraw", 0, "ViSpriteDraw", 1);
    }

    static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition m)
    {
        var stack = new Stack<TypeDefinition>(m.Types);
        while (stack.Count > 0) { var t = stack.Pop(); yield return t; foreach (var n in t.NestedTypes) stack.Push(n); }
    }
}
