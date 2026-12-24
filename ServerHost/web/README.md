# ServerHost/web — the public landing page

A static single page (plain HTML/CSS/JS, no build step, no framework, no CDN, no trackers, no external fonts). The web
server (Caddy, see `docs/HOSTING.md`) serves this folder from `/opt/starlight/web/` and proxies the two public JSON
endpoints the page reads. Everything else on the page is static.

| Path | What |
|---|---|
| `index.html` | the page: hero, the mod, costumes, screenshots, install + join, live server, footer |
| `assets/css/site.css` | all styles: the hall's night blue, gold, brass and red velvet; flat plates, no glow |
| `assets/js/boot.js` | runs before first paint: picks RU/EN, respects reduced motion |
| `assets/js/site.js` | strings, art manifest, operator info, live status polling, guest album, copy buttons, lightbox |
| `assets/i18n/ru.json`, `en.json` | every string of the page, one file per language (same keys) |
| `assets/fonts/` | WOFF2 subsets of two of the mod's OFL fonts, renamed (OFL 1.1), licences in `OFL.txt` |
| `assets/img/` | favicon, copy icon |
| `assets/art/` | art and screenshots (WebP + JPEG fallback) + `manifest.json`; the hero is linked from `index.html` directly; where each image comes from: `assets/art/LICENSE.md` |
| `tools/dev-server.py` | local preview with a fake API |
| `tools/make-fonts.py` | rebuilds `assets/fonts/` from `Mod/FestiveFonts/` |

## Data the page reads (all relative URLs, same origin)

- `GET /api/public/photos` returns up to 12 newest portraits with `id`, `names` and `taken_at` in Unix seconds.
  The album shows three at a time and requests earlier pages with `?before=<next>` when needed. The first view refreshes
  every 20 seconds while visible. Image URLs use `/api/public/photos/<id>.jpg`. The page draws nicknames into each full-resolution image using `heads` coordinates in pixels from its upper left. The server returns empty name lists when
  `public_names` is disabled. A name may be followed by ` ✦ ` and the title the guest had that evening; the page draws it smaller under the name. With `public_photos` disabled both routes return 404 and the page hides the album.
- `GET /api/public/status` — schema 1 (documented with the web server that serves it). The live block shows online/offline,
  server name and join address, players now / capacity, room, uptime, version; when `players.names_public` is true, a
  table of players (name, the host's title for them as optional `title: {text, color}`, role badge for host/DJ/operator/jury, team colour, where, score — phones get compact rows); during an
  evening, the team scoreboard and the time it started; and what is on the hall screen when something plays. Missing
  values show as «—»; with no version the version tile is hidden. Polled every 5 s while visible and online, 15 s while the world is offline, 60 s while the tab is
  hidden; on errors (and 429) 5 → 10 → 20 → 40 → 60 s, keeping the last good state. If it never answers, the page says so.
- `GET /api/public/info` — operator text from `/etc/starlight/web.json`: `display_name`, `description_ru`,
  `description_en`, `site`, `discord` (and optionally `thunderstore`, a direct package link). Missing → defaults.
  `site` is the page that offers the Windows installer; without it the installer step is not shown.
- `assets/art/manifest.json` (v1, see `assets/art/LICENSE.md`): `features[]` by key (`stage-dj`, `karaoke`, `quests`, `train`,
  `lights`, `snow` — the six cards), `screens[]` (gallery + lightbox; short captions come from the strings `shot.<key>`),
  `skins_strip` (the line-up banner) and `skins[]` (portraits with `name` and `role {en, ru}`). Each entry: `file` (WebP),
  `fallback` (JPEG), `width`, `height`, `alt {en, ru}`, `kind` (where it comes from, see `assets/art/LICENSE.md`). All images below
  the hero load lazily. The robots in the hero and the feature cards are renders of the game's own avatar in the mod's
  costumes, taken in the game; to change a card, render the costume in the game again rather than drawing a robot.

On purpose the page says little about the map: six feature cards with one or two plain sentences, hand-picked
screenshots without aerial views, no list of places or quests: the estate is for discovering in game.

Install and join (keep in step with the mod): the Windows installer from the mod site puts the mod into an r2modman or
Thunderstore Mod Manager profile, or straight into the game folder with BepInExPack when there is no mod manager. The
main-menu entry is «Сервер событий» / «Event server», the top line of the game's left column (2.34.21); there is no room
list (2.31): the client joins the first open room with free places. The address comes from `[Native server]` in the
cfg, else from `StarlightCabaret.server.json` next to the DLL (the mod site's download carries the main event server).

Server data always goes into the page as text (never HTML); team/colour values are validated; links from `info` must be
`http(s)://`. A strict Content-Security-Policy (`'self'` only) is set in the page; the web server should add the usual
headers (HSTS when on HTTPS, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`).

## Preview locally

```sh
python3 ServerHost/web/tools/dev-server.py                 # http://127.0.0.1:8099/  — an evening, 20 players
python3 ServerHost/web/tools/dev-server.py --mode offline   # world not running
# modes: evening (teams, screen) | quiet (4 players) | hidden (names private) | offline | error (503) | down (no answer)
# switch while running: http://127.0.0.1:8099/__dev/mode?set=hidden ;  --no-info: no operator info
# --art <folder>: serve assets/art/ from another folder (e.g. art in progress)
# --album: the guest album has two made-up photos (to check the album with and without names)
```

Language: browser language (ru/uk/be/kk → Russian, otherwise English), the RU/EN switch (remembered), or `?lang=ru`.

## Budget

First load ≈ 0.6 MB at 1440×900 and ≈ 0.4 MB at 390×844 (HTML + CSS + JS + strings + two fonts ≈ 120 KB, the hero WebP,
and the lazy images the browser fetches near the first screen); the whole page with every image ≈ 1.8 MB. Images below the
hero are lazy and carry their width and height. Nothing on the page moves by itself (no snowfall, no parallax); with
`prefers-reduced-motion` the few hover transitions and smooth scrolling are off too.
