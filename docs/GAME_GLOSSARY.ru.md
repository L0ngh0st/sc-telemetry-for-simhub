# Глоссарий игровых терминов

Русские строки страницы плагина и руководства сверены с терминологией Star Citizen: английское
значение `global.ini` → русское значение **того же ключа**. Это точечная сверка терминов, а не
повторный перевод интерфейса: менялись только места, где перевод расходился с названием системы,
состояния или ресурса в игре.

## Источник и границы

- Английский оригинал: `D:\StarCitizen\LIVE\data\Localization\english\global.ini` — 94 919 ключей.
- Русский перевод сообщества VERSiKit: `C:\!Projects\StarCitizenLocalServer_Cloud\versekit-ru\ru-updates\local-ru-dev.4-20261219-145039\data-before\global.ini`,
  он же `data-before\global.ini` в архиве обновления, — 94 907 ключей; все они совпадают с английскими.
- **Официального русского файла в установленной игре нет.** «Русский из игры» в таблице — это
  перевод VERSiKit из указанного файла, а не перевод Cloud Imperium Games.
- Сверка выполнялась вручную по выгрузке из этих файлов; она не входит в сборку. Плагин и мост
  `global.ini` в рантайме не читают и файлы игры не распространяют: они по-прежнему читают только
  собственные `locales/*.ini` и встроенное руководство. См. [LOCALIZATION.ru.md](LOCALIZATION.ru.md).

## Термины в русских строках плагина

| English (global.ini) | Русский (VERSiKit, тот же ключ) | Ключ-источник | Где применено |
|---|---|---|---|
| Shield | Щит | `RN_resource_Shield,P` | Уже совпадало: `page.live.tile.shield`, `page.details.shield`, `page.demo.meter.shield` |
| Shields | ЩИТЫ | `hud_Label_Shields`, `dfm_ui_Shields_Title` | Уже совпадало: `page.live.section.health` («Корпус и щиты»), `TUTORIAL.ru.md` |
| Hull | КОРПУС | `RN_Hull,P` | Уже совпадало: `page.live.tile.hull`, `page.details.hull`, `page.demo.meter.hull`, `TUTORIAL.ru.md` (корпус/корпуса) |
| Quantum Drive | Квантовый двигатель | `item_displayType_QuantumDrive`, `ui_CIQuantumDriveToggle`, `Hints_Quantum_Drive_Title` | `page.live.section.quantum`: «Квантовый привод» → «Квантовый двигатель»; `page.profiles.ambient.text` и `TUTORIAL.ru.md`: «пока привод выравнивается» → «пока двигатель выравнивается»; `page.build.values.text`: «квантового привода» → «квантового двигателя» |
| Spooling | ЗАРЯД | `hud_Spooling` | `page.details.spool`: «Раскрутка» → «Заряд» |
| Quantum Travel | КВАНТОВОЕ ПЕРЕМЕЩЕНИЕ | `Hints_Quantum_Travel_Title`, `dfm_ui_quantum_travel_started` | `page.quantum.state.traveling`: «переход» → «перемещение»; `demo.phase.travel`: «Переход» → «Перемещение»; `page.profiles.ambient.text`, `demo.stage.2.hint`, `demo.stage.2.expected`, `TUTORIAL.ru.md` (разделы 3 и 4): «переход» → «перемещение»/«Перемещение» в контексте квантового полёта |
| Quantum jump | квантовый прыжок (в репликах игры) | например `SP_JumpedScoutShips_Long,P` | Оставлено без замены: `demo.stage.2.name` и заголовки в `TUTORIAL.ru.md`. В игре так тоже говорят о прыжке; для названия системы используется «квантовый двигатель», для режима и фазы — «квантовое перемещение» |
| Aligning | ВЫРАВНИВАНИЕ | `hud_AligmentState_Aligning,P` | Уже совпадало: `page.quantum.state.aligning`, `demo.phase.align`, `TUTORIAL.ru.md` |
| Calibrating | КАЛИБРОВКА | `hud_qt_calibrating,P` | Уже совпадало: `page.details.calibration` |
| Cooling Down | ОХЛАЖДЕНИЕ | `ASD_CoolingDown,P`, `Hints_Quantum_Drive_CoolDown_Title` | Уже совпадало: `page.quantum.state.cooldown`, `demo.phase.cooldown` |
| Idle | ОЖИДАНИЕ | `engineering_ui_ItemState_Idle,P`, `jump_drive_operation_idle` | Уже совпадало: `page.quantum.state.idle` |
| Incapacitated (Downed) | ОТКАЗ ТЕЛА | `Hints_ActorStatusDowned_Title` | `page.details.downed`: «Сбит» → «Отказ тела»; `demo.stage.10.hint`: «Сбит, затем мёртв…» → «Отказ тела, затем мёртв…»; `TUTORIAL.ru.md` (справочник derived): «сбит» → «отказ тела». В игре встречается и «БЕЗ СОЗНАНИЯ» (`lens_health_status_incapacitated`); выбран заголовок подсказки для состояния Downed |
| Missile | Ракета | `item_displayType_MissileLauncher,P` | Уже совпадало: `page.profiles.dashboard.text`, `demo.stage.3.expected`, `TUTORIAL.ru.md` (ракета/ракеты) |
| Damage | УРОН | `mobiGlas_ui_shipSatus_Damage`, `weapon_stats_name_damage` | Уже совпадало: `TUTORIAL.ru.md`, справочник derived («урон»). «Удар» и «попадание» — бытовые слова для события попадания, не название показателя |

## Сверено, но править нечего

- **Boost** → УСКОРЕНИЕ (`hud_Label_TurboMode_Boost`, `ui_CIAfterburner`). В русских строках плагина
  русского названия нет: `boost` в `demo.stage.2.expected` — имя поля телеметрии, `Boost push` в
  `demo.stage.2.hint` — имя эффекта ShakeIt. Исходные имена не переводились.
- **Quantum Fuel** → КВАНТОВОЕ ТОПЛИВО (`RN_resource_QuantumFuel,P`, `hud_Label_QuantumFuel`) — в строках плагина отсутствует.
- **Hydrogen Fuel** → ВОДОРОДНОЕ ТОПЛИВО (`RN_resource_HydrogenFuel,P`) — отсутствует.
- **Scan** → СКАНИРОВАНИЕ (`ui_ScanChargeBar_Title`) — отсутствует.
- **Mining** → ДОБЫЧА (`Hints_Mining_Title`) — отсутствует.
- **Cargo** → ГРУЗ (`item_TypeCargo`) — отсутствует.
- **Refinery** → ПЕРЕРАБОТКА (`ui_interactor_generic_refinery`), «ЦЕНТР ПЕРЕРАБОТКИ» (`Maps_Amenities_Refinery,P`) — отсутствует.
- **Doors** → ДВЕРИ (`ui_label_doors`) — отсутствует.
- **GEAR** → ШАССИ (`flightHUD_Label_GEAR`) — отсутствует.
- **Power** → ПИТАНИЕ (`hud_Label_Power`) — отсутствует.
- **Weapons** → ОРУЖИЕ (`hud_Label_Weapons`) — отсутствует.
- **Thrusters** → МАНЕВРОВЫЕ ДВИГАТЕЛИ (`hud_Label_Thrusters`) — отсутствует.
- **Death** → СМЕРТЬ (`hud_scanning_info_death,P`). Литературные «Гибель» и «погибаете» в демо и
  руководстве оставлены: это не название системы, и в самой игре есть «принудительной гибели».

## Итог сверки

Проверено **27 терминов и понятий**: 14 в основной таблице и 13 в списке без правок. Исправлено
**4 понятия** — Quantum Drive, Quantum Travel, Spooling, Incapacitated (Downed): 10 значений в
`locales/ru.ini` и 4 строки в `docs/TUTORIAL.ru.md` (всего 15 замен вхождений в 14 строках).
Английские строки, ключи, число каталогов (254) и плейсхолдеры не менялись; сгенерированные профили
и их английские названия эффектов не затрагивались.
