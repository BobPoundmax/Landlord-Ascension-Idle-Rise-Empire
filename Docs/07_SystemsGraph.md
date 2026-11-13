# 07 · Граф систем

## 1. Схема связей (Mermaid — рендерится в GitHub, VS Code, Obsidian)

```mermaid
flowchart LR
    subgraph RUN["Забег"]
        PROP[Объекты<br/>Count, Tiers] -->|Gross/s| STOR[Кассы зданий<br/>Storage ≤ Cap]
        STOR -->|тап 100% + визит| CASH[(Cash)]
        MGR[Лестница автосбора группы<br/>вышибала → управляющий] -->|25/50/75/100%, без комиссии| CASH
        STOR -.->|авто| MGR
        CASH -->|покупка 1.15^n| PROP
        CASH -->|покупка| UPG[Тир-апгрейды]
        UPG -->|×2| PROP
        PROP -->|Maint/s| EXP[Расходы]
        EXP -->|списание сразу| CASH
        STOR -->|сбор| TAX[Налог при сборе<br/>50% → пол 5%]
        TAX -->|чистая сумма| CASH
        STAFF[Налоговые сотрудники<br/>групп −15%] -->|−ставка| TAX
        CASH -->|Cash<0| DEBT[Долг<br/>прогрессивная ставка]
        DEBT -->|проценты| DEBT
        DEBT -->|Debt>1ч дохода| CONF[Конфискация<br/>самый дорогой, 60с]
        CONF -->|−1 объект| PROP
        CONF -->|50% цены| CASH
        FLOOR[Железное дно] -.->|защищает| PROP
        KNOCK[Стук в дверь<br/>енот, налог 0%] -->|наличные| CASH
        WALLET[Кошелёк<br/>деньги / визитки] -->|деньги, ×7, налог 5%, прокурор ×3, риелтор ×2 скорость| PROP
        WALLET -->|деньги| CASH
    end

    subgraph META["Мета"]
        CASH -->|RunEarned / Lifetime| PREST[Великое пожертвование]
        PREST -->|Репутация| TREE[Дерево фонда<br/>кластеры]
        PREST -->|рекорд взноса| STATUS[Статус филантропа<br/>шкала рангов]
        STATUS -->|+2%/очко| PMULT[PrestigeMult]
        BOOK[Некрокадастр] -->|+% за страницы| PMULT
        PROP -.->|открытие| BOOK
        TREE -->|скидки, автоматизация| PROP
        TREE -->|−налог, −ставка, grace| TAX & DEBT & CONF
        PMULT -->|×доход| PROP
        ACH[Ачивки] -->|+%| PMULT
    end

    subgraph MON["Монетизация"]
        ADS[Rewarded ≤12/день] -->|серия −1%/сут, каникулы| TAX
        ADS -->|заморозка| DEBT
        ADS -->|выкуп| CONF
        ADS -->|×2 30мин| PROP
        ADS -->|Утренний выкуп| STOR
        IAP[IAP] -->|×доход, VIP| PMULT
    end

    OFF[Оффлайн-симуляция<br/>та же Advance] --> RUN
```

## 2. Петли обратной связи

| Петля | Тип | Описание | Регулятор |
|---|---|---|---|
| Покупка → доход → покупка | **+** усиливающая | Основной idle-рост | Цена ×1.15^n |
| Сбор → налог | **−** балансирующая | 50% удерживается при сборе | 3 источника снижения до пола 5% |
| Касса → сбор | **−** (внимание) | Без сбора доход простаивает | Управляющие, лимит кассы |
| Долг → проценты → долг | **+** опасная спираль | Главный источник напряжения | Порог конфискации, заморозка, мораторий оффлайн |
| Конфискация → меньше дохода → долг | **+** опасная | Может стать «спиралью смерти» | Пауза 60 с, гашение до 0.5×порога, железное дно |
| Забег → Репутация/Статус → быстрее забег | **+** мета | Престиж | Кубический корень; статус растёт только при побитом рекорде |
| Риск → реклама → спасение | монетизационная | Мотив смотреть rewarded | Лимит 12/день |

## 3. Машиночитаемый граф (YAML, для инструментов и AI-контекста)

```yaml
nodes:
  - {id: properties,   doc: 04, layer: run}
  - {id: storage,      doc: 02#2.1, layer: run}
  - {id: cash,         doc: 02#1, layer: run}
  - {id: managers,     doc: 04#3, layer: run}
  - {id: tier_upgrades,doc: 04#2, layer: run}
  - {id: maintenance,  doc: 02#3, layer: run}
  - {id: tax,          doc: 02#4, layer: run}
  - {id: tax_staff,    doc: 04#3.1, layer: run}
  - {id: debt,         doc: 02#5, layer: run}
  - {id: confiscation, doc: 06#2, layer: run}
  - {id: iron_floor,   doc: 06#4, layer: run}
  - {id: knock,        doc: 02#2.2, layer: run}
  - {id: wallet,       doc: 02#2.3, layer: run}
  - {id: prestige,     doc: 03, layer: meta}
  - {id: foundation_tree, doc: 03#4, layer: meta}
  - {id: philanthropist_status, doc: 03#3, layer: meta}
  - {id: necrocadastre, doc: 04#5, layer: meta}
  - {id: achievements, doc: 09, layer: meta}
  - {id: rewarded_ads, doc: 05#2, layer: monetization}
  - {id: iap,          doc: 05#3, layer: monetization}
  - {id: offline_sim,  doc: 08#4, layer: tech}
edges:
  - [properties, storage, gross_income]
  - [storage, cash, collect_tap]
  - [storage, managers, auto_collect]
  - [managers, cash, auto_collect_group]
  - [cash, properties, purchase]
  - [cash, tier_upgrades, purchase]
  - [tier_upgrades, properties, multiplier_x2]
  - [properties, maintenance, cost_per_sec]
  - [maintenance, cash, debit]
  - [storage, tax, withheld_on_collect]
  - [tax, cash, net_amount]
  - [tax_staff, tax, reduce_rate_group]
  - [cash, debt, negative_balance]
  - [debt, debt, interest_progressive]
  - [debt, confiscation, threshold_exceeded]
  - [confiscation, properties, remove_most_expensive]
  - [iron_floor, confiscation, blocks]
  - [knock, cash, tap_income_untaxed]
  - [wallet, cash, cash_card]
  - [wallet, properties, temp_boosts]
  - [cash, prestige, lifetime_earned]
  - [prestige, foundation_tree, reputation]
  - [prestige, philanthropist_status, record_donation]
  - [philanthropist_status, properties, status_multiplier]
  - [properties, necrocadastre, reveal_page]
  - [necrocadastre, properties, collection_bonus]
  - [rewarded_ads, tax, streak_discount]
  - [foundation_tree, tax, reduce_rate]
  - [foundation_tree, debt, reduce_rate]
  - [foundation_tree, confiscation, extend_grace]
  - [foundation_tree, managers, persist_and_discount]
  - [rewarded_ads, tax, tax_holiday]
  - [rewarded_ads, debt, freeze_interest]
  - [rewarded_ads, confiscation, buyback]
  - [rewarded_ads, storage, morning_collect_all]
  - [offline_sim, storage, same_advance_function]
```
