#!/bin/bash
# name|duration|prompt  (Unity AI, ElevenLabs Sound Effects V3; sidecars *.unityai.json written by the CLI)
U=/Users/server/unity-ai-trial/u.sh
while IFS='|' read -r n d p; do
  [ -z "$n" ] && continue
  [ -f "$n.wav" ] && continue
  $U ai generate --model elevenlabs-sound-effects-v3 --prompt "$p" --out "$n.wav" --param duration=$d --param output_format=wav_mono --yes > "$n.log" 2>&1
  echo "$n exit $? $(ls -la $n.wav 2>/dev/null | awk '{print $5}')"
done <<'LIST'
sleigh_bells|2.5|A horse-drawn sleigh standing still in snow: the horse shakes its harness so a string of small brass sleigh bells jingles, one soft horse snort. Outdoor winter night, quiet, no voices, no music, no wind howl.
coin_reward|1.2|A single bright gold coin reward: one clear metallic coin clink followed by a short sparkling chime. Dry close recording, no voices, no music.
cord_pull|0.8|A rope cord pulled hard through a brass ring: a short creak of rope and a wooden handle knock. Dry close recording, no echo, no voices, no music.
mail_grab|0.9|A heavy canvas mail sack yanked off an iron hook: a metallic hook clank and a soft thump of canvas into arms. Dry close recording, no voices, no music.
fox_bark|1.0|A red fox gives one short high yip in a snowy forest at night, distant. Outdoor, quiet, no voices, no music.
LIST
