# Hosting a Starlight Cabaret server

> Русская краткая версия: [HOSTING.ru.md](HOSTING.ru.md).

Starlight Cabaret is a R.E.P.O. mod whose evenings run on a **dedicated server**: the server owns the world (physics,
quests, the stage, the bar), players only send input and draw what the server says. This guide is for people who want
to run their own server for their friends or community.

**The setup this guide describes: one machine with a public IP address** running the world, the adapter, the panel
and (optionally) the film fetcher, with three UDP ports open. Nothing else is needed: no relay, no tunnel, no second
server. (Hosting at home behind a router is covered briefly in Appendix A.)

**Status of this guide (16 Dec 2026), honestly:**
- The Linux path (Ubuntu 24.04 x86_64, 2 dedicated vCPU / 8 GB) was built, run and load-tested with 60 bots on a rented
  server on 16 Dec 2026, by the production deployment script. `ServerHost/build-linux.sh` repeats those steps but **has not
  been run end to end on a clean machine yet**. If a step fails, the troubleshooting section lists every failure seen
  this week.
- `ServerHost/adapter` was built from scratch (fresh download of Luxon Server, patches applied) on macOS and passed the
  adapter test suite, and on Linux by `build-linux.sh` in the full install below (19 Dec 2026).
- `ServerHost/adapter` holds the same adapter sources the production server runs (room passwords, and the queue policy
  described in section 2), built as a Release binary.
- The web server (section 7a: landing page, `/admin/` login, Caddy, self-signed HTTPS on the IP, ufw) is tested in an
  Ubuntu 24.04 container with a fake world (`ServerHost/webserver/tests/docker-web-test.sh`). On 19 Dec 2026 the whole
  procedure of this guide ran on a fresh rented Ubuntu 24.04 x86_64 server (2 dedicated vCPU, 8 GB):
  `sudo ServerHost/build-linux.sh --public-ip <IP> --room "Test"` from a copy of the repository built the world and the
  adapter (under 30 min including the toolchain) and started everything; from outside, the landing showed live status, a game
  client that joined appeared in its player list within ~3 s, the `/admin/` login, lockout, `reset-password` and
  `regen-cert` worked, and only 22, 80, 443, 27000-27002/udp and 28090 were reachable. A real certificate for a domain
  is still to be tried.
- The server supports **only the latest published mod release**. Keep server and mod in step (see "Updating").
- **Placeholder:** section 9 describes the mod's server settings as in the 2.29 release candidate; 2.29 is not released
  yet. The published 2.28 mod already reads `Host`, `Port` and `Room` from the same `[Native server]` section.
- Licence: the repository is MIT ([LICENSE](../LICENSE)); third-party parts keep their own licences
  ([THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)).

---

## 1. The pieces

```
 players' game (R.E.P.O. + Starlight Cabaret)
        │  UDP 27000 name server · 27001 master (room list) · 27002 game (room, voice)
        ▼
 red-luxon-native  — the adapter: speaks Photon's protocol (Luxon Server inside), room entry, room passwords, voice zones
        │  private Unix socket  world/bridge.sock
        ▼
 red-native-world  — the world: Rust + PhysX, 50 ticks a second, the save (world/worlds.json)

 panel.py          — web control panel (rooms, entry, passwords, roles, kick), talks to the adapter through files in control/
 screen_fetcher.py — optional: turns YouTube / VK Video / your own Plex films into video segments for the stage screen (TCP 28090)
```

| Piece | Language | Source | Runs as |
|---|---|---|---|
| world `red-native-world` | Rust | `Server/` | `starlight-world.service` |
| adapter `red-luxon-native` | C++23 | `ServerHost/adapter/` + Luxon Server (fetched) | `starlight-adapter.service` |
| panel `panel.py` | Python 3 (stdlib only) | `ServerHost/panel/` | `starlight-panel.service` |
| film fetcher (optional) | Python 3 + ffmpeg + yt-dlp | `Server/tools/screen/` | `starlight-screen.service` |

## 2. Requirements (measured 16 Dec 2026)

| | 60 players | Notes |
|---|---|---|
| CPU | 2 **dedicated** vCPU (cloud VPS) | at 60 bots: world 16-22 % of a core, adapter 28-42 % of a core, 50.0 ticks/s, step p99 < 3 ms |
| RAM | 8 GB | the world and adapter use far less; films and builds use the rest |
| Disk | 20 GB free | build trees ~3 GB; film cache up to `cache_gb` (20 GB in the example) |
| Upload | ~1 Mbit/s **per player** (0.8-1.3) | 60 players: 50-80 Mbit/s out of the server; download per player is ~0.1 Mbit/s |
| Films (optional) | +1 core while encoding | 4K/HDR is re-encoded in software: prefer 1080p SDR sources on 2 vCPU |

Reserve upload capacity for voice and transport overhead in addition to gameplay.
Film delivery shares that link when the fetcher serves viewers directly. Set
`serve_mbps` in `/opt/starlight/screen.json` to the available film budget in decimal
Mbit/s, or pass `--serve-mbps` to the fetcher. The default of 0 leaves delivery
unlimited. The budget covers HTTP response bodies across all viewers, including
posters. If it falls below the combined playback rate, viewers can run out of
buffer. In that case reduce encoding bitrate or serve the files on a separate link.

- **The adapter MUST be a Release (optimised) build.** An unoptimised adapter ran one core at 94-98 % at 60 players and
  players got 14-22 world updates a second instead of 50 (movement looked jerky). `ServerHost/adapter/CMakeLists.txt`
  defaults to Release; never pass `-DCMAKE_BUILD_TYPE=Debug` for a real server.
- Shared-core cloud plans (burstable vCPU) were not tested; expect stutter at high player counts.
- **Give the world and the adapter the CPU.** When either is held up (a busy machine, a slow disk), the adapter does not
  drop anybody: while its queue to the world is behind it keeps only each player's newest movement input and drops the
  older unsent ones (like lost packets; log line `NATIVE wire shed stale_inputs=…`); other requests stay in order. On
  the test stand with 60 bots the adapter frozen for 1, 3 and 6 s and the world frozen for 0.3 and 0.6 s cost a hitch,
  no disconnects. The hard limit: if the world sends nothing for 3 s while the adapter runs (`reply_timeout`), every
  player is disconnected and the room comes back when the world answers again.

Supported platforms:
- **Linux x86_64, Ubuntu 24.04** (the tested one). Toolchain: `g++-14` for the adapter (GCC 13 lacks C++23 explicit
  object parameters; clang 18 cannot use libstdc++'s `std::expected`), `clang`/`clang++` for physx-sys (the world's
  physics), CMake ≥ 3.24, Ninja, Rust 1.100.1 (rustup), Python ≥ 3.9. Needs glibc ≥ 2.36 (Ubuntu 24.04 has 2.39).
- **macOS (Apple silicon)**: the production server runs there (Homebrew LLVM 22 for the adapter, the system linker tools).
  Fine for development; this guide's install script is Linux-only.
- Other distributions: build from source on the machine itself (binaries built on Ubuntu 24.04 need its glibc).
- Two of the world's ~475 tests (curling "Hard" time window, snowman seed 17) fail on x86_64 because PhysX trajectories
  differ slightly from Apple silicon. They are bot-scripted quest balance checks, not a broken build.

## 3. Getting the sources

```sh
git clone https://github.com/redos7/WinterEventREPO.git
cd WinterEventREPO
git checkout <the tag/commit of the latest published mod release>   # see "Updating"
```

Everything a server needs is in this repository (`Server/`, `ServerHost/`) or downloaded by the build from public
repositories (Luxon Server and its dependencies, Rust crates, rustup, yt-dlp). Licences: `THIRD_PARTY_NOTICES.md`.
The game itself is **not** needed on the server.

## 4. Build and install (Ubuntu 24.04)

### The short way

```sh
sudo ServerHost/build-linux.sh --public-ip 203.0.113.10 --capacity 60 --room "My Winter Room"   # --no-films: no film fetcher
# with a domain that points at the server (real HTTPS certificate):  ... --domain play.example.org
```

It installs the toolchain, builds the world (~5 min on 2 vCPU) and the adapter (~2 min, Release), installs everything
to `/opt/starlight` (user `starlight`), creates `config.yml` with your address, lets Luxon create `settings.sqlite3`,
sets the capacity, and starts the systemd units. It also installs the **web server** (section 7a): a public landing page
at `https://<your domain or IP>/` and the panel behind a password at `/admin/`; the admin password is generated and
printed **once** at the end. And it sets up the firewall (ufw, section 5). Re-running it rebuilds and keeps your
config, save, passwords and web settings.

| Flag | Default | What |
|---|---|---|
| `--public-ip <ip>` | guessed | the address players and browsers use |
| `--domain <name>` | none | real HTTPS (Let's Encrypt, automatic) for that name; without it: HTTPS on the IP, self-signed |
| `--email <addr>` | none | ACME account e-mail for the domain certificate (optional) |
| `--hostname <name>` | none | extra name in the self-signed certificate (repeatable) |
| `--public-names yes\|no` | yes | player names on the landing page, or only the count |
| `--no-web` | web on | no web server: panel on loopback only (SSH tunnel), as before |
| `--web-only` | | install/refresh only the panel and the web parts (no toolchain, no world/adapter build) |
| `--no-firewall` | firewall on | leave ufw alone |

### The same by hand

```sh
sudo apt-get install -y --no-install-recommends build-essential clang g++-14 cmake ninja-build pkg-config python3 git curl ca-certificates
curl -sSf https://sh.rustup.rs | sh -s -- -y --profile minimal --default-toolchain 1.100.1 && . ~/.cargo/env

# world
(cd Server && CARGO_TARGET_DIR=$PWD/../build/world cargo build --release --locked)
# optional, ~8 min: (cd Server && cargo test --release --locked --no-fail-fast)   # 2 known x86_64 failures, see above

# adapter (Release)
cmake -S ServerHost/adapter -B build/adapter -G Ninja -DCMAKE_C_COMPILER=gcc-14 -DCMAKE_CXX_COMPILER=g++-14 -DCMAKE_BUILD_TYPE=Release
ninja -C build/adapter red-luxon-native

sudo useradd --system --create-home --home-dir /var/lib/starlight --shell /usr/sbin/nologin starlight
sudo mkdir -p /opt/starlight/{bin,world,control,screen-cache}
sudo install -m 755 build/world/release/red-native-world build/adapter/red-luxon-native /opt/starlight/bin/
sudo install -m 644 ServerHost/panel/panel.py /opt/starlight/bin/
sudo install -m 644 Server/data/cabaret.json /opt/starlight/cabaret.json
sudo sed 's/203\.0\.113\.10/YOUR.PUBLIC.IP/g' ServerHost/config/server/config.yml.example | sudo tee /opt/starlight/config.yml >/dev/null
echo '[{"room": "Starlight Cabaret", "requested_open": true}]' | sudo tee /opt/starlight/control/rooms.json >/dev/null   # first room
sudo cp ServerHost/systemd/starlight-{world,adapter,panel}.service /etc/systemd/system/
sudo chown -R starlight:starlight /opt/starlight && sudo systemctl daemon-reload
sudo systemctl start starlight-world starlight-adapter && sleep 4 && sudo systemctl stop starlight-adapter   # creates settings.sqlite3
sudo -u starlight python3 ServerHost/tools/luxon_settings.py /opt/starlight/settings.sqlite3 --capacity 60
sudo systemctl enable --now starlight-world starlight-adapter starlight-panel
```

The world reads three files of the mod at build time (`Mod/Grounds/StallCat.json`, `Mod/Grounds/terrain.json`,
`Mod/Places/places.json`): build from a full clone, not from `Server/` alone.

### macOS

Build the world with `cargo build --release` in `Server/`. For the adapter use Homebrew LLVM (`brew install llvm ninja
cmake`) and the system archiver (LLVM's `ranlib` breaks Mbed TLS's archive on macOS):

```sh
cmake -S ServerHost/adapter -B build/adapter -G Ninja -DCMAKE_BUILD_TYPE=Release \
  -DCMAKE_C_COMPILER=$(brew --prefix llvm)/bin/clang -DCMAKE_CXX_COMPILER=$(brew --prefix llvm)/bin/clang++ \
  -DCMAKE_AR=/usr/bin/ar -DCMAKE_RANLIB=/usr/bin/ranlib "-DCMAKE_EXE_LINKER_FLAGS=-Wl,-rpath,$(brew --prefix llvm)/lib/c++"
ninja -C build/adapter red-luxon-native
```

Run the three programs from one folder as the units do (`red-native-world world cabaret.json`, then
`red-luxon-native world/bridge.sock` with `config.yml` in the working directory, then `python3 panel.py --host 127.0.0.1`).

## 5. Game server configuration

The game server's own settings — the address it advertises, ports, capacity, the first room, the panel — are
separate from the (optional) film source, which has its own files (section 12).

| Setting | Where |
|---|---|
| public address + ports | `/opt/starlight/config.yml` (`external_address`, `port`) |
| room capacity | `config.yml` `MaxGamePeers` + `settings.sqlite3` (`tools/luxon_settings.py --capacity`) |
| first room name | `build-linux.sh --room`, i.e. `/opt/starlight/control/rooms.json` before the first start; later rooms: the panel |
| panel bind / panel password | `starlight-panel.service` `ExecStart` (`--host`, `--port`) / `panel.py set-password` |

### Ports

| Port | Proto | What | Open to the internet? |
|---|---|---|---|
| 27000 | UDP | NameServer: first contact (the port players configure) | yes |
| 27001 | UDP | MasterServer: room list | yes |
| 27002 | UDP | GameServer: the room, game traffic and voice | yes |
| 28090 | TCP | film segments for the stage screen (only with the film fetcher) | yes, if you show films |
| 80, 443 | TCP (+443 UDP) | web server: landing page, `/admin/` (section 7a); 80 only redirects to HTTPS | yes, with the web server |
| 5090 | TCP | control panel | **no** — loopback only; reached through the web server at `/admin/` or SSH port forwarding |
| 5088 | TCP | Luxon's monitor page | no (loopback, or `enabled: false`) |
| 2019 | TCP | Caddy's admin API | no (loopback) |

`build-linux.sh` adds these ufw rules and enables ufw (existing rules are kept; SSH: 22 and the port `sshd` really
listens on); `--no-firewall` skips it. By hand:

```sh
sudo ufw allow 22/tcp && sudo ufw allow 27000:27002/udp && sudo ufw allow 28090/tcp \
  && sudo ufw allow 80/tcp && sudo ufw allow 443/tcp && sudo ufw allow 443/udp && sudo ufw enable
```

### `/opt/starlight/config.yml`

- `external_address` (three times): the address and port **players** use. The adapter hands these out; a wrong address
  is the classic "I see the room but cannot get in".
- `MaxGamePeers: 61` / `luxon_settings.py --capacity 60`: room capacity (60 tested).
- `Regions: [europe]`: leave it; the mod asks for "europe" whatever your real region is.
- Restart the adapter after changes: `sudo systemctl restart starlight-adapter`.

Logs: `journalctl -u starlight-adapter -f` (joins, refusals: `NATIVE … join actor=… in/refused`, `password …`),
`journalctl -u starlight-world -f`.

## 6. Rooms

A new server starts with one room (named by `--room`, default "Starlight Cabaret"; without a `rooms.json` the adapter
itself would call it "RED Native Test"), entry open, no password. In the panel you can create more rooms (they start
closed), **Open entry**, set a password, or delete rooms. Rooms and their worlds persist
across restarts. "Close entry" keeps the players who are inside. "Start the world over" wipes that room's evening,
results and items and disconnects its players; "Delete room" also deletes its save.

## 7. The control panel

`panel.py` is one Python file without dependencies. It shows server health (world/adapter running, measured tick rate,
players/capacity, uptime, last save, versions), the rooms, and per room: entry, room password, players with role, team
and where they are (role changes and kicks), the evening and the stage. Russian by default, English with the switch.
Every action is a POST with a CSRF token and asks before anything destructive.

**Default: no panel password, LAN/loopback only.** Without a panel password the panel refuses to bind to a public or
wildcard address, answers only loopback and its own private /24, and checks the Host header. On a rented server bind it
to 127.0.0.1 (the unit does) and reach it with SSH port forwarding (ordinary admin access, nothing to install):

```sh
ssh -L 5090:127.0.0.1:5090 you@your-server      # then open http://127.0.0.1:5090/ on your computer
```

**Panel password** (needed for a reverse proxy, a phone, or a non-private bind):

```sh
sudo -u starlight python3 /opt/starlight/bin/panel.py set-password     # asks twice; stores a salted PBKDF2 hash, 0600
sudo systemctl restart starlight-panel
```

Then the panel shows a login page; sessions are HttpOnly, SameSite=Strict cookies (12 h); 5 wrong passwords from one
address lock that address for 15 minutes, 30 from anywhere lock all logins for 15 minutes. `panel.py clear-password`
removes it.

**From the internet: use the web server (section 7a)** — `build-linux.sh` already puts the panel behind Caddy at
`https://<your server>/admin/` with a generated password. The rest of this section is for running your own proxy instead.

**Your own reverse proxy with TLS** (instead of the bundled Caddy, `--no-web`). Keep the panel on 127.0.0.1 and let nginx terminate TLS:

```nginx
server {
    listen 443 ssl; server_name panel.example.org;
    ssl_certificate /etc/letsencrypt/live/panel.example.org/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/panel.example.org/privkey.pem;
    location / { proxy_pass http://127.0.0.1:5090; proxy_set_header Host $host;
                 proxy_set_header X-Forwarded-For $remote_addr; }
}
```

and start the panel with `--public-origin https://panel.example.org --secure-cookie --trust-proxy` (edit
`ExecStart` in `starlight-panel.service`). A panel password is required for this; never expose the panel without one.

## 7a. Web: landing page and admin login

`build-linux.sh` (unless `--no-web`) installs **Caddy** from its official apt repository and serves, on ports 80/443:

| Path | What |
|---|---|
| `/` | the public **landing page** (static files from `ServerHost/web/`, installed to `/opt/starlight/web/`): the mod, how to join this server, live status |
| `/api/public/status` | read-only JSON for the landing (below) |
| `/api/public/photos` | the guest album, with nicknames over each guest’s head when enabled |
| `/api/public/photos/<id>.jpg` | a single published portrait |
| `/api/public/info` | the operator's texts from `/etc/starlight/web.json` |
| `/admin/` | the **control panel** (section 7) behind its password login; its API is `/admin/api/…` |

The panel itself still listens only on 127.0.0.1:5090 and serves both the panel (under the `/admin` prefix) and the
public API (one process: it already reads the world state; no second service to keep running). Caddy adds the security
headers (CSP, nosniff, referrer policy, no framing; HSTS only with a domain), zstd/gzip, no directory listings, and an
access log at `/var/log/caddy/starlight-access.log` (rolled at 10 MB, 10 files, 30 days).

**HTTPS, always.**
- **With `--domain play.example.org`** (an A record pointing at the server, ports 80/443 open): Caddy gets and renews a
  free Let's Encrypt certificate by itself. Browsers show no warning. This is the recommended setup; a free real
  certificate needs a domain (any cheap or free domain/subdomain works).
- **Without a domain**: HTTPS on the IP with a **self-signed certificate** made by the installer (P-256, valid 825
  days, for the IP and every `--hostname`; key in `/etc/starlight/tls/`, readable by root and Caddy only). Port 80
  redirects to HTTPS. Browsers warn **once** ("not private"/"potential risk"): compare the SHA-256 fingerprint the
  installer printed (`sudo starlight-admin show-url` shows it again) with the one in the browser's certificate details,
  then continue. No HSTS here, so a later certificate change never locks browsers out. `sudo starlight-admin
  regen-cert` makes a new certificate (the fingerprint changes; browsers warn once more).

**The admin password** is generated by the installer: 4 groups of 5 characters from a 32-symbol alphabet without
`i l o u` (e.g. `k7m2q-x9vbn-3hd8w-pt4ac`, exactly 100 bits), shown once at the end of the install and written to
`/etc/starlight/admin-password.txt` (root, 0600) — put it in your password manager and **delete that file**. The panel
keeps only a salted PBKDF2-SHA256 record (`/opt/starlight/panel-password.json`, the same format as `panel.py
set-password`). Case, spaces and dashes do not matter when typing it. Login: 5 wrong tries from one address lock it for
15 minutes (30 from anywhere lock all logins), session cookie `HttpOnly; Secure; SameSite=Strict; Path=/admin/` for 12 h,
every action CSRF-protected. The panel takes the client address from Caddy's `X-Forwarded-For` only when the connection
comes from 127.0.0.1, and accepts only the configured site names in `Host`/`Origin`.

**`starlight-admin`** (in `/usr/local/sbin`, run with sudo):

```sh
sudo starlight-admin show-url               # landing and admin URLs (+ certificate fingerprint without a domain)
sudo starlight-admin reset-password         # new admin password, printed once; everyone logged in is logged out
sudo starlight-admin public-names no        # landing shows only the number of players, not their names (yes = names)
sudo starlight-admin regen-cert             # new self-signed certificate (no-domain mode)
sudo starlight-admin apply                  # after editing /etc/starlight/web.env (DOMAIN, ADDRESS, HOSTNAMES, EMAIL)
```

**Landing texts**: `/etc/starlight/web.json` (created once by the installer, safe to edit, read within seconds):
`display_name` (default: the `--room` name), `description_ru`, `description_en`, `public_names`, `discord`, `site`
(https links only), `address`/`port` (the join address shown on the page; the installer sets the domain or IP).

**Guest album** (`/#photos`). Install the matching client, native world, panel and web assets. The second press of
Interact on the pond rug saves a PNG locally and sends a JPEG to the server. The landing page publishes each saved
portrait from all rooms with nicknames placed over the guests’ heads in the image. The original JPEG stays unmarked. A participant can share a group
photo that includes other guests. Tell guests this before they join.

In `/etc/starlight/web.json`, set `"public_names": false` to hide nicknames on the site or `"public_photos": false`
to hide the album and block the individual image URLs. Both settings default to true. Disabling publication leaves
server storage enabled. The panel reads paired JPEG and JSON files under `/opt/starlight/world/photos/`, or
`$REPOMODS_WORLD_DIR/photos/` for a custom state directory. Keep the state directory outside the web root.
To withdraw an image, move its JSON file out of that folder first, then move its matching JPEG. See
[the world notes](../Server/README.md#market-photo-booth) for storage limits and permissions.

**Public status** (`GET /api/public/status`, schema 1, `Cache-Control: public, max-age=2`, computed at most every 2 s,
about 1 request/s per address with bursts of 20, then 429): server name, join address and port, room, mod version and
world commit, online, uptime, capacity, whether the room has a password; players now — with names, role, team, where
(hall/room/train) and score only when `public_names` is on; the evening (running, start, teams with colours and scores,
what is on the screen). Never player addresses, ids, file paths or secrets; offline gives `online: false`.

**Without the web server** (`--no-web`) the panel is loopback-only at `/`, reached with an SSH tunnel (section 7).

**Updating only the web parts** (new landing page, panel): `sudo ServerHost/build-linux.sh --web-only` — no rebuild of
the world or adapter, the password and settings are kept. Tests: `python3 ServerHost/panel/test_panel.py` (login,
prefix, cookies, public status) and `ServerHost/webserver/tests/docker-web-test.sh` (the whole web install in an Ubuntu
24.04 container with a fake world; on Apple Silicon run it with `PLATFORM=linux/arm64`).

## 8. Room passwords

Any room can have a password; empty = open room (the default). Set, change or remove it in the panel (room → "Room
password"). Players already inside are **not** kicked when you set or change it.

- **Players with the current mod** get a password window (same style as the in-game host console) when they pick a
  locked room, or when the server asks; a wrong password says so and lets them retry. "Remember" (off by default) stores
  it in the mod's config file **in plain text**.
- **Players with an older mod** cannot enter a password room; they see "Native join failed: This room has a password.
  Update Starlight Cabaret to the latest version to enter it." Open rooms work for them as before.
- The server checks the password when the player asks to join the room, before they become part of it. It keeps only a
  salted PBKDF2-SHA256 hash in `control/room-passwords.json` (0600); the password is never logged, never sent to other
  players and never in room properties.
- Limits against guessing: per address + nickname 5 wrong tries, then one every 20 s; per address 30, then one every 4 s;
  at most 5 checks a second in total. Players behind one NAT share the per-address limit: someone guessing
  from that address can make others wait (open rooms are never affected). Use a password of 8+ random characters.
- Rolling the adapter back to a version without passwords **opens** password rooms (the old adapter ignores the file).

## 9. Pointing players at your server

> **Placeholder until mod 2.29 is released.** The keys below are those of the 2.29 release candidate (branch
> `red/thunderstore`); confirm them against the released mod's README before publishing your instructions. The
> published 2.28 mod already reads `Host`, `Port` and `Room` from this section; `Display name` and the
> `StarlightCabaret.server.json` file come with 2.29.

The mod has no server built in (from 2.29). Players set, in
`BepInEx/config/winterevent.starlightcabaret.cfg` (r2modman: *Config editor*):

```ini
[Native server]
Host = your.server.address      ; host name or IPv4, no port, no http://
Port = 27000                    ; the NameServer port from config.yml
Room =                          ; optional: a room to prefer (empty = the first open room with places)
Display name =                  ; optional: shown while connecting
```

Then «Сервер событий» (Event server) in the main menu: the client joins the first open room with places by itself (no room list). Instead of editing the cfg you can hand players a
`StarlightCabaret.server.json` to put next to `StarlightCabaret.dll`:
`{ "host": "your.server.address", "port": 27000, "room": "", "name": "My Winter Server" }` (a non-empty cfg `Host` wins).

## 10. Updating

- **The server supports only the latest published mod release** (RED's policy). Update the server when a new mod release
  comes out, and tell players to update the mod. A mismatch shows up as "Несовместимая физика сервера … Обновите мод и
  сервер вместе" ("update the mod and the server together") or as a protocol/map mismatch.
- To update: `git fetch && git checkout <release tag>`, re-run `sudo ServerHost/build-linux.sh` (it stops the services,
  installs, starts again), ideally with nobody connected. Close entry first and wait for 0 players.
- Back up `world/photos/` with its paired JPEGs and JSON metadata. Preserve the private directory (0700) and file (0600) permissions.
- Back up `world/worlds.json` before every update. A newer world reads older saves; an older world may not read a newer
  save (rolling back after an update can need the backup).

## 11. Backups

The whole persistent state is:
- `/opt/starlight/world/worlds.json` — every room's world (evening, results, items). Written atomically (temp file +
  rename) when something changed and on shutdown, so copying it at any time gives a consistent file.
- `/opt/starlight/world/worlds.ledger.json` — the score history (every change of points and where it came from, the last
  5000 a room; the panel's «История очков» reads it). Optional: without it the world starts with no history. Kept apart
  from `worlds.json` so an older world can still read the save; add it to the backup below when it exists.
- `/opt/starlight/control/rooms.json` (rooms and whether entry is open), `control/room-passwords.json` (hashes),
  `config.yml`, `settings.sqlite3`, and the panel's `panel-password.json`.
- Web: `/etc/starlight/web.json` (landing texts), `/etc/starlight/web.env` (domain/IP); the self-signed certificate
  can simply be regenerated, a domain certificate is fetched again by Caddy.

```sh
sudo tar czf starlight-$(date +%F).tgz -C /opt/starlight world/worlds.json control/rooms.json control/room-passwords.json config.yml settings.sqlite3
```

Restore with the services stopped (`systemctl stop starlight-panel starlight-adapter starlight-world`), then start them.

## 12. Films on the stage (optional, separate configuration)

The film fetcher is optional: without it the server runs normally and the panel says "stage films are not set up".
Its configuration is separate from the game server's:

| File | What |
|---|---|
| `/opt/starlight/screen.json` (from `ServerHost/config/films/screen.json.example`) | where segments go, the public `base_url` (`http://YOUR.PUBLIC.IP:28090/screen/`), cache size, threads, `plex_read_files`, `plex_sections`, tool paths |
| `/etc/starlight/plex.env` (from `ServerHost/config/films/plex.env.example`, root, 0600) | **your own** Plex: `PLEX_BASE_URL`, `PLEX_TOKEN` |

- **YouTube** works out of the box *if your server's address is not blocked*: YouTube often refuses data-centre
  addresses ("Sign in to confirm you're not a bot"); that film then shows an error and everything else carries on. Keep
  yt-dlp updated (`sudo /usr/local/bin/yt-dlp -U`).
- **VK Video** (2.30) links (vk.com, vk.ru, vkvideo.ru) are fetched by yt-dlp like YouTube. Only public videos play (no account,
  no cookies); yt-dlp reads vk.com and then fetches from whatever media hosts VK names (HTTPS, port 443). Where
  VK is blocked (for example in Ukraine) the host sees «сервер не может связаться с сайтом видео».
- **The way out, per source** (screen.json; the fetcher logs the route of each source at start-up):

  | Key | What |
  |---|---|
  | `"youtube_proxy"` | how yt-dlp reaches YouTube |
  | `"vk_proxy"` | how yt-dlp reaches VK Video (the pages and every media host VK names) |

  `""` (or no key) = direct from this machine. Otherwise a proxy URL with host and port: `socks5h://` (the proxy resolves
  the names: usually what you want), `socks5://`, `socks4://`, `socks4a://`, `http://`, `https://`, optionally `user:pass@`.
  Nothing else in the fetcher goes out (Plex is read from your Plex, the encoder reads local files only). A value that is not
  such a URL is reported at start-up (`vk_proxy is not a proxy URL …`); that source's videos are then refused with
  «сервер не может связаться с сайтом видео» and everything else works. Examples:
  - direct: `"youtube_proxy": "", "vk_proxy": ""`
  - a SOCKS proxy on the same machine (any SOCKS server you run there, listening on 127.0.0.1:1081): `"vk_proxy": "socks5h://127.0.0.1:1081"`
  - out through another machine of yours over ssh (that machine opens the tunnel; port 1080 on the server becomes a SOCKS
    proxy leaving from the other machine): there `ssh -N -R 127.0.0.1:1080 root@YOUR.SERVER`, here
    `"youtube_proxy": "socks5h://127.0.0.1:1080"`. To use a SOCKS proxy running on the other machine instead:
    `ssh -N -R 127.0.0.1:1081:127.0.0.1:<its port> root@YOUR.SERVER` and `"vk_proxy": "socks5h://127.0.0.1:1081"`.
- **Plex** is your own server. Put its URL and token in `/etc/starlight/plex.env`; systemd reads that root-only file and
  passes the values to the fetcher. By default the fetcher reads each film from Plex over HTTP (Plex can be on this
  machine or elsewhere; while encoding it pulls roughly 3× the film's bitrate from Plex). If the fetcher runs on the same
  disks as Plex, `"plex_read_files": true` reads the files directly instead. `"plex_sections": [1, 4]` limits it to those
  movie libraries (default: all). 4K/HDR is re-encoded in software: prefer 1080p sources on 2 vCPU.
- Open TCP 28090 and enable it: `sudo systemctl enable --now starlight-screen`.
- **Legal: you are responsible for what you screen.** Showing films to an audience can require rights you do not have.

## 13. Troubleshooting (all seen this week)

| Symptom | Cause | Fix |
|---|---|---|
| Players move in jerks; adapter at ~100 % of a core; ~14-22 updates/s | adapter built without optimisation | rebuild with `-DCMAKE_BUILD_TYPE=Release` (the default of ServerHost/adapter) |
| Adapter log `NATIVE wire shed stale_inputs=…`, short hitches | world or adapter did not get the CPU for a moment; old inputs were dropped instead of players | give the machine headroom (dedicated vCPU, nothing heavy next to the server) |
| Everyone disconnected at once, adapter log `NATIVE wire reset reason=reply_timeout` (or `backend_closed`) | the world was silent for 3 s (starved or restarted) | players rejoin from the menu; check `journalctl -u starlight-world` and the machine's load |
| world build: physx-sys fails to compile C++ | no clang++ | `apt install clang` |
| world build: `include_bytes!` file not found (`StallCat.json`, `terrain.json`, `places.json`) | built from `Server/` alone | build from a full clone of the repository |
| adapter build: errors about explicit object parameters (`this auto&`) | GCC 13 | use `g++-14` (`-DCMAKE_CXX_COMPILER=g++-14`) |
| adapter build: `std::expected` errors with clang 18 | clang 18 + libstdc++ | use `g++-14` on Linux |
| `GLIBC_2.3x not found` when starting a copied binary | built on a newer distribution | build on the server itself (or on the same release) |
| Room visible, joining hangs/fails | `external_address` wrong, or UDP 27001/27002 blocked | fix config.yml; open UDP 27000-27002 in ufw and in your provider's firewall |
| Nothing at all from outside | firewall | `ufw allow 27000:27002/udp`; cloud provider firewalls are separate |
| Players see «Обновите мод» / "update the mod" / physics or map mismatch | mod and server versions differ | everyone on the latest release, server built from that release |
| Old mod: "This room has a password. Update Starlight Cabaret…" | password room + old mod | players update, or remove the password |
| "Too many password attempts; try again in N s" | rate limit (possibly someone else on the same NAT guessing) | wait; use a stronger password; check `journalctl -u starlight-adapter | grep password` |
| Film: "Sign in to confirm you're not a bot" | YouTube blocks data-centre IPs | use your own Plex, or `youtube_proxy` with a proxy you control |
| Panel: "Refusing a public/wildcard bind without a panel password" | binding 0.0.0.0 / a public IP without a password | bind 127.0.0.1 + SSH port forwarding, or `panel.py set-password` + TLS proxy |
| Panel: 403 "Trusted LAN access only" | wrong Host / not loopback or LAN | use `http://127.0.0.1:5090/` through SSH port forwarding, or `--public-origin` behind a proxy |
| Two world tests fail on x86_64 (curling Hard, snowman seed 17) | PhysX differs slightly from Apple silicon | known; not a build problem |

## 14. Open points

1. **Prebuilt binaries** (optional): a GitHub release with Linux x86_64 binaries would spare hosts the build; the notices
   in THIRD_PARTY_NOTICES.md must ship with them.
2. **Config keys** in section 9: confirm against the released 2.29 README (they come from the release candidate).
3. `ServerHost/build-linux.sh` has not yet been run end to end on a clean Ubuntu machine.
4. The web server's real Let's Encrypt certificate (`--domain`) has not been issued in a test yet (the container test
   checks the domain Caddyfile only); the self-signed IP mode was tested end to end in a container.

## Appendix A. Hosting at home / behind NAT

The documented setup is one machine with a public IP. At home, forward UDP 27000-27002 (and TCP 28090 for films) on your
router to the server and put your public address in `config.yml`. If your provider gives you no public IPv4 address
(carrier-grade NAT), players cannot reach you directly; the usual way out is a small rented server with a public IP that
forwards those UDP ports to your machine (for example through a VPN between the two). That setup is
not covered or supported by this guide.
