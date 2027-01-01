using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace KaiCleave
{
    public sealed class SubModule : MBSubModuleBase
    {
        internal const string HarmonyId = "kai.cleave.bannerlord.1.3.15";
        internal const string Version = "v1.3.15.32";
        private Harmony _harmony;
        private static string _patchError;
        private static string _configWarning;
        internal static bool CombatReady { get; private set; }

        internal static string StatusText
        {
            get
            {
                string status = !CoopRuntime.CombatPatchesAllowed ? Lang.Pick("Сервер кампании", "Campaign server") :
                    !CombatReady ? Lang.Pick("Боевые патчи неактивны", "Combat patches inactive") :
                    Lang.Pick("Боевые патчи установлены", "Combat patches installed");
                if (_patchError != null) status += " (" + _patchError + ")";
                if (_configWarning != null) status += " | " + _configWarning;
                if (KaiSettings.DebugLogging && DebugLogger.Error != null) status += " | LOG " + DebugLogger.Error;
                if (!KaiSettings.Enabled || (!KaiSettings.FullMomentum && !KaiSettings.ForceSlicedThrough))
                    status += Lang.Pick(" | Клив отключён", " | Cleave off");
                else if (KaiSettings.MaxTargetsPerSwing == 1)
                    status += Lang.Pick(" | Лимит в одну цель", " | One target only");
                return status;
            }
        }

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            _configWarning = KaiSettings.Load();
            _patchError = null;
            CombatReady = false;
            DebugLogger.StartSession(Version);
            if (CoopRuntime.CombatPatchesAllowed)
            {
                try
                {
                    if (Harmony.HasAnyPatches(HarmonyId)) _patchError = "duplicate Harmony ID";
                    else
                    {
                        _harmony = new Harmony(HarmonyId);
                        _harmony.PatchAll(typeof(SubModule).Assembly);
                        CheckPatches();
                    }
                }
                catch (Exception ex)
                {
                    CombatReady = false;
                    _patchError = ex.GetType().Name;
                    DebugLogger.Write("patch installation failed " + ex.Message);
                    RemovePatches();
                }
            }

            if (KaiSettings.ShowLoadMessage || _configWarning != null || _patchError != null)
                InformationManager.DisplayMessage(new InformationMessage("[KaiCleave] " + Version + " | F10 | " + StatusText));
        }

        internal static bool Installed(MethodBase target, Type patchClass, bool prefix)
        {
            if (target == null)
            {
                if (KaiSettings.DebugLogging) DebugLogger.Write("patch class=" + patchClass.Name + " target=missing");
                return false;
            }
            Patches info = Harmony.GetPatchInfo(target);
            if (info == null)
            {
                if (KaiSettings.DebugLogging) DebugLogger.Write("patch target=" + target.Name + " installed=False owners=none");
                return false;
            }
            bool present = (prefix ? info.Prefixes : info.Postfixes)
                .Any(p => p.owner == HarmonyId && p.PatchMethod?.DeclaringType == patchClass);
            if (KaiSettings.DebugLogging)
                DebugLogger.Write("patch target=" + target.DeclaringType?.FullName + "." + target.Name +
                    " kind=" + (prefix ? "prefix" : "postfix") + " installed=" + present +
                    " owners=" + string.Join(",", info.Owners));
            return present;
        }

        private static bool CheckNative()
        {
            var register = AccessTools.Method(typeof(Mission), "RegisterBlow");
            var helper = typeof(MissionCombatMechanicsHelper);
            // Inspect every hook, even after a missing one, to make the failure actionable.
            bool ok = Installed(register, typeof(RegisterBlowPatch), true);
            ok &= Installed(register, typeof(RegisterBlowPatch), false);
            ok &= Installed(AccessTools.Method(helper, nameof(MissionCombatMechanicsHelper.UpdateMomentumRemaining)),
                typeof(CleaveMomentumPatch), true);
            ok &= Installed(AccessTools.Method(helper, nameof(MissionCombatMechanicsHelper.DecideWeaponCollisionReaction)),
                typeof(NativeReactionPatch), false);
            return ok;
        }

        private void CheckPatches()
        {
            if (_harmony == null) return;
            try
            {
                CombatReady = CheckNative();
                _patchError = CombatReady ? null : "missing native hook";
                if (CombatReady) TorCompatibility.TryPatch(_harmony);
            }
            catch (Exception ex)
            {
                CombatReady = false;
                _patchError = ex.GetType().Name;
                DebugLogger.Write("patch verification failed " + ex.Message);
            }
            DebugLogger.Write("combat patches " + (CombatReady ? "ACTIVE" : "INACTIVE") +
                " TOR=" + TorCompatibility.Status + " error=" + (_patchError ?? "none"));
        }

        internal static void StartDiagnostics()
        {
            DebugLogger.StartSession(Version);
            try
            {
                bool native = CheckNative();
                DebugLogger.Write("native installed=" + native + " active=" + CombatReady +
                    " TOR=" + TorCompatibility.Status + " error=" + (_patchError ?? "none"));
            }
            catch (Exception ex) { DebugLogger.Write("patch inspection failed " + ex.GetType().Name); }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            InGameSettings.Tick();
            if (Input.IsKeyPressed(InputKey.F10)) InGameSettings.OpenRoot();
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            CheckPatches();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            SwingTracker.Reset();
            CheckPatches();
            if (mission != null && CoopRuntime.CombatPatchesAllowed)
                mission.AddMissionBehavior(new SwingObserver());
            DebugLogger.Write("mission initialized | combat=" + CombatReady +
                " TOR=" + TorCompatibility.Status + " | " + CoopRuntime.Describe());
        }

        private void RemovePatches()
        {
            CombatReady = false;
            try { _harmony?.UnpatchAll(HarmonyId); }
            catch (Exception ex) { DebugLogger.Write("unpatch failed " + ex.GetType().Name); }
            _harmony = null;
            TorCompatibility.Reset();
        }

        protected override void OnSubModuleUnloaded()
        {
            RemovePatches();
            SwingTracker.Reset();
            DebugLogger.Summary();
            DebugLogger.Write("module unload | flushing async logger");
            DebugLogger.FlushAndStop();
            base.OnSubModuleUnloaded();
        }
    }
}
