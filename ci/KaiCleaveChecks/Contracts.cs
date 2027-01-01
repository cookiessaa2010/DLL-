using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Reflection-only lookup on the exact references resolved for this Release build.
// Never execute Bannerlord or Harmony in the portable test runner.
internal static class Contracts
{
    internal static void Verify(string references, string modulePath)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in File.ReadAllLines(references))
        {
            string key = Path.GetFileNameWithoutExtension(path);
            if (key.StartsWith("TaleWorlds.",StringComparison.Ordinal) || key=="0Harmony")
                files[key] = path;
        }

        AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve += (sender, args) =>
        {
            string path;
            if (files.TryGetValue(new AssemblyName(args.Name).Name, out path))
                return Assembly.ReflectionOnlyLoadFrom(path);
            return Assembly.ReflectionOnlyLoad(args.Name);
        };
        var game = Assembly.ReflectionOnlyLoadFrom(files["TaleWorlds.MountAndBlade"]);
        var mod = Assembly.ReflectionOnlyLoadFrom(modulePath);
        var helper = game.GetType("TaleWorlds.MountAndBlade.MissionCombatMechanicsHelper", true);
        var mission = game.GetType("TaleWorlds.MountAndBlade.Mission", true);
        Console.WriteLine("Contract reference = " + game.GetName().Name + " " + game.GetName().Version);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        foreach (var spec in new[] {
            new[] { "RegisterBlow", "RegisterBlowPatch", "Prefix" },
            new[] { "UpdateMomentumRemaining", "CleaveMomentumPatch", "Prefix" },
            new[] { "DecideWeaponCollisionReaction", "NativeReactionPatch", "Postfix" }
        })
        {
            Type owner = spec[0] == "RegisterBlow" ? mission : helper;
            var methods = owner.GetMethods(flags).Where(x => x.Name == spec[0]).ToArray();
            if (methods.Length == 0 && owner == mission)
            {
                Console.WriteLine("NOT TESTED: nonpublic RegisterBlow absent from reference metadata. Check the game via F10 and log.");
                continue;
            }
            if (methods.Length != 1) throw new Exception(spec[0] + " candidates = " + methods.Length);
            var original = methods.Single();
            var hook = mod.GetType("KaiCleave." + spec[1],true).GetMethod(spec[2],flags);
            var arguments = original.GetParameters().ToDictionary(p => p.Name);
            foreach (var p in hook.GetParameters().Where(x => !x.Name.StartsWith("__",StringComparison.Ordinal)))
            {
                ParameterInfo target;
                if (!arguments.TryGetValue(p.Name,out target) || Element(target.ParameterType) != Element(p.ParameterType))
                    throw new Exception(spec[0] + " parameter mismatch " + p.Name);
                if ((p.Name=="colReaction" || p.Name=="momentumRemaining" && spec[0]=="UpdateMomentumRemaining")
                        && (!target.ParameterType.IsByRef || !p.ParameterType.IsByRef))
                    throw new Exception(spec[0] + " lost writeback " + p.Name);
            }
            Console.WriteLine("Checked hook " + spec[0] + " args=" + string.Join(",",
                arguments.Values.Select(p => p.ParameterType.Name + " " + p.Name)));
        }
        var agent = game.GetType("TaleWorlds.MountAndBlade.Agent",true);
        var action = agent.GetMethod("GetCurrentActionStage",new[] { typeof(int) });
        if (action == null || action.ReturnType.FullName != "TaleWorlds.MountAndBlade.Agent+ActionStage")
            throw new Exception("Action stage API mismatch");
        Console.WriteLine("Checked Agent.GetCurrentActionStage");
    }

    private static string Element(Type t) => (t.IsByRef ? t.GetElementType() : t).FullName;
}
