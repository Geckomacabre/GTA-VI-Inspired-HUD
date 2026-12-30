// GTA6Hud chain step 40 (2026-12-02, on 914be519, step 39): the 3D pause map (ViMap3DStep.cs; written as step 34, held);
// the copier from step 30, plus Fuse (the projection pairs joined)
// copier from vi hud\safedial_patch\patcher (consumefix_patch's), plus: a public static helper field stays public in GTA6Hud
// (the fields other scripts set by reflection). From consumefix_patch: a helper method named ViCore__Method gets no body of its own; it stands for GTA6Hud's original Method,
// which is kept as MethodCore (the same body, moved), so the new Method can run the old one and add to it.
//
//   patcher publicize <GTA6Hud.dll> <out ref.dll> [reference dirs...]
//       A copy with every type and member public, for the helper to compile against.
//   patcher patch <GTA6Hud.dll in> <ViConsumeSpend.dll> <GTA6Hud.dll out> [reference dirs...]
//       A helper method named GTA6Hud__Method becomes the body of GTA6Hud.Method (for an instance method its first
//       parameter is its this). A helper method named ViCore__Method is a call to the original Method, renamed
//       MethodCore. Every other helper method is added to GTA6Hud.GTA6Hud as a private static one, every field as a static one (public if public in the helper).
//       Nothing else in the DLL changes.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

static class Program
{
    const string Helper = "ViMap3DStep";
    const string HomeType = "GTA6Hud.GTA6Hud";
    const string Marker = "_viMap3DDone";   // a field of the helper's: there once patched
    const string CorePrefix = "ViCore__";

    static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "publicize") return Publicize(args[1], args[2], args.Skip(3).ToArray());
        if (args.Length >= 4 && args[0] == "patch") return Patch(args[1], args[2], args[3], args.Skip(4).ToArray());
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
                var nm = new MethodDefinition(m.Name, MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, Type(m.ReturnType));
                foreach (ParameterDefinition p in m.Parameters) nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, Type(p.ParameterType)));
                _home.Methods.Add(nm);
                _methods[m.Name] = nm;
                pairs.Add((m, nm));
            }
            foreach (var (src, dst) in pairs) CopyBody(src, dst);
            Fuse(new HashSet<MethodDefinition>(pairs.Select(p => p.dst)));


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

    // Step 34 only. GTA6Hud turns map units into canvas px per axis (MapScreenX(mx), MapScreenY(my)) and back
    // (ScreenToMapX(sx), ScreenToMapY(sy)); a tilted, turned view needs both values at once. In every method of the module
    // (not this step's own), each X call is joined with the Y call that follows it: the Y call's argument (a pure load
    // sequence: locals, arguments, fields, constants, WorldToMapY and arithmetic) is copied in front of the X call, which
    // becomes ViMsx2(hud, mx, my) (ViS2mx2(hud, sx, sy)); the Y call becomes ViMsy2(hud, my) (ViS2my2). An X with no
    // joinable Y becomes ViMsx1(hud, mx) (the last Y). Each count is printed and checked.
    static void Fuse(HashSet<MethodDefinition> mine)
    {
        foreach (var set in new[] {
            new[] { "MapScreenX", "MapScreenY", "ViMsx2", "ViMsy2", "ViMsx1" },
            new[] { "ScreenToMapX", "ScreenToMapY", "ViS2mx2", "ViS2my2", "" } })
        {
            MethodDefinition fx = _home.Methods.Single(m => m.Name == set[0]), fy = _home.Methods.Single(m => m.Name == set[1]);
            MethodDefinition x2 = _methods[set[2]], y2 = _methods[set[3]], x1 = set[4] == "" ? null : _methods[set[4]];
            int joined = 0, single = 0, ys = 0;
            var where = new List<string>();
            foreach (TypeDefinition t in AllTypes(_mod))
                foreach (MethodDefinition m in t.Methods)
                {
                    if (!m.HasBody || mine.Contains(m) || m == fx || m == fy) continue;
                    var ins = m.Body.Instructions;
                    bool touched = false;
                    for (int k = 0; k < ins.Count; k++)
                    {
                        if (!IsCall(ins[k], fx)) continue;
                        int j = k + 1;
                        while (j < ins.Count && !IsCall(ins[j], fx) && !IsCall(ins[j], fy)) j++;
                        List<Instruction> arg = j < ins.Count && IsCall(ins[j], fy) ? ArgOf(ins, j) : null;
                        if (arg != null && !Pure(arg, ins, k, j)) arg = null;
                        Instruction xcall = ins[k];
                        if (arg != null)
                        {
                            var il = m.Body.GetILProcessor();
                            foreach (Instruction a in arg) { var c = Instruction.Create(OpCodes.Nop); c.OpCode = a.OpCode; c.Operand = a.Operand; il.InsertBefore(xcall, c); }
                            xcall.OpCode = OpCodes.Call; xcall.Operand = x2;
                            joined++;
                        }
                        else
                        {
                            if (x1 == null) throw new Exception(m.FullName + ": " + set[0] + " without a joinable " + set[1]);
                            xcall.OpCode = OpCodes.Call; xcall.Operand = x1;
                            single++;
                        }
                        touched = true;
                        k = ins.IndexOf(xcall);
                    }
                    for (int k = 0; k < ins.Count; k++)
                        if (IsCall(ins[k], fy)) { ins[k].OpCode = OpCodes.Call; ins[k].Operand = y2; ys++; touched = true; }
                    if (touched) { m.Body.SimplifyMacros(); m.Body.OptimizeMacros(); where.Add(t.Name + "." + m.Name); }
                }
            Console.WriteLine("fuse " + set[0] + "/" + set[1] + ": " + joined + " joined, " + single + " single, " + ys + " Y calls in " + string.Join(", ", where));
            if (joined == 0) throw new Exception("fuse " + set[0] + ": nothing joined");
        }
    }

    static bool IsCall(Instruction i, MethodDefinition target)
    {
        return (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference r && r.Resolve() == target;
    }

    // the instructions that push the last argument of the call at j (stack effects walked back)
    static List<Instruction> ArgOf(Mono.Collections.Generic.Collection<Instruction> ins, int j)
    {
        int need = 1; var o = new List<Instruction>();
        for (int k = j - 1; k >= 0 && need > 0; k--)
        {
            int push, pop; if (!Effect(ins[k], out push, out pop)) return null;
            need -= push; if (need < 0) return null;
            need += pop;
            o.Insert(0, ins[k]);
            if (o.Count > 12) return null;
        }
        return need == 0 ? o : null;
    }

    static bool Effect(Instruction i, out int push, out int pop)
    {
        push = pop = 0;
        if (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt)
        {
            var r = (MethodReference)i.Operand;
            pop = r.Parameters.Count + (r.HasThis ? 1 : 0); push = r.ReturnType.FullName == "System.Void" ? 0 : 1; return true;
        }
        switch (i.OpCode.StackBehaviourPop)
        {
            case StackBehaviour.Pop0: pop = 0; break;
            case StackBehaviour.Pop1: case StackBehaviour.Popi: case StackBehaviour.Popref: pop = 1; break;
            case StackBehaviour.Pop1_pop1: case StackBehaviour.Popi_pop1: case StackBehaviour.Popi_popi: case StackBehaviour.Popi_popi8:
            case StackBehaviour.Popi_popr4: case StackBehaviour.Popi_popr8: case StackBehaviour.Popref_pop1: case StackBehaviour.Popref_popi: pop = 2; break;
            default: return false;
        }
        switch (i.OpCode.StackBehaviourPush)
        {
            case StackBehaviour.Push0: push = 0; break;
            case StackBehaviour.Push1: case StackBehaviour.Pushi: case StackBehaviour.Pushi8: case StackBehaviour.Pushr4: case StackBehaviour.Pushr8: case StackBehaviour.Pushref: push = 1; break;
            default: return false;
        }
        return true;
    }

    // only loads and arithmetic, no branch into it, and no local it reads written between the X call and the Y call
    static bool Pure(List<Instruction> arg, Mono.Collections.Generic.Collection<Instruction> ins, int k, int j)
    {
        var locals = new HashSet<int>();
        foreach (Instruction a in arg)
        {
            Code c = a.OpCode.Code;
            switch (c)
            {
                case Code.Ldloc: case Code.Ldloc_S: case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3:
                case Code.Ldloca: case Code.Ldloca_S:
                    locals.Add(LocalIndex(a)); break;
                case Code.Ldarg: case Code.Ldarg_S: case Code.Ldarg_0: case Code.Ldarg_1: case Code.Ldarg_2: case Code.Ldarg_3:
                case Code.Ldfld: case Code.Ldsfld: case Code.Ldc_R4: case Code.Ldc_R8: case Code.Ldc_I4: case Code.Ldc_I4_S:
                case Code.Ldc_I4_0: case Code.Ldc_I4_1: case Code.Ldc_I4_2: case Code.Ldc_I4_3: case Code.Ldc_I4_4: case Code.Ldc_I4_5:
                case Code.Ldc_I4_6: case Code.Ldc_I4_7: case Code.Ldc_I4_8: case Code.Conv_R4: case Code.Conv_R8:
                case Code.Add: case Code.Sub: case Code.Mul: case Code.Div:
                    break;
                case Code.Call:
                    var r = (MethodReference)a.Operand;
                    if (r.Name != "WorldToMapY" && r.Name != "WorldToMapX") return false;
                    break;
                default: return false;
            }
        }
        for (int q = k + 1; q < j; q++)
        {
            Code c = ins[q].OpCode.Code;
            bool st = c == Code.Stloc || c == Code.Stloc_S || c == Code.Stloc_0 || c == Code.Stloc_1 || c == Code.Stloc_2 || c == Code.Stloc_3;
            if (st && locals.Contains(LocalIndex(ins[q]))) return false;
        }
        return true;
    }

    static int LocalIndex(Instruction a)
    {
        switch (a.OpCode.Code)
        {
            case Code.Ldloc_0: case Code.Stloc_0: return 0;
            case Code.Ldloc_1: case Code.Stloc_1: return 1;
            case Code.Ldloc_2: case Code.Stloc_2: return 2;
            case Code.Ldloc_3: case Code.Stloc_3: return 3;
        }
        return a.Operand is VariableDefinition v ? v.Index : -1;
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

    static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition m)
    {
        var stack = new Stack<TypeDefinition>(m.Types);
        while (stack.Count > 0) { var t = stack.Pop(); yield return t; foreach (var n in t.NestedTypes) stack.Push(n); }
    }
}
