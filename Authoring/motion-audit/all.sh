#!/bin/bash
# The short set: all.sh <Audit.dll> <audit_bridge>. Exits with the number of failed runs.
map="$(cd "$(dirname "$0")/../.." && pwd)/Server/data/cabaret.json"; failed=0
run(){ dotnet "$1" "$2" "$map" "${@:3}" | grep -v '^train'; [ "${PIPESTATUS[0]}" = 0 ] || failed=$((failed+1)); }
for rtt in 0 80 150; do
  run "$1" "$2" --course flat --rtt $rtt --loss 1 --limit 8 --observer-limit 4
  for heading in 0 90 180 270; do run "$1" "$2" --edge $heading --rtt $rtt --limit 3; done
  for course in ramp-up ramp-down roof-down ramp-walk-up ramp-walk-down bank roof-stairs-up roof-stairs-down; do
    run "$1" "$2" --course $course --rtt $rtt --limit 15 --observer-limit 4.5; done
done
echo "$failed failed"; exit $failed
