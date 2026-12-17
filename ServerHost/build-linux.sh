#!/usr/bin/env bash
# Build and install a Starlight Cabaret server on Ubuntu 24.04 x86_64 from this repository (see docs/HOSTING.md).
#   sudo ServerHost/build-linux.sh [--public-ip 203.0.113.10] [--capacity 60] [--room "My Room"] [--no-films]
# Installs to /opt/starlight (user "starlight"), systemd units starlight-{world,adapter,panel[,screen]}.
# Re-running rebuilds and reinstalls the binaries; config.yml, settings.sqlite3, the save (world/) and the panel
# password are kept. It does NOT open the firewall for you: see the guide (UDP 27000-27002, TCP 28090 for films).
set -euo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
OPT=/opt/starlight
PUBLIC_IP=""; CAPACITY=60; FILMS=1; ROOM="Starlight Cabaret"
while [ $# -gt 0 ]; do case "$1" in
  --public-ip) PUBLIC_IP="$2"; shift 2;; --capacity) CAPACITY="$2"; shift 2;; --room) ROOM="$2"; shift 2;; --no-films) FILMS=0; shift;;
  *) echo "unknown option $1"; exit 64;; esac; done
[ "$(id -u)" = 0 ] || { echo "run as root (sudo)"; exit 1; }
. /etc/os-release; [ "${VERSION_ID:-}" = "24.04" ] || echo "WARNING: tested on Ubuntu 24.04 only (this is ${PRETTY_NAME:-unknown})"
[ "$(uname -m)" = x86_64 ] || echo "WARNING: tested on x86_64 only"
if [ -z "$PUBLIC_IP" ]; then PUBLIC_IP=$(curl -4 -s --max-time 5 https://api.ipify.org || true); echo "public IP guessed: ${PUBLIC_IP:-none} (pass --public-ip to set it)"; fi
[ -n "$PUBLIC_IP" ] || { echo "no public IP: pass --public-ip"; exit 1; }

echo "== toolchain"
export DEBIAN_FRONTEND=noninteractive
apt-get update -q >/dev/null
# g++-14: Luxon needs C++23 explicit object parameters (GCC 13 lacks them) and std::expected (clang 18 cannot use
# libstdc++'s). clang: physx-sys (the world's physics) builds its C++ with clang.
apt-get install -yq --no-install-recommends build-essential clang g++-14 cmake ninja-build pkg-config python3 git curl ca-certificates >/dev/null
if [ "$FILMS" = 1 ]; then
  apt-get install -yq --no-install-recommends ffmpeg >/dev/null
  curl -sSfL --max-time 120 https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_linux -o /usr/local/bin/yt-dlp && chmod 755 /usr/local/bin/yt-dlp
fi
if ! command -v cargo >/dev/null && [ ! -x /root/.cargo/bin/cargo ]; then
  curl -sSf --max-time 120 https://sh.rustup.rs | sh -s -- -y -q --profile minimal --default-toolchain 1.100.1
fi
export PATH=/root/.cargo/bin:$PATH
id starlight >/dev/null 2>&1 || useradd --system --create-home --home-dir /var/lib/starlight --shell /usr/sbin/nologin starlight
mkdir -p $OPT/bin $OPT/world $OPT/control $OPT/build $OPT/screen-cache

echo "== world (Rust, ~5 min on 2 vCPU)"
( cd "$REPO/Server" && CARGO_TARGET_DIR=$OPT/build/world cargo build --release --locked )

echo "== adapter (C++, Release, ~2 min; fetches Luxon Server and its dependencies from GitHub/GitLab)"
B=$OPT/build/adapter
grep -q 'CMAKE_CXX_COMPILER:.*g++-14' $B/CMakeCache.txt 2>/dev/null || rm -rf $B
cmake -S "$REPO/ServerHost/adapter" -B $B -G Ninja -DCMAKE_C_COMPILER=gcc-14 -DCMAKE_CXX_COMPILER=g++-14 -DCMAKE_BUILD_TYPE=Release >/dev/null
ninja -C $B red-luxon-native >/dev/null

echo "== install"
systemctl stop starlight-panel starlight-screen starlight-adapter starlight-world 2>/dev/null || true
install -m 755 $OPT/build/world/release/red-native-world $OPT/bin/
install -m 755 $B/red-luxon-native $OPT/bin/
install -m 644 "$REPO/ServerHost/panel/panel.py" $OPT/bin/panel.py
install -m 644 "$REPO/Server/data/cabaret.json" $OPT/cabaret.json
if [ "$FILMS" = 1 ]; then install -m 644 "$REPO/Server/tools/screen/screen_fetcher.py" "$REPO/Server/tools/screen/plex_library.py" $OPT/bin/; fi
# Game server configuration (address, ports, capacity): config.yml. Films have their own, separate files below.
[ -f $OPT/config.yml ] || sed "s/203\.0\.113\.10/$PUBLIC_IP/g" "$REPO/ServerHost/config/server/config.yml.example" > $OPT/config.yml
# The first room (the adapter would otherwise create one called "RED Native Test"): entry open, no password.
[ -f $OPT/control/rooms.json ] || python3 -c 'import json,sys;json.dump([{"room":sys.argv[1],"requested_open":True}],open(sys.argv[2],"w"))' "$ROOM" $OPT/control/rooms.json
if [ "$FILMS" = 1 ] && [ ! -f $OPT/screen.json ]; then sed "s/203\.0\.113\.10/$PUBLIC_IP/g" "$REPO/ServerHost/config/films/screen.json.example" > $OPT/screen.json; fi
# Your own Plex is optional and configured separately: /etc/starlight/plex.env (root, 0600), see ServerHost/config/films/plex.env.example.
mkdir -p /etc/starlight && chmod 700 /etc/starlight
chmod 600 $OPT/config.yml
cp "$REPO"/ServerHost/systemd/starlight-{world,adapter,panel}.service /etc/systemd/system/
[ "$FILMS" = 1 ] && cp "$REPO/ServerHost/systemd/starlight-screen.service" /etc/systemd/system/
chown -R starlight:starlight $OPT/world $OPT/control $OPT/screen-cache $OPT/config.yml
[ -f $OPT/settings.sqlite3 ] && chown starlight:starlight $OPT/settings.sqlite3
chown starlight:starlight $OPT
systemctl daemon-reload

if [ ! -f $OPT/settings.sqlite3 ]; then
  echo "== first start: Luxon creates settings.sqlite3, then the room capacity is set to $CAPACITY"
  systemctl start starlight-world starlight-adapter; sleep 4; systemctl stop starlight-adapter
  python3 "$REPO/ServerHost/tools/luxon_settings.py" $OPT/settings.sqlite3 --capacity "$CAPACITY"
  chown starlight:starlight $OPT/settings.sqlite3; chmod 600 $OPT/settings.sqlite3
fi
UNITS="starlight-world starlight-adapter starlight-panel"; [ "$FILMS" = 1 ] && UNITS="$UNITS starlight-screen"
systemctl enable $UNITS >/dev/null 2>&1
systemctl restart starlight-world; sleep 1; systemctl restart starlight-adapter; sleep 1; systemctl restart $UNITS
for u in $UNITS; do echo "$u $(systemctl is-active $u)"; done
echo "Server address for players: $PUBLIC_IP:27000. Panel: ssh -L 5090:127.0.0.1:5090 <you>@$PUBLIC_IP, then http://127.0.0.1:5090/"
echo "First room: \"$ROOM\", entry open, no password (change both in the panel). Films: YouTube works if your IP is not blocked; your own Plex goes in /etc/starlight/plex.env."
