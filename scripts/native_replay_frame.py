#!/usr/bin/env python3
"""Find the screenshot taken closest to a replay record while scripts/native_replay_play.py ran with --shots.

Usage: scripts/native_replay_frame.py RUN_DIR REPLAY.ydr RECORD_INDEX [--after SECONDS]
The record's time is the time the original's queue head reached that opcode (the Nth command of that opcode in the
last duel of probe.jsonl, N counted in the .ydr up to the record). Prints the nearest frames in RUN_DIR/shots.
"""
import argparse, glob, json, os, struct
ap = argparse.ArgumentParser()
ap.add_argument("run"); ap.add_argument("replay"); ap.add_argument("record", type=int)
ap.add_argument("--after", type=float, default=0.0)
a = ap.parse_args()
heads = [r for r in map(json.loads, open(os.path.join(a.run, "probe.jsonl"))) if r["k"] == "d"]
segs, cur = [], []
for r in heads:
    if r["a"] & 0xFFF == 0x14 and cur:
        segs.append(cur); cur = []
    cur.append(r)
segs.append(cur); seg = segs[-1]
d = open(a.replay, "rb").read(); p = 0x1C
for _ in range(6):
    p += 2 + 2 * struct.unpack_from("<H", d, p)[0]
n = struct.unpack_from("<I", d, p)[0]; p += 4
ops = [struct.unpack_from("<H", d, p + 8 * i)[0] & 0xFFF for i in range(n)]
op = ops[a.record]
k = sum(1 for o in ops[:a.record + 1] if o == op)
same = [r for r in seg if r["a"] & 0xFFF == op]
if k > len(same):
    raise SystemExit(f"record not reached: {k}-th 0x{op:02X} but only {len(same)} played")
t = same[k - 1]["t"] + a.after
print(f"record {a.record} (0x{op:02X} #{k}) at {t:.3f}")
for f in sorted(glob.glob(os.path.join(a.run, "shots", "*.png")), key=lambda f: abs(float(os.path.basename(f)[:-4]) - t))[:3]:
    print(f, f"{float(os.path.basename(f)[:-4]) - t:+.1f}s")
