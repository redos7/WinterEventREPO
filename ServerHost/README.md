# ServerHost — what you need to host a Starlight Cabaret server, besides `Server/`

Read **docs/HOSTING.md** first. The setup is one machine with a public IP; nothing here assumes a relay, a tunnel or
anyone else's Plex. This directory holds:

| Path | What |
|---|---|
| `adapter/` | `red-luxon-native`, the Photon-compatible adapter (C++23). `CMakeLists.txt` fetches Luxon Server at the commit production runs and applies `patches/`. Same sources the production server is built from; `tests/` has the queue-policy test. |
| `panel/panel.py` | The control panel (one Python file, no dependencies), also the public status API behind the web server. `panel/test_panel.py`: its login/prefix/cookie/status tests. |
| `webserver/` | The web server: `Caddyfile.template` (landing, `/admin/`, `/api/public/*`, headers, TLS), `starlight-admin` (show-url, reset-password, regen-cert, public-names, apply → `/usr/local/sbin`), a fallback page (used only if `web/` is missing), and `tests/docker-web-test.sh` (the web install in Docker). |
| `web/` | The public landing page (static HTML/CSS/JS), installed to `/opt/starlight/web/`. |
| `systemd/` | Unit files: world, adapter, panel, optional film fetcher. Paths assume `/opt/starlight` and a `starlight` user. |
| `config/server/` | Game server: `config.yml.example` (Luxon: public address, ports, capacity). First room: `build-linux.sh --room`. |
| `config/films/` | Optional stage films, separate: `screen.json.example` (fetcher) and `plex.env.example` (YOUR Plex URL + token → `/etc/starlight/plex.env`, root-only). |
| `tools/luxon_settings.py` | Sets the room capacity in Luxon's settings database after its first start. |
| `build-linux.sh` | Build + install on Ubuntu 24.04 x86_64 in one go: world, adapter, panel, web server (`--domain`, `--no-web`, `--public-names`, `--web-only`), ufw. |
| `THIRD_PARTY.md` | Pointer to `../THIRD_PARTY_NOTICES.md` (every third-party component and its licence). |
| `adapter/tests/wire_shed_test.cpp` | The adapter's queue-policy test against a fake world (build line in its header). |

`adapter/` and `panel/` are copies of the sources the production server is built from; they are kept in step with it.
