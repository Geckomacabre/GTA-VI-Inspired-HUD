// Which instruction produced each argument of a call: a backward walk over straight-line IL (no branch or branch target in
// the way; otherwise null, "don't know"). Shared by tools\il_check (the type check) and chain\29_hudframe\patcher (the
// constant Hash at a Function.Call site). A dup's value is traced back to what it duplicated.
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class StackArgs
{
    public static int Pops(Instruction i)
    {
        switch (i.OpCode.StackBehaviourPop)
        {
            case StackBehaviour.Pop0: return 0;
            case StackBehaviour.Pop1: case StackBehaviour.Popi: case StackBehaviour.Popref: return 1;
            case StackBehaviour.Pop1_pop1: case StackBehaviour.Popi_pop1: case StackBehaviour.Popi_popi: case StackBehaviour.Popi_popi8:
            case StackBehaviour.Popi_popr4: case StackBehaviour.Popi_popr8: case StackBehaviour.Popref_pop1: case StackBehaviour.Popref_popi: return 2;
            case StackBehaviour.Popi_popi_popi: case StackBehaviour.Popref_popi_popi: case StackBehaviour.Popref_popi_popi8:
            case StackBehaviour.Popref_popi_popr4: case StackBehaviour.Popref_popi_popr8: case StackBehaviour.Popref_popi_popref: return 3;
            case StackBehaviour.Varpop:
                if (i.Operand is MethodReference m)
                {
                    if (i.OpCode.Code == Code.Newobj) return m.Parameters.Count;
                    return m.Parameters.Count + (m.HasThis && !m.ExplicitThis ? 1 : 0);
                }
                return -1;
            default: return -1;
        }
    }

    public static int Pushes(Instruction i)
    {
        switch (i.OpCode.StackBehaviourPush)
        {
            case StackBehaviour.Push0: return 0;
            case StackBehaviour.Push1_push1: return 2;
            case StackBehaviour.Varpush:
                if (i.Operand is MethodReference m) return m.ReturnType.MetadataType == MetadataType.Void ? 0 : 1;
                return -1;
            default: return 1;
        }
    }

    public static HashSet<Instruction> Targets(MethodBody b)
    {
        var t = new HashSet<Instruction>();
        foreach (var i in b.Instructions)
        {
            if (i.Operand is Instruction x) t.Add(x);
            else if (i.Operand is Instruction[] xs) foreach (var y in xs) t.Add(y);
        }
        foreach (var h in b.ExceptionHandlers) { t.Add(h.TryStart); t.Add(h.HandlerStart); if (h.FilterStart != null) t.Add(h.FilterStart); }
        return t;
    }

    /// <summary>The producers of the call's n arguments (index 0 = the first), or null when the walk can't tell.</summary>
    public static Instruction[] Producers(Instruction call, int n, HashSet<Instruction> targets)
    {
        var res = new Instruction[n];
        var tags = new List<int>();          // the stack still to account for, top last: arg index, or -1 for nested
        for (int a = 0; a < n; a++) tags.Add(a);
        int left = n;
        if (targets.Contains(call)) { }      // the call itself may be a target: its arguments still come before it
        for (var j = call.Previous; j != null && left > 0; j = j.Previous)
        {
            var fc = j.OpCode.FlowControl;
            if (fc == FlowControl.Branch || fc == FlowControl.Cond_Branch || fc == FlowControl.Return || fc == FlowControl.Throw) return null;
            int push = Pushes(j), pop = Pops(j);
            if (push < 0 || pop < 0) return null;
            if (j.OpCode.Code == Code.Dup)
            {
                if (tags.Count < 2) return null;
                int top = tags[tags.Count - 1], under = tags[tags.Count - 2];
                tags.RemoveRange(tags.Count - 2, 2);
                // dup: both copies are the one value below it
                int keep = top >= 0 ? top : under;
                if (top >= 0 && under >= 0) return null;
                tags.Add(keep);
            }
            else
            {
                if (tags.Count < push) return null;
                for (int p = 0; p < push; p++)
                {
                    int tag = tags[tags.Count - 1];
                    tags.RemoveAt(tags.Count - 1);
                    if (tag >= 0) { if (push != 1) return null; res[tag] = j; left--; }
                }
                for (int p = 0; p < pop; p++) tags.Add(-1);
            }
            if (left > 0 && targets.Contains(j)) return null;
        }
        return left == 0 ? res : null;
    }
}
