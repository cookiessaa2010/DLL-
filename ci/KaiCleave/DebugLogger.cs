using System;
using System.Globalization;
using System.Threading;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace KaiCleave
{
    internal enum TraceStage { Register, Momentum, Native, Tor, Count }
    internal enum Reject
    {
        InactivePatch, Disabled, Passive, Network, MissingAgent, InactiveVictim, NotPlayer,
        Friendly, Missile, Alternative, Thrust, NoWeapon, NoUsage, WeaponOff, Shield,
        WeaponBlock, OtherCollision, NoDamage, MomentumOff, Crush, Depleted,
        ReactionOff, Limit, Count
    }

    internal static class DebugLogger
    {
        private static volatile LogWriter _writer;
        private static string _startError;
        private static readonly int[] Calls = new int[(int)TraceStage.Count];
        private static readonly int[] Rejections = new int[(int)TraceStage.Count * (int)Reject.Count];
        private static float _elapsed;
        internal static string Error => _startError ?? _writer?.Error;

        internal static void StartSession(string version)
        {
            if (!KaiSettings.DebugLogging) return;
            _startError = null;
            if (_writer != null && _writer.Stopping && _writer.Running)
            {
                _startError = "log drain pending";
                return;
            }
            if (_writer == null || !_writer.Running)
            {
                try { _writer = new LogWriter(KaiSettings.LogPath); }
                catch (Exception ex) { _startError = ex.GetType().Name; return; }
            }
            Write("KaiCleave " + version + " session started | AsyncLogging=True | timingThresholdMs=2");
            Write("runtime " + CoopRuntime.Describe());
            Write("settings " + KaiSettings.DescribeRuntimeSettings());
        }

        internal static void Write(string message)
        {
            if (!KaiSettings.DebugLogging) return;
            _writer?.Write(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " | " + message);
        }

        internal static void FlushAndStop()
        {
            var writer = _writer;
            if (writer == null) return;
            if (writer.Stop()) _writer = null;
            else _startError = "log drain timeout";
        }

        internal static long Begin(TraceStage stage)
        {
            if (!KaiSettings.DebugLogging) return 0;
            Interlocked.Increment(ref Calls[(int)stage]);
            return System.Diagnostics.Stopwatch.GetTimestamp();
        }

        internal static bool Denied(TraceStage stage, Reject reason, Agent attacker, Agent victim,
            in AttackCollisionData data, in MissionWeapon weapon)
        {
            if (!KaiSettings.DebugLogging) return false;
            int idx = (int)stage * (int)Reject.Count + (int)reason;
            int n = Interlocked.Increment(ref Rejections[idx]);
            // Keep AI traffic out of the detailed player trace while still counting every rejection.
            if (n <= 2 || (attacker != null && attacker.IsMainAgent && n <= 24))
            {
                string kind = weapon.IsEmpty || weapon.CurrentUsageItem == null ? "none" : weapon.CurrentUsageItem.WeaponClass.ToString();
                Write("deny stage=" + stage + " reason=" + reason + " attacker=" + attacker?.Index +
                      " main=" + attacker?.IsMainAgent + " victim=" + victim?.Index + " weapon=" + kind +
                      " slot=" + data.AffectorWeaponSlotOrMissileIndex + " dir=" + data.AttackDirection +
                      " progress=" + data.AttackProgress + " collision=" + data.CollisionResult +
                      " strike=" + data.StrikeType + " shield=" + data.AttackBlockedWithShield);
            }
            return false;
        }

        internal static void Tick(float dt)
        {
            if (!KaiSettings.DebugLogging) return;
            _elapsed += dt;
            if (_elapsed >= 15) Summary();
        }

        internal static void Summary()
        {
            _elapsed = 0;
            if (!KaiSettings.DebugLogging) return;
            for (int i = 0; i < Calls.Length; i++)
            {
                var text = new System.Text.StringBuilder();
                text.Append("summary stage=").Append((TraceStage)i).Append(" calls=").Append(Interlocked.Exchange(ref Calls[i], 0));
                for (int j = 0; j < (int)Reject.Count; j++)
                {
                    int n = Interlocked.Exchange(ref Rejections[i * (int)Reject.Count + j], 0);
                    if (n > 0) text.Append(" ").Append((Reject)j).Append("=").Append(n);
                }
                Write(text.Append(" dropped=").Append(_writer?.Dropped ?? 0).ToString());
            }
        }

        internal static void WriteTiming(string stage, long started, Agent attacker, Agent victim)
        {
            if (!KaiSettings.DebugLogging || started == 0) return;
            long elapsedTicks = System.Diagnostics.Stopwatch.GetTimestamp() - started;
            var ms = elapsedTicks * 1000d / System.Diagnostics.Stopwatch.Frequency;
            if (ms < 2d) return;
            Write("CLEAVE_TIMING|stage=" + stage +
                  "; ms=" + ms.ToString("0.###", CultureInfo.InvariantCulture) +
                  "; attacker=" + (attacker != null ? attacker.Index.ToString() : "null") +
                  "; victim=" + (victim != null ? victim.Index.ToString() : "null"));
        }

        internal static void WriteBlock(string stage, Agent attacker, Agent victim,
            in AttackCollisionData collisionData, WeaponClass weaponClass)
        {
            if (!KaiSettings.DebugLogging) return;
            Write(stage +
                  " attacker=" + (attacker != null ? attacker.Index.ToString() : "null") +
                  " victim=" + (victim != null ? victim.Index.ToString() : "null") +
                  " weapon=" + weaponClass +
                  " shield=" + collisionData.AttackBlockedWithShield +
                  " correctShield=" + collisionData.CorrectSideShieldBlock +
                  " collision=" + collisionData.CollisionResult +
                  " progress=" + collisionData.AttackProgress.ToString("0.000", CultureInfo.InvariantCulture));
        }

        internal static void WriteHit(string stage, Agent attacker, Agent victim,
            in AttackCollisionData collisionData, in MissionWeapon attackerWeapon,
            int damage, float momentum, MeleeCollisionReaction? before, MeleeCollisionReaction? after)
        {
            if (!KaiSettings.DebugLogging) return;
            string weapon = attackerWeapon.CurrentUsageItem != null ? attackerWeapon.CurrentUsageItem.WeaponClass.ToString() : "None";
            string reaction = before.HasValue ? " reaction=" + before.Value + "->" + (after.HasValue ? after.Value.ToString() : "?") : string.Empty;
            Write(stage +
                  " attacker=" + (attacker != null ? attacker.Index.ToString() : "null") +
                  " victim=" + (victim != null ? victim.Index.ToString() : "null") +
                  " weapon=" + weapon +
                  " damage=" + damage +
                  " armorAbsorb=" + collisionData.AbsorbedByArmor +
                  " momentum=" + momentum.ToString("0.000", CultureInfo.InvariantCulture) +
                  " progress=" + collisionData.AttackProgress.ToString("0.000", CultureInfo.InvariantCulture) +
                  " target=" + (attacker != null ? SwingTracker.GetHitCount(attacker).ToString() : "0") + reaction);
        }
    }
}

