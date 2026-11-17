# 11 · План реализации в Unity

> Инженерная раскладка [01_Roadmap.md](01_Roadmap.md) на задачи. Roadmap отвечает «что и к какой стадии», этот файл — «какие классы, в каком порядке, как проверить».
> Правило: задача закрыта, когда есть **код + EditMode-тесты + обновлённый документ** (08 §10). Отмечать `[x]` здесь и статус спринта в 01 §4.
> Ссылки вида `02 §2.1` — на разделы документов `Docs/`.

## 0. Состояние на старте (2026-11-17)

| Что | Статус |
|---|---|
| Unity-проект в корне репозитория (`Assets/`, `Packages/`, `ProjectSettings/`) | ✅ |
| Редактор **6000.6.1f1** (единственный установленный с Android-модулем), шаблон **URP 2D** | ✅ |
| Пакеты: uGUI 2.6 (+TextMeshPro), Input System, Test Framework, Newtonsoft JSON, 2D Sprite/Animation/PSD | ✅ |
| Слои и asmdef по 08 §2.1: `Landlord.Core` (без UnityEngine), `.Services`, `.UI`, `.Bootstrap`, `.Editor`, `.Core.Tests` | ✅ |
| `GameRoot` (единственный `Update`) + `FixedStepClock` (шаг 0.2 с) + тесты | ✅ |
| `ProjectSetup` (меню **Landlord ▸ Setup**): Android, IL2CPP, ARM64, API 26+, портрет, сцена `Bootstrap` | ✅ |
| `CLAUDE.md` в корне — правила для AI | ✅ |
| APK на телефоне | ⏳ S0-4 |

## 1. Порядок работы и зависимости

```
S0  каркас ──► S1 ядро «деньги текут» ──► S2 «деньги утекают» + сейвы/оффлайн ──► S3 престиж, конфискация, кошелёк
                     │                                                    │
                     └─► C#-симулятор v1 (сверка с Python ±5%) ◄──────────┘ (v2: циклы пожертвований)
```
Главный риск проекта — экономика, а не графика. Поэтому до конца MVP: **ядро на чистом C# + тесты + симулятор**, UI — серые карточки (01 §0).

Ключевые решения архитектуры (08 §2):
- `GameState` (POCO) — всё состояние забега и меты. Меняется **только** в `Systems` и `Commands`.
- `Simulation.Advance(state, dt, mode)` — единственная точка хода времени: онлайн (шаг 0.2 с), оффлайн (чанки 60 с), симулятор.
- `BalanceData` (POCO) ← `BalanceConfig` (ScriptableObject) ← CSV из Google Sheet / `balance_config.py` (пресет `tuned`) ← позже Remote Config.
- Все бонусы — `ModifierDef` → `ModifierAggregator` (08 §11). Сразу закладываем, даже если в MVP источник один.
- `EventBus` в Core — для UI и журнала операций (02 §7); UI подписывается, но не пишет в состояние.

---

## 2. Sprint 0 — остаток (нед. 1–2)

- [x] **S0-1** Unity-проект, структура папок, asmdef, `.gitignore`, `CLAUDE.md`.
- [x] **S0-2** `ProjectSetup`: Player/Android-настройки, сцена `Bootstrap` в Build Settings.
- [x] **S0-3** Smoke-тест EditMode (`FixedStepClockTests`) проходит в batchmode.
- [ ] **S0-4** Пустой APK на телефон: File ▸ Build Profiles ▸ Android ▸ Build And Run. Проверить запуск, портрет, 60 FPS. Записать модель телефона в 01 §4.
- [ ] **S0-5** (CSV уже есть: `Assets/_Project/Config/Csv/`, 8 листов — загрузить их в Google Sheet как вкладки) Google Sheet баланса из `Tools/BalanceSim/balance_config.py` (пресет `tuned`): листы `Properties`, `Tiers`, `Automation`, `TaxStaff`, `KnockUpgrades`, `Wallet`, `Economy`. Экспорт CSV в `Assets/_Project/Config/Csv/`.
- [ ] **S0-6** Приватный GitHub-репозиторий, ветка `main` защищена, работа через PR.
- [ ] **S0-7** (Should) 3–5 тестов AI-стиля арта → `Docs/art_style.md` (Q-10).

**Exit S0:** APK запускается на телефоне; тесты зелёные в batchmode.

---

## 3. Sprint 1 — «Деньги текут» (нед. 3–4)

| ID | Задача | Где (Assets/_Project/Scripts/…) | Тесты / критерий |
|---|---|---|---|
| [x] S1-1 | **Модель данных**: `GameState`, `RunState`, `MetaState`, `PropertyState` (Count, Storage, Ticks, TickProgress, TiersBought), `KnockState` | `Core/State` | Создание нового забега: 1 коробка, Cash = старт из конфига |
| [x] S1-2 | **Конфиг**: `BalanceData`, `PropertyDef`, `TierDef`, `KnockUpgradeDef`, `EconomyDef` (MaxTicks, MaintRate, r0, rMax…); пресеты `tuned`/`docs` в `BalancePresets` (порт `balance_config.py`) | `Core/Config` | Валидация: 18 типов, периоды > 0, цены растут |
| [x] S1-3 | `BalanceConfig` (ScriptableObject) + `BalanceImporter` (CSV → asset), меню **Landlord ▸ Balance ▸ Import CSV** / **Export Tuned Preset to CSV**; парсер `BalanceCsv` в Core; asset подключён к `GameRoot` | `Bootstrap/` (SO), `Editor/` | Импорт `tuned` = числа из 04 §1 |
| [x] S1-4 | **Формулы**: `Cost(n)`, `Cost(n,k)`, `MaxAffordable`, `SellPrice` 75/50% | `Core/Config/Formulas.cs` | Таблица эталонов из Python (`sim.py`); + цена тира и ступени автосбора |
| [x] S1-5 | **IncomeSystem + StorageSystem**: Gross/s, тики с аккумулятором, касса до MaxTicks, простой при 100/100 (02 §2.1); множитель Статуса; бусты = ×1 до S3-8, доли автосбора — в S2-4 | `Core/Systems` | Любой `dt` (0.2 с и 3600 с) даёт одинаковый итог; простой останавливает тики |
| [x] S1-6 | `Simulation.Advance(state, dt, SimMode)` — порядок систем фиксирован и задокументирован | `Core/Simulation.cs` | Детерминизм: 2 прогона = одинаковый state |
| [x] S1-7 | **Команды**: `BuyPropertyCommand` (×1/×10/×Max, превью для кнопок); `KnockCommand` перенесён в S1-8 вместе со стуком | `Core/Commands` | Нельзя купить без денег; ×Max = `MaxAffordable` |
| [x] S1-8 | **Стук** (02 §2.2, D-036/041/042/046): фазы «аренда / заначка», выбор кассы, настойчивость +0.2 до ×5, сброс через 1 с, усталость 30, отдых 15 с, 10 апгрейдов руки + `KnockCommand`, `BuyKnockUpgradeCommand`, `TaxSystem` v0 (налог группы с персоналом), `Treasury` | `Core/Systems/KnockSystem.cs` | Сценарии из 02 §2.2: полная касса = 31 стук; усталость на 30 с; стук во время отдыха перезапускает таймер |
| [x] S1-9 | `ITimeService` (`UnityTimeService` / `MockTimeService`) + `OfflineTime.SecondsSince` (перевод часов назад → 0, кап 7 суток) | `Services/` | Mock для тестов |
| [x] S1-10 | `NumberFormatter`: K, M, B, T, Qa, Qi, Sx, Sp, Oc, No, Dc… + кэш строк | `Core/Formatting` | 999 → «999», 1500 → «1.50K», 1e21 → «1.00Sx» |
| [x] S1-11 | **UI v0** (серый, собирается из кода; скриншот — `Docs/Screenshots/ui_v0.png`): верх — Cash, Gross/Net в секунду; центр — дверь-кнопка; низ — список карточек (цена, кол-во, касса ×N/100, кнопки ×1/×10/×Max) | `Presentation/` | PlayMode-тест `GameScreenPlayTests` (сцена грузится, стук и покупка, скриншот); UI ходит в состояние только через `IGameSession` |
| [x] S1-12 | **C#-симулятор v1** (ядро-паритет: `Tools/BalanceSim/parity.py` → `parity/core_active.csv`, тест `ParityTests`; на 3 ч ACTIVE расхождение 0.5–4.5%): бот из `sim.py` (жадный ROI, стук по расписанию), сценарии ACTIVE/B/C, CSV-вывод; EditorWindow **Landlord ▸ Balance Simulator** | `Core/Sim/` + `Editor/` | Вехи 02 §8.2 совпадают с Python в пределах **±5%** |

**Exit S1:** цикл «стучу → покупаю → кассы копятся → стуком собираю» играется в редакторе; C#-симулятор сходится с Python.

---

## 4. Sprint 2 — «Деньги утекают» (нед. 5–6)

| ID | Задача | Где | Тесты / критерий |
|---|---|---|---|
| [x] S2-1 | **ExpenseSystem**: обслуживание 12% валового без бустов/престижа, каждую секунду со счёта, не платится на простое (02 §3.1) | `Core/Systems` | Cash уходит в минус; простой = 0 обслуживания |
| [x] S2-2 | **TaxSystem**: налог группы при сборе, `max(5%, 50% − сокращения)` (02 §4), `TaxBreakdown` по источникам (дерево / реклама+пакет / персонал, потолок 15 п.п. каждый); дерево = 0 до S3-4, `ModifierAggregator` перенесён в S3-4 вместе с деревом | `Core/Systems`, `Core/Modifiers` | Налог никогда не уводит в минус; стук-заначка без налога |
| [x] S2-3 | **DebtSystem**: проценты раз в минуту, прогрессивная ставка `clamp(r0·(1+Debt/H), r0, rMax)`, сбор при Cash < 0 гасит долг (02 §5.1) | `Core/Systems` | Долг 1 H → 0.4%/мин; 5 H → 1.2%/мин |
| [x] S2-4 | **Лестница автосбора** на группу (D-045/047): 4 ступени 50/75/90/100%, цена = ¼ тира, открытие по 10/25/50/100 зданий; доля — целыми тиками через счётчик-остаток, приход управляющего собирает кассы группы | `Core/Systems/AutomationSystem.cs`, `Commands` | Доля уходит в Cash за вычетом налога, остаток в кассе |
| [x] S2-5 | **Тир-апгрейды** UI: кнопка следующего тира на карточке (`BuyTier` через `IGameSession`), показ ×TierMult; команда/`BuyTierCommand` уже были для симулятора; 1/10/25/…/1000 (×2), остаются после продажи (D-027) | `Presentation/PropertyCardView`, `Commands` | TierMult = 2^bought |
| [x] S2-6 | **Налоговый персонал групп** (04 §3.1) | `Core/Systems` | −2/−3/−4/−6% только своей группе |
| [x] S2-7 | **Сейв**: `SaveData` DTO ≠ runtime-state, `SaveMapper`, Newtonsoft JSON + GZip, `SaveVersion` + `IMigration`, атомарная запись tmp → `File.Replace` → `.bak` (08 §3) | `Services/Save` | Round-trip без потерь; битый файл → загрузка `.bak` |
| [x] S2-8 | Автосейв каждые 30 с + `OnApplicationPause`/`Focus`/`Quit`; экспорт/импорт Base64 есть в `SaveSerializer` (кнопки — в debug-панели S2-11); меню **Landlord ▸ Save ▸ Delete Save** | `Bootstrap/GameRoot` | Убить процесс → прогресс не потерян (≤ 30 с) |
| [x] S2-9 | **Оффлайн**: чанки по 60 с через `Simulation.Advance(..., SimMode.Offline)`, защита от перевода часов, TechCap 7 суток (08 §4) | `Core/Offline` | 8 ч оффлайна < 50 мс; offline ≡ online для управляемых типов |
| [x] S2-10 | Экран **«Пока вас не было»** (без рекламы; скриншот `Docs/Screenshots/ui_offline.png`): заработано, налог, обслуживание, долг | `Presentation/` | Показывается при оффлайне ≥ 30 мин |
| [x] S2-11 | **Debug-панель** (08 §8.3): ×10 скорость, +$1M, +8 ч (оффлайн-репорт), сброс сейва, Base64 copy/paste; только `DEVELOPMENT_BUILD` / Editor (`IDebugControls` на `GameRoot`) | `Presentation/Debug` | Не попадает в release-сборку |
| [x] S2-12 | UI: полоса группы, обслуживание/долг в шапке; **«Бухгалтерия» v0** (тап по балансу): breakdown 02 §7 + `OperationLedger` (50 записей: стук/покупки); всплывающие числа стука уже были | `Presentation/AccountingPanel`, `Core/Events`, `Core/Systems/Accounting` | Игрок видит, за что списали деньги |

**Exit S2:** можно уйти в долг и выбраться; сейвы переживают убийство процесса; оффлайн корректен.

---

## 5. Sprint 3 — «Великое пожертвование» (нед. 7–8)

| ID | Задача | Где | Тесты / критерий |
|---|---|---|---|
| [ ] S3-1 | **PrestigeSystem**: Репутация `floor(cbrt(Lifetime/5e6))`, Статус `cbrt(Record/1e10)`, StatusMult, ранги 0–10 (03 §2–3) | `Core/Systems` | Мелкие сбросы не растят Статус |
| [ ] S3-2 | `DonateCommand`: сброс по таблице 03 §5, железное дно сохраняется | `Core/Commands` | Что остаётся — остаётся (табличный тест) |
| [ ] S3-3 | Экран-превью пожертвования (03 §6 п.1–2), без церемонии | `Presentation/` | Показывает Δ Репутации, Δ Статуса, новый множитель |
| [ ] S3-4 | **Дерево фонда v0** как данные: `TreeNodeDef`, `ModifierDef`, центр + «Пиар» + «Наследство» (~10–12 узлов) (03 §4, 08 §11) | `Core/Prestige/Tree`, CSV | Узел даёт модификатор через агрегатор; нельзя купить без связи |
| [ ] S3-5 | UI дерева v0: ScrollRect + узлы-кнопки, линии — один UI-меш | `Presentation/Tree` | 12 узлов, pan |
| [ ] S3-6 | **ConfiscationSystem** (06 §2, D-028): порог 1 H, grace 5 мин, продажа самого дорогого по 50%, пауза 2× макс. период (≥ 60 с), железное дно; оффлайн-мораторий (06 §3, Q-03); «долг замораживается, если продавать нечего» (06 §4) | `Core/Systems` | Сценарии 06 §2–3; коробка не продаётся никогда |
| [ ] S3-7 | Ручная продажа 75% + HUD «Коллекторы через 04:12» + кнопка «Продать самому» | `Commands`, `Presentation/` | — |
| [ ] S3-8 | **Кошелёк v0** (02 §2.3): онбординг-деньги + 7 видов содержимого, бусты с потолком ×20 (`BoostSystem`) | `Core/Systems` | Распределение шансов на 10 000 прогонов (seed) |
| [ ] S3-9 | **Симулятор v2**: 10+ забегов подряд, кривая Репутации/Статуса, сверка с Python | `Core/Sim` | Ритм B: 1-е пожертвование 1–2 дня |
| [ ] S3-10 | Сборка на телефон, **3 дня самотеста**, заметки в 01 §4 | — | MVP Exit (01 §2) |
| [ ] S3-11 | (Should) звуки стука/сбора, тап-события v0 (09 §7) | `Presentation/Audio` | — |

**Exit MVP:** 8 типов, полный цикл, престиж работает, сохранения не теряются, оффлайн корректен. Ты сам 3 дня подряд **хочешь** открыть игру.

---

## 6. Alpha → Release (крупно, детализировать в начале стадии)

| Стадия | Инженерные блоки | Новые сервисы / пакеты |
|---|---|---|
| **Alpha** S4–S6 | 18 типов + 144 апгрейда из таблицы; Hidden → Silhouette → Revealed; «Утренний выкуп» с `MockAdService`; дерево ~60 узлов; Некрокадастр v1; туториал 5–7 шагов; локализация (ключи с первого дня, EN + ES-LATAM, RU); арт v1 | `com.unity.localization`, Firebase Analytics + Crashlytics, DOTween |
| **Beta** S7–S9 | `IAdService` → AdMob Rewarded + UMP, лимит 12/день (`AdLedger`); `IIapService` → Unity IAP (No-Ads/VIP, Starter, восстановление); Remote Config поверх `BalanceData`; GPGS Saved Games; локальные уведомления (≤ 2/день); juice | Google Mobile Ads, `com.unity.purchasing`, Firebase Remote Config, GPGS, `com.unity.mobile.notifications` |
| **Closed / Open Test** | Дашборд метрик и воронка (08 §7), A/B через Remote Config, языки волны 2 | — |

Принцип 01 §0 п.5: плейсменты рекламы закладываются в UI с Alpha через `MockAdService`, SDK — только в Beta.

---

## 7. Открытые вопросы, которые блокируют задачи

| Вопрос | Блокирует | Что делать до решения |
|---|---|---|
| Q-03 мораторий оффлайн | S3-6 | Реализовать по рекомендации, параметры в конфиг |
| Q-09 докупка коробки | S1-7 | Да (по рекомендации) — коробка как обычный тип |
| Q-11 главный экран | S1-11 | Плейсхолдер: дверь + нижняя панель покупок |
| Q-12 делители Репутации/Статуса | S3-1 | Брать из `tuned`, вынести в конфиг |
| Q-10 стиль арта | Alpha | Не блокирует MVP |

## 8. Как работать с AI по этому плану
1. Одна задача = один запрос: «Реализуй S1-5 по 02 §2.1 + EditMode-тесты, отметь в 11».
2. Перед задачей — проверить связанные ❓ OPEN в файле 10.
3. После задачи — `[x]` здесь, при изменении механики — строка в Decision Log.
