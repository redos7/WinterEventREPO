set -eu
src=$1;pack=$2;clean=$3;adapter=$4;shift 4
for key in "$@"; do
 python3 -B driver/stage.py --suite "$key" --work "$PWD/$key" --checkout "$src" --package "$pack" --adapter "$adapter" --game "$clean" >"stage-$key.log" 2>&1 || { tail -10 "stage-$key.log"|cut -c1-179;exit 1; }
 cp start.sh "$key/"
 python3 -B identity.py "$src" "$pack" "$key"
 date
done
