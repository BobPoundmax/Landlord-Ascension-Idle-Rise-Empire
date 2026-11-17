# 08 · Технические рекомендации (Unity, Android)

## 1. Стек (бесплатный)

| Область | Выбор | Почему |
|---|---|---|
| Движок | **Unity 6** — проект на **6000.6.1f1**, URP 2D (D-049) | Бесплатно до порога выручки, долгий саппорт. При выходе LTS-ветки — обновиться |
| UI | **uGUI + TextMeshPro** | Зрелее UI Toolkit для мобильных, больше примеров для AI |
| Анимация UI | DOTween (free) | Juice за минимум кода |
| Сериализация | Newtonsoft JSON (`com.unity.nuget.newtonsoft-json`) | Словари, полиморфизм, версии |
| Реклама | **Google Mobile Ads (AdMob) Unity plugin** + UMP | Простой путь, высокий fill; LevelPlay — альтернатива для медиации позже |
| IAP | **Unity IAP** (`com.unity.purchasing`, Google Play Billing) | Официально, локальная валидация чеков |
| Аналитика / краши / баланс | **Firebase**: Analytics, Crashlytics, Remote Config | Бесплатно, A/B-тесты баланса |
| Облачные сейвы | Google Play Games Services — Saved Games | Бесплатно, нативно для Android |
| Уведомления | Unity Mobile Notifications | Локальные, без сервера |
| Локализация | Unity Localization | EN основной + 7 языков (D-032), таблицы строк; шрифты: TMP + fallback-атласы для JA/KO (динамические, чтобы APK не раздувался) |
| Большие числа | `double` (до 1.8e308) | Хватит на весь контент (CC тоже на double). BreakInfinity — только если понадобится > 1e308 |
| Ассеты-заглушки | Kenney.nl (CC0), freesound (CC0) | Легально и бесплатно |

## 2. Архитектура

### 2.1 Слои и asmdef
```
Assets/_Project/
├─ Scripts/
│  ├─ Core/            [asmdef: Landlord.Core, noEngineReferences = true]
│  │   ├─ State/       GameState, PropertyState, RunState, MetaState (POCO)
│  │   ├─ Config/      BalanceData (POCO), формулы
│  │   ├─ Systems/     IncomeSystem, StorageSystem, ExpenseSystem, TaxSystem,
│  │   │               DebtSystem, ConfiscationSystem, PrestigeSystem, BoostSystem, UnlockSystem
│  │   ├─ Simulation.cs   ← Advance(GameState, double dt) — ЕДИНСТВЕННАЯ точка изменения времени
│  │   ├─ Commands/    BuyCommand, CollectCommand, PrestigeCommand … (все действия игрока)
│  │   └─ Events/      EventBus (CashChanged, Confiscated, TaxCharged…)
│  ├─ Services/        [Landlord.Services] ISaveService, IAdService, IIapService,
│  │                   IAnalytics, ITimeService, IRemoteConfig + реализации и Mock'и
│  ├─ Presentation/    [Landlord.UI] MonoBehaviour-вьюхи, презентеры, форматтеры
│  └─ Bootstrap/       GameRoot (composition root, ручной DI)
├─ Config/             BalanceConfig.asset (ScriptableObject → маппится в POCO BalanceData)
├─ Art/ Audio/ Prefabs/ Scenes/ Localization/
└─ Tests/EditMode/     [Landlord.Core.Tests] NUnit
```

**Правила:**
1. `Core` не знает про Unity. Тестируется мгновенно, переносится в консольный симулятор баланса.
2. UI **читает** состояние и **отправляет команды**, но не меняет `GameState` напрямую.
3. DI ручной, один `GameRoot`. Для соло VContainer/Zenject — лишняя сложность.
4. Один `GameLoop.Update()` на всю игру, никаких `Update()` в каждом здании.

### 2.2 Тик
- Логика: фиксированный шаг **0.2 с** (аккумулятор `dt`), налоги и проценты — по своим таймерам внутри систем.
- UI-числа обновляются 5–10 раз в секунду, интерполируются визуально.
- `Application.targetFrameRate = 60` при взаимодействии, 30 в простое (экономия батареи).

## 3. Сохранения

| Требование | Реализация |
|---|---|
| Формат | `SaveData` DTO (отдельно от runtime-состояния), JSON → GZip |
| Версионирование | `int SaveVersion` + цепочка `IMigration` (v1→v2→…) |
| Атомарность | Запись в `landlord.tmp` → `File.Replace(tmp, landlord.save, landlord.bak)` (фолбэк: копия в .bak + Move, если Replace не поддержан). Реализовано: `Services/Save/FileSaveService` |
| Резерв | При ошибке парсинга грузим `.bak`, логируем в Crashlytics |
| Когда | Автосейв каждые 30 с, `OnApplicationPause(true)`, `OnApplicationFocus(false)`, сразу после IAP и престижа |
| Облако | GPGS Saved Games. Конфликт → выбирать сейв с бо́льшим `LifetimeEarned`, при сомнении показать выбор |
| Экспорт | Строка Base64 «Скопировать сохранение» (как в CC) — бесплатная поддержка игроков |
| Путь | `Application.persistentDataPath` |

## 4. Оффлайн-доход

### 4.1 Принцип
**Одна функция для всего:** `Simulation.Advance(state, dt)`. Оффлайн = много вызовов `Advance` чанками.
```csharp
// Отдельного лимита оффлайн-часов нет (D-020): типы с управляющим работают всё время отсутствия,
// типы без управляющего упираются в MaxTicks (100) и простаивают.
// TechCap = 7 суток — только защита от перевода часов и долгой симуляции (7 сут = 10 080 шагов, < 50 мс).
double offline = Math.Clamp(now - state.LastSaveUtc, 0, TechCapSeconds);
var before = Snapshot(state);
const double chunk = 60; // 8 ч = 480 шагов — мгновенно
for (double t = 0; t < offline; t += chunk)
    Simulation.Advance(state, Math.Min(chunk, offline - t), mode: SimMode.Offline);
ShowMorningScreen(Diff(before, state));   // экран «Утренний выкуп»
```
- `SimMode.Offline` включает правила из `06_Risks.md` §3: мораторий, ставка `r0`, отложенный grace.
- Чанк 60 с даёт точность и делает логику конфискации, процентов и бустов корректной без аналитических формул.
- Тики аренды считаются через аккумулятор `TickProgress` (02 §2.1), поэтому работают при любом `dt`: `ticks = floor((progress + dt) / Period)`, с ограничением до `MaxTicks`. Остаток прогресса сохраняется в сейве.

### 4.2 Время
- Хранить `DateTime.UtcNow.Ticks`, никогда не локальное время.
- Используем и `OnApplicationPause`, и холодный старт, оба через один код.

### 4.3 Защита от перевода часов (бесплатно)
- Если `now < LastSaveUtc` → `offline = 0`, `LastSaveUtc` не уменьшаем.
- Для лимита рекламы и суточных сбросов дополнительно можно брать время из HTTP-заголовка `Date` любого надёжного HTTPS-ответа (например, запрос конфига Firebase). Нет сети → доверяем устройству, но с монотонной проверкой.
- Для однопользовательской игры глубокий анти-чит не нужен: цель — не дать случайно сломать лимиты.

## 5. Реклама

```csharp
public interface IAdService {
    bool IsRewardedReady(AdPlacement p);
    void ShowRewarded(AdPlacement p, Action onReward, Action onFail);
    int RemainingToday { get; }
}
```
- Реализации: `AdMobAdService`, `MockAdService` (Editor и тесты: награда через 1 с).
- Награда выдаётся **только** в `OnUserEarnedReward`, не в `OnAdClosed`.
- `MobileAds.RaiseAdEventsOnUnityMainThread = true`, чтобы не трогать Unity API из чужого потока.
- Сразу после показа загружаем следующую рекламу; повторные попытки с экспоненциальной паузой.
- Счётчик 12/день живёт в сейве (`AdLedger`: дата, count, timestamp льготы).
- VIP-лицензия: `ShowRewarded` сразу вызывает `onReward` и тоже уменьшает лимит.
- Тестовые ID AdMob в debug-сборках — **обязательно**, иначе бан аккаунта.

## 6. IAP
- Unity IAP: `ConfigurationBuilder` с продуктами из 05 §3; `IStoreListener`/новый API v5 — по актуальной версии пакета.
- Non-consumable восстанавливаются автоматически на Google при инициализации; выдача **идемпотентна** (флаг в сейве).
- Локальная валидация: `CrossPlatformValidator` + обфускация ключа Google Play (Tangle).
- После выдачи — немедленный сейв, событие в аналитику.

## 7. Аналитика (минимальный набор событий)
`tutorial_step`, `property_buy{type,count}`, `type_unlocked{type,time_since_install}`, `manager_hire`, `debt_start{amount_h}`, `confiscation{type,offline}`, `tax_charged`, `prestige{n,offshores,run_time}`, `ad_offer_shown{placement}`, `ad_watched{placement}`, `iap_purchase{sku}`, `session_start{offline_sec}`.
Воронка Must: install → tutorial_complete → first_manager → first_debt → first_prestige.

## 8. Инструменты баланса (критично для соло)
1. **Google Sheet** — источник истины для 18 типов, 144 апгрейдов и дерева. Экспорт CSV → Editor-скрипт `BalanceImporter` → `BalanceConfig.asset`.
2. **Симулятор (EditMode test или EditorWindow):** бот-игрок жадно покупает по лучшему `ΔGross / Cost`, тапает каждые N секунд, престижит по правилу 03 §5 п.2. Выдаёт CSV «время до типа N / до престижа N». Запускать после каждого изменения баланса и сравнивать с целями 02 §8.
3. **Debug-панель в билде:** ×10 скорость, +деньги, сдвиг времени на +8 ч (проверка оффлайна), принудительная конфискация, сброс лимита рекламы.
4. **Remote Config:** все множители и пороги с дефолтами из `BalanceConfig`.

## 9. Производительность Android
- Пулы для всплывающих чисел и частиц.
- Не пересобирать строки каждый кадр: кэш форматтера, обновлять текст только при изменении отображаемого значения.
- Один Canvas на статичное, отдельный на часто меняющееся.
- IL2CPP + ARM64 (требование Play), минимальный API 26+ (минимум Unity 6.6, D-049).

## 10. Работа с AI
- `CLAUDE.md` в корне: стек, правила слоёв (§2.1), «не менять GameState вне Commands/Systems», ссылка на `Docs/`.
- Одна система = одна задача: код + тесты + обновление документа.
- Арт: фиксированный стиль-промпт (`Docs/art_style.md`), генерировать пачками, одинаковый размер (512×512, прозрачный фон), финальная чистка вручную.

## 11. Дерево фонда и Некрокадастр как данные
Дерево на 120–150 узлов нельзя писать кодом на каждый узел. Модель:
```csharp
class TreeNodeDef { string Id; NodeKind Kind; int Ring; Vector2 Pos; string[] Links;
                    double Cost; ModifierDef[] Effects; string Cluster; }
class ModifierDef { Target Target;   // Global | Group(id) | Type(id) | Stat(StartCash, TaxRate, DebtRate, MaxTicks, Period, ...)
                    Op Op;           // AddPercent | Multiply | Flag (открыть механику)
                    double Value; }
```
- Все источники бонусов (дерево, ранги статуса, Некрокадастр, ачивки, IAP) выдают одинаковые `ModifierDef`. Один `ModifierAggregator` считает итоговые множители и кэширует их до следующего изменения.
- Раскладку дерева (позиции узлов) удобно рисовать в Editor-окне или прямо в Google Sheet (колонки X/Y), импортировать тем же `BalanceImporter`.
- UI дерева: ScrollRect с pan/zoom; линии связей — один UI-меш (UILineRenderer), а не сотни Image.
