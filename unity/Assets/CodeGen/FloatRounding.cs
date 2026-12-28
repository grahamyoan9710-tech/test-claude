using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace ClashHorizon.CodeGen
{
    // Online play needs the same float bits on every machine. Mono (PC) keeps float intermediates in double, IL2CPP (phones)
    // rounds each step: this rounds every float operation of an assembly (conv.r4), so no source line has to remember it.
    public static class FloatRounding
    {
        enum Kind : byte { Other, R4, R8 }

        public static int Apply(ModuleDefinition module)  // the number of roundings added
        {
            int n = 0;
            foreach (var t in module.GetTypes())
                foreach (var m in t.Methods)
                    if (m.HasBody) n += Method(m);
            return n;
        }

        static int Method(MethodDefinition m)
        {
            var body = m.Body;
            body.SimplifyMacros();
            var round = new List<Instruction>();
            var stack = new Stack<Kind>();
            var at = new Dictionary<Instruction, Kind[]>();  // the stack a forward branch brings to its target (c ? a : b)
            foreach (var h in body.ExceptionHandlers)
            {
                if (h.HandlerType != ExceptionHandlerType.Finally) at[h.HandlerStart] = new[] { Kind.Other };
                if (h.FilterStart != null) at[h.FilterStart] = new[] { Kind.Other };
            }
            bool falls = true;
            foreach (var i in body.Instructions)
            {
                if (at.TryGetValue(i, out var saved) || !falls)
                {
                    stack.Clear();
                    if (saved != null) for (int k = saved.Length - 1; k >= 0; --k) stack.Push(saved[k]);  // ToArray: top first
                }
                falls = true;
                Step(m, i, stack, round);
                if (i.Operand is Instruction target) at[target] = stack.ToArray();
                if (i.Operand is Instruction[] targets) foreach (var t in targets) at[t] = stack.ToArray();
                var flow = i.OpCode.FlowControl;
                if (flow == FlowControl.Branch || flow == FlowControl.Return || flow == FlowControl.Throw) falls = false;
            }
            var il = body.GetILProcessor();
            foreach (var i in round) il.InsertAfter(i, il.Create(OpCodes.Conv_R4));
            body.OptimizeMacros();
            return round.Count;
        }

        static void Step(MethodDefinition m, Instruction i, Stack<Kind> stack, List<Instruction> round)
        {
            void Pop(int n) { while (n-- > 0) stack.Pop(); }
            void Rounded()
            {
                stack.Push(Kind.R4);
                if (i.Next == null || i.Next.OpCode != OpCodes.Conv_R4) round.Add(i);
            }
            switch (i.OpCode.Code)
            {
                case Code.Add: case Code.Sub: case Code.Mul: case Code.Div: case Code.Rem:
                    Kind b = stack.Pop(), a = stack.Pop();
                    if (a == Kind.R8 || b == Kind.R8) stack.Push(Kind.R8);
                    else if (a == Kind.R4 || b == Kind.R4) Rounded();
                    else stack.Push(Kind.Other);
                    return;
                case Code.Dup: stack.Push(stack.Peek()); return;
                case Code.Neg: return;
                case Code.Ret: stack.Clear(); return;
                case Code.Leave: case Code.Leave_S: stack.Clear(); return;
                case Code.Call: case Code.Callvirt: case Code.Newobj:
                    var r = (MethodReference)i.Operand;
                    Pop(r.Parameters.Count + (r.HasThis && i.OpCode.Code != Code.Newobj ? 1 : 0));
                    if (i.OpCode.Code == Code.Newobj) { stack.Push(Kind.Other); return; }
                    if (r.ReturnType.MetadataType == MetadataType.Void) return;
                    Kind k = Of(r.ReturnType, r.DeclaringType, r);
                    if (k == Kind.R4 && r.DeclaringType.Scope != m.Module) Rounded();  // MathF: a JIT may inline it in double
                    else stack.Push(k);
                    return;
            }
            Pop(Count(i.OpCode.StackBehaviourPop));
            for (int n = Count(i.OpCode.StackBehaviourPush); n > 0; --n) stack.Push(Pushed(i));
        }

        static Kind Pushed(Instruction i)
        {
            switch (i.OpCode.Code)
            {
                case Code.Ldc_R4: case Code.Ldind_R4: case Code.Ldelem_R4: case Code.Conv_R4: return Kind.R4;
                case Code.Ldc_R8: case Code.Ldind_R8: case Code.Ldelem_R8: case Code.Conv_R8: case Code.Conv_R_Un: return Kind.R8;
                case Code.Ldloc: return Of(((VariableDefinition)i.Operand).VariableType);
                case Code.Ldarg: return Of(((ParameterDefinition)i.Operand).ParameterType);
                case Code.Ldfld: case Code.Ldsfld: var f = (FieldReference)i.Operand; return Of(f.FieldType, f.DeclaringType);
                case Code.Ldobj: case Code.Ldelem_Any: case Code.Unbox_Any: return Of((TypeReference)i.Operand);
                default: return Kind.Other;
            }
        }

        static Kind Of(TypeReference t, TypeReference owner = null, MethodReference call = null)
        {
            if (t is GenericParameter g)  // List<float>.Item, (float, int).Item1
            {
                var args = g.Type == GenericParameterType.Method ? (call as GenericInstanceMethod)?.GenericArguments
                                                                 : (owner as GenericInstanceType)?.GenericArguments;
                if (args == null) return Kind.Other;
                t = args[g.Position];
            }
            return t.MetadataType == MetadataType.Single ? Kind.R4 : t.MetadataType == MetadataType.Double ? Kind.R8 : Kind.Other;
        }

        static int Count(StackBehaviour b)
        {
            switch (b)
            {
                case StackBehaviour.Pop0: case StackBehaviour.Push0: return 0;
                case StackBehaviour.Pop1: case StackBehaviour.Popi: case StackBehaviour.Popref:
                case StackBehaviour.Push1: case StackBehaviour.Pushi: case StackBehaviour.Pushi8: case StackBehaviour.Pushr4:
                case StackBehaviour.Pushr8: case StackBehaviour.Pushref: return 1;
                case StackBehaviour.Pop1_pop1: case StackBehaviour.Popi_pop1: case StackBehaviour.Popi_popi: case StackBehaviour.Popi_popi8:
                case StackBehaviour.Popi_popr4: case StackBehaviour.Popi_popr8: case StackBehaviour.Popref_pop1: case StackBehaviour.Popref_popi:
                case StackBehaviour.Push1_push1: return 2;
                case StackBehaviour.Popi_popi_popi: case StackBehaviour.Popref_popi_popi: case StackBehaviour.Popref_popi_popi8:
                case StackBehaviour.Popref_popi_popr4: case StackBehaviour.Popref_popi_popr8: case StackBehaviour.Popref_popi_popref: return 3;
                default: throw new System.NotSupportedException("stack behaviour " + b);
            }
        }
    }
}
