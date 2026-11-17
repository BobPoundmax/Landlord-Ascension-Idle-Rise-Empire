"""Reference run for the C# simulator (Docs/11 S1-12).

The C# core grows system by system, so the full sim.py cannot be matched yet. This script runs the
Python engine with only the systems that already exist in Landlord.Core switched on and writes the
milestones to parity/<name>.csv. The C# test ParityTests compares its own run with that file (±5%).

Systems ON : rent ticks + storages (MaxTicks), knock (rent/stash, persistence, fatigue, hand upgrades),
             tax at collection, maintenance (idle types pay nothing), overdraft interest,
             automation ladder (D-045/D-047), group tax staff,
             buying with the greedy bot (types, tiers, hand upgrades, ladder steps, staff).
Systems OFF: confiscation, wallet, ads/boosts, donation.
Known model difference: Python keeps fractional ticks in automated storages, C# whole ticks with a carry
(D-047 "1 of 2 / 3 of 4 / 9 of 10"); the totals agree, the timing of single ticks differs slightly.
Grow this list together with the C# core and regenerate:  python parity.py

Usage: python parity.py [--hours 3]
"""
import argparse
import os

import balance_config as bc
from balance_config import P

import sim

CORE = dict()               # every P value as in the tuned preset


def run_core(hours, knock_rate=2.0):
    bc.apply_preset("tuned")
    P.update(CORE)

    meta = sim.Meta()
    bot = sim.Bot(tap_interval=0, ads_per_day=0, knock_rate=knock_rate, knock_weight=1.0)
    run = sim.Run(meta, 0.0, True)
    stats = dict(produced=0.0, debt_sec=0.0, max_debt_h=0.0, confiscations=0, ads=0, staff=0,
                 idle_type_sec=0.0, online=0.0, wallets_spawned=0)
    run_log = {}
    rows = []
    end = int(hours * 3600)
    for t in range(end):
        run.advance(1.0, float(t), stats)
        run.online_time += 1.0
        bot.act(run, float(t), stats, run_log)
        if (t + 1) % 600 == 0:
            rows.append((f"earned_{(t + 1) // 60}m", run.earned))
    for key, (since_start, _online) in sorted(run_log.items(), key=lambda kv: kv[1][0]):
        rows.append((key, since_start))
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--hours", type=float, default=3.0)
    a = ap.parse_args()
    rows = run_core(a.hours)
    out_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "parity")
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, "core_active.csv")
    with open(path, "w", newline="\n", encoding="utf-8") as f:
        f.write("milestone,value\n")
        for k, v in rows:
            f.write(f"{k},{v!r}\n")
    print(f"wrote {path}")
    for k, v in rows:
        print(f"  {k:16s} {v:.6g}")


if __name__ == "__main__":
    main()
