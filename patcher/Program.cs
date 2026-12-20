// The Plane Image Plugin fix: LordAshes' PlaneImagePlugin 2.0.1, edited in its own compiled code (Mono.Cecil) at the
// places that no longer match the game, so nothing else about it changes.
//
//   dotnet run -- <path to PlaneImagePlugin.dll>      patches that file in place
//
// Patching an already patched file changes nothing (and says so).

using Mono.Cecil;
using Mono.Cecil.Cil;

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: dotnet run -- <PlaneImagePlugin.dll>");
    return 2;
}

var path = Path.GetFullPath(args[0]);
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(path));
var bytes = File.ReadAllBytes(path); // read fully, so the file can be written back in place
using var module = ModuleDefinition.ReadModule(new MemoryStream(bytes), new ReaderParameters { AssemblyResolver = resolver });
var changed = PlaneImage.Patch(module);
if (changed == 0)
{
    Console.WriteLine("nothing to change: already patched, or a version this patcher does not know");
    return 1;
}
module.Write(path);
Console.WriteLine($"patched {changed} place(s) in {Path.GetFileName(path)}");
return 0;

static class PlaneImage
{
    // 1. TaleSpire's SystemMessage.AskForTextInput is now
    //   (string title, string message, int minimumStringLength, string acceptBtnText, Action<string> onAccept,
    //    string cancelBtnText = "", Action onCancel = null, string inputString = "")
    // PlaneImagePlugin 2.0.1 builds its argument array for the old order, with the accept button's text where the
    // minimum length now goes: every add/replace hotkey throws "String cannot be converted to Int32". Its array is
    //   [0] title  [1] message  [2] "Set"  [3] onAccept  [5] "Canel"  [7] "Plane Image"
    // and becomes
    //   [0] title  [1] message  [2] 1  [3] "Set"  [4] onAccept  [5] "Cancel"  [7] ""
    public static int Patch(ModuleDefinition module)
    {
        var type = module.GetType("LordAshes.PlaneImagePlugin") ?? throw new Exception("no LordAshes.PlaneImagePlugin type");
        return PromptArguments(module, type) + Culling(module, type);
    }

    // 2. PlaneBuild sets every plane's renderer.bounds to a 2-tile cube at the board's origin. On a MeshRenderer that is
    // the culling box in world space, wherever the plane is and however big: the plane is drawn only while that
    // spot is on screen. A plane away from the origin, or a big one looked at anywhere but there, vanishes. The
    // fixed box goes; ResetBounds() hands culling back to the mesh's own bounds, which follow the plane.
    static int Culling(ModuleDefinition module, TypeDefinition type)
    {
        var build = type.Methods.Single(m => m.Name == "PlaneBuild");
        var il = build.Body.GetILProcessor();
        var done = 0;
        foreach (var call in build.Body.Instructions.Where(i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference m
                     && m.Name == "set_bounds" && m.DeclaringType.Name == "Renderer").ToList())
        {
            var renderer = ((MethodReference)call.Operand).DeclaringType;
            var reset = new MethodReference("ResetBounds", module.TypeSystem.Void, renderer) { HasThis = true };
            il.InsertBefore(call, il.Create(OpCodes.Pop)); // the Bounds value
            call.Operand = module.ImportReference(reset);
            done++;
        }
        return done;
    }

    static int PromptArguments(ModuleDefinition module, TypeDefinition type)
    {
        var update = type.Methods.Single(m => m.Name == "Update");
        var il = update.Body.GetILProcessor();
        var code = update.Body.Instructions;
        var done = 0;
        for (var i = 2; i < code.Count; i++)
        {
            // dup; ldc.i4.2; ldstr "Set"; stelem.ref — the accept text in the minimum length's place
            if (!(code[i].OpCode == OpCodes.Ldstr && (string)code[i].Operand == "Set" && code[i - 1].OpCode == OpCodes.Ldc_I4_2
                  && code[i - 2].OpCode == OpCodes.Dup)) continue;

            // the onAccept delegate's slot, before the array reaches its call; checked before anything changes
            var j = i + 1;
            while (j < code.Count && code[j].OpCode != OpCodes.Ldc_I4_3 && code[j].OpCode != OpCodes.Call) j++;
            if (j == code.Count || code[j].OpCode != OpCodes.Ldc_I4_3)
            {
                Console.Error.WriteLine($"skipped the prompt at IL_{code[i].Offset:x4}: no onAccept slot after \"Set\"");
                continue;
            }
            code[i - 1].OpCode = OpCodes.Ldc_I4_3; // "Set" moves to acceptBtnText
            code[j].OpCode = OpCodes.Ldc_I4_4;
            for (var k = j; k < code.Count && code[k].OpCode != OpCodes.Call; k++)
            {
                if (code[k].OpCode != OpCodes.Ldstr) continue;
                if ((string)code[k].Operand == "Canel") code[k].Operand = "Cancel";
                else if ((string)code[k].Operand == "Plane Image" && code[k - 1].OpCode == OpCodes.Ldc_I4_7) code[k].Operand = ""; // inputString: start empty
            }
            // the new minimum length, 1, in slot 2: dup; ldc.i4.2; ldc.i4.1; box int32; stelem.ref
            var at = code[i - 2];
            il.InsertBefore(at, il.Create(OpCodes.Dup));
            il.InsertBefore(at, il.Create(OpCodes.Ldc_I4_2));
            il.InsertBefore(at, il.Create(OpCodes.Ldc_I4_1));
            il.InsertBefore(at, il.Create(OpCodes.Box, module.TypeSystem.Int32));
            il.InsertBefore(at, il.Create(OpCodes.Stelem_Ref));
            i += 5;
            done++;
        }
        return done;
    }
}
