"""Landlord Ascension - balance simulator v0.2 (Sprint 0, D-033).

Usage:
    python sim.py                          # preset docs  -> out/docs/report.html
    python sim.py --preset tuned --days 42 # preset tuned -> out/tuned/report.html

Engine follows Docs v0.9: rent ticks + 100-tick storage (money sum), tax 50%->5% withheld on collect,
maintenance from cash, progressive overdraft, confiscation with cooldown, managers per type, staff per
group, KNOCK on the door (tap income, D-036), WALLET as golden cookie with business cards (D-037),
donation (prestige) with a simplified foundation tree.
"""
import argparse
import csv
import math
import os
import random

import balance_config as bc
from balance_config import TYPES, GROUPS, P, TARGETS

N = len(TYPES)
SIMPLIFICATIONS = [
    "Дерево фонда упрощено до 3 цепочек: налог (−1% за узел, до −15%), доход (+5% за узел), «Наследство» (стартовый капитал).",
    "В оффлайне конфискация не запускается (приближение моратория из 06 §3).",
    "Стук (D-046): knock_rate тапов/с онлайн в одну дверь. Пока есть тики в кассах — стук забирает ⌊настойчивость⌋ тиков из самой полной кассы (с налогом, без усталости); кассы пусты — заначка (без налога, с усталостью). Настойчивость +0.2 за стук (интервал ≤ 0.5 с) до ×5; после 30 с заначки — отдых 15 с.",
    "Отдельного тапа по кассам нет: кассы собирает стук. Автосбор — лестница группы (D-045): вышибала 1 из 2 тиков, коллектор 3 из 4, агент 9 из 10, управляющий все (D-047).",
    "Кошелёк ловится с вероятностью 90%; «Риелтор» моделируется как ускорение тиков ×2 (механики заселения ещё нет).",
    "Ускорения из 09 §7 (арендаторы, класс жилья, комбо), утренний выкуп, кредиты, ачивки, Некрокадастр, IAP — НЕ моделируются.",
]
WALLET_NAMES = {"cash": "Деньги", "marketer": "Маркетолог", "taxman": "Налоговый консультант",
                "prosecutor": "Прокурор", "realtor": "Риелтор", "billionaire": "Миллиардер", "irs": "Повестка IRS"}


def knock_cycle_mult(rate):
    """Average persistence per online second over a full knock + rest cycle (fatigue included)."""
    step = P["KNOCK_COMBO_STEP"] * rate if 1.0 / rate <= P["KNOCK_COMBO_INTERVAL"] else 0.0
    c, tot, secs = 1.0, 0.0, int(P["FATIGUE_MAX"])
    for _ in range(secs):
        c1 = min(P["KNOCK_COMBO_MAX"], c + step)
        tot += 0.5 * (c + c1)
        c = c1
    return tot / (secs + P["FATIGUE_REST_SEC"])


def cbrt(x):
    return x ** (1.0 / 3.0) if x > 0 else 0.0


def fmt(x):
    if x is None:
        return "—"
    neg = x < 0
    x = abs(x)
    units = ["", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc"]
    i = 0
    while x >= 1000 and i < len(units) - 1:
        x /= 1000.0
        i += 1
    s = (f"{x:.0f}" if x >= 100 else f"{x:.1f}" if x >= 10 else f"{x:.2f}") + units[i]
    return "-" + s if neg else s


def fmt_t(sec):
    if sec is None:
        return "—"
    sec = int(sec)
    d, rem = divmod(sec, 86400)
    h, rem = divmod(rem, 3600)
    m, s = divmod(rem, 60)
    if d:
        return f"{d}д {h}ч"
    if h:
        return f"{h}ч {m:02d}м"
    if m:
        return f"{m}м {s:02d}с"
    return f"{s}с"


# --------------------------------------------------------------------------- meta (survives donations)
class Meta:
    def __init__(self):
        self.lifetime = 0.0
        self.rep_granted = 0
        self.rep_unspent = 0
        self.record = 0.0
        self.tree_tax = 0
        self.tree_income = 0
        self.tree_inherit = 0
        self.streak = 0
        self.streak_last_day = -1
        self.streak_expires = -1.0
        self.peak_gross_last = 0.0

    def status_points(self):
        return math.floor(cbrt(self.record / P["STATUS_DIV"]) + 1e-9)

    def prestige_mult(self):
        return (1 + P["STATUS_PER_POINT"] * self.status_points()) * (1 + P["TREE_INCOME_STEP"] * self.tree_income)

    def ad_cut(self):
        bundle = P["TAX_BUNDLE"]
        room = max(0, P["STREAK_CAP"] - round(bundle * 100))
        return min(0.15, bundle + min(self.streak, room) * 0.01)

    def start_cash(self):
        best = P["START_CASH"]
        for k in range(self.tree_inherit):
            _, fixed, secs = P["TREE_INHERIT"][k]
            best = max(best, fixed, self.peak_gross_last * secs)
        return best

    def spend_tree(self):
        while True:
            opts = []
            if self.tree_tax < len(P["TREE_TAX_COSTS"]):
                opts.append((P["TREE_TAX_COSTS"][self.tree_tax], "tax"))
            opts.append((math.ceil(P["TREE_INCOME_COST_BASE"] ** self.tree_income), "income"))
            if self.tree_inherit < len(P["TREE_INHERIT"]):
                opts.append((P["TREE_INHERIT"][self.tree_inherit][0], "inherit"))
            cost, kind = min(opts)
            if cost > self.rep_unspent:
                return
            self.rep_unspent -= cost
            setattr(self, "tree_" + kind, getattr(self, "tree_" + kind) + 1)


# --------------------------------------------------------------------------- one run (between donations)
class Run:
    def __init__(self, meta, t0, first_run):
        self.meta = meta
        self.t0 = t0
        self.first_run = first_run
        self.count = [0] * N
        self.count[0] = 1                       # iron floor box (tenant: the trash panda)
        if first_run and P["FREE_GARAGE_FIRST_RUN"]:
            self.count[1] = 1
        self.tiers = [0] * N
        self.managed = [False] * N
        self.gmanaged = [False] * len(GROUPS)
        self.stage = [0] * len(GROUPS)       # ladder: 0 none, 1 bouncer, 2 collector, 3 agent, 4 manager
        self.storage = [0.0] * N
        self.ticks = [0] * N
        self.prog = [0.0] * N
        self.staff = [0] * len(GROUPS)
        self.knock_tier = 0
        self.combo = 1.0                # persistence x1..x3
        self.fatigue = 0.0              # 0..FATIGUE_MAX seconds of streak
        self.exhausted_until = -1e18
        self.last_knock = -1e18
        self.knock_acc = 0.0
        self.cash = meta.start_cash()
        self.earned = 0.0
        self.peak_gross = 0.0
        self.boost_until = 0.0          # ad x2
        self.frenzy_until = 0.0         # marketer x7
        self.tax5_until = 0.0           # tax consultant
        self.speed_until = 0.0          # realtor
        self.kfrenzy_until = 0.0        # billionaire
        self.grace_until = None
        self.next_sale = None
        self.online_time = 0.0
        self.now = t0

    # ---- formulas
    def unit_rent(self, i):
        return TYPES[i][3] * (2 ** self.tiers[i])

    def boost(self, t):
        ad = 2.0 if t < self.boost_until else 1.0
        fr = P["MARKETER_MULT"] if t < self.frenzy_until else 1.0
        return min(P["BOOST_CAP"], ad * fr)

    def gross_type(self, i, t, pm=None):
        pm = self.meta.prestige_mult() if pm is None else pm
        return self.unit_rent(i) * self.count[i] * pm * self.boost(t)

    def gross_total(self, t):
        pm = self.meta.prestige_mult()
        return sum(self.gross_type(i, t, pm) for i in range(N) if self.count[i])

    def maint_type(self, i):
        return P["MAINT_RATE"] * self.unit_rent(i) * self.count[i]

    def staff_cut(self, g):
        return sum(P["STAFF_CUTS"][: self.staff[g]])

    def tax(self, g):
        if self.now < self.tax5_until:
            return P["TAX_FLOOR"]
        m = self.meta
        return max(P["TAX_FLOOR"], P["TAX_START"] - 0.01 * m.tree_tax - m.ad_cut() - self.staff_cut(g))

    def cost(self, i, n=None):
        n = self.count[i] if n is None else n
        return TYPES[i][2] * P["COST_GROWTH"] ** n

    def net_factor(self, i):
        g = TYPES[i][5]
        return (1 - self.tax(g)) * ((1 - P["COMMISSION"]) if self.managed[i] else 1.0)

    def group_types(self, g):
        return [i for i in range(N) if TYPES[i][5] == g]

    def staff_unlocked(self, g, k):
        ts = self.group_types(g)
        cnt = sum(self.count[i] for i in ts)
        if k == 0:
            return self.stage[g] > 0 or any(self.managed[i] and self.count[i] for i in ts)
        if k == 1:
            return cnt >= P["STAFF_UNLOCK_COUNT"][1]
        if k == 2:
            return all(self.count[i] > 0 for i in ts)
        return cnt >= P["STAFF_UNLOCK_COUNT"][3]

    # ---- knock (D-036)
    def knock_parts(self, tier=None):
        tier = self.knock_tier if tier is None else tier
        mult, pct = 1.0, 0.0
        for c, kind, v in P["KNOCK_UPGRADES"][:tier]:
            if kind == "mult":
                mult *= v
            else:
                pct += v
        return mult, pct

    def knock_value(self, t, tier=None):
        mult, pct = self.knock_parts(tier)
        v = P["KNOCK_BASE"] * mult + pct * self.gross_total(t)
        if t < self.kfrenzy_until:
            v *= P["BILLIONAIRE_KNOCK"]
        return v

    def rent_target(self):
        """Storage the polite knock takes from: closest to idle (most ticks), tie -> pricier type (D-046)."""
        best = None
        for i in range(N):
            if self.count[i] and not self.managed[i] and self.ticks[i] > 1e-9:
                if best is None or (self.ticks[i], i) > (self.ticks[best], best):
                    best = i
        return best

    def knock_second(self, t, rate, stats):
        """One second of knocking at `rate` taps/s (02 §2.2, D-046).
        Rent phase: a knock takes floor(persistence) ticks from a storage (taxed, no fatigue).
        Stash phase: all storages empty -> KnockValue x persistence (untaxed, builds fatigue)."""
        if rate <= 0:
            return
        exhausted = t < self.exhausted_until
        gap = t - self.last_knock
        if gap > 1.0 + P["KNOCK_COMBO_RESET"]:        # a real pause happened
            self.combo = 1.0
            self.fatigue = max(0.0, self.fatigue - P["FATIGUE_DECAY"] * (gap - 1.0))
        grow = 1.0 / rate <= P["KNOCK_COMBO_INTERVAL"]
        self.knock_acc += rate
        knocked, stash = False, 0
        while self.knock_acc >= 1.0:
            self.knock_acc -= 1.0
            i = self.rent_target()
            if i is not None:
                take = min(1.0 if exhausted else float(int(self.combo)), self.ticks[i])
                money = self.storage[i] * take / self.ticks[i]
                self.storage[i] -= money
                self.ticks[i] -= take
                if self.ticks[i] < 1e-9:
                    self.storage[i], self.ticks[i] = 0.0, 0
                self._receive(money * (1 - self.tax(TYPES[i][5])), stats, "rent")
                stats["rent_knocks"] = stats.get("rent_knocks", 0) + 1
            elif not exhausted:
                self._receive(self.combo * self.knock_value(t), stats, "knock")
                stash += 1
            else:
                self.knock_acc = 0.0                  # hand exhausted, nothing owed: bot rests
                break
            knocked = True
            if grow and not exhausted:
                self.combo = min(P["KNOCK_COMBO_MAX"], self.combo + P["KNOCK_COMBO_STEP"])
        if knocked:
            self.last_knock = t
        if stash and t >= self.kfrenzy_until:         # no fatigue during the Billionaire
            self.fatigue += stash / rate
        if self.fatigue >= P["FATIGUE_MAX"]:
            self.exhausted_until = t + P["FATIGUE_REST_SEC"]
            self.fatigue, self.combo = 0.0, 1.0
            stats["exhaustions"] = stats.get("exhaustions", 0) + 1

    # ---- simulation step (shared online/offline, like Simulation.Advance)
    def advance(self, dt, t, stats):
        self.now = t
        m = self.meta
        pm = m.prestige_mult()
        b = self.boost(t)
        speed = P["REALTOR_SPEED"] if t < self.speed_until else 1.0
        maint = 0.0
        produced = 0.0
        for i in range(N):
            c = self.count[i]
            if not c:
                continue
            per = TYPES[i][4]
            g = TYPES[i][5]
            gross = self.unit_rent(i) * c * pm * b
            if self.managed[i]:
                maint += self.maint_type(i)
                produced += gross * dt * speed
                self.prog[i] += dt * speed
                n = int(self.prog[i] // per)
                if n:
                    self.prog[i] -= n * per
                    self._receive(gross * per * n * (1 - P["COMMISSION"]) * (1 - self.tax(g)), stats, "rent")
            elif self.stage[g] > 0:
                share = P["LADDER_SHARE"][self.stage[g] - 1]
                maint += self.maint_type(i)
                produced += gross * dt * speed
                self.prog[i] += dt * speed
                n = int(self.prog[i] // per)
                if n:
                    self.prog[i] -= n * per
                    money = gross * per * n
                    self._receive(money * share * (1 - self.tax(g)), stats, "rent")
                    keep = (1 - share) * n
                    add = min(keep, P["MAX_TICKS"] - self.ticks[i])
                    if add > 0:
                        self.storage[i] += gross * per * add
                        self.ticks[i] += add
                    stats["overflow_lost"] = stats.get("overflow_lost", 0.0) + gross * per * (keep - max(add, 0))
            elif self.ticks[i] < P["MAX_TICKS"]:
                maint += self.maint_type(i)
                produced += gross * dt * speed
                self.prog[i] += dt * speed
                n = min(int(self.prog[i] // per), P["MAX_TICKS"] - self.ticks[i])
                if n:
                    self.prog[i] -= n * per
                    self.storage[i] += gross * per * n
                    self.ticks[i] += n
                if self.ticks[i] >= P["MAX_TICKS"]:
                    self.prog[i] = 0.0
            else:
                stats["idle_type_sec"] += dt
        self.cash -= maint * dt
        stats["produced"] += produced
        if self.cash < 0:
            H = max(self.gross_total(t) * 3600, 1e-9)
            D = -self.cash
            rate = min(P["DEBT_RMAX"], max(P["DEBT_R0"], P["DEBT_R0"] * (1 + D / H)))
            D *= (1 + rate) ** (dt / 60.0)
            self.cash = -D
            stats["debt_sec"] += dt
            stats["max_debt_h"] = max(stats["max_debt_h"], D / H)
        while m.streak > 0 and m.streak_expires >= 0 and t > m.streak_expires:
            m.streak = max(0, m.streak - P["STREAK_SOFT_BURN"])
            m.streak_expires += 86400

    def _receive(self, amt, stats, src):
        self.cash += amt
        self.earned += amt
        self.meta.lifetime += amt
        stats["income_" + src] = stats.get("income_" + src, 0.0) + amt

    def collect(self, i, stats, mult=1.0):
        if self.storage[i] <= 0:
            return
        amt = self.storage[i] * mult * (1 - self.tax(TYPES[i][5]))
        self.storage[i] = 0.0
        self.ticks[i] = 0
        self._receive(amt, stats, "rent" if mult == 1.0 else "wallet")

    # ---- wallet (D-037)
    def open_wallet(self, t, rng, stats, onboarding):
        kind = "cash" if onboarding else rng.choices([k for k, _ in P["WALLET_TABLE"]],
                                                     [w for _, w in P["WALLET_TABLE"]])[0]
        stats["wallet_" + kind] = stats.get("wallet_" + kind, 0) + 1
        g = self.gross_total(t)
        if kind == "cash":
            amt = P["WALLET_CASH_MIN"] + min(P["WALLET_CASH_PCT"] * max(self.cash, 0), P["WALLET_CASH_SEC"] * g)
            if onboarding:
                amt = max(amt, 40 + 20 * g)
            self._receive(amt, stats, "wallet")
        elif kind == "marketer":
            self.frenzy_until = t + P["MARKETER_SEC"]
        elif kind == "taxman":
            self.tax5_until = t + P["TAXMAN_SEC"]
        elif kind == "prosecutor":
            for i in range(N):
                if self.count[i]:
                    if self.managed[i]:
                        amt = self.gross_type(i, t) * P["PROSECUTOR_MANAGED_SEC"] * P["PROSECUTOR_MULT"] \
                              * (1 - self.tax(TYPES[i][5]))
                        self._receive(amt, stats, "wallet")
                    else:
                        self.collect(i, stats, P["PROSECUTOR_MULT"])
        elif kind == "realtor":
            self.speed_until = t + P["REALTOR_SEC"]
        elif kind == "billionaire":
            self.kfrenzy_until = t + P["BILLIONAIRE_SEC"]
        elif kind == "irs":
            if self.cash > 0:
                self.cash -= P["IRS_FINE"] * self.cash

    # ---- confiscation (06 §2, online only in v0)
    def confiscation(self, t, stats):
        gross = self.gross_total(t)
        thr = P["CONF_THRESHOLD_SEC"] * gross
        if self.cash < 0 and -self.cash > thr:
            if self.grace_until is None:
                self.grace_until = t + P["CONF_GRACE"]
            elif t >= self.grace_until and (self.next_sale is None or t >= self.next_sale):
                best, price = None, -1
                for i in range(N):
                    c = self.count[i]
                    if c == 0 or (i == 0 and c <= 1):
                        continue
                    pr = self.cost(i, c - 1)
                    if pr > price:
                        best, price = i, pr
                if best is None:
                    return
                self.count[best] -= 1
                self.cash += P["FORCED_SALE"] * price
                stats["confiscations"] += 1
                longest = max((TYPES[i][4] for i in range(N) if self.count[i]), default=10)
                self.next_sale = t + max(P["CONF_COOLDOWN_MIN"], P["CONF_COOLDOWN_MULT"] * longest)
        else:
            self.grace_until = None
            self.next_sale = None


# --------------------------------------------------------------------------- bot player
class Bot:
    def __init__(self, tap_interval, ads_per_day, knock_rate, knock_weight,
                 manager_value=0.5, donate_min=10, donate_ratio=1.0):
        self.tap_interval = tap_interval      # unused since D-046 (storages are collected by knocking)
        self.ads_per_day = ads_per_day
        self.knock_rate = knock_rate
        self.knock_weight = knock_weight
        self.manager_value = manager_value
        self.donate_min = donate_min
        self.donate_ratio = donate_ratio
        self.tap_timer = 0.0
        self.ads_day = -1
        self.ads_today = 0

    def options(self, r, t):
        pm = r.meta.prestige_mult()
        b = r.boost(t)
        opts = []
        top = max(i for i in range(N) if r.count[i] > 0)
        for i in range(min(N, top + 2)):
            nf = r.net_factor(i)
            unit_g = r.unit_rent(i) * pm
            unit_m = P["MAINT_RATE"] * r.unit_rent(i)
            gain = unit_g * nf - unit_m
            if gain > 0:
                opts.append((r.cost(i) / gain, r.cost(i), "buy", i))
            if r.count[i] == 0:
                continue
            type_net = r.gross_type(i, t, pm) / b * nf - r.maint_type(i)
            k = r.tiers[i]
            if k < len(P["TIER_THRESH"]) and r.count[i] >= P["TIER_THRESH"][k] and type_net > 0:
                c = TYPES[i][2] * P["TIER_COST_MULT"][k]
                opts.append((c / type_net, c, "tier", i))
            if P["MANAGER_SCOPE"] == "type" and not r.managed[i] and r.count[i] >= P["MANAGER_UNLOCK"] and type_net > 0:
                c = r.cost(i, 10) * P["MANAGER_COST_MULT"]
                opts.append((c / (self.manager_value * type_net), c, "manager", i))
        if P["MANAGER_SCOPE"] == "ladder":
            for g in range(len(GROUPS)):
                k = r.stage[g]
                ts = r.group_types(g)
                if k >= 4 or sum(r.count[i] for i in ts) < P["LADDER_UNLOCK"][k]:
                    continue
                net = sum(r.gross_type(i, t, pm) / b * r.net_factor(i) - r.maint_type(i)
                          for i in ts if r.count[i] and not r.managed[i])
                d_share = P["LADDER_SHARE"][k] - (P["LADDER_SHARE"][k - 1] if k else 0.0)
                if net > 0:
                    c = P["LADDER_PRICE_SCALE"] * P["LADDER_COST_MULT"][k] * TYPES[ts[-1]][2]   # 1/4 of the x2 tier of the top type
                    opts.append((c / (self.manager_value * d_share * net), c, "ladder", g))
        if P["MANAGER_SCOPE"] == "group":
            for g in range(len(GROUPS)):
                ts = r.group_types(g)
                if r.gmanaged[g] or sum(r.count[i] for i in ts) < P["MANAGER_GROUP_UNLOCK"]:
                    continue
                net = sum(r.gross_type(i, t, pm) / b * r.net_factor(i) - r.maint_type(i)
                          for i in ts if r.count[i] and not r.managed[i])
                if net > 0:
                    c = P["MANAGER_GROUP_MULT"] * TYPES[ts[-1]][2]
                    opts.append((c / (self.manager_value * net), c, "gmanager", g))
        for g in range(len(GROUPS)):
            k = r.staff[g]
            if k < 4 and r.staff_unlocked(g, k):
                ggross = sum(r.gross_type(i, t, pm) / b * ((1 - P["COMMISSION"]) if r.managed[i] else 1)
                             for i in r.group_types(g) if r.count[i])
                if ggross > 0:
                    c = ggross * P["STAFF_COST_SEC"][k]
                    opts.append((c / (ggross * P["STAFF_CUTS"][k]), c, "staff", g))
        k = r.knock_tier
        if k < len(P["KNOCK_UPGRADES"]):
            c = P["KNOCK_UPGRADES"][k][0]
            g_now = r.gross_total(t) / b
            m0, p0 = r.knock_parts(k)
            m1, p1 = r.knock_parts(k + 1)
            dv = P["KNOCK_BASE"] * (m1 - m0) + (p1 - p0) * g_now
            gain = dv * self.knock_rate * knock_cycle_mult(self.knock_rate) * self.knock_weight
            if gain > 0:
                opts.append((c / gain, c, "knock", k))
        return opts

    def act(self, r, t, stats, run_log):
        day = int(t // 86400)
        if day != self.ads_day:
            self.ads_day, self.ads_today = day, 0
        if self.ads_today < self.ads_per_day and t >= r.boost_until:
            self.ads_today += 1
            stats["ads"] += 1
            r.boost_until = min(t + P["AD_BOOST_MAX_SEC"], max(r.boost_until, t) + P["AD_BOOST_SEC"])
            m = r.meta
            if m.streak == 0:
                m.streak, m.streak_last_day = 1, day
            elif day > m.streak_last_day:
                m.streak += 1
                m.streak_last_day = day
            m.streak_expires = t + 86400
        # knock on the door: collects storages (rent), then shakes the stash (D-046)
        r.knock_second(t, self.knock_rate, stats)
        # greedy buying by payback
        for _ in range(200):
            opts = self.options(r, t)
            if not opts:
                break
            pb, c, kind, i = min(opts)
            if r.cash < c:
                break
            r.cash -= c
            if kind == "buy":
                if r.count[i] == 0:
                    run_log.setdefault(f"type_{i + 1}", (t - r.t0, r.online_time))
                r.count[i] += 1
                if r.gmanaged[TYPES[i][5]]:
                    r.managed[i] = True
            elif kind == "tier":
                r.tiers[i] += 1
            elif kind == "manager":
                r.managed[i] = True
                run_log.setdefault("first_manager", (t - r.t0, r.online_time))
                r.collect(i, stats)
            elif kind == "ladder":
                r.stage[i] += 1
                run_log.setdefault("first_auto", (t - r.t0, r.online_time))
                run_log.setdefault(f"ladder_{i + 1}_{r.stage[i]}", (t - r.t0, r.online_time))
                if r.stage[i] == 4:
                    r.gmanaged[i] = True
                    run_log.setdefault("first_manager", (t - r.t0, r.online_time))
                    for j in r.group_types(i):
                        if r.count[j]:
                            r.collect(j, stats)
                        r.managed[j] = True
            elif kind == "gmanager":
                r.gmanaged[i] = True
                run_log.setdefault("first_manager", (t - r.t0, r.online_time))
                run_log.setdefault(f"gmanager_{i + 1}", (t - r.t0, r.online_time))
                for j in r.group_types(i):
                    if r.count[j]:
                        r.collect(j, stats)
                    r.managed[j] = True
            elif kind == "staff":
                r.staff[i] += 1
                stats["staff"] += 1
            elif kind == "knock":
                r.knock_tier += 1
                run_log.setdefault(f"knock_{r.knock_tier}", (t - r.t0, r.online_time))

    def want_donate(self, m):
        gain = math.floor(cbrt(m.lifetime / P["REP_DIV"]) + 1e-9) - m.rep_granted
        return gain >= max(self.donate_min, self.donate_ratio * m.rep_granted), gain


# --------------------------------------------------------------------------- scenarios
SCENARIOS = {
    "ACTIVE": dict(desc="Онлайн без перерыва, стук 2 тапа/с (замер целей 02 §8)", sessions=None, days=1.0,
                   tap_interval=1.5, ads_per_day=12, knock_rate=2.0, knock_weight=1.0),
    "B": dict(desc="Сбалансированный: 5 сессий/день × 5 мин (8,12,16,20,23 ч), стук 2 тапа/с",
              sessions=[(8, 300), (12, 300), (16, 300), (20, 300), (23, 300)], days=30,
              tap_interval=2, ads_per_day=5, knock_rate=2.0, knock_weight=0.3),
    "C": dict(desc="Расслабленный: 2 сессии/день × 15 мин (9, 21 ч), стук 1.5 тапа/с",
              sessions=[(9, 900), (21, 900)], days=30, tap_interval=2, ads_per_day=2,
              knock_rate=1.5, knock_weight=0.3),
}


def is_online(sc, t):
    if sc["sessions"] is None:
        return True, None
    tod = t % 86400
    for h, ln in sc["sessions"]:
        s = h * 3600
        if s <= tod < s + ln:
            return True, None
    nxt = min(((h * 3600 - tod) % 86400) for h, _ in sc["sessions"])
    return False, nxt


def simulate(name, sc, days=None, seed=42):
    days = days if days is not None else sc["days"]
    end = days * 86400
    rng = random.Random(seed)
    meta = Meta()
    bot = Bot(sc["tap_interval"], sc["ads_per_day"], sc["knock_rate"], sc["knock_weight"])
    stats = dict(produced=0.0, debt_sec=0.0, max_debt_h=0.0, confiscations=0, ads=0, staff=0,
                 idle_type_sec=0.0, online=0.0, wallets_spawned=0)
    run = Run(meta, 0.0, True)
    runs, run_log, timeline = [], {}, []
    t = 0.0
    wallet_in = rng.uniform(*P["WALLET_ONBOARD_INTERVAL"])
    next_sample = 0.0
    donate_check = 0.0
    while t < end:
        online, wait = is_online(sc, t)
        dt = 1.0 if online else min(60.0, max(1.0, wait))
        run.advance(dt, t, stats)
        if online:
            stats["online"] += dt
            run.online_time += dt
            onboarding = run.first_run and run.online_time <= P["WALLET_ONBOARD_WINDOW"]
            wallet_in -= dt
            if wallet_in <= 0:
                stats["wallets_spawned"] += 1
                if rng.random() < P["WALLET_CATCH"]:
                    run.open_wallet(t, rng, stats, onboarding)
                wallet_in = rng.uniform(*(P["WALLET_ONBOARD_INTERVAL"] if onboarding else P["WALLET_INTERVAL"]))
            bot.act(run, t, stats, run_log)
            run.confiscation(t, stats)
            run.peak_gross = max(run.peak_gross, run.gross_total(t) / run.boost(t))
            donate_check += dt
            if donate_check >= 60:
                donate_check = 0
                ok, gain = bot.want_donate(meta)
                if ok:
                    top = max(i for i in range(N) if run.count[i] > 0)
                    meta.record = max(meta.record, run.earned)
                    meta.rep_granted += gain
                    meta.rep_unspent += gain
                    meta.peak_gross_last = run.peak_gross
                    runs.append(dict(n=len(runs) + 1, t_end=t, length=t - run.t0, online=run.online_time,
                                     rep_gain=gain, rep_total=meta.rep_granted, earned=run.earned,
                                     top_type=top + 1, log=dict(run_log)))
                    meta.spend_tree()
                    runs[-1]["status"] = meta.status_points()
                    runs[-1]["start_cash_next"] = meta.start_cash()
                    run = Run(meta, t, False)
                    run_log = {}
        if t >= next_sample:
            next_sample += 600
            top = max(i for i in range(N) if run.count[i] > 0)
            gt = run.gross_total(t) / run.boost(t)
            timeline.append(dict(t=t, cash=run.cash, gross=gt, top_type=top + 1,
                                 status=meta.status_points(), rep=meta.rep_granted,
                                 donations=len(runs), streak=meta.streak, tax_box=run.tax(0),
                                 knock_tier=run.knock_tier, knock_value=run.knock_value(t)))
        t += dt
    final = dict(top_type=max(i for i in range(N) if run.count[i] > 0) + 1,
                 status=meta.status_points(), rep=meta.rep_granted, lifetime=meta.lifetime,
                 tree=(meta.tree_tax, meta.tree_income, meta.tree_inherit), streak=meta.streak,
                 current_log=run_log, current_len=t - run.t0)
    return dict(name=name, sc=sc, days=days, stats=stats, runs=runs, final=final, timeline=timeline)


# --------------------------------------------------------------------------- report
COLORS = ["#2a6fdb", "#e0832b", "#2f9e5b", "#c23b5a", "#7a4fd1"]


def svg_chart(series, title, ylabel, logy=True, xdays=True):
    W, H, L, R, T, B = 760, 300, 60, 20, 30, 40
    pts_all = [(x, y) for s in series.values() for x, y in s if (y > 0 or not logy)]
    if not pts_all:
        return ""
    tf = (lambda v: math.log10(v)) if logy else (lambda v: v)
    xs = [x for x, _ in pts_all]
    ys = [tf(y) for _, y in pts_all]
    x0, x1 = 0, max(xs) or 1
    y0, y1 = min(ys), max(ys)
    if y1 - y0 < 1e-9:
        y1 = y0 + 1
    sx = lambda x: L + (x - x0) / (x1 - x0) * (W - L - R)
    sy = lambda y: H - B - (y - y0) / (y1 - y0) * (H - T - B)
    out = [f'<svg viewBox="0 0 {W} {H}" width="100%" style="max-width:{W}px;background:#fff;border:1px solid #ddd;border-radius:6px">',
           f'<text x="{L}" y="18" font-size="13" font-weight="600">{title}</text>']
    for k in range(6):
        yv = y0 + (y1 - y0) * k / 5
        yy = sy(yv)
        lab = fmt(10 ** yv) if logy else f"{yv:.0f}"
        out.append(f'<line x1="{L}" x2="{W - R}" y1="{yy:.1f}" y2="{yy:.1f}" stroke="#eee"/>'
                   f'<text x="{L - 6}" y="{yy + 4:.1f}" font-size="10" text-anchor="end" fill="#666">{lab}</text>')
    for k in range(6):
        xv = x0 + (x1 - x0) * k / 5
        lab = f"{xv / 86400:.1f}д" if xdays else f"{xv / 3600:.1f}ч"
        out.append(f'<text x="{sx(xv):.1f}" y="{H - B + 16}" font-size="10" text-anchor="middle" fill="#666">{lab}</text>')
    out.append(f'<text x="14" y="{H / 2}" font-size="10" fill="#666" transform="rotate(-90 14 {H / 2})">{ylabel}</text>')
    for n, (name, s) in enumerate(series.items()):
        c = COLORS[n % len(COLORS)]
        p = " ".join(f"{sx(x):.1f},{sy(tf(y)):.1f}" for x, y in s if (y > 0 or not logy))
        out.append(f'<polyline fill="none" stroke="{c}" stroke-width="2" points="{p}"/>')
        out.append(f'<rect x="{W - 180}" y="{T + n * 16}" width="10" height="10" fill="{c}"/>'
                   f'<text x="{W - 165}" y="{T + n * 16 + 9}" font-size="11">{name}</text>')
    out.append("</svg>")
    return "\n".join(out)


def verdict(val, rng):
    if val is None:
        return "❌ не достигнуто"
    lo, hi = rng
    if val < lo:
        return "⚡ быстрее цели"
    if val > hi:
        return "🐢 медленнее цели"
    return "✅ в цели"


def build_report(results, out_dir, preset):
    md = ["# Balance Sim v0.2 — отчёт", "",
          f"Пресет: **{preset}** · Конфиг: `Tools/BalanceSim/balance_config.py`", ""]
    md += ["## Упрощения", ""] + [f"- {s}" for s in SIMPLIFICATIONS] + [""]
    act = next((r for r in results if r["name"] == "ACTIVE"), None)
    if act:
        first = act["runs"][0]["log"] if act["runs"] else act["final"]["current_log"]
        md += ["## Цели первого забега (ACTIVE)", "", "| Веха | Цель | Факт | Вердикт |", "|---|---|---|---|"]
        for key, rng in TARGETS.items():
            v = (act["runs"][0]["length"] if act["runs"] else None) if key == "first_donation" \
                else first.get(key, (None,))[0]
            md.append(f"| {key} | {fmt_t(rng[0])}–{fmt_t(rng[1])} | {fmt_t(v)} | {verdict(v, rng)} |")
        md += ["", "### Открытие типов и апгрейдов стука (первый забег ACTIVE)", "",
               "| # | Тип | Время | | Апгрейд стука | Время |", "|---|---|---|---|---|---|"]
        for i in range(max(N, len(P["KNOCK_UPGRADES"]))):
            a = (f"{i + 1} | {TYPES[i][1]} | {fmt_t(first.get(f'type_{i + 1}', (None,))[0]) if i else 'старт'}"
                 if i < N else " | | ")
            k = (f"{i + 1} | {fmt_t(first.get(f'knock_{i + 1}', (None,))[0])}" if i < len(P["KNOCK_UPGRADES"]) else " | ")
            md.append(f"| {a} | | {k} |")
        md.append("")
    md += ["## Сводка по сценариям", "",
           "| Сценарий | Дней | Онлайн | Пожертв. | Топ-тип | Статус | Долг, % времени | Конфиск. | Доля стука | Усталостей | Доля кошельков | Кошельков (поймано) |",
           "|---|---|---|---|---|---|---|---|---|---|---|---|"]
    for r in results:
        s, f = r["stats"], r["final"]
        tot = sum(v for k, v in s.items() if k.startswith("income_")) or 1
        caught = sum(v for k, v in s.items() if k.startswith("wallet_"))
        md.append(f"| {r['name']} | {r['days']} | {fmt_t(s['online'])} | {len(r['runs'])} | {f['top_type']} | {f['status']} | "
                  f"{s['debt_sec'] / (r['days'] * 864):.1f}% | {s['confiscations']} | "
                  f"{s.get('income_knock', 0) / tot:.0%} | {s.get('exhaustions', 0)} | {s.get('income_wallet', 0) / tot:.0%} | "
                  f"{s['wallets_spawned']} ({caught}) |")
    md += ["", "### Содержимое пойманных кошельков", "", "| Сценарий | " + " | ".join(WALLET_NAMES.values()) + " |",
           "|---|" + "---|" * len(WALLET_NAMES)]
    for r in results:
        md.append(f"| {r['name']} | " + " | ".join(str(r["stats"].get("wallet_" + k, 0)) for k in WALLET_NAMES) + " |")
    md.append("")
    for r in results:
        md += [f"## Сценарий {r['name']} — {r['sc']['desc']}", ""]
        if r["runs"]:
            md += ["| # | Длина забега | Онлайн | Топ-тип | +Репутация | Статус после | Старт. капитал след. |",
                   "|---|---|---|---|---|---|---|"]
            for x in r["runs"]:
                md.append(f"| {x['n']} | {fmt_t(x['length'])} | {fmt_t(x['online'])} | {x['top_type']} | "
                          f"{x['rep_gain']} | {x['status']} | {fmt(x['start_cash_next'])} |")
        else:
            md.append("Пожертвований не было.")
        f = r["final"]
        md += ["", f"Финал: тип {f['top_type']}, статус {f['status']}, дерево (налог/доход/наследство) = {f['tree']}, "
                   f"серия рекламы {f['streak']}, текущий забег {fmt_t(f['current_len'])}.", ""]
    md_text = "\n".join(md)
    with open(os.path.join(out_dir, "report.md"), "w", encoding="utf-8") as fh:
        fh.write(md_text)
    charts = []
    longs = [r for r in results if r["name"] != "ACTIVE"]
    if longs:
        charts.append(svg_chart({r["name"]: [(p["t"], p["gross"]) for p in r["timeline"]] for r in longs},
                                "Валовый доход/с (без бустов), лог-шкала", "gross/s"))
        charts.append(svg_chart({r["name"]: [(p["t"], p["top_type"]) for p in r["timeline"]] for r in longs},
                                "Самый дорогой открытый тип", "тип #", logy=False))
    if act:
        charts.append(svg_chart({"ACTIVE": [(p["t"], p["top_type"]) for p in act["timeline"]]},
                                "ACTIVE: самый дорогой тип", "тип #", logy=False, xdays=False))
        charts.append(svg_chart({"ACTIVE": [(p["t"], p["knock_value"]) for p in act["timeline"]]},
                                "ACTIVE: доход за 1 стук", "за стук", xdays=False))
    html = ["<!doctype html><html lang='ru'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>",
            "<title>Balance Sim</title><style>body{font:14px/1.5 system-ui,sans-serif;max-width:900px;margin:24px auto;padding:0 16px;color:#222;background:#fafafa}"
            "table{border-collapse:collapse;margin:8px 0 16px;font-size:13px}td,th{border:1px solid #ddd;padding:4px 8px}th{background:#f0f0f0}</style></head><body>"]
    html += charts
    html.append(md_to_html(md_text))
    html.append("</body></html>")
    with open(os.path.join(out_dir, "report.html"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(html))


def md_to_html(md):
    out, in_table = [], False
    for line in md.split("\n"):
        if line.startswith("|"):
            cells = [c.strip() for c in line.strip("|").split("|")]
            if all(set(c) <= set("-") for c in cells):
                continue
            tag = "th" if not in_table else "td"
            if not in_table:
                out.append("<table>")
                in_table = True
            out.append("<tr>" + "".join(f"<{tag}>{c}</{tag}>" for c in cells) + "</tr>")
            continue
        if in_table:
            out.append("</table>")
            in_table = False
        if line.startswith("### "):
            out.append(f"<h3>{line[4:]}</h3>")
        elif line.startswith("## "):
            out.append(f"<h2>{line[3:]}</h2>")
        elif line.startswith("# "):
            out.append(f"<h1>{line[2:]}</h1>")
        elif line.startswith("- "):
            out.append(f"<li>{line[2:]}</li>")
        elif line.strip():
            out.append(f"<p>{line}</p>")
    if in_table:
        out.append("</table>")
    return "\n".join(out).replace("`", "").replace("**", "")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--scenario", choices=list(SCENARIOS), default=None)
    ap.add_argument("--days", type=float, default=None)
    ap.add_argument("--preset", choices=list(bc.PRESETS), default="docs")
    ap.add_argument("--out", default=None)
    a = ap.parse_args()
    bc.apply_preset(a.preset)
    a.out = a.out or os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", a.preset)
    os.makedirs(a.out, exist_ok=True)
    names = [a.scenario] if a.scenario else list(SCENARIOS)
    results = []
    for n in names:
        sc = SCENARIOS[n]
        days = a.days if (a.days is not None and sc["sessions"] is not None) else None
        r = simulate(n, sc, days)
        results.append(r)
        with open(os.path.join(a.out, f"timeline_{n}.csv"), "w", newline="", encoding="utf-8") as fh:
            w = csv.DictWriter(fh, fieldnames=list(r["timeline"][0].keys()))
            w.writeheader()
            w.writerows(r["timeline"])
        print(f"{n}: donations={len(r['runs'])} top_type={r['final']['top_type']} status={r['final']['status']}")
    build_report(results, a.out, a.preset)
    print("report:", os.path.join(a.out, "report.html"))


if __name__ == "__main__":
    main()
