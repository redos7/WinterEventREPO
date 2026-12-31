# Stage screen (2.19): what production needs

Nothing here is applied by the code; these are the pieces to put in place at release.

## The pieces

- **World** (`red-native-world`): makes `<state>/screen/` by itself (production: `native-live/world/screen/`)
  and talks to the fetcher only through `requests.json` / `status.json` there. Without a fetcher the host's
  queue says «Сервер видео не отвечает» and nothing else changes.
- **Adapter** (`red-luxon-native`): must pass the `screen` action (repomods-luxon d904f53). Deploy it with the
  world (`deploy_backend.py`). An adapter built before it drops every host command of the page (luxon.log:
  `NATIVE DENIED op=253 reason=Use the canonical native interaction API`; the queue never fills).
- **Fetcher** (`Server/tools/screen/screen_fetcher.py`, stdlib only, Python 3.9+): a LaunchAgent on this Mac.
  It downloads with `/opt/homebrew/bin/yt-dlp`, encodes with `/opt/homebrew/bin/ffmpeg`, and serves the segments
  on the tunnel address only (`10.0.0.2:28090`), so nothing new is open on the host's other interfaces.
- **Edge** (198.51.100.6): nginx caches `/screen/` from the host over the tunnel: each segment crosses the
  tunnel once, the edge serves every player (2 Mbit/s each; 60 players ≈ 120 Mbit/s out of the edge).

## Fetcher config: `<native-live>/screen.json`

(`<native-live>` is the folder of the live world and adapter on the host; write the absolute path in.)

```json
{
  "screen_dir": "<native-live>/world/screen",
  "cache": "<native-live>/screen-cache",
  "base_url": "https://event.srv.test/screen/",
  "serve": "10.0.0.2:28090",
  "max_minutes": 60,
  "cache_gb": 20,
  "min_free_gb": 15,
  "threads": 4,
  "nice": 8
}
```

(`base_url` is what clients fetch: the edge's https name with `/screen/`. Change it if the edge serves
another name.)

## Videos that do not come at the first try (2.34.78)

What failed on the evenings of December 2026 and what is done about it:

- **deno** must be installed (`js_runtime`, or in PATH). yt-dlp needs a JavaScript runtime for YouTube; without one a
  single player is left, whose files YouTube answers with HTTP 403 for many videos. The fetcher warns at its start.
- `exits`: per source the ways out in the order to try them. A plain one is `{"name", "proxy"}` (`""` = direct, never a
  login in the URL). A paid one is `{"name", "login": file, "host", "port", "country", "minutes", "daily_gb", "total_gb",
  "video_mb"}`; its login stays in the file (mode 600; user and password on two lines) and in the fetcher, which runs a
  small forwarder on the loopback: nothing of it is in a process list, a log or a URL. It is used only for the video on
  the screen and the next one, counts its bytes in `<cache>/traffic.json`, and is left out once a limit is reached. With
  `ports: [first, last]` each port is a fixed address with a rest of its own. A paid way that stands first is used only
  after a light background check has found that the site takes it.
- A refused, broken or silent download goes on by the next way from where it is. Age-restricted, private, members-only,
  region-locked and sign-in videos are refused; no way around them is tried.
- `yt_dlp_dir`: yt-dlp is renewed there once a day while the screen is free (checked against the release's checksums and
  by running it); the last one that fetched a video stays as the way back.
- The whole queue is made ready in its order as long as `cache_gb` (80 %) and `min_free_gb` allow; `whole_queue: false`
  goes back to the first seconds only.
- `base_urls`: every address players may fetch segments from. They measure them and keep the best; add a relay here.
  `small_kbps` (350) adds a 640x360 picture for slow lines, about a quarter more encoding; 0 = none. Films have none.
- Segments are served in pieces (`Range`). In front of a web server: pass `/screen/` through, and keep visitors'
  addresses for it out of the access log.

Tests: `python3 -m unittest test_cards test_robust test_vk test_screen_scheduling test_plex_cache`; the player's side against bad
lines: `net_test/` with `fault_proxy.py` (freezes every connection after 16 kB, loses packets, slow, silent for 20 s).

## Cards: title and picture before the video (2.37)

Copy `screen_cards.py` beside `screen_fetcher.py` (and `plex_library.py`). Without it the fetcher runs as before, without
cards: the queue then has its titles when the facts are there, and the suggestions stand without a title or picture.

- For every YouTube/VK id in the queue, and for what the guests suggest (`cards` in requests.json, no download of those):
  `cards` in status.json and `<cache>/public/<id>-card/poster.jpg`, served under `/screen/` as the segments are (nothing to change
  at the edge). At most 640x360 and 80 KB, made anew by ffmpeg; kept a week, evicted with the video.
- YouTube: oembed and i.ytimg.com by `/usr/bin/curl` through the source's ordinary ways out, never a paid one. It does not say how
  long a video is: a YouTube suggestion has no length until the host takes it. VK: one yt-dlp lookup a suggestion.
- World and fetcher may be renewed in either order. The world without the suggestions: `RED_SCREEN_WISHES=off` in its environment.

## LaunchAgent: `~/Library/LaunchAgents/org.example.screen-fetcher.plist`

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>org.example.screen-fetcher</string>
  <key>ProgramArguments</key><array>
    <string>/opt/homebrew/bin/python3</string>
    <string><native-live>/bin/screen_fetcher.py</string>
    <string>--config</string><string><native-live>/screen.json</string>
  </array>
  <key>WorkingDirectory</key><string><native-live></string>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><true/>
  <key>ThrottleInterval</key><integer>10</integer>
  <key>Nice</key><integer>5</integer>
  <key>Umask</key><integer>63</integer>
  <key>StandardOutPath</key><string><native-live>/screen-fetcher.log</string>
  <key>StandardErrorPath</key><string><native-live>/screen-fetcher.log</string>
</dict></plist>
```

Install: copy `screen_fetcher.py` to `native-live/bin/`, write `screen.json`, then
`launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/org.example.screen-fetcher.plist`.
Check: `curl -sI http://10.0.0.2:28090/screen/x` → 404 (the server answers; there is no such segment).
The status the world reads: `native-live/world/screen/status.json` (`alive` within the last 2 s).

## Edge nginx

In the `http {}` block:

```nginx
proxy_cache_path /var/cache/nginx/screen levels=1:2 keys_zone=screen:16m max_size=10g inactive=3h use_temp_path=off;
```

In the https `server {}` of `event.srv.test`:

```nginx
location /screen/ {
    limit_except GET HEAD { deny all; }
    proxy_pass http://10.0.0.2:28090;
    proxy_http_version 1.1;
    proxy_set_header Connection "";
    proxy_connect_timeout 3s;
    proxy_read_timeout 15s;
    proxy_cache screen;
    proxy_cache_key $uri;
    # Sixty players asking for the same new segment: one request goes to the host, the rest wait for it.
    proxy_cache_lock on;
    proxy_cache_lock_timeout 10s;
    proxy_cache_valid 200 3h;
    proxy_cache_valid 404 1s;
    proxy_ignore_headers Set-Cookie;
    add_header X-Cache $upstream_cache_status always;
}
```

Segments never change once made (the fetcher never rewrites one, and a new encoding gets a new folder name),
so a long cache time is safe. Check from outside: `curl -sI https://event.srv.test/screen/x` → 404, then
after a video has been shown, a segment twice → `X-Cache: MISS`, then `HIT`.

## Plex integration (2.20)

Copy **both** `screen_fetcher.py` and `plex_library.py` into the service bin directory.
Merge `"plex_env": "/absolute/path/to/server-only.env"` into the existing screen.json; preserve all existing options.
The env file supplies `PLEX_TOKEN` and optional `PLEX_BASE_URL` (default localhost:32400). Never publish it.
Inspect the service and config before restarting; production deployment remains a separate release step.

The fetcher refreshes movie titles every minute. Only opaque movie IDs and titles enter status.json and the room;
Plex token, upstream URLs and NAS file paths remain server-only. The host's **Фильмы** tab lists titles,
filters by a copied title fragment, pages through four films, and queues selected movies. The host controls both Plex and YouTube; the operator controls only the camera.
The operator must stop their camera broadcast before playing a movie.

Films use the same VP8/WebM picture + stereo Opus audio pipeline as YouTube. Selected Plex audio stream is used;
NAS files are read in place, not copied. Encoder runs at most 60 seconds ahead and restarts at seeks.
4K/HDR uses the spike-tested VideoToolbox scale/tone-map to Rec.709, with GPU frames retained until 720p.
Dolby Vision profile 5 is explicitly refused, rather than displayed with incorrect colors.
Audio-track selection, subtitle selection and posters are not implemented in this increment.

Important: all three client screen-clock conversions use NativeCabaretClient.TickHz, not the former 30 Hz.
On a 50 Hz world the old TickNow returned 60% of the real tick and never reached the scheduled start,
leaving the screen on a still frame with no sound.

## Disk and CPU

- Cache: sources (the YouTube files, kept for seeks) + segments (picture ~1.9 Mbit/s + sound ~133 kbit/s, measured on a trailer: ~0.9 GB an hour of video). The
  fetcher keeps `cache_gb` and evicts the least recently wanted videos nobody has queued; it refuses new work
  below `min_free_gb`.
- One encoder at a time: VP8 realtime (cpu-used 8, 4 threads) costs 0.62 CPU-seconds per second of 720p24 video:
  6.7x real time on a quiet Mac (first segment 3.1 s after the facts), but only 0.6-0.75x at load average 40-68 (seven
  agents building and running games), when the screen holds everybody every few seconds. Keep heavy builds off the
  live Mac while a video plays, or run the fetcher at nice 0. (VP8 token partitions `-slices 4` cost 20x the CPU here;
  cpu-used 12 is no cheaper.) It runs ahead of the playhead and then stops until a seek needs more.

Posters (2.22.2): the world publishes poster_base; the fetcher proxies /screen/plex##########-v1/poster.jpg using server-only Plex credentials. JPEGs are resized to120×180 and cached for24h. Unknown film IDs and oversized/non-JPEG responses are rejected. Deploy BOTH the world (host authority) and fetcher (catalog/posters); updating the fetcher alone cannot change role checks.
