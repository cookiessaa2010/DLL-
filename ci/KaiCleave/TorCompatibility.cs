using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace KaiCleave
{
    internal static class TorCompatibility
    {
        internal static string Status { get; private set; } = "not-checked";
        internal static void Reset() => Status = "not-checked";

        internal static void TryPatch(Harmony harmony)
        {
            try
            {
                Type torType = AccessTools.TypeByName("TOR_Core.Models.TORAgentApplyDamageModel");
                if (torType == null)
                {
                    Status = "not-found";
                    return;
                }
                MethodInfo postfix = AccessTools.Method(typeof(TorCompatibility), nameof(TorReactionPostfix));
                var parameters = postfix.GetParameters();
                Type[] signature = Array.ConvertAll(parameters, p => p.ParameterType);
                MethodInfo target = torType.GetMethod("DecideWeaponCollisionReaction",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, signature, null);
                if (target == null || target.ReturnType != typeof(void) || target.IsAbstract)
                {
                    Status = "incompatible-signature";
                    return;
                }
                if (target.DeclaringType != torType)
                {
                    Status = "inherited:" + target.DeclaringType?.FullName;
                    return;
                }
                if (!SubModule.Installed(target, typeof(TorCompatibility), false))
                    harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                Status = SubModule.Installed(target, typeof(TorCompatibility), false)
                    ? "installed" : "missing-postfix";
            }
            catch (Exception ex)
            {
                Status = "failed:" + ex.GetType().Name;
                DebugLogger.Write("TOR patch failed: " + ex.GetType().Name + " " + ex.Message);
            }
        }

        private static void TorReactionPostfix(
            in Blow registeredBlow,
            in AttackCollisionData collisionData,
            Agent attacker,
            Agent defender,
            in MissionWeapon attackerWeapon,
            bool isFatalHit,
            bool isShruggedOff,
            float momentumRemaining,
            ref MeleeCollisionReaction colReaction)
        {
            long started = DebugLogger.Begin(TraceStage.Tor);
            try
            {
                CleaveReaction.Apply(in registeredBlow, in collisionData, attacker, defender,
                    in attackerWeapon, momentumRemaining, ref colReaction, TraceStage.Tor, isFatalHit);
            }
            finally
            {
                DebugLogger.WriteTiming("tor-reaction", started, attacker, defender);
            }
        }
    }
}

