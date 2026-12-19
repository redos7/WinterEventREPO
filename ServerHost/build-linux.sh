#!/usr/bin/env bash
# Build and install a Starlight Cabaret server on Ubuntu 24.04 x86_64 from this repository (see docs/HOSTING.md).
#   sudo ServerHost/build-linux.sh [--public-ip 203.0.113.10] [--capacity 60] [--room "My Room"] [--no-films]
#        [--domain play.example.org [--email you@example.org]] [--hostname name]... [--public-names yes|no]
#        [--no-web] [--web-only] [--no-firewall]
# Installs to /opt/starlight (user "starlight"), systemd units starlight-{world,adapter,panel[,screen]}, and (unless
# --no-web) the web server: Caddy with the landing page at https://<domain or IP>/, the panel behind a password at /admin/
# (password generated here, printed once) and `starlight-admin` for later changes. Without --domain the site is HTTPS on
# the IP with a self-signed certificate (browsers warn once; the fingerprint is printed to check it).
# Firewall (ufw): SSH, UDP 27000-27002, TCP 28090 (films), TCP 80/443 + UDP 443 (web); existing rules are kept.
# --web-only installs/refreshes only the panel and the web parts (no toolchain, no world/adapter build).
# Re-running rebuilds and reinstalls the binaries; config.yml, settings.sqlite3, the save (world/), the panel
# password, web.json and the web choices (domain, hostnames) are kept.
set -euo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
OPT=/opt/starlight
PUBLIC_IP=""; CAPACITY=60; FILMS=1; ROOM="Starlight Cabaret"
WEB=1; WEB_ONLY=0; FIREWALL=1; PUBLIC_NAMES=""; DOMAIN=""; HOSTNAMES=""; EMAIL=""; NEW_HOSTNAMES=""
# A re-run keeps the earlier web choices unless flags change them.
if [ -f /etc/starlight/web.env ]; then
  DOMAIN=$(sed -n 's/^DOMAIN=//p' /etc/starlight/web.env); HOSTNAMES=$(sed -n 's/^HOSTNAMES=//p' /etc/starlight/web.env)
  EMAIL=$(sed -n 's/^EMAIL=//p' /etc/starlight/web.env)
fi
while [ $# -gt 0 ]; do case "$1" in
  --public-ip) PUBLIC_IP="$2"; shift 2;; --capacity) CAPACITY="$2"; shift 2;; --room) ROOM="$2"; shift 2;; --no-films) FILMS=0; shift;;
  --domain) DOMAIN="$2"; shift 2;; --no-domain) DOMAIN=""; shift;; --email) EMAIL="$2"; shift 2;;
  --hostname) NEW_HOSTNAMES="$NEW_HOSTNAMES $2"; shift 2;;
  --public-names) PUBLIC_NAMES="$2"; shift 2;; --web) WEB=1; shift;; --no-web) WEB=0; shift;;
  --web-only) WEB_ONLY=1; shift;; --no-firewall) FIREWALL=0; shift;;
  *) echo "unknown option $1"; exit 64;; esac; done
[ -n "$NEW_HOSTNAMES" ] && HOSTNAMES=$(echo $NEW_HOSTNAMES)
case "$PUBLIC_NAMES" in ""|yes|no) ;; *) echo "--public-names yes|no"; exit 64;; esac
[ "$WEB_ONLY" = 1 ] && [ "$WEB" = 0 ] && { echo "--web-only and --no-web exclude each other"; exit 64; }
[ "$(id -u)" = 0 ] || { echo "run as root (sudo)"; exit 1; }
. /etc/os-release; [ "${VERSION_ID:-}" = "24.04" ] || echo "WARNING: tested on Ubuntu 24.04 only (this is ${PRETTY_NAME:-unknown})"
[ "$(uname -m)" = x86_64 ] || echo "WARNING: tested on x86_64 only"
if [ -z "$PUBLIC_IP" ]; then PUBLIC_IP=$(curl -4 -s --max-time 5 https://api.ipify.org || true); echo "public IP guessed: ${PUBLIC_IP:-none} (pass --public-ip to set it)"; fi
[ -n "$PUBLIC_IP" ] || { echo "no public IP: pass --public-ip"; exit 1; }

export DEBIAN_FRONTEND=noninteractive
apt-get update -q >/dev/null
if [ "$WEB_ONLY" = 0 ]; then
echo "== toolchain"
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
fi
apt-get install -yq --no-install-recommends python3 curl ca-certificates >/dev/null
id starlight >/dev/null 2>&1 || useradd --system --create-home --home-dir /var/lib/starlight --shell /usr/sbin/nologin starlight
mkdir -p $OPT/bin $OPT/world $OPT/control $OPT/build $OPT/screen-cache

if [ "$WEB_ONLY" = 0 ]; then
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
cp "$REPO"/ServerHost/systemd/starlight-{world,adapter}.service /etc/systemd/system/
if [ "$FILMS" = 1 ]; then cp "$REPO/ServerHost/systemd/starlight-screen.service" /etc/systemd/system/; fi
chown -R starlight:starlight $OPT/world $OPT/control $OPT/screen-cache $OPT/config.yml
if [ -f $OPT/settings.sqlite3 ]; then chown starlight:starlight $OPT/settings.sqlite3; fi
fi   # not --web-only

echo "== panel"
mkdir -p /etc/starlight && chmod 700 /etc/starlight
install -m 644 "$REPO/ServerHost/panel/panel.py" $OPT/bin/panel.py
cp "$REPO/ServerHost/systemd/starlight-panel.service" /etc/systemd/system/
# What the landing shows as the version: the mod's version and this checkout's commit.
python3 - "$REPO" $OPT/version.json <<'EOF'
import json, subprocess, sys
repo, out = sys.argv[1], sys.argv[2]
try:
    mod = json.load(open(repo + "/Mod/manifest.json", encoding="utf-8-sig")).get("version_number")
except (OSError, ValueError):
    mod = None
try:
    world = subprocess.run(["git", "-C", repo, "rev-parse", "--short", "HEAD"], capture_output=True, text=True).stdout.strip() or None
except OSError:
    world = None
json.dump({"mod": mod, "world": world}, open(out, "w"))
EOF
chmod 644 $OPT/version.json
chown starlight:starlight $OPT
systemctl daemon-reload

ADMIN_PASSWORD=""
if [ "$WEB" = 1 ]; then
  echo "== web server (Caddy from its official apt repository)"
  if ! command -v caddy >/dev/null; then
    apt-get install -yq --no-install-recommends debian-keyring debian-archive-keyring apt-transport-https gnupg >/dev/null
    curl -1sSLf --max-time 60 https://dl.cloudsmith.io/public/caddy/stable/gpg.key | gpg --dearmor --yes -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
    curl -1sSLf --max-time 60 https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt > /etc/apt/sources.list.d/caddy-stable.list
    chmod o+r /usr/share/keyrings/caddy-stable-archive-keyring.gpg /etc/apt/sources.list.d/caddy-stable.list
    apt-get update -q >/dev/null
    apt-get install -yq caddy >/dev/null
  fi
  apt-get install -yq --no-install-recommends openssl >/dev/null
  # The landing page: ServerHost/web/ (static files; its tools/ are not published), or a placeholder until it exists.
  SRC="$REPO/ServerHost/web"; [ -f "$SRC/index.html" ] || SRC="$REPO/ServerHost/webserver/placeholder"
  rm -rf $OPT/web.new && mkdir -p $OPT/web.new
  tar -C "$SRC" --exclude=./tools --exclude='*/.*' --exclude='*.md' -cf - . | tar -C $OPT/web.new -xf -
  chown -R root:root $OPT/web.new && chmod -R u=rwX,go=rX $OPT/web.new
  rm -rf $OPT/web.old; if [ -d $OPT/web ]; then mv $OPT/web $OPT/web.old; fi; mv $OPT/web.new $OPT/web; rm -rf $OPT/web.old
  install -d -m 755 $OPT/share
  install -m 644 "$REPO/ServerHost/webserver/Caddyfile.template" $OPT/share/Caddyfile.template
  install -m 755 "$REPO/ServerHost/webserver/starlight-admin" /usr/local/sbin/starlight-admin
  # /etc/starlight: traversable (the panel reads web.json), every secret in it stays 0600 root.
  chmod 711 /etc/starlight
  if [ -n "$DOMAIN" ]; then
    resolved=$(getent ahostsv4 "$DOMAIN" | awk '{print $1}' | sort -u | tr '\n' ' ' || true)
    case " $resolved " in *" $PUBLIC_IP "*) ;; *) echo "WARNING: $DOMAIN resolves to '${resolved:-nothing}', not $PUBLIC_IP: the certificate cannot be issued until DNS points here.";; esac
  fi
  ( umask 077; printf 'DOMAIN=%s\nADDRESS=%s\nHOSTNAMES=%s\nEMAIL=%s\n' "$DOMAIN" "$PUBLIC_IP" "$HOSTNAMES" "$EMAIL" > /etc/starlight/web.env )
  # Landing settings (operator-editable, no secrets): created once; address follows the install, public_names the flag.
  python3 - /etc/starlight/web.json "$ROOM" "${DOMAIN:-$PUBLIC_IP}" "$PUBLIC_NAMES" <<'EOF'
import json, os, sys
path, room, address, names = sys.argv[1:5]
try:
    data = json.load(open(path, encoding="utf-8"))
except FileNotFoundError:
    data = {"display_name": room, "description_ru": "", "description_en": "", "public_names": True, "public_photos": True, "discord": "", "site": ""}
except (OSError, ValueError) as error:
    sys.exit(f"Cannot read {path}. Preserving existing privacy settings. {error}")
data.setdefault("port", 27000)
data["address"] = address
if names:
    data["public_names"] = names == "yes"
tmp = path + ".tmp"
with open(tmp, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)
    f.write("\n")
os.chmod(tmp, 0o644)
os.replace(tmp, path)
EOF
  starlight-admin apply --no-reload >/dev/null
  if [ ! -f $OPT/panel-password.json ]; then
    ADMIN_PASSWORD=$(starlight-admin reset-password --no-restart | sed -n 's/^    \([0-9a-z-]\{23\}\)$/\1/p')
  fi
  systemctl enable caddy >/dev/null 2>&1; systemctl restart caddy
else
  # --no-web: the panel goes back to loopback-only at / (SSH tunnel); our Caddy site is switched off.
  rm -f /etc/starlight/panel.env
  if [ -f /etc/caddy/Caddyfile ] && grep -q 'GENERATED by `starlight-admin apply`' /etc/caddy/Caddyfile; then
    systemctl disable --now caddy >/dev/null 2>&1 || true
  fi
fi

if [ "$FIREWALL" = 1 ]; then
  echo "== firewall (ufw; existing rules kept)"
  apt-get install -yq --no-install-recommends ufw >/dev/null
  # Never lock out the SSH session that runs this: 22 plus whatever port sshd really listens on.
  for p in 22 $(sshd -T 2>/dev/null | awk '$1=="port"{print $2}'); do ufw allow "$p/tcp" >/dev/null; done
  ufw allow 27000:27002/udp >/dev/null
  if [ "$FILMS" = 1 ]; then ufw allow 28090/tcp >/dev/null; fi
  if [ "$WEB" = 1 ]; then ufw allow 80/tcp >/dev/null; ufw allow 443/tcp >/dev/null; ufw allow 443/udp >/dev/null; fi
  # Panel 5090, Luxon monitor 5088 and Caddy's admin API 2019 listen on 127.0.0.1 only and stay closed here too.
  ufw --force enable >/dev/null
fi

if [ "$WEB_ONLY" = 0 ] && [ ! -f $OPT/settings.sqlite3 ]; then
  echo "== first start: Luxon creates settings.sqlite3, then the room capacity is set to $CAPACITY"
  systemctl start starlight-world starlight-adapter; sleep 4; systemctl stop starlight-adapter
  python3 "$REPO/ServerHost/tools/luxon_settings.py" $OPT/settings.sqlite3 --capacity "$CAPACITY"
  chown starlight:starlight $OPT/settings.sqlite3; chmod 600 $OPT/settings.sqlite3
fi
if [ "$WEB_ONLY" = 1 ]; then
  UNITS="starlight-panel"
else
  UNITS="starlight-world starlight-adapter starlight-panel"; if [ "$FILMS" = 1 ]; then UNITS="$UNITS starlight-screen"; fi
fi
systemctl enable $UNITS >/dev/null 2>&1
if [ "$WEB_ONLY" = 0 ]; then systemctl restart starlight-world; sleep 1; systemctl restart starlight-adapter; sleep 1; fi
systemctl restart $UNITS
ACTIVE="$UNITS"; if [ "$WEB" = 1 ]; then ACTIVE="$ACTIVE caddy"; fi
for u in $ACTIVE; do echo "$u $(systemctl is-active $u)"; done
echo
echo "Server address for players: ${DOMAIN:-$PUBLIC_IP}:27000"
if [ "$WEB_ONLY" = 0 ]; then
  echo "First room: \"$ROOM\", entry open, no password (change both in the panel). Films: YouTube works if your IP is not blocked; your own Plex goes in /etc/starlight/plex.env."
fi
if [ "$WEB" = 1 ]; then
  starlight-admin show-url
  if [ -n "$ADMIN_PASSWORD" ]; then
    echo
    echo "  ADMIN PASSWORD (shown once):   $ADMIN_PASSWORD"
    echo "  Also in /etc/starlight/admin-password.txt (root only) - store it in a password manager, then delete that file."
    echo "  New one any time: sudo starlight-admin reset-password"
  else
    echo "Admin password: unchanged (kept from before). New one: sudo starlight-admin reset-password"
  fi
else
  echo "Panel: ssh -L 5090:127.0.0.1:5090 <you>@$PUBLIC_IP, then http://127.0.0.1:5090/"
fi
