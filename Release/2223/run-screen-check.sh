#!/bin/bash
set -e
mkdir /tmp/red-stand.lock
trap 'rmdir /tmp/red-stand.lock' EXIT
export PATH=/Users/server/.dotnet:$PATH DOTNET_ROOT=/Users/server/.dotnet GameManaged=/Users/server/Desktop/REPO/REPO_Data/Managed BepInExCore=/Users/server/repomods-luxon/native-client-diagnostic/game/BepInEx/core
cp /tmp/screen-probe-out/ClientView.dll /Users/server/repomods-luxon/native-client-diagnostic/plugin/ClientView.dll
mkdir -p /Users/server/repomods-screen-controls/Server/target/release
cp /tmp/red-screen-target/release/red-native-world /Users/server/repomods-screen-controls/Server/target/release/red-native-world
export RED_SCREEN_PAUSE=5
if [ "$1" = plex ]; then
 export RED_SCREEN_PLEX=plex0000000011 RED_SCREEN_PLEX_ENV=/Users/server/.openclaw/workspace/discord-plex-watch/.env
fi
python3 /Users/server/repomods-luxon/native-server/probe/client_view_test.py --luxon-binary /tmp/screen-luxon --graphics --outdoor-check screen --arrive=0,0.55,-2 --source /Users/server/repomods-screen-controls --world-binary /tmp/red-screen-target/release/red-native-world
