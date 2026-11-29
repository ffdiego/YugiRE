#!/usr/bin/env bash
# Local regression smoke: CPU vs CPU Alpha duels without a window.
# Requires the local DAT (../passion/data.dat); not run in CI.
# Usage: scripts/alpha_smoke.sh [first_seed] [last_seed]
set -uo pipefail
first=${1:-1}; last=${2:-60}
root=$(cd "$(dirname "$0")/.." && pwd)
dotnet build "$root/src/Joey.App" -nologo -v q >/dev/null || { echo "build failed"; exit 2; }
app="$root/src/Joey.App/bin/Debug/net10.0/Joey.App.dll"
out=$(mktemp -d)
failed=0; attacks=0
for seed in $(seq "$first" "$last"); do
    YUGIRE_ALPHA_SEED=$seed timeout 120 dotnet "$app" --alpha-headless > "$out/$seed.txt" 2>&1
    status=$?
    attacks=$((attacks + $(grep -c 'attack admitted' "$out/$seed.txt")))
    if [ $status -ne 0 ]; then
        failed=$((failed + 1))
        echo "seed $seed: exit $status: $(grep -m1 -A1 'Unhandled' "$out/$seed.txt" | tr '\n' ' ' | cut -c1-200)"
        echo "  last step: $(grep '^Turn' "$out/$seed.txt" | tail -1)"
    fi
done
total=$((last - first + 1))
echo "alpha smoke: $((total - failed))/$total duels finished, $attacks attacks admitted (logs: $out)"
[ $failed -eq 0 ]
