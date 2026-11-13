"""Compare balance variants quickly: python sweep.py
Each variant = overrides for P (and optionally TYPES rents). Prints milestone table."""
import copy
import sim
import balance_config as bc

BASE_TYPES = copy.deepcopy(bc.TYPES)
BASE_P = copy.deepcopy(bc.P)


def rents_by_payback(first=100.0, growth=1.55):
    return bc.rents_by_payback(copy.deepcopy(BASE_TYPES), first, growth)


VARIANTS = {
    "0 baseline (docs v0.7)": dict(),
    "1 rep/status div 1e8": dict(P=dict(REP_DIV=1e8, STATUS_DIV=1e8)),
    "2 payback x1.55/type": dict(TYPES=rents_by_payback(100, 1.55)),
    "3 = 1 + 2": dict(P=dict(REP_DIV=1e8, STATUS_DIV=1e8), TYPES=rents_by_payback(100, 1.55)),
    "4 = 3, payback x1.45": dict(P=dict(REP_DIV=1e8, STATUS_DIV=1e8), TYPES=rents_by_payback(100, 1.45)),
    "G payback x1.8, rep 5e6, status 1e10 (preset tuned)": dict(P=dict(REP_DIV=5e6, STATUS_DIV=1e10), TYPES=rents_by_payback(100, 1.8)),
}


def apply(v):
    bc.P.clear(); bc.P.update(copy.deepcopy(BASE_P)); bc.P.update(v.get("P", {}))
    bc.TYPES[:] = v.get("TYPES", copy.deepcopy(BASE_TYPES))
    sim.P, sim.TYPES = bc.P, bc.TYPES


def main():
    rows = []
    for name, v in VARIANTS.items():
        apply(v)
        a = sim.simulate("ACTIVE", sim.SCENARIOS["ACTIVE"], None)
        log = a["runs"][0]["log"] if a["runs"] else a["final"]["current_log"]
        b = sim.simulate("B", sim.SCENARIOS["B"], 20)
        rows.append([name,
                     sim.fmt_t(log.get("first_manager", (None,))[0]),
                     sim.fmt_t(log.get("type_5", (None,))[0]),
                     sim.fmt_t(log.get("type_8", (None,))[0]),
                     sim.fmt_t(a["runs"][0]["length"] if a["runs"] else None),
                     a["final"]["top_type"] if not a["runs"] else a["runs"][0]["top_type"],
                     sim.fmt_t(b["runs"][0]["length"] if b["runs"] else None),
                     len(b["runs"]), b["final"]["top_type"], b["final"]["status"],
                     f"{b['stats']['debt_sec'] / (20 * 864):.1f}%", b["stats"]["confiscations"]])
        print("done", name, flush=True)
    hdr = ["variant", "1st mgr", "type5", "type8", "ACTIVE 1st donation", "ACTIVE top",
           "B 1st donation", "B donations/20d", "B top", "B status", "B debt", "B conf"]
    print("| " + " | ".join(hdr) + " |")
    print("|" + "---|" * len(hdr))
    for r in rows:
        print("| " + " | ".join(str(x) for x in r) + " |")
    apply({})


if __name__ == "__main__":
    main()
