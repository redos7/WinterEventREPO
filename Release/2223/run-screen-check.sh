#!/bin/bash
set -e
mkdir /tmp/red-stand.lock
trap 'rmdir /tmp/red-stand.lock' EXIT
export PATH=/home/builder/.dotnet:$PATH DOTNET_ROOT=/home/builder/.dotnet GameManaged=/home/builder/Desktop/REPO/REPO_Data/Managed BepInExCore=/home/builder/repomods-luxon/native-client-diagnostic/game/BepInEx/core
cp /tmp/screen-probe-out/ClientView.dll /home/builder/repomods-luxon/native-client-diagnostic/plugin/ClientView.dll
mkdir -p /home/builder/repomods-screen-controls/Server/target/release
cp /tmp/red-screen-target/release/red-native-world /home/builder/repomods-screen-controls/Server/target/release/red-native-world
export RED_SCREEN_PAUSE=5
if [ "$1" = plex ]; then
 export RED_SCREEN_PLEX=plex0000000011 RED_SCREEN_PLEX_ENV=/home/builder/.openclaw/workspace/discord-plex-watch/.env
fi
python3 /home/builder/repomods-luxon/native-server/probe/client_view_test.py --luxon-binary /tmp/screen-luxon --graphics --outdoor-check screen --arrive=0,0.55,-2 --source /home/builder/repomods-screen-controls --world-binary /tmp/red-screen-target/release/red-native-world
