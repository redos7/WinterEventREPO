set -eu
export RED_CURLING_TRACE=1
for group in r3 r2 r1; do
 for n in {1..300};do if test -f "$group/builds.json"; then break; fi;sleep 1; done
 test -s "$group/builds.json"
 (cd "$group"; bash start.sh) >"$group/start.log" 2>&1 &
 echo "$group" "$!"
 case "$group" in
 r3) a=$!;sleep 25;;
 r2) b=$!;sleep 25;;
 r1) c=$!;;
 esac
done
rc=0
for pid in "$a" "$b" "$c";do wait "$pid" || rc=1;done
exit "$rc"
