#!/bin/bash
# gen.sh <take-number> [cue ...] — generate raw/<cue>_t<take>.wav (+ .unityai.json sidecar) with Unity AI
# from cues.json. Skips existing outputs. Logs go to $LOG (default /tmp/fire_audio_gen). ≤4 parallel jobs.
set -u
HERE=$(cd "$(dirname "$0")" && pwd); U=${U:?set U to the Unity AI trial wrapper (u.sh)}; LOG=${LOG:-/tmp/fire_audio_gen}
take=$1; shift; mkdir -p "$HERE/raw" "$LOG"
cues=$(python3 -c "import json,sys;c=json.load(open(sys.argv[1]))['cues'];print(' '.join(sys.argv[2:] or c))" "$HERE/cues.json" "$@")
one() { local cue=$1 out=$HERE/raw/${1}_t$take.wav
  [ -e "$out" ] && { echo "skip $cue t$take"; return; }
  local args=(); while IFS= read -r l; do args+=("$l"); done < <(python3 -c "
import json,sys;d=json.load(open(sys.argv[1]));c=d['cues'][sys.argv[2]]
print('--prompt');print(c['prompt']);print('--param');print('duration=%s'%c['duration'])
print('--param');print('prompt_influence=%s'%c.get('prompt_influence',d['prompt_influence']))
print('--param');print('output_format='+d['output_format'])
if c.get('loop'):print('--param');print('loop=true')" "$HERE/cues.json" "$cue")
  "$U" ai generate --model elevenlabs-sound-effects-v3 "${args[@]}" --out "$out" --format json > "$LOG/$cue-t$take.json" 2>&1
  local rc=$?
  if [ -e "$out.unityai.json" ]; then echo "ok $cue t$take $(python3 -c "import json,sys;print(json.load(open(sys.argv[1])).get('pointsCost'))" "$out.unityai.json")pt"
  else echo "FAIL $cue t$take rc=$rc"; fi; }
n=0; for c in $cues; do one "$c" & n=$((n+1)); [ $((n % 4)) = 0 ] && wait; done; wait
