set -eu
test ! -f run/stop
test ! -e run/A.log
ps -p $$ -o pid= >/dev/null
python3 -B -u serve.py run >run/serve.log 2>&1 &
srv=$!
for n in {1..200}; do if grep -q 'live' run/serve.log; then break; fi; if ! kill -0 "$srv" 2>/dev/null; then cat run/serve.log; exit 1;fi; sleep .2; done
cat run/serve.log
if ! grep -q 'live' run/serve.log; then touch run/stop; wait $srv; exit 2; fi
rc=0
python3 -B -u players.py run >run/players.log 2>&1 || rc=$?
cat run/players.log
touch run/stop
wait $srv
exit $rc
