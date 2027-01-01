# Kai Cleave v1.3.15.32

Состояние на 01.01.2027. Сборка для проверки в одиночной игре. База разработки Bannerlord Steam 1.3.15.110062, Harmony 2.4.2, net472. Проверка с TOR 1.3.15 входит в план.

| Статус | Дата и версия | Сценарий и источник |
| --- | --- | --- |
| CODE CHANGED | 01.01.2027 • v1.3.15.32 | [a5b035a](https://github.com/cookiessaa2010/DLL-/commit/a5b035a363dff6c866401e8831e1f3922e33d255) и [bec67b3](https://github.com/cookiessaa2010/DLL-/commit/bec67b3a4e6740c949c2ed9056cb1d1d48cc4a67). Трекер, диагностика, конфигурация, локализация, сборка и проверки. |
| BUILD PASS | 01.01.2027 • v1.3.15.32 • bec67b3 | [Windows Actions № 22](https://github.com/cookiessaa2010/DLL-/actions/runs/53132692290), Release, net472. Ошибок и предупреждений компилятора нет. |
| TEST PASS | 01.01.2027 • v1.3.15.32 • bec67b3 | [Журнал задания](https://github.com/cookiessaa2010/DLL-/actions/runs/53132692290/job/164532568772). 922 проверки условий трекера, лимитов, INI, чтения языка и журналов. Дополнительно сверены имена и типы параметров трёх методов по метаданным сборочных ссылок, проверен Agent.GetCurrentActionStage, выполнено четыре переключения языка в cmd.exe. ZIP проверен по списку из 7 файлов, CRC и SHA-256. |

## Следующая проверка

[План проверки в Bannerlord](../KaiCleave/LIVE_TEST.md). LIVE PASS пока отсутствует. NOT TESTED для фактической установки Harmony внутри игры, порядка вызовов TOR, поведения анимаций и урона, влияния на FPS и воспроизведения исходной жалобы. Базовые сигнатуры проверены по сборочным библиотекам. Данные о стадиях из 12 старых пар контактов отсутствуют, в проверках они заданы как отдельные контролируемые входы. Пропущенная фаза замаха может оставить старую эвристику активной. Переход на другое направление и откат прогресса также проверяются.

Нет статуса RELEASE READY. Публикация Workshop не выполнялась. Установка тестовой версии поверх старой не предусмотрена. Состав и контрольные суммы указаны для задания № 22. Для повторной сборки на Windows запустить ci/Build-KaiCleave.ps1 с установленным .NET SDK 8 и .NET Framework 4.7.2 или новее. Тесты требуют доступа к пакетам NuGet при первом восстановлении.

| Файл | SHA-256 |
| --- | --- |
| KaiCleave-v1.3.15.32-LIVE-TEST.zip | de0cd9f18c40b17f1389cc2da07269a34d4259e3274ae308a269ea3f7c1b0fcf |
| KaiCleave.dll | 395254471e84d34aaed6fc26f313e8dca57c5fe45d242ce8573c18d714ea89e5 |

## English

Windows build and automated checks passed on 1 January 2027 for bec67b3. The tests cover the swing tracker and file operations, reference metadata, the language switcher and package contents. Live combat, TOR interactions, FPS and the reported symptom remain unverified. No Steam update was published.
