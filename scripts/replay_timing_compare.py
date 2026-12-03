#!/usr/bin/env python3
"""Compare how long the original and the App take between the same replay commands.

Usage: scripts/replay_timing_compare.py NATIVE_PROBE.jsonl APP_TIMING.json [--json out.json] [--threshold 2]
NATIVE_PROBE.jsonl: probe 92 written while scripts/native_replay_play.py played the replay in the original.
APP_TIMING.json: `Joey.App DATA.DAT --replay-timing=X.ydr --timing-out=APP_TIMING.json` (App gate, real frame loop,
fixed 60 FPS frames; Classic profile = 30 updates/s).

The two sides share "anchor" commands: the ones the engine maps to the replay's own four words (draws, LP, placements,
attack declarations, battle removal, turn advance). Anchors are paired in order by those words; identical anchors run back to back are folded into one on both sides
(the probe only sees a change of head). Between two anchors the
original also runs commands the engine does not model as commands (phase banners, notices, shuffles...); their native
durations are listed in the gap so that a difference can be blamed on an opcode. Everything is in 30 Hz updates: the
original's speed word at 005EB618 is read from the probe and must be 30 (Classic) for the comparison to be valid.
"""
import argparse, json, statistics
from collections import Counter, defaultdict
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("native", type=Path)
ap.add_argument("app", type=Path)
ap.add_argument("--json", type=Path)
ap.add_argument("--threshold", type=float, default=2.0, help="flag gaps whose difference is above this many updates")
args = ap.parse_args()

heads = [r for r in map(json.loads, args.native.read_text().splitlines()) if r["k"] == "d"]
segments, current = [], []
for r in heads:
    if (r["a"] & 0xFFF) == 0x14 and current:
        segments.append(current); current = []
    current.append(r)
segments.append(current)
app = json.loads(args.app.read_text())
fps = app["framesPerSecond"]
app_ups = app["updatesPerSecond"]
cmds = [c for c in app["commands"] if c["startFrame"] >= 0]
# Probe 92 logs a head only when its words change, so identical commands run back to back (an effect drawing two cards:
# 0x61 1 1, 0x61 1 1) are one native row. Fold the App's back-to-back identical anchors the same way (sequence numbers
# adjacent: nothing ran between them) so that both sides pair one row with one run.
folded = []
for c in cmds:
    if folded and folded[-1]["words"] == c["words"] and c["sequence"] == folded[-1]["lastSequence"] + 1:
        folded[-1]["lastSequence"] = c["sequence"]; folded[-1]["run"] += 1
    else:
        folded.append(dict(c, lastSequence=c["sequence"], run=1))
cmds = folded
UPS = 30.0

def rows_of(segment):
    return [dict(words=(r["a"] & 0xFFFF, r["a"] >> 16, r["b"] & 0xFFFF, r["b"] >> 16), t=r["t"] - segment[0]["t"], op=r["a"] & 0xFFF,
                 speed=r.get("s")) for r in segment]

ANCHOR_OPS = {0x61, 0x42, 0x43, 0xCE, 0xCF, 0x33, 0x3C, 0x7C, 0x03}
MAPPED_IN_APP = {0x03, 0x42, 0x43, 0x61, 0xCE, 0xCF, 0x33, 0x34, 0x3C, 0x7C}

def pair(rows):
    # Align the App's mapped commands with the native rows by their four words as a whole sequence (longest common
    # subsequence), so that the ambiguous draw anchors (identical words) cannot be matched greedily into the wrong place.
    import difflib
    # Key each anchor by its turn (turn advances, 0x03, seen before it) as well as its words: a repetitive stretch
    # (jam turns 33-45) otherwise lets the matching blocks slide whole turns, pairing one turn with another.
    def keyed(words_list):
        turn, out = 0, []
        for words in words_list:
            out.append((turn, tuple(words)))
            if (words[0] & 0xFFF) == 0x03: turn += 1
        return out
    matcher = difflib.SequenceMatcher(None, keyed(c["words"] for c in cmds), keyed(r["words"] for r in rows), autojunk=False)
    out = []
    for block in matcher.get_matching_blocks():
        for k in range(block.size):
            out.append((block.b + k, cmds[block.a + k], block.a + k))
    return out

# The probe also sees the idle demo and any later duel (a new 0x14 starts a segment): keep the segment the replay's anchors fit best.
best = max(range(len(segments)), key=lambda i: len(pair(rows_of(segments[i]))))
rows = rows_of(segments[best])
pairs = pair(rows)
speeds = Counter(r["speed"] for r in rows)
print(f"native speed word(s) at 005EB618: {dict(speeds)}; App profile {app['profile']} {app_ups:g} updates/s; "
      f"{len(rows)} native commands (segment {best} of {len(segments)}), {len(cmds)} timed App commands, {len(pairs)} paired anchors")
if set(speeds) - {30}:
    print("WARNING: the original ran at another speed than Classic (30); the comparison is not valid")

table = []
dirty = 0
for (j0, c0, i0), (j1, c1, i1) in zip(pairs, pairs[1:]):
    native_updates = (rows[j1]["t"] - rows[j0]["t"]) * UPS
    app_updates = (c1["startFrame"] - c0["startFrame"]) * app_ups / fps
    gap = Counter(f"0x{rows[k]['op']:02X}" for k in range(j0 + 1, j1))
    # Clean: the two anchors are neighbours in the App's own list and no native command that the engine maps lies between
    # them. Otherwise the native side ran an anchor-type command the App never produced (a real divergence, listed apart).
    native_only = sorted(f"0x{rows[k]['op']:02X}" for k in range(j0 + 1, j1) if rows[k]["op"] in MAPPED_IN_APP)
    if i1 != i0 + 1 or native_only:
        dirty += 1
        continue
    table.append(dict(anchor=f"0x{rows[j0]['op']:02X}", native_row=j0, native_updates=round(native_updates, 1),
                      app_updates=round(app_updates, 1), delta=round(app_updates - native_updates, 1),
                      sequence=c0["sequence"], gap_native_ops=dict(gap)))
print(f"{len(table)} clean gaps; {dirty} gaps skipped (anchors not adjacent in the App, or the original ran an anchor-type command between them)")

by_anchor = defaultdict(list)
for t in table:
    by_anchor[t["anchor"]].append(t["delta"])
print("\nper anchor opcode (App minus original, updates; the gap after each anchor up to the next one):")
for op, deltas in sorted(by_anchor.items()):
    print(f"  {op}: n={len(deltas):3d} median {statistics.median(deltas):+6.1f}  min {min(deltas):+6.1f}  max {max(deltas):+6.1f}")
tot_n = sum(t["native_updates"] for t in table); tot_a = sum(t["app_updates"] for t in table)
print(f"\ntotal over {len(table)} gaps: original {tot_n:.0f} updates, App {tot_a:.0f} updates ({tot_a - tot_n:+.0f})")
flagged = [t for t in table if abs(t["delta"]) > args.threshold]
print(f"{len(flagged)} gaps differ by more than {args.threshold:g} updates (first 25):")
for t in flagged[:25]:
    print(f"  seq {t['sequence']:5d} anchor {t['anchor']} native {t['native_updates']:7.1f}  App {t['app_updates']:7.1f}  "
          f"delta {t['delta']:+7.1f}  native gap ops {t['gap_native_ops']}")
if args.json:
    args.json.write_text(json.dumps(dict(speedWords=dict(speeds), appProfile=app["profile"], pairs=len(pairs), table=table), indent=1))
