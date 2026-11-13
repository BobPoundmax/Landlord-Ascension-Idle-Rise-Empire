"""Balance config for Landlord Ascension simulator v0.

Mirrors Docs/02_Economy.md, 03_Prestige.md, 04_Properties.md (v0.7).
All numbers are TUNE placeholders: change them here, rerun sim.py, compare reports.
"""

# id, name, base_cost, base_rent_per_sec, tick_period_sec, group
TYPES = [
    ("box",        "Cardboard Box",     15,       0.1,     10,  0),
    ("garage",     "Garage",            100,      1,       30,  0),
    ("room",       "Shared Room",       1.1e3,    8,       15,  0),
    ("micro",      "Micro-studio",      12e3,     47,      40,  1),
    ("flat",       "Panel Flat",        130e3,    260,     20,  1),
    ("townhouse",  "Townhouse",         1.4e6,    1.4e3,   60,  1),
    ("hostel",     "Hostel",            20e6,     7.8e3,   12,  2),
    ("office",     "Office Center",     330e6,    44e3,    90,  2),
    ("mall",       "Shopping Mall",     5.1e9,    260e3,   25,  2),
    ("block",      "Residential Block", 75e9,     1.6e6,   45,  3),
    ("tower",      "Skyscraper",        1e12,     10e6,    120, 3),
    ("resort",     "Resort Island",     14e12,    65e6,    30,  3),
    ("city",       "Private City",      170e12,   430e6,   75,  4),
    ("country",    "Country",           2.1e15,   2.9e9,   18,  4),
    ("continent",  "Continent",         26e15,    21e9,    100, 4),
    ("planet",     "Planet",            310e15,   150e9,   35,  5),
    ("starsystem", "Star System",       71e18,    1.1e12,  80,  5),
    ("galaxy",     "Galaxy",            12e21,    8.3e12,  60,  5),
]
GROUPS = ["Slums", "Bedroom", "Commerce", "Metropolis", "Power", "Space"]

P = dict(
    # --- economy (02) ---
    COST_GROWTH=1.15,
    MAX_TICKS=100,
    MAINT_RATE=0.12,          # of base*count*tier, not affected by prestige/boosts
    COMMISSION=0.0,           # D-044: manager is a one-time purchase, no cut (was 0.10)
    TAX_START=0.50,
    TAX_FLOOR=0.05,
    TIER_THRESH=[1, 10, 25, 50, 100, 250, 500, 1000],
    TIER_COST_MULT=[10, 50, 500, 5e4, 5e6, 5e8, 5e11, 5e14],
    MANAGER_SCOPE="ladder",   # D-045: bouncer->collector->agent->manager per group ('group' = D-044, 'type' = D-023)
    MANAGER_GROUP_UNLOCK=25,  # total buildings in the group (scope 'group')
    # scope 'ladder' (D-045): bouncer -> collector -> agent -> manager, per group, one-time each
    LADDER_UNLOCK=[10, 25, 50, 100],                 # total buildings in the group
    LADDER_SHARE=[0.50, 0.75, 0.90, 1.0],            # D-047: 1 of 2, 3 of 4, 9 of 10 ticks; 4 = manager (was 25/50/75)
    LADDER_COST_MULT=[50, 500, 5e4, 5e6],            # = TIER_COST_MULT at 10/25/50/100, x Base of the group's top type
    LADDER_PRICE_SCALE=0.25,                         # 4x cheaper than the x2 tier upgrade of that grade
    MANAGER_GROUP_MULT=3,     # price = MULT x Base cost of the group's most expensive type
    MANAGER_UNLOCK=10,        # own >= N of type (scope 'type' only)
    MANAGER_COST_MULT=5,      # x Cost(n=10)
    STAFF_CUTS=[0.02, 0.03, 0.04, 0.06],
    STAFF_COST_SEC=[600, 3600, 6 * 3600, 24 * 3600],  # seconds of group gross
    STAFF_UNLOCK_COUNT=[1, 50, 3, 250],               # see engine.staff_unlocked
    # --- debt / confiscation (02 §5, 06 §2) ---
    DEBT_R0=0.002, DEBT_RMAX=0.02,                    # per minute
    CONF_THRESHOLD_SEC=3600,                          # debt > 1h of gross
    CONF_GRACE=300,
    CONF_COOLDOWN_MULT=2, CONF_COOLDOWN_MIN=60,
    FORCED_SALE=0.5, MANUAL_SALE=0.75,
    # --- start ---
    START_CASH=0,
    FREE_GARAGE_FIRST_RUN=False,
    BOOST_CAP=20.0,                                   # ad x2 * marketer x7 = x14 must fit
    # --- knock on the door (D-036): KnockValue = (BASE * mult + pct * Gross/s) * combo, tax 0% ---
    KNOCK_BASE=1.0,
    # "persistence" x1..x5 (D-042): +0.2 per knock if interval <= 0.5 s, reset after 1 s pause
    KNOCK_COMBO_STEP=0.2, KNOCK_COMBO_MAX=5.0, KNOCK_COMBO_INTERVAL=0.5, KNOCK_COMBO_RESET=1.0,
    # fatigue (D-041): +1/s while a streak is alive, -2/s at rest; at 30 -> exhausted:
    # persistence locked at x1, 15 s rest timer, every knock during it restarts the timer
    FATIGUE_MAX=30.0, FATIGUE_REST_SEC=15.0, FATIGUE_DECAY=2.0,
    # (cost, kind, value): kind 'mult' multiplies base; 'pct' adds % of Gross/s per knock
    KNOCK_UPGRADES=[(100, "mult", 2), (500, "mult", 2), (25e3, "mult", 2),
                    (50e3, "pct", 0.01), (5e6, "pct", 0.01), (500e6, "pct", 0.01),
                    (50e9, "pct", 0.01), (5e12, "pct", 0.01), (500e15, "pct", 0.01), (50e21, "pct", 0.01)],
    # --- wallet = golden cookie (D-037) ---
    WALLET_ONBOARD_WINDOW=600, WALLET_ONBOARD_INTERVAL=(30, 50),   # first run, first 10 min online: cash only
    WALLET_INTERVAL=(90, 240), WALLET_LIFETIME=13, WALLET_CATCH=0.9,
    WALLET_TABLE=[("cash", 50), ("marketer", 25), ("taxman", 10), ("prosecutor", 8),
                  ("realtor", 5), ("billionaire", 1), ("irs", 1)],
    WALLET_CASH_PCT=0.15, WALLET_CASH_SEC=900, WALLET_CASH_MIN=13,
    MARKETER_MULT=7, MARKETER_SEC=77,
    TAXMAN_SEC=180,                                   # tax = floor 5%
    PROSECUTOR_MULT=3, PROSECUTOR_MANAGED_SEC=300,    # storages x3 + managed types 5 min of gross x3
    REALTOR_SPEED=2, REALTOR_SEC=120,                 # rent ticks twice as fast
    BILLIONAIRE_KNOCK=777, BILLIONAIRE_SEC=13,
    IRS_FINE=0.05,
    # --- ads (05) ---
    AD_BOOST_SEC=1800, AD_BOOST_MAX_SEC=4 * 3600,
    STREAK_CAP=15, STREAK_SOFT_BURN=5, TAX_BUNDLE=0.0,
    # --- prestige (03) ---
    REP_DIV=1e10, STATUS_DIV=1e10, STATUS_PER_POINT=0.02,
    # tree v0 (simplified chains, bot buys cheapest node first)
    TREE_TAX_COSTS=[1, 1, 1, 3, 3, 3, 9, 9, 9, 27, 27, 27, 81, 81, 81],      # each -1% tax
    TREE_INCOME_STEP=0.05, TREE_INCOME_COST_BASE=1.5,                       # +5% gross, cost ceil(1.5^i)
    TREE_INHERIT=[(1, 500, 0), (5, 0, 60), (9, 0, 180), (135, 0, 600),      # (cost, fixed, sec of last peak gross)
                  (81, 0, 1800), (1215, 0, 3600), (3645, 0, 14400)],
)

def rents_by_payback(types, first=100.0, growth=1.8):
    """Rescale BaseRent so base payback (cost/rent) = first * growth^(i-1) from Garage on (box unchanged)."""
    out = []
    for i, (tid, name, cost, rent, per, g) in enumerate(types):
        if i >= 1:
            rent = cost / (first * growth ** (i - 1))
        out.append((tid, name, cost, rent, per, g))
    return out


# Presets: "docs" = Docs v0.7 as written; "tuned" = variant G from the first sweep (2026-11-11)
PRESETS = {
    "docs": dict(P={}, TYPES=None),
    "tuned": dict(P=dict(REP_DIV=5e6, STATUS_DIV=1e10), TYPES=dict(first=100.0, growth=1.8)),
}


def apply_preset(name):
    pr = PRESETS[name]
    P.update(pr["P"])
    if pr["TYPES"]:
        TYPES[:] = rents_by_payback(list(TYPES), **pr["TYPES"])


# milestone targets from Docs/02_Economy.md §8 (active play, seconds)
TARGETS = {
    "type_2": (20, 90),
    "first_auto": (300, 900),        # D-045: first bouncer (was first_manager 3-5 min)
    "type_5": (15 * 60, 30 * 60),
    "type_8": (90 * 60, 150 * 60),
    "first_donation": (2 * 3600, 4 * 3600),
}
