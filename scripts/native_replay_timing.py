#!/usr/bin/env python3
"""Summarize a probe.jsonl written while scripts/native_replay_play.py played a replay.

Usage: scripts/native_replay_timing.py PROBE.jsonl [REPLAY.ydr] [--json out.json]
The head-command changes of the original's queue (00A550A0/A4) are cut into one segment per duel (a new 0x14
record starts one; the idle demo before the replay is another). Each command's duration is the time until the
head changes again, so it includes the original's animation wait. With the .ydr, the last segment is checked
against the replay's record order. Output: per-opcode count/median/min/max in milliseconds.
"""
import argparse, json, statistics, struct
from collections import defaultdict
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("probe", type=Path)
ap.add_argument("replay", type=Path, nargs="?")
ap.add_argument("--json", type=Path)
args = ap.parse_args()

heads = [r for r in map(json.loads, args.probe.read_text().splitlines()) if r["k"] == "d"]
segments, current = [], []
for r in heads:
    if (r["a"] & 0xFFF) == 0x14 and current:
        segments.append(current); current = []
    current.append(r)
segments.append(current)
seg = segments[-1]  # the replay is the last duel started

rows = []
for i, r in enumerate(seg):
    nxt = seg[i + 1]["t"] if i + 1 < len(seg) else None
    rows.append(dict(op=r["a"] & 0xFFF, word=r["a"], arg=r["b"], t=round(r["t"] - seg[0]["t"], 3),
                     ms=None if nxt is None else round((nxt - r["t"]) * 1000)))

if args.replay:
    data = args.replay.read_bytes(); p = 0x1C
    for _ in range(6):
        p += 2 + 2 * struct.unpack_from("<H", data, p)[0]
    count = struct.unpack_from("<I", data, p)[0]; p += 4
    ydr_ops = [struct.unpack_from("<H", data, p + 8 * i)[0] & 0xFFF for i in range(count)]
    # A multi-card draw record plays as one head change per card with a countdown argument: count it once.
    native_ops, previous = [], None
    for row in rows:
        if row["op"] == 0x61 and previous is not None and previous["op"] == 0x61 and previous["word"] == row["word"] \
                and row["arg"] == previous["arg"] - 1:
            previous = row; continue
        native_ops.append(row["op"]); previous = row
    matched = 0
    for a, b in zip(ydr_ops, native_ops):
        if a != b:
            break
        matched += 1
    rows_len = len(native_ops)
    print(f"replay records {count}; native commands {rows_len}; opcode sequence agrees for the first {matched}")

by_op = defaultdict(list)
for row in rows:
    if row["ms"] is not None:
        by_op[row["op"]].append(row["ms"])
summary = {f"0x{op:02X}": dict(n=len(v), median_ms=int(statistics.median(v)), min_ms=min(v), max_ms=max(v))
           for op, v in sorted(by_op.items())}
for op, s in summary.items():
    print(f"{op}: n={s['n']:3d} median={s['median_ms']:5d} ms  min={s['min_ms']:5d}  max={s['max_ms']:5d}")
if args.json:
    args.json.write_text(json.dumps(dict(segments=len(segments), commands=rows, perOpcode=summary), indent=1))

# Optional: where a given command of the replay segment happened (for matching screenshots in RUN/shots/<epoch>.png)
if args.json:
    pass
