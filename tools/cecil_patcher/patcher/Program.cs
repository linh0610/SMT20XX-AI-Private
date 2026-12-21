using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 4)
        {
            Console.Error.WriteLine("Usage: CecilPatcher <lb|smt20xx> <origAssembly.dll> <runtime.dll> <outAssembly.dll>");
            return 2;
        }

        string mode = args[0].ToLowerInvariant();
        string origPath = Path.GetFullPath(args[1]);
        string runtimePath = Path.GetFullPath(args[2]);
        string outPath = Path.GetFullPath(args[3]);
        string managedDir = Path.GetDirectoryName(outPath)!;

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managedDir);
        resolver.AddSearchDirectory(Path.GetDirectoryName(origPath)!);
        resolver.AddSearchDirectory(Path.GetDirectoryName(runtimePath)!);

        using var runtimeAsm = AssemblyDefinition.ReadAssembly(runtimePath);
        using var targetAsm = AssemblyDefinition.ReadAssembly(origPath, new ReaderParameters
        {
            AssemblyResolver = resolver,
            ReadWrite = false
        });

        var module = targetAsm.MainModule;
        var hooksType = runtimeAsm.MainModule.Types.First(t => t.Name == "Hooks");
        int patched = 0;

        if (mode == "smt20xx")
        {
            var translateRef = module.ImportReference(hooksType.Methods.First(m => m.Name == "TranslateDrawString"));
            patched += PatchDrawString(module, translateRef);
        }
        else if (mode == "lb")
        {
            var drawRef = module.ImportReference(hooksType.Methods.First(m => m.Name == "TranslateDrawString"));
            var winWrapRef = module.ImportReference(hooksType.Methods.First(m => m.Name == "TranslateWindowWrap"));
            var winNoWrapRef = module.ImportReference(hooksType.Methods.First(m => m.Name == "TranslateWindowNoWrap"));
            var selectRef = module.ImportReference(hooksType.Methods.First(m => m.Name == "TranslateSelectArray"));

            patched += PatchDrawString(module, drawRef);
            patched += PatchGtWndText(module, winWrapRef);
            patched += PatchGtWndSelect(module, selectRef);
            patched += PatchMap2DGetString(module, winNoWrapRef);
        }
        else
        {
            Console.Error.WriteLine($"Unknown mode: {mode}");
            return 2;
        }

        if (patched == 0)
        {
            Console.Error.WriteLine("ERROR: 0 methods patched!");
            return 1;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        targetAsm.Write(outPath);
        Console.WriteLine($"SUCCESS: Patched {patched} method(s) in {outPath}");
        return 0;
    }

    static int PatchDrawString(ModuleDefinition module, MethodReference translateRef)
    {
        var type = module.Types.FirstOrDefault(t => t.Name == "StGraphics");
        if (type == null) { Console.WriteLine("WARN: StGraphics not found"); return 0; }
        int count = 0;
        foreach (var m in type.Methods.Where(m => m.Name == "DrawString" && m.HasBody))
        {
            var strParam = m.Parameters.FirstOrDefault(p => p.ParameterType.FullName == "System.String");
            if (strParam == null) continue;
            var il = m.Body.GetILProcessor();
            var first = m.Body.Instructions[0];
            // arg = TranslateDrawString(arg)
            int argIdx = m.IsStatic ? strParam.Index : strParam.Index + 1;
            il.InsertBefore(first, il.Create(OpCodes.Ldarg, strParam));
            il.InsertBefore(first, il.Create(OpCodes.Call, translateRef));
            il.InsertBefore(first, il.Create(OpCodes.Starg, strParam));
            Console.WriteLine($"  Patched StGraphics.{m.Name}({string.Join(", ", m.Parameters.Select(p => p.ParameterType.Name))}) [param {strParam.Name}]");
            count++;
        }
        return count;
    }

    static int PatchGtWndText(ModuleDefinition module, MethodReference winWrapRef)
    {
        var type = module.Types.FirstOrDefault(t => t.Name == "GT_Wnd");
        if (type == null) { Console.WriteLine("WARN: GT_Wnd not found"); return 0; }
        int count = 0;
        foreach (var m in type.Methods.Where(m => m.Name == "Text" && m.HasBody && m.Parameters.Count == 2))
        {
            if (m.Parameters[0].ParameterType.FullName != "System.String") continue;
            var il = m.Body.GetILProcessor();
            var first = m.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg, m.Parameters[0]));
            il.InsertBefore(first, il.Create(OpCodes.Call, winWrapRef));
            il.InsertBefore(first, il.Create(OpCodes.Starg, m.Parameters[0]));
            Console.WriteLine($"  Patched GT_Wnd.Text(string, {m.Parameters[1].ParameterType.Name})");
            count++;
        }
        return count;
    }

    static int PatchGtWndSelect(ModuleDefinition module, MethodReference selectRef)
    {
        var type = module.Types.FirstOrDefault(t => t.Name == "GT_Wnd");
        if (type == null) return 0;
        int count = 0;
        foreach (var m in type.Methods.Where(m => m.Name == "Select" && m.HasBody))
        {
            var arrParam = m.Parameters.FirstOrDefault(p => p.ParameterType.FullName == "System.String[]");
            if (arrParam == null) continue;
            var il = m.Body.GetILProcessor();
            var first = m.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg, arrParam));
            il.InsertBefore(first, il.Create(OpCodes.Call, selectRef));
            Console.WriteLine($"  Patched GT_Wnd.Select({string.Join(", ", m.Parameters.Select(p => p.ParameterType.Name))})");
            count++;
        }
        return count;
    }

    static int PatchMap2DGetString(ModuleDefinition module, MethodReference winNoWrapRef)
    {
        var type = module.Types.FirstOrDefault(t => t.Name == "Map2D");
        if (type == null) { Console.WriteLine("WARN: Map2D not found"); return 0; }
        int count = 0;
        foreach (var m in type.Methods.Where(m => m.Name == "Get_string" && m.HasBody && m.ReturnType.FullName == "System.String"))
        {
            var il = m.Body.GetILProcessor();
            var rets = m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList();
            foreach (var r in rets)
            {
                var call = il.Create(OpCodes.Call, winNoWrapRef);
                il.InsertBefore(r, call);
                // Fix any branches targeting the ret instruction so they pass through our call first
                foreach (var instr in m.Body.Instructions)
                {
                    if (instr.Operand == r)
                        instr.Operand = call;
                    else if (instr.Operand is Instruction[] targets)
                    {
                        for (int i = 0; i < targets.Length; i++)
                            if (targets[i] == r) targets[i] = call;
                    }
                }
            }
            Console.WriteLine($"  Patched Map2D.Get_string() postfix ({rets.Count} ret sites)");
            count++;
        }
        return count;
    }
}
