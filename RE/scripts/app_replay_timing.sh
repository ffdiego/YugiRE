#!/usr/bin/env bash
# Play an original replay (.ydr) through the App's real gate and frame loop under Xvfb (software GL) and write the
# per-command frame timing. Usage: RE/scripts/app_replay_timing.sh REPLAY.ydr OUT.json [Joey.App options, e.g. --fast]
# Env: YUGIRE_XVFB (Xvfb binary), YUGIRE_DISPLAY (default 92). Compare with RE/scripts/replay_timing_compare.py.
set -euo pipefail
replay="$(realpath "$1")"; out="$(realpath -m "$2")"; shift 2
root="$(cd "$(dirname "$0")/../.." && pwd)"
xvfb="${YUGIRE_XVFB:-$root/scratch/v15-xvfb/local/usr/bin/Xvfb}"
display_number="${YUGIRE_DISPLAY:-92}"
test ! -e "/tmp/.X${display_number}-lock"
dotnet build "$root/src/Joey.App" -nologo -v q >/dev/null
run="$(mktemp -d "$root/scratch/app-timing.XXXXXX")"
export DISPLAY=":$display_number" XAUTHORITY="$run/xauthority" LIBGL_ALWAYS_SOFTWARE=1
touch "$XAUTHORITY"; chmod 600 "$XAUTHORITY"
xauth -f "$XAUTHORITY" add "$DISPLAY" MIT-MAGIC-COOKIE-1 "$(python3 -c 'import secrets; print(secrets.token_hex(16))')"
LD_LIBRARY_PATH="$(dirname "$(dirname "$xvfb")")/lib64:${LD_LIBRARY_PATH:-}" \
  "$xvfb" "$DISPLAY" -screen 0 800x600x24 -nolisten tcp -auth "$XAUTHORITY" >"$run/xvfb.log" 2>&1 &
xvfb_pid=$!
trap 'kill "$xvfb_pid" 2>/dev/null || true' EXIT
for _ in {1..50}; do test -S "/tmp/.X11-unix/X${display_number}" && break; sleep 0.1; done
cd "$root"
dotnet "$root/src/Joey.App/bin/Debug/net10.0/Joey.App.dll" "$root/../passion/data.dat" --no-audio --no-music \
    --replay-timing="$replay" --timing-out="$out" "$@" 2>&1 | grep -v "^INFO:\|lab timing" | tail -15
