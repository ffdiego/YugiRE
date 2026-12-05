#!/usr/bin/env bash
# Run the original Joey under Proton + Xvfb (no window) and attach a GDB probe.
# Follows RE/docs/research/joey-proton-validation.md with a disposable prefix.
# Usage: RE/scripts/proton_capture.sh <probe.gdb> <seconds> [joey args...]
# Env: YUGIRE_PROTON (Proton "files" dir), YUGIRE_XVFB, YUGIRE_PROBE_OUT, YUGIRE_DISPLAY.
set -euo pipefail
probe="$(realpath "$1")"; seconds="$2"; shift 2
root="$(cd "$(dirname "$0")/../.." && pwd)"
joey_source="$(realpath "$root/../passion")"
proton="${YUGIRE_PROTON:-$HOME/.local/share/Steam/steamapps/common/Proton 9.0 (Beta)/files}"
xvfb="${YUGIRE_XVFB:-$root/scratch/v15-xvfb/local/usr/bin/Xvfb}"
display_number="${YUGIRE_DISPLAY:-91}"
test ! -e "/tmp/.X${display_number}-lock"

printf '%s  %s\n' db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de \
  "$joey_source/joey_pc.exe" | sha256sum --check --quiet

run="$(mktemp -d "$root/scratch/proton-capture.XXXXXX")"
export YUGIRE_RUN_DIR="$run"
export YUGIRE_PROBE_OUT="${YUGIRE_PROBE_OUT:-$run/probe.jsonl}"
export DISPLAY=":$display_number" XAUTHORITY="$run/xauthority" LIBGL_ALWAYS_SOFTWARE=1
export WINEPREFIX="$run/prefix" WINEARCH=win64 WINESERVER="$proton/bin/wineserver"
export WINEDLLPATH="$proton/lib64/wine:$proton/lib/wine"
export WINEDLLOVERRIDES='winemenubuilder.exe=d;mscoree=d;mshtml=d' PATH="$proton/bin:$PATH"
touch "$XAUTHORITY"; chmod 600 "$XAUTHORITY"
xauth -f "$XAUTHORITY" add "$DISPLAY" MIT-MAGIC-COOKIE-1 "$(python3 -c 'import secrets; print(secrets.token_hex(16))')"
LD_LIBRARY_PATH="$(dirname "$(dirname "$xvfb")")/lib64:${LD_LIBRARY_PATH:-}" \
  "$xvfb" "$DISPLAY" -screen 0 800x600x24 -nolisten tcp -auth "$XAUTHORITY" >"$run/xvfb.log" 2>&1 &
xvfb_pid=$!
trap '"$WINESERVER" -k 2>/dev/null || true; kill "$xvfb_pid" 2>/dev/null || true' EXIT
for _ in {1..50}; do test -S "/tmp/.X11-unix/X${display_number}" && break; sleep 0.1; done

wine="$proton/bin/wine"
"$wine" wineboot.exe -u >"$run/wineboot.log" 2>&1
unlink "$WINEPREFIX/dosdevices/z:" 2>/dev/null || true
for dll in libvkd3d-1.dll libvkd3d-shader-1.dll; do
  cp -- "$proton/lib/vkd3d/$dll" "$WINEPREFIX/drive_c/windows/syswow64/"
  cp -- "$proton/lib64/vkd3d/$dll" "$WINEPREFIX/drive_c/windows/system32/"
done
game_dir="$WINEPREFIX/drive_c/joey"; mkdir -p "$game_dir"
cp --reflink=auto -- "$joey_source"/{joey_pc.exe,data.dat,Region.dat,Voice.dat} "$game_dir/"
# Optional: replays for the game's own folder, "C:\Yu-Gi-Oh! Power of Chaos Common" (Replay Mode lists it).
# YUGIRE_REPLAYS="a.ydr b.ydr"; the files stay in the disposable prefix.
if [ -n "${YUGIRE_REPLAYS:-}" ]; then
  common="$WINEPREFIX/drive_c/Yu-Gi-Oh! Power of Chaos Common"; mkdir -p "$common"
  for f in $YUGIRE_REPLAYS; do cp -- "$f" "$common/"; done
fi
"$wine" reg.exe add 'HKCU\Software\KONAMI\Yu-Gi-Oh! Power Of Chaos' /v InstallDirJ /t REG_SZ /d 'C:\joey' /f >>"$run/wineboot.log" 2>&1
(cd "$game_dir" && exec "$wine" joey_pc.exe "$@") >"$run/game.log" 2>&1 &

pid=
for _ in {1..300}; do
  for candidate in $(pgrep -x joey_pc.exe || true); do
    if [ "$(readlink "/proc/$candidate/cwd")" = "$game_dir" ] && grep -q '^00400000-.*joey_pc\.exe' "/proc/$candidate/maps"; then
      pid=$candidate; break 2; fi
  done
  sleep 0.2
done
test -n "$pid" || { echo "game process not found (see $run/game.log)"; exit 1; }
echo "session $run pid $pid; probing for ${seconds}s"
timeout --signal=INT "$seconds" gdb -q -batch -p "$pid" -x "$probe" >"$run/gdb.log" 2>&1 || true
python3 -c 'from PIL import ImageGrab; ImageGrab.grab().convert("RGB").save("'"$run"'/last.png")' 2>/dev/null || true
echo "probe output: $YUGIRE_PROBE_OUT ($(wc -l <"$YUGIRE_PROBE_OUT" 2>/dev/null || echo 0) lines)"
