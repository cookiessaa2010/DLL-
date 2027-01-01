using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace KaiCleave
{
    internal static class CleaveRules
    {
        internal static bool Eligible(TraceStage stage, Agent attacker, Agent victim,
            in AttackCollisionData data, in MissionWeapon weapon, int damage)
        {
            Reject reason;
            if (!SubModule.CombatReady) reason = Reject.InactivePatch;
            else if (!KaiSettings.Enabled || (!KaiSettings.FullMomentum && !KaiSettings.ForceSlicedThrough))
                reason = Reject.Disabled;
            else if (!CoopRuntime.CombatPatchesAllowed) reason = Reject.Passive;
            else if (!CoopRuntime.CoopModuleActive && GameNetwork.IsSessionActive) reason = Reject.Network;
            else if (attacker == null || victim == null) reason = Reject.MissingAgent;
            else if (!victim.IsActive()) reason = Reject.InactiveVictim;
            else if (!CoopRuntime.IsEligiblePlayerAttacker(attacker)) reason = Reject.NotPlayer;
            else if (!KaiSettings.AllowFriendlyTargets && attacker.IsFriendOf(victim)) reason = Reject.Friendly;
            else if (data.IsMissile) reason = Reject.Missile;
            else if (data.IsAlternativeAttack) reason = Reject.Alternative;
            else if (!KaiSettings.AllowThrusts && (StrikeType)data.StrikeType != StrikeType.Swing) reason = Reject.Thrust;
            else if (weapon.IsEmpty) reason = Reject.NoWeapon;
            else if (weapon.CurrentUsageItem == null) reason = Reject.NoUsage;
            else if (!KaiSettings.IsWeaponEnabled(weapon.CurrentUsageItem.WeaponClass)) reason = Reject.WeaponOff;
            else
            {
                WeaponClass kind = weapon.CurrentUsageItem.WeaponClass;
                bool canPassBlock = stage != TraceStage.Register && KaiSettings.IsHeavyTraversalWeapon(kind);
                if (data.AttackBlockedWithShield)
                {
                    if (canPassBlock && KaiSettings.HeavyShieldContinue)
                    {
                        DebugLogger.WriteBlock("heavy-shield-continue", attacker, victim, in data, kind);
                        return true;
                    }
                    reason = Reject.Shield;
                }
                else if (data.CollisionResult == CombatCollisionResult.Blocked ||
                         data.CollisionResult == CombatCollisionResult.Parried ||
                         data.CollisionResult == CombatCollisionResult.ChamberBlocked)
                {
                    if (canPassBlock && KaiSettings.HeavyWeaponBlockContinue)
                    {
                        DebugLogger.WriteBlock("heavy-weapon-block-continue", attacker, victim, in data, kind);
                        return true;
                    }
                    reason = Reject.WeaponBlock;
                }
                else if (data.CollisionResult != CombatCollisionResult.StrikeAgent) reason = Reject.OtherCollision;
                else if (damage <= 0) reason = Reject.NoDamage;
                else return true;
            }
            return DebugLogger.Denied(stage, reason, attacker, victim, in data, in weapon);
        }
    }

    [HarmonyPatch(typeof(Mission), "RegisterBlow")]
    internal static class RegisterBlowPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(
            Agent attacker,
            Agent victim,
            Blow b,
            ref AttackCollisionData collisionData,
            in MissionWeapon attackerWeapon,
            out SwingTracker.Reservation __state)
        {
            __state = default;
            long started = DebugLogger.Begin(TraceStage.Register);
            try
            {
                // Only real damage hits enter the duplicate/target-count registry.
                // Shield/weapon blocks may allow traversal, but they are not counted as damaged targets.
                if (!CleaveRules.Eligible(TraceStage.Register, attacker, victim, in collisionData, in attackerWeapon, b.InflictedDamage))
                    return true;

                return SwingTracker.TryRegisterHit(attacker, victim, in collisionData, out __state);
            }
            finally
            {
                DebugLogger.WriteTiming("register-blow", started, attacker, victim);
            }
        }

        // Another prefix can veto the original after our reservation. Do not spend a target on it.
        [HarmonyPostfix]
        private static void Postfix(SwingTracker.Reservation __state, bool __runOriginal)
        {
            SwingTracker.Complete(__state, __runOriginal);
        }
    }

    [HarmonyPatch(typeof(MissionCombatMechanicsHelper), nameof(MissionCombatMechanicsHelper.UpdateMomentumRemaining))]
    internal static class CleaveMomentumPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(
            ref float momentumRemaining,
            in Blow b,
            in AttackCollisionData collisionData,
            Agent attacker,
            Agent victim,
            in MissionWeapon attackerWeapon,
            bool isCrushThrough)
        {
            const TraceStage stage = TraceStage.Momentum;
            long started = DebugLogger.Begin(stage);
            try
            {
                if (!KaiSettings.FullMomentum || isCrushThrough)
                {
                    DebugLogger.Denied(stage, !KaiSettings.FullMomentum ? Reject.MomentumOff : Reject.Crush,
                        attacker, victim, in collisionData, in attackerWeapon);
                    return true;
                }
                if (!CleaveRules.Eligible(stage, attacker, victim, in collisionData, in attackerWeapon, b.InflictedDamage))
                    return true;
                if (momentumRemaining <= 0f || !SwingTracker.CanContinueAfterCurrent(attacker, in collisionData))
                {
                    DebugLogger.Denied(stage, momentumRemaining <= 0f ? Reject.Depleted : Reject.Limit,
                        attacker, victim, in collisionData, in attackerWeapon);
                    return true;
                }

                DebugLogger.WriteHit("momentum-preserved", attacker, victim, in collisionData, in attackerWeapon,
                    b.InflictedDamage, momentumRemaining, null, null);

                // Skip native momentum reduction for accepted cleave traversal.
                return false;
            }
            finally
            {
                DebugLogger.WriteTiming("momentum", started, attacker, victim);
            }
        }
    }

    [HarmonyPatch(typeof(MissionCombatMechanicsHelper), nameof(MissionCombatMechanicsHelper.DecideWeaponCollisionReaction))]
    internal static class NativeReactionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(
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
            long started = DebugLogger.Begin(TraceStage.Native);
            try
            {
                CleaveReaction.Apply(in registeredBlow, in collisionData, attacker, defender,
                    in attackerWeapon, momentumRemaining, ref colReaction, TraceStage.Native, isFatalHit);
            }
            finally
            {
                DebugLogger.WriteTiming("native-reaction", started, attacker, defender);
            }
        }
    }

    internal static class CleaveReaction
    {
        internal static void Apply(
            in Blow registeredBlow,
            in AttackCollisionData collisionData,
            Agent attacker,
            Agent defender,
            in MissionWeapon attackerWeapon,
            float momentumRemaining,
            ref MeleeCollisionReaction colReaction,
            TraceStage stage, bool isFatalHit)
        {
            if (KaiSettings.DebugLogging && attacker != null && attacker.IsMainAgent && isFatalHit)
                DebugLogger.Write("fatal stage=" + stage + " victim=" + defender?.Index + " active=" + defender?.IsActive());
            if (!KaiSettings.ForceSlicedThrough)
            {
                DebugLogger.Denied(stage, Reject.ReactionOff, attacker, defender, in collisionData, in attackerWeapon);
                return;
            }
            if (!CleaveRules.Eligible(stage, attacker, defender, in collisionData, in attackerWeapon,
                    registeredBlow.InflictedDamage)) return;
            if (!SwingTracker.CanContinueAfterCurrent(attacker, in collisionData))
            {
                DebugLogger.Denied(stage, Reject.Limit, attacker, defender, in collisionData, in attackerWeapon);
                return;
            }

            MeleeCollisionReaction before = colReaction;
            colReaction = MeleeCollisionReaction.SlicedThrough;

            DebugLogger.WriteHit(stage == TraceStage.Native ? "native-reaction" : "TOR-final-reaction", attacker, defender, in collisionData, in attackerWeapon,
                registeredBlow.InflictedDamage, momentumRemaining, before, colReaction);
        }
    }
}

