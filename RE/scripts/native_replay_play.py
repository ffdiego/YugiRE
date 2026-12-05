#!/usr/bin/env python3
"""Play a .ydr replay in the original Joey (Proton + Xvfb) and log the command queue with timestamps.

Usage: scripts/native_replay_play.py REPLAY.ydr [--seconds 150] [--probe scripts/regression/92-wine-replay-command-timing.gdb]
Starts scripts/proton_capture.sh with the replay copied into the game's own folder, clicks through
DUEL MODE > REPLAY MODE > the first listed replay > LOAD (scripts/proton_drive.py), and leaves the
probe output (JSON lines) in the session directory. Prints the session directory and a one-line summary.
Needs the local ../passion files, Proton 9 and the Xvfb described in docs/research/joey-proton-validation.md.
"""
import argparse, os, re, subprocess, sys, time
from pathlib import Path

root = Path(__file__).resolve().parent.parent
ap = argparse.ArgumentParser()
ap.add_argument("replay", type=Path)
ap.add_argument("--seconds", type=int, default=150, help="how long the probe stays attached")
ap.add_argument("--probe", type=Path, default=root / "scripts/regression/92-wine-replay-command-timing.gdb")
ap.add_argument("--boot", type=int, default=40, help="seconds the game needs to reach its demo/title")
ap.add_argument("--shots", type=float, default=0, help="screenshot every N seconds into RUN/shots/<epoch>.png (0: off)")
args = ap.parse_args()
env = dict(os.environ, YUGIRE_REPLAYS=str(args.replay.resolve()))
log = root.parent / "scratch" / f"native-replay-{args.replay.stem}.log"
proc = subprocess.Popen(["bash", str(root / "scripts/proton_capture.sh"), str(args.probe), str(args.seconds)],
                        env=env, stdout=open(log, "w"), stderr=subprocess.STDOUT)
run = None
for _ in range(400):
    time.sleep(0.5)
    match = re.search(r"session (\S+) pid", log.read_text())
    if match:
        run = match.group(1); break
    if proc.poll() is not None:
        sys.exit(f"capture ended early, see {log}")
if run is None:
    sys.exit(f"no session, see {log}")
drive = lambda *a: subprocess.run([sys.executable, str(root / "scripts/proton_drive.py"), run, *map(str, a)], check=True)
time.sleep(args.boot)
for step in [("click", 400, 300), ("click", 400, 340), ("click", 400, 490), ("click", 330, 240), ("click", 355, 387)]:
    drive(*step); time.sleep(3)
print(f"session {run}")
if args.shots:
    (Path(run) / "shots").mkdir(exist_ok=True)
    while proc.poll() is None:
        drive("shot", Path(run) / "shots" / f"{time.time():.3f}.png"); time.sleep(args.shots)
proc.wait()
out = Path(run) / "probe.jsonl"
lines = out.read_text().splitlines() if out.exists() else []
print(f"probe lines: {len(lines)} ({out})")
