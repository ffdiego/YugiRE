#!/usr/bin/env bash
# Local regression over the original's replays (.ydr are private and not versioned).
# Usage: RE/scripts/replay_regression.sh [replay-dir=scratch/replays] [data.dat=../passion/data.dat]
# Compares each replay with RE/scripts/ydr_baseline.txt; replays missing from the directory are skipped.
# A replay that regresses (not Match, or stops before its baseline record) fails the run.
set -u
cd "$(dirname "$0")/../.."
dir="${1:-scratch/replays}"; dat="${2:-../passion/data.dat}"
dotnet build src/Joey.Lab -c Release -v q 2>&1 | grep -E " error " && exit 2
fail=0
while read -r name status records; do
    [[ -z "$name" || "$name" == \#* ]] && continue
    f="$dir/$name.ydr"; [[ -f "$f" ]] || { echo "SKIP $name (no file)"; continue; }
    out=$(dotnet run --no-build --project src/Joey.Lab -c Release -- ydr-replay "$f" --dat "$dat" 2>&1 | tail -1)
    got=$(sed -E 's/^([A-Za-z]+): records ([0-9]+)\/.*/\1 \2/' <<<"$out")
    gs=${got%% *}; gr=${got##* }
    if [[ "$status" == Match && "$gs" == Match ]] || [[ "$status" == Inconclusive && "$gs" == Match ]] \
       || [[ "$status" == Inconclusive && "$gs" == Inconclusive && "$gr" -ge "$records" ]]; then
        echo "PASS $name: $gs $gr/$records"
    else echo "FAIL $name: expected $status $records, got: $out"; fail=1; fi
done < RE/scripts/ydr_baseline.txt
exit $fail
