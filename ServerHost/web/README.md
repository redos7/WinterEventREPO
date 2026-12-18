# ServerHost/web — the public landing page

A static single page (plain HTML/CSS/JS, no build step, no framework, no CDN, no trackers, no external fonts). The web
server (Caddy, see `docs/HOSTING.md`) serves this folder from `/opt/starlight/web/` and proxies the two public JSON
endpoints the page reads. Everything else on the page is static.

| Path | What |
|---|---|
| `index.html` | the page: hero, the mod, costumes, screenshots, install + join, live server, footer |
| `assets/css/site.css` | all styles (night blue, snow, gold, brass, red velvet) |
| `assets/js/boot.js` | runs before first paint: picks RU/EN, respects reduced motion |
| `assets/js/site.js` | strings, art manifest, operator info, live status polling, copy buttons, lightbox, snowfall |
| `assets/i18n/ru.json`, `en.json` | every string of the page, one file per language (same keys) |
| `assets/fonts/` | WOFF2 subsets of the mod's OFL fonts, renamed (OFL 1.1), licences in `OFL.txt` |
| `assets/img/` | favicon, copy icon, the placeholder hero drawing |
| `assets/art/` | art and screenshots + `manifest.json` (delivered separately; the page works without it) |
| `tools/dev-server.py` | local preview with a fake API |
| `tools/make-fonts.py` | rebuilds `assets/fonts/` from `Mod/FestiveFonts/` |

## Data the page reads (all relative URLs, same origin)

- `GET /api/public/status` — schema 1 (documented with the web server that serves it). The page shows only: online/offline,
  players now / capacity, the names as chips when `players.names_public` is true, «an evening is on» from
  `evening.running`, and the join address (`server.address`, `server.port`, `server.room` if present). Other fields are
  ignored. Polled every 5 s while visible and online, 15 s while the world is offline, 60 s while the tab is hidden;
  on errors 5 → 10 → 20 → 40 → 60 s. If it never answers, the page says so and keeps the rest readable.
- `GET /api/public/info` — operator text from `/etc/starlight/web.json`: `display_name`, `description_ru`,
  `description_en`, `site`, `discord` (and optionally `thunderstore`, a direct package link). Missing → defaults.
- `assets/art/manifest.json` — optional:
  `{"hero": E, "features": [{"key": "stage|karaoke|quests|train|snow|shop|lights|screen|costumes", ...E}], "screens": [E...], "skins": [E + "name_ru"/"name_en"]}`
  where `E` is `"file.webp"` or `{"webp"|"file": "...", "jpg"|"fallback": "...", "w": 1600, "h": 900, "alt_ru", "alt_en",
  "caption_ru", "caption_en", "thumb"}`; paths are relative to `assets/art/`. Without a manifest the page shows drawn
  placeholders of the same size, so nothing moves when art arrives.

Server data always goes into the page as text (never HTML); team/colour values are validated; links from `info` must be
`http(s)://`. A strict Content-Security-Policy (`'self'` only) is set in the page; the web server should add the usual
headers (HSTS when on HTTPS, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`).

## Preview locally

```sh
python3 ServerHost/web/tools/dev-server.py                 # http://127.0.0.1:8099/  — an evening, 20 players
python3 ServerHost/web/tools/dev-server.py --mode offline   # world not running
# modes: evening | quiet | hidden (names private, password) | offline | error (503) | down (no answer)
# switch while running: http://127.0.0.1:8099/__dev/mode?set=hidden ;  --no-info: no operator info
# --art <folder>: serve assets/art/ from another folder (e.g. art in progress)
```

Language: browser language (ru/uk/be/kk → Russian, otherwise English), the RU/EN switch (remembered), or `?lang=ru`.

## Budget

First load without art ≈ 140 KB (HTML + CSS + JS + one strings file + three fonts ≈ 50 KB + the placeholder SVG).
Images below the hero are lazy. Layout shift measured 0 at 390×844 and 1440×900. With `prefers-reduced-motion` there is
no snowfall, no parallax and no transitions; the snowfall also stops when the hero is off screen or the tab is hidden.
