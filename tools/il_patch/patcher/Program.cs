// Copies methods out of a stub DLL into the real one (GTA6Hud.dll, ViMinimap.dll: no source for either).
//   patcher <real dll> <stub dll> <out dll> <dir with ScriptHookVDotNet3.dll> <class>
//           [--replace M1,M2] [--add M3,M4] [--redirect Method:field:Setter] [--redirect-call Method:Callee:NewCallee]
// Members of the stub's class map to the real class's by name (and parameter types for methods); stub fields the
// real class lacks are added (not consts: their values are inlined). --replace gives real methods the stub's body,
// --add adds stub methods, --redirect turns the one "this.field = value" in Method into "this.Setter(value)",
// --redirect-call turns the one call to Callee in Method into a call to NewCallee (same signature).
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

string ClassName = args[4];
string[] replace = Opt("--replace");
string[] add = Opt("--add");
string[] redirect = Opt("--redirect");
string[] redirectCall = Opt("--redirect-call");
// Method:literal:control:count -> each of the `count` (exactly) ldstr "literal" in Method becomes this.Wrapper(control, "literal")
string[] wrapKey = Opt("--wrap-key");
string wrapper = Opt("--wrapper").FirstOrDefault();
string[] Opt(string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
}

var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(args[3]);
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
var rp = new ReaderParameters { AssemblyResolver = resolver, InMemory = true };
var real = ModuleDefinition.ReadModule(args[0], rp);
var stub = ModuleDefinition.ReadModule(args[1], new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
var realT = real.GetType(ClassName);
var stubT = stub.GetType(ClassName);

// the stub's SHVDN reference becomes one the real DLL already has
foreach (var ar in stub.AssemblyReferences)
{
    var have = real.AssemblyReferences.Where(r => r.Name == ar.Name).OrderByDescending(r => r.Version).FirstOrDefault();
    if (have != null) ar.Version = have.Version;
}

TypeDefinition RealType(TypeDefinition t)
{
    var r = real.GetType(t.FullName);   // nested: "GTA6Hud.GTA6Hud/KitAnchor"
    if (r == null) throw new Exception("no real type " + t.FullName);
    return r;
}

TypeReference MapType(TypeReference t)
{
    if (t is ByReferenceType br) return new ByReferenceType(MapType(br.ElementType));
    if (t is ArrayType at) return new ArrayType(MapType(at.ElementType), at.Rank);
    if (t is GenericInstanceType git)   // Dictionary<string, PmAtlas>: the arguments can be the stub's own types
    {
        var g = new GenericInstanceType(MapType(git.ElementType));
        foreach (var a in git.GenericArguments) g.GenericArguments.Add(MapType(a));
        return g;
    }
    if (t.Scope == stub || (t is TypeDefinition td && td.Module == stub)) return RealType(t.Resolve());
    return real.ImportReference(t);
}

// fields
foreach (var f in stubT.Fields)
{
    if (f.IsLiteral || realT.Fields.Any(x => x.Name == f.Name)) continue;
    var nf = new FieldDefinition(f.Name, f.Attributes, MapType(f.FieldType));
    realT.Fields.Add(nf);
    Console.WriteLine("+ field " + f.Name);
}

bool SameSig(MethodDefinition a, MethodReference b) =>
    a.Name == b.Name && a.Parameters.Count == b.Parameters.Count &&
    a.Parameters.Select(p => p.ParameterType.Name).SequenceEqual(b.Parameters.Select(p => p.ParameterType.Name));

// added methods: signatures first, bodies below
foreach (var name in add)
{
    if (realT.Methods.Any(m => m.Name == name)) throw new Exception(name + " is already in the real DLL");
    var sm = stubT.Methods.Single(m => m.Name == name);
    var nm = new MethodDefinition(sm.Name, sm.Attributes, MapType(sm.ReturnType)) { HasThis = sm.HasThis };
    foreach (var p in sm.Parameters) nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, MapType(p.ParameterType)));
    realT.Methods.Add(nm);
    Console.WriteLine("+ method " + name);
}

MethodReference MapMethod(MethodReference m)
{
    if (m is GenericInstanceMethod gim)
    {
        var g = new GenericInstanceMethod(MapMethod(gim.ElementMethod));
        foreach (var a in gim.GenericArguments) g.GenericArguments.Add(MapType(a));
        return g;
    }
    // a method of an outside generic type over the stub's own types (List<InvLine>.get_Count): the same method on the
    // real types, or the stub's assembly ends up referenced
    if (m.DeclaringType is GenericInstanceType dgit)
    {
        var nm = new MethodReference(m.Name, m.ReturnType, MapType(dgit))
        {
            HasThis = m.HasThis, ExplicitThis = m.ExplicitThis, CallingConvention = m.CallingConvention
        };
        foreach (var p in m.Parameters) nm.Parameters.Add(new ParameterDefinition(p.ParameterType));
        foreach (var gp in m.GenericParameters) nm.GenericParameters.Add(new GenericParameter(gp.Name, nm));
        return real.ImportReference(nm);
    }
    if (m.DeclaringType.Scope == stub || m.DeclaringType is TypeDefinition { Module: var mod } && mod == stub)
    {
        var rt = RealType(m.DeclaringType.Resolve());
        var hits = rt.Methods.Where(x => SameSig(x, m)).ToList();
        if (hits.Count != 1) throw new Exception($"{hits.Count} matches for {m.FullName}");
        return hits[0];
    }
    return real.ImportReference(m);
}

FieldReference MapField(FieldReference f)
{
    if (f.DeclaringType.Scope == stub || f.DeclaringType is TypeDefinition { Module: var mod } && mod == stub)
    {
        var rf = RealType(f.DeclaringType.Resolve()).Fields.SingleOrDefault(x => x.Name == f.Name)
                 ?? throw new Exception("no real field " + f.Name);
        if (rf.FieldType.FullName != MapType(f.FieldType).FullName) throw new Exception("type differs: " + f.Name);
        return rf;
    }
    return real.ImportReference(f);
}

foreach (var name in replace.Concat(add))
{
    var sm = stubT.Methods.Single(m => m.Name == name);
    var rm = realT.Methods.Single(m => m.Name == name && m.Parameters.Count == sm.Parameters.Count);
    if (!SameSig(rm, sm)) throw new Exception("signature differs: " + name);
    var body = new MethodBody(rm) { InitLocals = sm.Body.InitLocals, MaxStackSize = sm.Body.MaxStackSize };
    foreach (var v in sm.Body.Variables) body.Variables.Add(new VariableDefinition(MapType(v.VariableType)));
    var map = new Dictionary<Instruction, Instruction>();
    var il = new List<Instruction>();
    foreach (var ins in sm.Body.Instructions)
    {
        Instruction n = ins.Operand switch
        {
            null => Instruction.Create(ins.OpCode),
            TypeReference t => Instruction.Create(ins.OpCode, MapType(t)),
            MethodReference m => Instruction.Create(ins.OpCode, MapMethod(m)),
            FieldReference f => Instruction.Create(ins.OpCode, MapField(f)),
            VariableDefinition v => Instruction.Create(ins.OpCode, body.Variables[v.Index]),
            ParameterDefinition p => Instruction.Create(ins.OpCode, rm.Parameters[p.Index]),
            string s => Instruction.Create(ins.OpCode, s),
            sbyte b => Instruction.Create(ins.OpCode, b),
            byte b => Instruction.Create(ins.OpCode, b),
            int i => Instruction.Create(ins.OpCode, i),
            long l => Instruction.Create(ins.OpCode, l),
            float f => Instruction.Create(ins.OpCode, f),
            double d => Instruction.Create(ins.OpCode, d),
            Instruction or Instruction[] => Instruction.Create(OpCodes.Nop),   // fixed below
            _ => throw new Exception("operand " + ins.Operand.GetType()),
        };
        if (ins.Operand is Instruction or Instruction[]) n.OpCode = ins.OpCode;
        map[ins] = n;
        il.Add(n);
    }
    foreach (var ins in sm.Body.Instructions)
    {
        if (ins.Operand is Instruction t) map[ins].Operand = map[t];
        else if (ins.Operand is Instruction[] ts) map[ins].Operand = ts.Select(x => map[x]).ToArray();
    }
    foreach (var n in il) body.Instructions.Add(n);
    foreach (var h in sm.Body.ExceptionHandlers)
        body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType)
        {
            TryStart = map[h.TryStart], TryEnd = h.TryEnd == null ? null : map[h.TryEnd],
            HandlerStart = map[h.HandlerStart], HandlerEnd = h.HandlerEnd == null ? null : map[h.HandlerEnd],
            FilterStart = h.FilterStart == null ? null : map[h.FilterStart],
            CatchType = h.CatchType == null ? null : MapType(h.CatchType),
        });
    rm.Body = body;
    Console.WriteLine("= body " + name + " (" + il.Count + " instructions)");
}

// this.field = value  ->  this.Setter(value): the stack (this, value) is what an instance call with one argument takes
foreach (var spec in redirect)
{
    var parts = spec.Split(':');
    var method = realT.Methods.Single(m => m.Name == parts[0]);
    var field = realT.Fields.Single(f => f.Name == parts[1]);
    var setter = realT.Methods.Single(m => m.Name == parts[2] && m.Parameters.Count == 1 && m.HasThis);
    if (setter.Parameters[0].ParameterType.FullName != field.FieldType.FullName) throw new Exception("setter type differs");
    var stores = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference fr && fr.Name == field.Name).ToList();
    if (stores.Count != 1) throw new Exception($"{stores.Count} stores of {field.Name} in {method.Name}, expected 1");
    stores[0].OpCode = OpCodes.Call;
    stores[0].Operand = setter;
    Console.WriteLine($"~ {method.Name}: {field.Name} = ... -> {setter.Name}(...)");
}

// "Method" is the class's own; "Renderer/Method" is a nested class's (MiniMap/Renderer)
MethodDefinition FindMethod(string spec)
{
    // "Method#3": the overload with 3 parameters
    int hash = spec.IndexOf('#');
    if (hash > 0)
    {
        int n = int.Parse(spec.Substring(hash + 1));
        string name = spec.Substring(0, hash);
        return realT.Methods.Single(m => m.Name == name && m.Parameters.Count == n);
    }
    int k = spec.LastIndexOf('/');
    if (k < 0) return realT.Methods.Single(m => m.Name == spec);
    var t = real.GetType(ClassName + "/" + spec.Substring(0, k)) ?? throw new Exception("no real type for " + spec);
    return t.Methods.Single(m => m.Name == spec.Substring(k + 1));
}

// the target has the callee's signature, or is static and takes the callee's instance first
foreach (var spec in redirectCall)
{
    var parts = spec.Split(':');
    var method = FindMethod(parts[0]);
    var callee = FindMethod(parts[1]);
    var target = FindMethod(parts[2]);
    var want = callee.Parameters.Select(p => p.ParameterType.FullName).ToList();
    if (callee.HasThis && !target.HasThis) want.Insert(0, callee.DeclaringType.FullName);
    else if (callee.HasThis != target.HasThis) throw new Exception($"{parts[2]} can't stand for {parts[1]}");
    if (callee.ReturnType.FullName != target.ReturnType.FullName || !want.SequenceEqual(target.Parameters.Select(p => p.ParameterType.FullName)))
        throw new Exception($"{parts[2]} doesn't have {parts[1]}'s signature");
    // name and type first: resolving every call would need every assembly the method touches (System.Drawing.Common)
    var calls = method.Body.Instructions.Where(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference mr
        && mr.Name == callee.Name && mr.DeclaringType.FullName == callee.DeclaringType.FullName && mr.Resolve() == callee).ToList();
    // an optional 4th part is how many calls there are to point (all of them); otherwise exactly one
    int expected = parts.Length > 3 ? int.Parse(parts[3]) : 1;
    if (calls.Count != expected) throw new Exception($"{calls.Count} calls to {callee.Name} in {method.Name}, expected {expected}");
    foreach (var call in calls)
    {
        if (!target.HasThis) call.OpCode = OpCodes.Call;
        call.Operand = target;
    }
    Console.WriteLine($"~ {parts[0]}: {parts[1]}(...) -> {parts[2]}(...)" + (expected > 1 ? $" x{expected}" : ""));
}

// --redirect-static Method:Type.Name:Callee:NewCallee -> the one call in Method to a static method of another assembly
// (System.Math:Pow) becomes a call to the class's own NewCallee, which must be static with the same signature
foreach (var spec in Opt("--redirect-static"))
{
    var parts = spec.Split(':');
    var method = FindMethod(parts[0]);
    var target = FindMethod(parts[3]);
    var calls = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference mr
        && mr.Name == parts[2] && mr.DeclaringType.FullName == parts[1]).ToList();
    if (calls.Count != 1) throw new Exception($"{calls.Count} calls to {parts[1]}.{parts[2]} in {method.Name}, expected 1");
    var callee = (MethodReference)calls[0].Operand;
    if (callee.HasThis || target.HasThis || callee.ReturnType.FullName != target.ReturnType.FullName
        || !callee.Parameters.Select(q => q.ParameterType.FullName).SequenceEqual(target.Parameters.Select(q => q.ParameterType.FullName)))
        throw new Exception($"{parts[3]} doesn't have {parts[2]}'s signature");
    calls[0].Operand = target;
    Console.WriteLine($"~ {parts[0]}: {parts[1]}.{parts[2]}(...) -> {parts[3]}(...)");
}

foreach (var spec in wrapKey)
{
    var parts = spec.Split(':');
    var method = realT.Methods.Single(m => m.Name == parts[0]);
    string literal = parts[1];
    int control = int.Parse(parts[2]), expect = int.Parse(parts[3]);
    var wrap = realT.Methods.Single(m => m.Name == wrapper && m.HasThis && m.Parameters.Count == 2);
    if (!method.HasThis) throw new Exception(method.Name + " is static: no this for " + wrapper);
    var body = method.Body;
    var sites = body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == literal).ToList();
    if (sites.Count != expect) throw new Exception($"{sites.Count} \"{literal}\" in {method.Name}, expected {expect}");
    var il = body.GetILProcessor();
    body.SimplifyMacros();   // short branches back to long ones: the inserted code can push a target out of a short branch's reach
    foreach (var s in sites)
    {
        var first = Instruction.Create(OpCodes.Ldarg_0);
        il.InsertBefore(s, first);
        il.InsertBefore(s, Instruction.Create(OpCodes.Ldc_I4, control));
        il.InsertAfter(s, Instruction.Create(OpCodes.Call, wrap));
        // anything that jumped to the ldstr now starts at the inserted ldarg.0
        foreach (var i in body.Instructions)
        {
            if (i.Operand == s && i != first && i.OpCode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch) i.Operand = first;
            else if (i.Operand is Instruction[] ts) for (int k = 0; k < ts.Length; k++) if (ts[k] == s) ts[k] = first;
        }
        foreach (var h in body.ExceptionHandlers)
        {
            if (h.TryStart == s) h.TryStart = first;
            if (h.HandlerStart == s) h.HandlerStart = first;
            if (h.TryEnd == s) h.TryEnd = first;
            if (h.HandlerEnd == s) h.HandlerEnd = first;
        }
    }
    body.OptimizeMacros();
    body.MaxStackSize += 2;
    Console.WriteLine($"~ {method.Name}: \"{literal}\" x{sites.Count} -> {wrapper}({control}, \"{literal}\")");
}

real.Write(args[2]);
Console.WriteLine("wrote " + args[2]);
foreach (var r in real.AssemblyReferences) Console.WriteLine("  ref " + r.FullName);
