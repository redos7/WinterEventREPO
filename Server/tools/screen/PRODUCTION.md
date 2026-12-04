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
  on the WireGuard address only (`10.9.0.2:28090`), so nothing new is open on the Mac's other interfaces.
- **Edge** (62.238.48.69): nginx caches `/screen/` from the Mac over the tunnel: each segment crosses the
  tunnel once, the edge serves every player (2 Mbit/s each; 60 players ≈ 120 Mbit/s out of the edge).

## Fetcher config: `<native-live>/screen.json`

(`<native-live>` is the folder of the live world and adapter on the Mac; write the absolute path in.)

```json
{
  "screen_dir": "<native-live>/world/screen",
  "cache": "<native-live>/screen-cache",
  "base_url": "https://repo.redos7.uk/screen/",
  "serve": "10.9.0.2:28090",
  "max_minutes": 60,
  "cache_gb": 20,
  "min_free_gb": 15,
  "threads": 4,
  "nice": 8
}
```

(`base_url` is what clients fetch: the edge's https name with `/screen/`. Change it if the edge serves
another name.)

## LaunchAgent: `~/Library/LaunchAgents/com.redos7.repo.screen-fetcher.plist`

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>com.redos7.repo.screen-fetcher</string>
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
`launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/com.redos7.repo.screen-fetcher.plist`.
Check: `curl -sI http://10.9.0.2:28090/screen/x` → 404 (the server answers; there is no such segment).
The status the world reads: `native-live/world/screen/status.json` (`alive` within the last 2 s).

## Edge nginx

In the `http {}` block:

```nginx
proxy_cache_path /var/cache/nginx/screen levels=1:2 keys_zone=screen:16m max_size=10g inactive=3h use_temp_path=off;
```

In the https `server {}` of `repo.redos7.uk`:

```nginx
location /screen/ {
    limit_except GET HEAD { deny all; }
    proxy_pass http://10.9.0.2:28090;
    proxy_http_version 1.1;
    proxy_set_header Connection "";
    proxy_connect_timeout 3s;
    proxy_read_timeout 15s;
    proxy_cache screen;
    proxy_cache_key $uri;
    # Sixty players asking for the same new segment: one request goes to the Mac, the rest wait for it.
    proxy_cache_lock on;
    proxy_cache_lock_timeout 10s;
    proxy_cache_valid 200 3h;
    proxy_cache_valid 404 1s;
    proxy_ignore_headers Set-Cookie;
    add_header X-Cache $upstream_cache_status always;
}
```

Segments never change once made (the fetcher never rewrites one, and a new encoding gets a new folder name),
so a long cache time is safe. Check from outside: `curl -sI https://repo.redos7.uk/screen/x` → 404, then
after a video has been shown, a segment twice → `X-Cache: MISS`, then `HIT`.

## Films from Plex (the operator's, next): the same layer, the same files

A film plugs into the screen as another source of the same segments; the client needs nothing new.

- Files: `<base><rk>-<profile>/v<k>.webm` + `a<k>.opk`, published through the same `status.json` entry
  (`state`, `title`, `duration`, `key`, `seg`, `have`). The world accepts any `seg` of 0.5-10 s; the client plays
  any of them (two players taking turns, the next one held on its first frame; the sound is the clock).
- Picture: VP8 WebM, at most 1280x720, segments of a whole number of frames with a key frame first: 6.006 s =
  144 frames at 23.976, 6 s at 24/25 (`-force_key_frames expr:gte(t,n_forced*<seg>)` + the segment muxer, as
  `Run` does with `video.seg`). H.264/MP4 is out (Unity under Wine: "Cannot read file").
- Sound: Opus 48 kHz stereo in `.opk`, one encoder stream per run cut at the segments' edges in whole 20 ms
  packets (`Run.edge`: where `seg` is not a multiple of 20 ms a segment starts at the packet nearest its time;
  the header carries its exact first sample, so the client lays it where it belongs). The game's own Opus decoder
  (Photon Voice) decodes it; no seams inside a run. 5.1/7.1 → stereo (the spike's matrix, C −3 dB) + limiter.
  (The spike's exact-length Vorbis chunks are not needed: one format for both sources.)
- Source: the film file on the NAS (Plex `Part.file`), one ffmpeg per (film, sound track) running ~60 s ahead
  of the furthest segment asked for, as in the spike's `plex_segmenter.py`; 4K/HDR via videotoolbox + scale_vt.
- Still to build: the world's `Film` source (operator role; `operator_required` for others), the operator's
  page (catalog `/films.json`, posters through the edge), sound-track switch, subtitles (`s<k>.json` drawn by
  the client), and the segmenter's status in the fetcher's `status.json` format.

## Disk and CPU

- Cache: sources (the YouTube files, kept for seeks) + segments (picture ~1.9 Mbit/s + sound ~133 kbit/s, measured on a trailer: ~0.9 GB an hour of video). The
  fetcher keeps `cache_gb` and evicts the least recently wanted videos nobody has queued; it refuses new work
  below `min_free_gb`.
- One encoder at a time: VP8 realtime (cpu-used 8, 4 threads) costs 0.62 CPU-seconds per second of 720p24 video:
  6.7x real time on a quiet Mac (first segment 3.1 s after the facts), but only 0.6-0.75x at load average 40-68 (seven
  agents building and running games), when the screen holds everybody every few seconds. Keep heavy builds off the
  live Mac while a video plays, or run the fetcher at nice 0. (VP8 token partitions `-slices 4` cost 20x the CPU here;
  cpu-used 12 is no cheaper.) It runs ahead of the playhead and then stops until a seek needs more.
