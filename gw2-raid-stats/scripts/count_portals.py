#!/usr/bin/env python3
"""
Count Mesmer portal use from the Elite Insights reports (each player's skill rotation).

  Portal Entre   = portal placed
  Portal Exeunt  = exit opened (the portal actually used)

Usage (on the server, from the gw2-raid-stats folder):
  python3 scripts/count_portals.py data/gw2-logs/encounters 2026

Reads <folder>/<year>/*/*/report.json (and .json.gz). Read-only.
"""
import glob
import gzip
import json
import os
import sys
from collections import Counter, defaultdict

if len(sys.argv) < 2:
    raise SystemExit(__doc__)
folder = sys.argv[1]
year = sys.argv[2] if len(sys.argv) > 2 else "2026"
SKILLS = {"Portal Entre": "placed", "Portal Exeunt": "opened"}

files = sorted(glob.glob(os.path.join(folder, year, "*", "*", "report.json*")))
if not files:
    raise SystemExit(f"No report.json files under {os.path.join(folder, year)}")

casts = defaultdict(Counter)       # account -> {placed, opened}
fights_with_portal = Counter()     # account -> fights where they placed one
fights = Counter()                 # account -> fights seen
bosses = defaultdict(Counter)      # account -> boss -> portals placed
unreadable = 0

for path in files:
    try:
        opener = gzip.open if path.endswith(".gz") else open
        with opener(path, "rt", encoding="utf-8") as f:
            log = json.load(f)
    except Exception:
        unreadable += 1
        continue

    # Skill ids for the portal skills in this log (looked up by name)
    ids = {}
    for key, skill in (log.get("skillMap") or {}).items():
        name = (skill or {}).get("name")
        if name in SKILLS and key.startswith("s"):
            ids[int(key[1:])] = SKILLS[name]
    boss = log.get("fightName") or log.get("name") or "?"

    for p in log.get("players") or []:
        if p.get("notInSquad") or p.get("friendlyNPC"):
            continue
        account = p.get("account", "?")
        fights[account] += 1
        placed_here = 0
        for entry in p.get("rotation") or []:
            kind = ids.get(entry.get("id"))
            if kind:
                n = len(entry.get("skills") or [])
                casts[account][kind] += n
                if kind == "placed":
                    placed_here += n
        if placed_here:
            fights_with_portal[account] += 1
            bosses[account][boss] += placed_here

print(f"{len(files)} reports read" + (f", {unreadable} unreadable" if unreadable else ""))
print(f"{'account':28} {'placed':>7} {'opened':>7} {'fights w/ portal':>17} {'fights':>7}")
for account, c in sorted(casts.items(), key=lambda kv: -kv[1]["placed"]):
    if c["placed"] or c["opened"]:
        print(f"{account:28} {c['placed']:>7} {c['opened']:>7} {fights_with_portal[account]:>17} {fights[account]:>7}")

top = max(casts, key=lambda a: casts[a]["placed"], default=None)
if top:
    print(f"\nWhere {top} placed portals most:")
    for boss, n in bosses[top].most_common(10):
        print(f"  {n:4}  {boss}")
