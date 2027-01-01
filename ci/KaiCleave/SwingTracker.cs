using System.Collections.Generic;
using TaleWorlds.MountAndBlade;

namespace KaiCleave
{
    internal static class SwingTracker
    {
        // Do not retain native agents after the mission. The reference also distinguishes
        // a respawn from an old occupant of the same agent index.
        private static readonly Dictionary<int, Entry> States = new Dictionary<int, Entry>();
        private static readonly object Sync = new object();

        private sealed class Entry
        {
            internal Agent Agent;
            internal readonly SwingWindow Window = new SwingWindow();
        }

        internal struct Reservation
        {
            internal SwingWindow Window;
            internal int Id, Victim;
        }

        internal static void Reset()
        {
            lock (Sync) States.Clear();
        }

        private static int Ready(Agent.ActionStage stage, int bit) =>
            stage == Agent.ActionStage.AttackReady || stage == Agent.ActionStage.AttackQuickReady ? bit : 0;

        private static int Released(Agent.ActionStage stage, int bit) =>
            stage == Agent.ActionStage.AttackRelease ? bit : 0;

        private static void Sample(Agent agent, SwingWindow window)
        {
            var a = agent.GetCurrentActionStage(0);
            var b = agent.GetCurrentActionStage(1);
            window.Observe(Ready(a, 1) | Ready(b, 2), Released(a, 1) | Released(b, 2));
        }

        internal static void ObservePlayer(Agent player)
        {
            if (player == null || !player.IsActive()) return;
            lock (Sync)
            {
                if (States.TryGetValue(player.Index, out Entry entry) && ReferenceEquals(entry.Agent, player))
                    Sample(player, entry.Window);
            }
        }

        // A contact can precede the tick which observes release. Sample on both paths.
        private static SwingWindow Contact(Agent attacker, in AttackCollisionData data)
        {
            int index = attacker.Index;
            if (!States.TryGetValue(index, out Entry entry) || !ReferenceEquals(entry.Agent, attacker))
                States[index] = entry = new Entry { Agent = attacker };
            SwingWindow window = entry.Window;
            Sample(attacker, window);
            int slot = data.AffectorWeaponSlotOrMissileIndex;
            var mission = Mission.Current;
            double seconds = mission != null ? mission.CurrentTime :
                (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
            var reason = window.Contact(slot, (int)data.AttackDirection, data.AttackProgress, seconds);
            if (reason != SwingBoundary.Same && KaiSettings.DebugLogging)
                DebugLogger.Write("swing=" + window.Id + " reset=" + reason + " attacker=" + index +
                    " slot=" + slot + " direction=" + data.AttackDirection + " progress=" + data.AttackProgress);
            return window;
        }

        internal static bool TryRegisterHit(Agent attacker, Agent victim, in AttackCollisionData data,
            out Reservation state)
        {
            state = default;
            lock (Sync)
            {
                var swing = Contact(attacker, in data);
                var result = swing.Register(victim.Index, KaiSettings.MaxTargetsPerSwing);
                if (result != HitDecision.Accept)
                {
                    if (KaiSettings.DebugLogging)
                        DebugLogger.Write((result == HitDecision.Duplicate ? "duplicate-suppressed" : "target-cap-suppressed") +
                            " swing=" + swing.Id + " attacker=" + attacker.Index + " victim=" + victim.Index +
                            " progress=" + data.AttackProgress + " count=" + swing.Count);
                    return false;
                }
                state = new Reservation { Window = swing, Id = swing.Id, Victim = victim.Index };
                return true;
            }
        }

        internal static void Complete(Reservation state, bool ran)
        {
            if (state.Window == null) return;
            if (!ran)
            {
                lock (Sync) state.Window.Cancel(state.Id, state.Victim);
            }
            if (KaiSettings.DebugLogging)
                DebugLogger.Write("register-result swing=" + state.Id + " victim=" + state.Victim + " original=" + ran);
        }

        internal static bool CanContinueAfterCurrent(Agent attacker, in AttackCollisionData data)
        {
            lock (Sync) return Contact(attacker, in data).Count < KaiSettings.MaxTargetsPerSwing;
        }

        internal static int GetHitCount(Agent attacker)
        {
            lock (Sync)
                return States.TryGetValue(attacker.Index, out Entry e) && ReferenceEquals(e.Agent, attacker)
                    ? e.Window.Count : 0;
        }
    }

    internal sealed class SwingObserver : MissionLogic
    {
        public override void OnMissionTick(float dt)
        {
            base.OnMissionTick(dt);
            if (SubModule.CombatReady && KaiSettings.Enabled)
                SwingTracker.ObservePlayer(Mission.MainAgent);
            DebugLogger.Tick(dt);
        }

        public override void OnRemoveBehavior()
        {
            DebugLogger.Summary();
            SwingTracker.Reset();
            base.OnRemoveBehavior();
        }
    }
}
