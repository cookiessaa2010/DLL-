using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace KaiCleave
{
    /// <summary>
    /// Dependency-free in-game settings UI. Uses Bannerlord's native inquiry widgets,
    /// so KaiCleave does not require MCM/ButterLib/UIExtenderEx just to expose settings.
    /// </summary>
    internal static class InGameSettings
    {
        private static bool _menuOpen;
        private static bool _reopenRoot;

        internal static void Tick()
        {
            if (_reopenRoot && !_menuOpen)
            {
                _reopenRoot = false;
                OpenRoot();
            }
        }

        internal static void OpenRoot()
        {
            if (_menuOpen)
                return;

            _menuOpen = true;
            var options = new List<InquiryElement>
            {
                Entry("enabled", Lang.Pick("Клив: ", "Cleave: ") + OnOff(KaiSettings.Enabled),
                    Lang.Pick("Главный переключатель мода. Изменение применяется сразу.", "Master switch. Changes apply immediately.")),
                Entry("momentum", Lang.Pick("Сохранять импульс: ", "Keep momentum: ") + OnOff(KaiSettings.FullMomentum),
                    Lang.Pick("Сохраняет оставшийся импульс при допустимом контакте.", "Preserve remaining momentum on eligible contact.")),
                Entry("reaction", Lang.Pick("Продолжать взмах: ", "Force swing continuation: ") + OnOff(KaiSettings.ForceSlicedThrough),
                    Lang.Pick("Применяет SlicedThrough. Для полного отключения используйте Клив.", "Apply SlicedThrough. Use Cleave to disable the whole mod.")),
                Entry("maxTargets", Lang.Pick("Максимум целей за взмах: ", "Targets per swing: ") + KaiSettings.MaxTargetsPerSwing,
                    Lang.Pick("Считаются только цели, получившие урон. Блок щитом или оружием лимит не расходует.", "Only damaged targets count. Shield or weapon blocks do not use the target limit.")),
                Entry("shield", Lang.Pick("Двуручное / древковое проходит через щит: ", "2H / polearm through shield: ") + OnOff(KaiSettings.HeavyShieldContinue),
                    Lang.Pick("Для двуручного оружия и всех древковых, включая одноручный хват.", "For two-handed weapons and all polearms, including one-handed grip.")),
                Entry("weaponBlock", Lang.Pick("Двуручное / древковое проходит через блок оружием: ", "2H / polearm through weapon block: ") + OnOff(KaiSettings.HeavyWeaponBlockContinue),
                    Lang.Pick("Если включено, двуручное и древковое оружие может продолжить взмах после блока оружием, парирования или chamber-блока. Сильнее влияет на баланс дуэлей.", "When enabled, two-handed weapons and polearms may continue after a weapon block, parry or chamber. This affects duel balance more strongly.")),
                Entry("thrusts", Lang.Pick("Клив колющими атаками: ", "Thrust cleave: ") + OnOff(KaiSettings.AllowThrusts),
                    Lang.Pick("Рекомендуется выключить. Обычный клив рассчитан на рубящие и вертикальные взмахи.", "Recommended OFF. Normal cleave is intended for horizontal and vertical swings.")),
                Entry("friendly", Lang.Pick("Удары по союзникам: ", "Friendly hits: ") + OnOff(KaiSettings.AllowFriendlyTargets),
                    Lang.Pick("Рекомендуется выключить.", "Recommended OFF.")),
                Entry("weapons", Lang.Pick("Классы оружия...", "Weapon classes"),
                    Lang.Pick("Включение или отключение клива для отдельных классов оружия. Это не профиль урона и не снижение урона по цепочке.", "Enable or disable cleave by weapon class. This does not alter damage or reduce it along the hit chain.")),
                Entry("debug", Lang.Pick("Отладочный лог: ", "Debug log: ") + OnOff(KaiSettings.DebugLogging),
                    Lang.Pick("Асинхронный диагностический лог ударов, блоков и таймингов.", "Asynchronous diagnostic log for hits, blocks and timing.")),
                Entry("loadMessage", Lang.Pick("Сообщение при загрузке: ", "Load message: ") + OnOff(KaiSettings.ShowLoadMessage),
                    Lang.Pick("Показывать версию KaiCleave и режим работы при загрузке мода.", "Show KaiCleave version and mode when the module loads."))
            };

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                "KaiCleave " + SubModule.Version + Lang.Pick(" — Настройки", " Settings"),
                Lang.Pick("Выберите пункт и нажмите ИЗМЕНИТЬ. Настройки сохраняются в KaiCleave.ini.", "Select an option and press CHANGE. Settings are saved in KaiCleave.ini.") + "\n" + SubModule.StatusText,
                options,
                true,
                1,
                1,
                Lang.Pick("ИЗМЕНИТЬ", "CHANGE"),
                Lang.Pick("ЗАКРЫТЬ", "CLOSE"),
                OnRootSelected,
                OnClosed));
        }

        private static void OnRootSelected(List<InquiryElement> selected)
        {
            _menuOpen = false;
            if (selected == null || selected.Count == 0)
                return;

            string id = selected[0].Identifier as string;
            switch (id)
            {
                case "enabled":
                    KaiSettings.Enabled = !KaiSettings.Enabled;
                    SwingTracker.Reset();
                    SaveAndReturn();
                    break;
                case "momentum":
                    KaiSettings.FullMomentum = !KaiSettings.FullMomentum;
                    SaveAndReturn();
                    break;
                case "reaction":
                    KaiSettings.ForceSlicedThrough = !KaiSettings.ForceSlicedThrough;
                    SaveAndReturn();
                    break;
                case "maxTargets":
                    OpenMaxTargets();
                    break;
                case "shield":
                    KaiSettings.HeavyShieldContinue = !KaiSettings.HeavyShieldContinue;
                    SaveAndReturn();
                    break;
                case "weaponBlock":
                    KaiSettings.HeavyWeaponBlockContinue = !KaiSettings.HeavyWeaponBlockContinue;
                    SaveAndReturn();
                    break;
                case "thrusts":
                    KaiSettings.AllowThrusts = !KaiSettings.AllowThrusts;
                    SaveAndReturn();
                    break;
                case "friendly":
                    KaiSettings.AllowFriendlyTargets = !KaiSettings.AllowFriendlyTargets;
                    SaveAndReturn();
                    break;
                case "weapons":
                    OpenWeapons();
                    break;
                case "debug":
                    if (KaiSettings.DebugLogging) DebugLogger.Summary();
                    KaiSettings.DebugLogging = !KaiSettings.DebugLogging;
                    if (KaiSettings.DebugLogging) SubModule.StartDiagnostics();
                    else DebugLogger.FlushAndStop();
                    SaveAndReturn();
                    break;
                case "loadMessage":
                    KaiSettings.ShowLoadMessage = !KaiSettings.ShowLoadMessage;
                    SaveAndReturn();
                    break;
                default:
                    _reopenRoot = true;
                    break;
            }
        }

        private static void OpenMaxTargets()
        {
            _menuOpen = true;
            int[] values = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 16, 24, 32 };
            var options = new List<InquiryElement>();
            foreach (int value in values)
            {
                options.Add(new InquiryElement(
                    value,
                    (value == KaiSettings.MaxTargetsPerSwing ? Lang.Pick("[ТЕКУЩЕЕ] ", "[CURRENT] ") : string.Empty) + value + Lang.Pick(" целей", " hits"),
                    null,
                    true,
                    Lang.Pick("Максимальное количество целей, которые могут получить урон за один отслеживаемый взмах.", "Maximum number of targets that may take damage during one tracked swing.")));
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                Lang.Pick("KaiCleave — Максимум целей", "KaiCleave - Target cap"),
                Lang.Pick("Выберите максимальное количество целей, получающих урон за один взмах.", "Choose the max targets that can take damage from one swing."),
                options,
                true,
                1,
                1,
                Lang.Pick("УСТАНОВИТЬ", "SET"),
                Lang.Pick("НАЗАД", "BACK"),
                selected =>
                {
                    _menuOpen = false;
                    if (selected != null && selected.Count > 0 && selected[0].Identifier is int value)
                    {
                        KaiSettings.MaxTargetsPerSwing = value;
                        SaveAndReturn();
                    }
                    else
                    {
                        _reopenRoot = true;
                    }
                },
                OnBack));
        }

        private static void OpenWeapons()
        {
            _menuOpen = true;
            var options = new List<InquiryElement>
            {
                WeaponEntry("1hs", Lang.Pick("Одноручный меч", "1H sword"), KaiSettings.OneHandedSword),
                WeaponEntry("2hs", Lang.Pick("Двуручный меч", "2H sword"), KaiSettings.TwoHandedSword),
                WeaponEntry("1ha", Lang.Pick("Одноручный топор", "1H axe"), KaiSettings.OneHandedAxe),
                WeaponEntry("2ha", Lang.Pick("Двуручный топор", "2H axe"), KaiSettings.TwoHandedAxe),
                WeaponEntry("1hp", Lang.Pick("Одноручное древковое", "1H polearm"), KaiSettings.OneHandedPolearm),
                WeaponEntry("2hp", Lang.Pick("Двуручное древковое", "2H polearm"), KaiSettings.TwoHandedPolearm),
                WeaponEntry("lgp", Lang.Pick("Древковое с низким хватом", "Low-grip polearm"), KaiSettings.LowGripPolearm),
                WeaponEntry("mace", Lang.Pick("Булава", "Mace"), KaiSettings.Mace),
                WeaponEntry("2hm", Lang.Pick("Двуручная булава", "Two-handed mace"), KaiSettings.TwoHandedMace),
                WeaponEntry("dagger", Lang.Pick("Кинжал", "Dagger"), KaiSettings.Dagger),
                WeaponEntry("pick", Lang.Pick("Кирка", "Pick"), KaiSettings.Pick)
            };

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                Lang.Pick("KaiCleave — Классы оружия", "KaiCleave - Weapons"),
                Lang.Pick("Выберите один класс оружия и нажмите ПЕРЕКЛЮЧИТЬ.", "Select one weapon class and press TOGGLE."),
                options,
                true,
                1,
                1,
                Lang.Pick("ПЕРЕКЛЮЧИТЬ", "TOGGLE"),
                Lang.Pick("НАЗАД", "BACK"),
                OnWeaponSelected,
                OnBack));
        }

        private static void OnWeaponSelected(List<InquiryElement> selected)
        {
            _menuOpen = false;
            if (selected == null || selected.Count == 0)
            {
                _reopenRoot = true;
                return;
            }

            switch (selected[0].Identifier as string)
            {
                case "1hs": KaiSettings.OneHandedSword = !KaiSettings.OneHandedSword; break;
                case "2hs": KaiSettings.TwoHandedSword = !KaiSettings.TwoHandedSword; break;
                case "1ha": KaiSettings.OneHandedAxe = !KaiSettings.OneHandedAxe; break;
                case "2ha": KaiSettings.TwoHandedAxe = !KaiSettings.TwoHandedAxe; break;
                case "1hp": KaiSettings.OneHandedPolearm = !KaiSettings.OneHandedPolearm; break;
                case "2hp": KaiSettings.TwoHandedPolearm = !KaiSettings.TwoHandedPolearm; break;
                case "lgp": KaiSettings.LowGripPolearm = !KaiSettings.LowGripPolearm; break;
                case "mace": KaiSettings.Mace = !KaiSettings.Mace; break;
                case "2hm": KaiSettings.TwoHandedMace = !KaiSettings.TwoHandedMace; break;
                case "dagger": KaiSettings.Dagger = !KaiSettings.Dagger; break;
                case "pick": KaiSettings.Pick = !KaiSettings.Pick; break;
            }

            SaveAndReturn();
        }

        private static InquiryElement Entry(string id, string title, string hint)
        {
            return new InquiryElement(id, title, null, true, hint);
        }

        private static InquiryElement WeaponEntry(string id, string name, bool enabled)
        {
            return Entry(id, name + ": " + OnOff(enabled), Lang.Pick("Переключить клив для этого класса оружия.", "Toggle cleave for this weapon class."));
        }

        private static string OnOff(bool value)
        {
            return value ? Lang.Pick("ВКЛ", "ON") : Lang.Pick("ВЫКЛ", "OFF");
        }

        private static void SaveAndReturn()
        {
            bool ok = KaiSettings.Save();
            string message = ok
                ? Lang.Pick("Настройки сохранены.", "Settings saved.")
                : Lang.Pick("Ошибка записи KaiCleave.ini. Изменения действуют до выхода.", "Could not save KaiCleave.ini. Changes are temporary.");
            InformationManager.DisplayMessage(new InformationMessage("[KaiCleave] " + message));
            _reopenRoot = true;
        }

        private static void OnBack(List<InquiryElement> ignored)
        {
            _menuOpen = false;
            _reopenRoot = true;
        }

        private static void OnClosed(List<InquiryElement> ignored)
        {
            _menuOpen = false;
        }
    }
}

