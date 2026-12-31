#!/usr/bin/env python3
"""The stage screen's fetcher (2.19): streams the host's YouTube and VK Video videos to the hall's screen, in short segments.

(2.34.78, "fail-safe video") Nothing here gives up on the first refusal. Asking for a video's facts and fetching its files goes
through a list of ways (Fetcher.ways): fresh addresses, another of yt-dlp's own players, a stream instead of a file, the
other permitted way out, the last yt-dlp that worked. A download that stands still for STALL seconds is taken up by the
next way where it stopped (the same format), and the encoder goes on reading: it never sees the change. What is final (age,
private, members, region, account) is refused at once with its reason and never tried another way: no accounts, no cookies.
The queue is made ready whole, in its order, as far as the disk allows, so a bad link is known before its turn.

The world (screen_video.rs) lists what it needs in <screen-dir>/requests.json: every queued video's id, and for the
one on the screen the segment its playhead is at. This process says what it has made in <screen-dir>/status.json
(rewritten at least every two seconds: its `alive` is how the world knows the fetcher is there): for each video its
facts and which segments exist. For each video:

  1. yt-dlp reads the facts (live streams, premieres, age-restricted, private and members-only videos and anything
     longer than --max-minutes are refused with a reason the host's console puts in words) and picks the picture
     (720p or less, H.264 or VP9) and the sound;
  2. two yt-dlp downloads (picture, sound; no cookies, no account, no user configuration) write the source files
     into the cache at full speed, kept for seeks;
  3. ffmpeg reads them while they are still coming (piped from here) and makes 2-second segments as it goes:
     the picture as WebM VP8 (decoded in software by Unity on every platform, Wine included), at most 1280x720 and
     30 fps, a key frame at every segment's start; the sound as Opus (48 kHz stereo, 20 ms packets), which this
     process cuts into the same 2-second segments (.opk: a small header, then the packets; the client decodes them
     with the game's own Opus decoder, one stream across segments, so the sound has no seams);
  4. a segment is published (<cache>/public/<id>-<profile>/v00012.webm and a00012.opk) once both halves are there,
     never rewritten; the world is told, and the playhead may run up to it.

A video starts within seconds: the first segments exist long before the download ends. A seek beyond what is made
starts the encoder again at the seek point (from the cached source). One encoder runs at a time, at low priority:
the screens with the least buffered playback first, then the start of the queued videos. The cache keeps at most --cache-gb; the
least recently wanted videos that no room needs go first.

Only the id from requests.json is used (an 11-character YouTube id, vk<owner>_<video> in digits, plex<10 digits>),
checked again here; the address yt-dlp gets is built here from it, and every program runs from an absolute path with
an argument list, never through a shell.

VK Video (2.30): yt-dlp runs with its VK extractor only (a VK page that hands over to another site is refused, so a
link never makes this process fetch anything but VK and VK's own media hosts; a VK page that only embeds a YouTube video is
played as that YouTube video, by its eleven-character id), without cookies or an account, so
only videos anybody may watch play; its way out is set per source like YouTube's (--youtube-proxy, --vk-proxy: see source_proxy). VK gives
the picture and the sound together: one download feeds both halves of the encoder. HLS and DASH are written as they
come (the encoder starts at once); a plain MP4 is encoded only once it is whole (its index may be at its end). --serve serves public/ over HTTP (the stand; in production the
edge's nginx caches it, see the 2.19 notes).
"""
import argparse, base64, hashlib, http.server, json, math, os, random, re, shutil, signal, socket, struct, subprocess, sys, threading, time, urllib.request
from pathlib import Path
from plex_library import PlexLibrary
try:
    from screen_cards import Cards  # titles and pictures before the video (2.37); without the file the fetcher does without
except Exception:
    Cards = None

VK_ID = r'vk-?[1-9][0-9]{0,14}_[1-9][0-9]{0,14}'
IDS = r'(?:[A-Za-z0-9_-]{11}|plex[0-9]{10}|%s)' % VK_ID
ID = re.compile(r'^%s\Z' % IDS)  # \Z: no newline after it either
PROFILE = 'v1'  # ('v2' with the small picture beside it: Fetcher.profile)
# in every segment folder's name: a new encoding gets new folders, and nothing stale is served
SEG = 2.0
RATE, PACKET = 48000, 960  # Opus at 48 kHz, 20 ms packets
PREFETCH = 4  # segments made ahead of time for queued videos
REFILL = 15  # Plex and shared encoders refill below 30 seconds of contiguous playback
STALL = 8.  # seconds without a byte before a download is taken up another way (STARTUP for its first one)
STARTUP = 20.
TRIES = 14  # of one half of a video, before the host is told it cannot be had
SLICE = 6  # up to 12 seconds at a time when screens share the encoder
SERVED = re.compile(r'^/screen/(%s-[a-z0-9]{1,16})/((?:[vl]\d{5}\.webm|a\d{5}\.opk)|poster\.jpg)$' % IDS)
ERRORS = {'live', 'upcoming', 'age_restricted', 'private', 'members_only', 'unavailable', 'too_long', 'download_failed', 'convert_failed', 'no_space', 'timeout', 'failed', 'no_formats', 'geo_blocked', 'plex_unavailable', 'plex_unsupported', 'login_required', 'unreachable', 'site_refused', 'stalled', 'bot_check'}
# Refusals no other way changes: the host is told at once. The rest is tried again another way.
FINAL = {'live', 'upcoming', 'age_restricted', 'private', 'members_only', 'too_long', 'geo_blocked', 'plex_unavailable', 'plex_unsupported', 'no_space'}
# yt-dlp's words for the refusals the host should read as such.
REFUSALS = [
    # YouTube refuses this server's address for now, not the video (HTTP 429, the "not a bot" check).
    (re.compile(r'confirm you.{1,8}re not a bot|HTTP Error 429|too many requests', re.I), 'bot_check'),
    (re.compile(r'private video', re.I), 'private'),
    (re.compile(r'sign in to confirm your age|age[- ]restricted|inappropriate for some users', re.I), 'age_restricted'),
    (re.compile(r'members[- ]only|join this channel|available to this channel.s members', re.I), 'members_only'),
    (re.compile(r'live event will begin|premieres in|premiere will begin', re.I), 'upcoming'),
    (re.compile(r'not (?:made )?(?:this video )?available in your country|blocked it in your country', re.I), 'geo_blocked'),
    (re.compile(r'please sign in|--cookies|LOGIN_REQUIRED', re.I), 'login_required'),
    (re.compile(r'video unavailable|has been removed|this video is unavailable|account associated with this video has been terminated', re.I), 'unavailable'),
]
# VK's words (yt-dlp's VK extractor, English pages): checked before the shared ones above.
VK_REFUSALS = [
    (re.compile(r'only available for registered users|login required|log ?in to|sign in|account credentials|--cookies', re.I), 'login_required'),
    (re.compile(r'access denied|access restricted|private|restricted by (?:its|the) (?:owner|privacy)|hidden by', re.I), 'private'),
    (re.compile(r'not available in your (?:region|country)', re.I), 'geo_blocked'),
    (re.compile(r'does not exist|has been deleted|was deleted|been removed|removed from public access|no longer available|temporarily unavailable|not found|unsupported url|no suitable extractor', re.I), 'unavailable'),
    (re.compile(r'unable to download|timed out|connection (?:refused|reset)|name or service not known|nodename nor servname|ssl|network is unreachable|no route to host|proxy', re.I), 'unreachable'),
]


# What a download that broke off says; anything else reads "download_failed".
TROUBLE = [
    (re.compile(r'no space left', re.I), 'no_space'),
    (re.compile(r'HTTP Error (?:403|410)|Forbidden', re.I), 'site_refused'),
    (re.compile(r'timed out|connection|refused|transporterror|unable to download (?:webpage|api page)|reset by peer|unreachable|proxy|ssl|name or service|incomplete read|read, \d+ more', re.I), 'unreachable'),
    (re.compile(r'requested format is not available', re.I), 'no_formats'),
]
YOUTUBE_EMBED = re.compile(r'(?:youtube(?:-nocookie)?\.com/(?:embed/|watch\?v=)|youtu\.be/)([A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])')


def trouble(text, vid):
    """yt-dlp's last words of a download -> a reason, never an empty one."""
    for pattern, reason in TROUBLE:
        if pattern.search(text):
            return reason
    for pattern, reason in (VK_REFUSALS if is_vk(vid) else []) + REFUSALS:
        if pattern.search(text):
            return reason
    return 'download_failed'


def is_vk(vid):
    return vid.startswith('vk')


def source_url(vid):
    """The address yt-dlp gets, built from the checked id only."""
    if is_vk(vid):
        owner, video = vid[2:].split('_')
        return 'https://vk.com/video%d_%d' % (int(owner), int(video))
    return 'https://www.youtube.com/watch?v=' + vid


# ---- the way out, per source (config keys youtube_proxy / vk_proxy). yt-dlp only ever fetches YouTube or VK here
# (Plex films are read from Plex itself, ffmpeg reads local files only), so these two keys cover every outgoing request.
# "" = direct; a value = a proxy URL yt-dlp understands: socks5:// socks5h:// (names resolved by the proxy) socks4://
# socks4a:// http:// https://, with host and port. Not set (null/absent): yt_dlp_proxy, the pre-2.30.3 key, if present.
PROXY_URL = re.compile(r'^(?:socks5h?|socks4a?|https?)://(?:[^@/\s:]+(?::[^@/\s]*)?@)?(?:[A-Za-z0-9.-]+|\[[0-9A-Fa-f:.]+\]):([0-9]{1,5})/?$')
SOURCES = ('youtube', 'vk')


def source_proxy(a, source):
    """-> (proxy URL or None for direct, None) or (None, why the configured value is not usable)."""
    v = getattr(a, source + '_proxy', None)
    if v is None:
        v = getattr(a, 'yt_dlp_proxy', None)
    if v is None or v == '':
        return None, None
    m = PROXY_URL.match(v) if isinstance(v, str) else None
    if not m or not 1 <= int(m.group(1)) <= 65535:
        return None, '%s_proxy is not a proxy URL (socks5/socks5h/socks4/socks4a/http/https://host:port)' % source
    return v, None


def check_proxies(a):
    """Start-up: one log line per source; a bad value only makes that source's videos fail (unreachable)."""
    for source in SOURCES:
        url, bad = source_proxy(a, source)
        if bad:
            log('screen fetcher: %s; %s videos will be refused as unreachable' % (bad, source))
        else:
            log('screen fetcher: %s goes out %s' % (source, 'through ' + re.sub(r'//[^@/]*@', '//***@', url) if url else 'directly'))


def yt_dlp_args(a, vid, proxy=None):
    """Per source: the source's proxy (source_proxy), or the given one ('' = direct); VK runs with its extractor only."""
    source = 'vk' if is_vk(vid) else 'youtube'
    url, bad = (proxy, None) if proxy is not None else source_proxy(a, source)
    if bad:
        raise Refused('unreachable', bad)
    out = ['--fixup', 'never', '--hls-use-mpegts'] + (['--proxy', url] if url else [])
    return (['--use-extractors', 'vk'] if source == 'vk' else js_args(a)) + out


def js_args(a):
    """YouTube's addresses need a JavaScript runtime (deno). Without one yt-dlp is down to a single player whose files
    YouTube often refuses (HTTP 403): that was most of the failed videos of December 2026."""
    path = getattr(a, 'js_runtime', None)
    return ['--js-runtimes', 'deno:' + path] if path else []


class Way:
    """One way to ask for a video and fetch it: which yt-dlp, which way out, which of its players, file or stream."""
    def __init__(self, name, tool, exit, extra=(), stream=False, session=''):
        self.name, self.tool, self.exit, self.extra, self.stream, self.session = name, tool, exit, list(extra), stream, session

    @property
    def proxy(self):
        return self.exit.url(self.session)

    def __str__(self):
        return '%s, %s' % (self.exit.name, self.name)


class Exit:
    """A way out (config "exits": per source a list in the order to try them). Plain: a proxy URL without a login, "" =
    direct, None = the source's own key. One that lets us down rests a while and is then tried again."""
    REST = 300.
    paid = False

    def __init__(self, name, proxy):
        self.name, self.proxy, self.until, self.bad = name, proxy, 0., 0

    def url(self, session):
        return self.proxy

    def ready(self):
        return time.monotonic() >= self.until

    def trouble(self, reason):
        """Twice running without a connection or movement and it rests. The site's refusals do not count: this way still has
        its other players and streams to try."""
        if reason not in ('unreachable', 'timeout', 'stalled'):
            return
        self.bad += 1
        if self.bad >= 2:
            if self.ready():
                log('way out "%s" rests %d s: %s' % (self.name, self.REST, reason))
            self.until, self.bad = time.monotonic() + self.REST, 0

    def refused(self, session, reason):
        self.trouble(reason)

    def worked(self, session=''):
        self.bad = 0


class PaidExit(Exit):
    """An HTTP proxy with a login, paid by the gigabyte. The login stays in its own file (mode 600: user and password on two
    lines, or JSON {"username", "password", optional "host", "port", "country"}) and in this process: yt-dlp gets the
    address of a small forwarder on this machine's loopback, which adds the login, counts every byte and stops at the
    day's limit. One address for one video (the site ties a file's address to it): with `ports` (first, last) each port is
    a fixed address of its own; without, a session name in the user part keeps one, and a new name is a new address.

    The money is guarded four ways: a day's limit, a total (the plan's), a limit per video, and only the video on the
    screen and the next one may use it (Fetcher.ways). The day's and the total count are kept in a file.

    The site may refuse such addresses for hours ("not a bot"). As the first way of a source it is therefore taken only
    while it is `proven`, by a light lookup in the background (Fetcher.check_paid) or by its last video; as a later one it
    is asked when its turn comes. Two refusals running and it rests; each refused fixed address rests REST seconds, twice
    as long every time. Nothing here answers a challenge."""
    paid = True
    REST = 1800.
    MOST = 4 * 3600.

    def __init__(self, name, login, book, daily_gb=1., total_gb=None, video_mb=60., host=None, port=None, ports=None, country='nl', minutes=30, first=False):
        super().__init__(name, None)
        self.login_file, self.book = Path(login), book
        self.limit, self.total, self.video = daily_gb * 1e9, total_gb * 1e9 if total_gb is not None else math.inf, video_mb * 1e6
        self.host, self.usual_port, self.country, self.minutes, self.first = host, port, country, minutes, first
        self.sum, self.videos = 0, {}  # bytes in all; by video
        self.rest = {p: [0., 0] for p in (range(ports[0], ports[1] + 1) if ports else (0,))}  # address -> [rests until, refusals running]
        self.proven, self.check_at, self.misses, self.serial = False, 0., 0, 0
        self.lock, self.port, self.said = threading.Lock(), 0, None
        self.day, self.used, self.saved = '', 0, 0.
        self.server = None

    def login(self):
        """-> the login, or None (said once in the log, never its content)."""
        why = None
        try:
            if self.login_file.stat().st_mode & 0o077:
                why = 'its login file is readable by others (chmod 600)'
            else:
                text = self.login_file.read_text()
                lines = text.splitlines()
                d = json.loads(text) if text.lstrip().startswith('{') else {'username': lines[0].strip(), 'password': lines[1].strip()} if len(lines) > 1 else {}
                d = dict({'host': self.host, 'port': self.usual_port or min(self.rest) or 7000, 'country': self.country}, **d)
                if all(isinstance(d.get(k), str) and d[k] and not re.search(r'[\x00-\x20]', d[k]) for k in ('host', 'username', 'password')) and 0 < int(d.get('port', 0)) < 65536:
                    self.said = None
                    return d
                why = 'its login file is incomplete'
        except FileNotFoundError:
            why = 'it has no login file yet'
        except (OSError, ValueError, TypeError, AttributeError):
            why = 'its login file cannot be read'
        if why != self.said:
            self.said = why
            log('way out "%s" is left out: %s' % (self.name, why))
        return None

    def able(self):
        return super().ready() and self.left() > 0 and self.login() is not None

    def ready(self):
        return (self.proven or not self.first) and self.able()

    @staticmethod
    def tag(vid):
        return hashlib.sha256(vid.encode()).hexdigest()[:10]

    def left_for(self, vid):
        """How many bytes this video may still take here."""
        return min(self.left(), self.video - self.videos.get(self.tag(vid), 0))

    def sessions(self, tag, n):
        """Up to n names, each its own address, none that rests; `tag` keeps them apart from other videos'."""
        now = time.monotonic()
        free = sorted((p for p, (until, _) in self.rest.items() if until <= now), key=lambda p: self.rest[p][0])
        if not free:
            return []
        if free == [0]:
            return ['p0x%s%x%d' % (tag, random.getrandbits(24), i) for i in range(n)]
        self.serial += 1  # (videos share the few addresses evenly)
        return ['p%dx%s%x' % (free[(self.serial + i) % len(free)], tag, random.getrandbits(24)) for i in range(min(n, len(free)))]

    def refused(self, session, reason):
        """The site refused this address, or nothing came through it."""
        m = re.match(r'^p(\d+)x', session)
        port = int(m.group(1)) if m else 0
        if port in self.rest:
            rest = self.rest[port]
            rest[1] += 1
            rest[0] = time.monotonic() + min(self.MOST, self.REST * 2 ** (rest[1] - 1)) if port else 0.
        self.bad += 1
        if self.bad >= 2 and self.ready():
            self.proven, self.check_at = False, time.monotonic() + self.REST
            if not self.first:
                self.until, self.bad = time.monotonic() + self.REST / 3, 0
            log('way out "%s": refused twice running (%s); the other ways go on, asked again in %d min' % (self.name, reason, self.REST / (60 if self.first else 180)))

    def worked(self, session=''):
        self.bad = self.misses = 0
        m = re.match(r'^p(\d+)x', session)
        if m and int(m.group(1)) in self.rest:
            self.rest[int(m.group(1))] = [0., 0]
        if self.first and not self.proven:
            self.proven = True
            log('way out "%s" works again' % self.name)

    def missed(self):
        """A background check that found it still refused: the next one later and later."""
        self.misses += 1
        self.check_at = time.monotonic() + min(self.MOST, self.REST * 2 ** (self.misses - 1))

    # ---- the traffic book: bytes a day, kept over restarts
    def left(self):
        with self.lock:
            self.today()
            return min(self.limit - self.used, self.total - self.sum)

    def spent(self):
        """Used up for today or for good."""
        return self.left() <= 0

    def read(self):
        try:
            d = json.loads(self.book.read_text())
            return d if isinstance(d, dict) else {}
        except (OSError, ValueError):
            return {}

    def today(self):
        day = time.strftime('%Y-%m-%d')
        if day != self.day:
            mine = self.read().get(self.name)
            mine = mine if isinstance(mine, dict) else {}
            self.sum = max(self.sum, int(mine.get('total', 0)))
            self.day, self.used = day, int(mine.get('used', 0)) if mine.get('day') == day else 0

    def count(self, n, tag=''):
        """-> False once a limit is reached (the day's, the total, this video's): the connection is cut."""
        with self.lock:
            self.today()
            before, self.used, self.sum = self.used, self.used + n, self.sum + n
            if tag:
                self.videos[tag] = self.videos.get(tag, 0) + n
            over = self.used >= self.limit or self.sum >= self.total
            new = over and before < self.limit and self.sum - n < self.total
            if time.monotonic() - self.saved > 2 or new:
                self.saved = time.monotonic()
                self.save()
            if new:
                log('way out "%s": used up (%.2f GB today, %.2f GB in all); the other ways go on' % (self.name, self.used / 1e9, self.sum / 1e9))
            return not over and self.videos.get(tag, 0) < self.video

    def save(self):
        try:
            write_json(self.book, dict(self.read(), **{self.name: {'day': self.day, 'used': self.used, 'total': self.sum}}))
        except OSError:
            pass

    # ---- the forwarder
    def url(self, session):
        with self.lock:
            if not self.port:
                self.server = socket.create_server(('127.0.0.1', 0), backlog=64)
                self.port = self.server.getsockname()[1]
                threading.Thread(target=self.serve, daemon=True).start()
        return 'http://%s:x@127.0.0.1:%d' % (session or 'one', self.port)

    def serve(self):
        while True:
            try:
                c, _ = self.server.accept()
            except OSError:
                return
            threading.Thread(target=self.one, args=(c,), daemon=True).start()

    @staticmethod
    def head(sock):
        data = b''
        while b'\r\n\r\n' not in data:
            more = sock.recv(4096)
            if not more or len(data) > 16384:
                raise OSError('no answer')
            data += more
        return data.split(b'\r\n\r\n', 1)

    def one(self, c):
        up = None
        try:
            c.settimeout(15)
            head, rest = self.head(c)
            m = re.match(rb'^CONNECT ([A-Za-z0-9.-]{1,253}:443) HTTP/1\.[01]\r?\n?', head)
            who = re.search(rb'(?im)^proxy-authorization: basic ([A-Za-z0-9+/=]+)', head)
            session = re.sub(r'[^A-Za-z0-9]', '', base64.b64decode(who.group(1)).decode('latin1').split(':')[0])[:32] if who else 'one'
            login = self.login()
            tag = session.rpartition('x')[2][:10]
            if not m or not login or self.left() <= 0 or self.videos.get(tag, 0) >= self.video:
                c.sendall(b'HTTP/1.1 503 Not now\r\nContent-Length: 0\r\n\r\n')
                return
            which = re.match(r'^p(\d+)x', session)
            port = int(which.group(1)) if which and int(which.group(1)) in self.rest else 0
            up = socket.create_connection((login['host'], port or int(login['port'])), timeout=10)
            up.settimeout(15)
            user = login['username']
            if not port:
                user = 'user-%s%s-session-%s-sessionduration-%d' % (user, '-country-' + login['country'] if re.match(r'^[a-z]{2}\Z', str(login.get('country') or '')) else '', session, self.minutes)
            auth = base64.b64encode(('%s:%s' % (user, login['password'])).encode()).decode()
            target = m.group(1).decode()
            up.sendall(('CONNECT %s HTTP/1.1\r\nHost: %s\r\nProxy-Authorization: Basic %s\r\n\r\n' % (target, target, auth)).encode())
            answer, more = self.head(up)
            code = answer.split(b' ', 2)[1][:3].decode('latin1')
            if code != '200':
                log('way out "%s": the proxy answered %s%s' % (self.name, code, ' (login or traffic)' if code in ('407', '402', '403') else ''))
                if code in ('407', '402'):
                    self.until = time.monotonic() + self.REST
                c.sendall(b'HTTP/1.1 502 Proxy\r\nContent-Length: 0\r\n\r\n')
                return
            c.sendall(b'HTTP/1.1 200 OK\r\n\r\n' + more)
            if rest:
                up.sendall(rest)
            for s in (c, up):
                s.settimeout(120)
            t = threading.Thread(target=self.pipe, args=(c, up, tag), daemon=True)
            t.start()
            self.pipe(up, c, tag)
            t.join(5)
        except (OSError, ValueError, IndexError):
            if up is None:
                self.until = max(self.until, time.monotonic() + 30)
        finally:
            with self.lock:
                self.save()
            for s in (c, up):
                if s:
                    s.close()

    def pipe(self, a, b, tag):
        try:
            while True:
                data = a.recv(1 << 16)
                if not data or not self.count(len(data), tag):
                    break
                b.sendall(data)
        except OSError:
            pass
        for s in (a, b):
            try:
                s.shutdown(socket.SHUT_RDWR)
            except OSError:
                pass


def read_exits(a, book):
    """The config's exits -> {source: [Exit]}. Without them: the source's one proxy key and its fallback, as before."""
    out, config = {}, getattr(a, 'exits', None) or {}
    paid = {}
    for source in SOURCES:
        found = []
        for e in config.get(source) or []:
            name = str(e.get('name', ''))
            if not re.match(r'^[a-z][a-z0-9-]{0,15}\Z', name):
                raise SystemExit('exits: a name is 1-16 of a-z 0-9 -')
            if e.get('login'):
                if name not in paid:
                    ports = e.get('ports')
                    if ports is not None and not (isinstance(ports, list) and len(ports) == 2 and all(type(p) is int for p in ports) and 0 < ports[0] <= ports[1] < 65536 and ports[1] - ports[0] < 100):
                        raise SystemExit('exits: "%s": ports is [first, last]' % name)
                    paid[name] = PaidExit(name, e['login'], book, **{k: e[k] for k in ('daily_gb', 'total_gb', 'video_mb', 'host', 'port', 'country', 'minutes') if e.get(k) is not None}, ports=ports, first=not found)
                found.append(paid[name])
                continue
            url = e.get('proxy')
            if url != '' and not (isinstance(url, str) and PROXY_URL.match(url)):
                raise SystemExit('exits: "%s" has no usable proxy URL' % name)
            if '@' in url:
                raise SystemExit('exits: "%s": a login belongs into a login file, not into the URL' % name)
            found.append(Exit(name, url))
        if not found:
            found = [Exit('usual', None)]
            other = getattr(a, source + '_fallback_proxy', None)
            if other == '' or isinstance(other, str) and PROXY_URL.match(other):
                found.append(Exit('other', other))
        out[source] = found
    return out


class Tools:
    """yt-dlp kept current without risk (config yt_dlp_dir): once a day the newest release goes into that folder, checked
    against the release's SHA2-256SUMS and by running it. The one that last fetched a video stays as the way back."""
    BASE = 'https://github.com/yt-dlp/yt-dlp/releases/latest/download/'
    KEEP = 3

    def __init__(self, a):
        self.a = a
        self.folder = Path(a.yt_dlp_dir) if getattr(a, 'yt_dlp_dir', None) else None
        self.good = None
        self.lock = threading.Lock()
        if self.folder:
            self.folder.mkdir(parents=True, exist_ok=True)
            try:
                self.good = (self.folder / 'good').read_text().strip()
            except OSError:
                pass

    def all(self):
        """Newest first, then the last good one, then the system's."""
        found = sorted((p for p in self.folder.glob('yt-dlp-2*') if os.access(p, os.X_OK)), key=lambda p: p.name, reverse=True) if self.folder else []
        order = [str(p) for p in found[:1]] + [str(p) for p in found if p.name == self.good] + [self.a.yt_dlp]
        return list(dict.fromkeys(order))

    def worked(self, tool):
        name = os.path.basename(tool)
        if self.folder and str(self.folder) == os.path.dirname(tool) and name != self.good:
            self.good = name
            try:
                (self.folder / 'good').write_text(name)
            except OSError:
                pass

    def update(self, get=None):
        """-> the new version's name, or None (nothing newer, or it does not check out: the old one stays)."""
        get = get or (lambda name: urllib.request.urlopen(self.BASE + name, timeout=120).read())
        asset = 'yt-dlp_linux' if sys.platform.startswith('linux') else 'yt-dlp_macos'
        with self.lock:
            sums = dict(reversed(l.split(None, 1)) for l in get('SHA2-256SUMS').decode().splitlines() if len(l.split(None, 1)) == 2)
            want = sums.get(asset)
            if not want or not re.match(r'^[0-9a-f]{64}$', want):
                raise ValueError('no checksum for ' + asset)
            try:
                if (self.folder / 'sum').read_text() == want:
                    return None
            except OSError:
                pass
            body = get(asset)
            if hashlib.sha256(body).hexdigest() != want:
                raise ValueError('checksum mismatch')
            new = self.folder / 'new'
            new.write_bytes(body)
            os.chmod(new, 0o755)
            version = subprocess.run([str(new), '--version'], capture_output=True, text=True, timeout=60, env=ENV).stdout.strip()
            if not re.match(r'^20\d\d\.\d\d\.\d\d(?:\.\d+)?$', version):
                new.unlink()
                raise ValueError('it does not run')
            target = self.folder / ('yt-dlp-' + version)
            os.replace(new, target)
            (self.folder / 'sum').write_text(want)
            for old in sorted(self.folder.glob('yt-dlp-2*'), key=lambda p: p.name, reverse=True)[self.KEEP:]:
                if old.name != self.good:
                    old.unlink()
            return target.name


def vk_pick(formats, height_cap=720):
    """VK's formats -> (picture, sound, streamable). Separate DASH/HTTPS picture+sound first (the YouTube way), then a
    combined HLS stream (one download for both halves), then a combined plain MP4 (encoded once it is whole)."""
    def tall(f):
        h = f.get('height') or 0
        return 0 < h <= height_cap
    def none(c):
        return c == 'none'
    streams = [f for f in formats if f.get('format_id') and f.get('protocol') in ('https', 'http_dash_segments', 'm3u8_native')]
    pictures = [f for f in streams if not none(f.get('vcodec')) and f.get('vcodec') and none(f.get('acodec')) and tall(f)
                and str(f.get('vcodec')).startswith(('avc1', 'vp09', 'vp9', 'hvc1', 'hev1', 'av01'))]
    sounds = [f for f in streams if none(f.get('vcodec')) and f.get('acodec') and not none(f.get('acodec'))]
    if pictures and sounds:
        picture = max(pictures, key=lambda f: (f.get('height') or 0, (f.get('fps') or 30) <= 31, str(f.get('vcodec')).startswith('avc1'), f.get('tbr') or 0))
        sound = max(sounds, key=lambda f: (f.get('acodec') == 'opus', f.get('abr') or f.get('tbr') or 0))
        return picture, sound, True
    both = [f for f in streams if not none(f.get('vcodec')) and not none(f.get('acodec')) and tall(f)]
    for protocol, streamable in (('m3u8_native', True), ('https', False)):
        found = [f for f in both if f.get('protocol') == protocol]
        if found:
            f = max(found, key=lambda f: (f.get('height') or 0, f.get('tbr') or 0))
            return f, f, streamable
    raise Refused('no_formats')


def youtube_pick(formats, stream=False, height_cap=720, budget=None):
    """YouTube's formats -> (picture, sound). Separate files first, then separate streams (HLS), then both in one; `stream`
    asks for the streams first (a file is refused now and then where the stream is not); `budget` (bytes; a way out that
    is paid by the gigabyte) for the smallest file of the best height that fits into it."""
    usable = [f for f in formats if f.get('format_id') and not str(f['format_id']).endswith('-drc')]
    if budget is not None:
        usable = [f for f in usable if 0 < (f.get('filesize') or f.get('filesize_approx') or 0) < budget * .9]
    def has(f, c):
        return f.get(c) not in (None, 'none')
    def tall(f):
        return 0 < (f.get('height') or 0) <= height_cap and str(f.get('vcodec', '')).startswith(('avc1', 'vp09', 'vp9'))
    # The tallest picture up to 720 lines; at a height, 30 fps over 60 (half the decoding), H.264 over VP9.
    def best(f):
        if budget is not None:
            return f.get('height') or 0, (f.get('fps') or 30) <= 31, -(f.get('filesize') or (f.get('tbr') or 9999) * 1e4)
        return f.get('height') or 0, (f.get('fps') or 30) <= 31, str(f.get('vcodec')).startswith('avc1'), f.get('tbr') or 0
    def loud(f):
        # (An original track over a dubbed one: yt-dlp says so in language_preference.)
        return f.get('language_preference') or 0, f.get('acodec') == 'opus', f.get('abr') or f.get('tbr') or 0
    for protocol in (('m3u8_native', 'https') if stream else ('https', 'm3u8_native')):
        here = [f for f in usable if f.get('protocol') == protocol]
        if protocol == 'm3u8_native':
            here = [f for f in here if not has(f, 'vcodec') or str(f['vcodec']).startswith('avc1')]
        pictures = [f for f in here if tall(f) and not has(f, 'acodec')]
        # (A stream of sound alone carries no codec in the list: "audio only".)
        sounds = [f for f in here if f.get('vcodec') == 'none' and (has(f, 'acodec') or protocol == 'm3u8_native')]
        if protocol == 'm3u8_native' and pictures and not sounds:
            sounds = [f for f in usable if f.get('protocol') == 'https' and f.get('vcodec') == 'none' and has(f, 'acodec')]
        if pictures and sounds:
            return max(pictures, key=best), max(sounds, key=loud)
    both = [f for f in usable if f.get('protocol') in ('https', 'm3u8_native') and tall(f) and has(f, 'acodec')]
    if both:
        one = max(both, key=best)
        return one, one
    raise Refused('no_formats')


ENV = {'PATH': '/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin', 'HOME': os.environ.get('HOME', '/tmp'), 'LANG': 'en_US.UTF-8'}


def log(*words):
    print(time.strftime('%H:%M:%S'), *words, file=sys.stderr, flush=True)


def write_json(path, value):
    temp = path.with_name(path.name + '.%d.tmp' % os.getpid())
    with open(temp, 'w') as f:
        json.dump(value, f, separators=(',', ':'))
    os.replace(temp, path)


def clean_title(text):
    text = ''.join(' ' if ord(c) < 32 or 127 <= ord(c) < 160 else c for c in str(text or ''))
    return ' '.join(text.split())[:100]


def nice_fps(fps):
    """A whole frame rate of 30 or less, so that two seconds are a whole number of frames (key frames on the grid)."""
    try:
        fps = float(fps or 30)
    except (TypeError, ValueError):
        fps = 30.
    if fps > 31:
        fps /= 2
    return max(10, min(30, int(round(fps))))


def ranges(indices):
    out = []
    for k in sorted(indices):
        if out and out[-1][1] == k:
            out[-1][1] = k + 1
        else:
            out.append([k, k + 1])
    return out


NICE = 5



def spawn(argv, **kw):
    return subprocess.Popen(['/usr/bin/nice', '-n', str(NICE)] + argv, env=ENV, start_new_session=True, **kw)


def kill(p):
    if p is not None and p.poll() is None:
        try:
            os.killpg(p.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass


class Refused(Exception):
    def __init__(self, reason, detail=''):
        super().__init__(reason)
        self.reason = reason if reason in ERRORS else 'failed'
        self.detail = detail


class Video:
    def __init__(self, vid):
        self.id = vid
        self.key = vid + '-' + PROFILE
        self.state = 'resolving'
        self.error = ''
        self.title = ''
        self.duration = 0.
        self.fps = 30
        self.seg = SEG  # seconds a segment: a whole number of frames (another source may cut longer ones)
        self.formats = None  # (video format id, audio format id)
        self.have = set()
        self.used = time.time()
        self.download = None
        self.failures = 0
        self.ended = False  # an encoder reached the end: `duration` is what it made
        self.via = ''  # spare (the paid way out) or usual: all the host is told of the way
        self.bytes = {}  # by way out
        self.phase = 'lookup'  # what the host reads: lookup, download, convert, wait (between two tries), ready
        self.tries = 0  # ways tried without success since the last success
        self.last = ''  # why the last one failed
        self.next_at = 0.  # when the next one starts (unix), 0: now
        self.alias = None  # a VK page that only embeds a YouTube video: that video's id
        self.small = False  # the small picture is made beside the big one
        self.generation = 0  # the host's «try again» this one answers
        self.place = 0  # its place in the queue
        self.streamable = True  # False: a source that is encoded only once it is whole (VK's plain MP4)


class Half:
    """The picture or the sound of a download (or both in one stream): one file, one yt-dlp at a time."""
    def __init__(self, path):
        self.path = path
        self.fmt = None
        self.process = None
        self.done = False
        self.got = 0
        self.want = 0  # its size as the site says it, 0: not known
        self.moved = 0.  # when it last grew
        self.fresh = True  # nothing yet from the running process
        self.stuck = 0  # tries in a row that brought nothing
        self.words = []

    def part(self):
        return self.path.with_name(self.path.name + '.part')

    def size(self):
        for p in (self.part(), self.path):
            try:
                return p.stat().st_size
            except OSError:
                pass
        return 0

    def clear(self):
        for p in self.path.parent.glob(self.path.name + '*'):
            p.unlink(missing_ok=True)
        self.done, self.got = False, 0

    def open(self):
        """The file as it is now, still growing or whole; None while there is none."""
        for p in (self.part(), self.path):
            try:
                return open(p, 'rb')
            except OSError:
                pass
        return None


class Download:
    """The picture and the sound, each from its own yt-dlp, into the cache at full speed. A half that is refused, breaks
    off or stands still goes on from where it is by the next way (Fetcher.ways); `complete` once both are whole, `failed`
    with a `reason` once every way has been tried. `epoch` counts the times a half had to start again in another format:
    an encoder that read the old bytes stops then."""
    def __init__(self, fetcher, video):
        self.f, self.v = fetcher, video
        self.dir = fetcher.cache / 'src' / video.id
        self.dir.mkdir(parents=True, exist_ok=True)
        self.files = [self.dir / 'v.src', self.dir / 'a.src']
        self.processes = [None, None]
        self.complete = self.failed = self.stopped = False
        self.reason, self.epoch, self.halves = '', 0, []
        if video.formats == ('plex', 'plex'):
            # A local NAS path, or an http URL of the file on Plex (kept a string: Path() would fold its '//').
            src = video.plex_file if str(video.plex_file).startswith('http') else Path(video.plex_file)
            self.files = [src, src]
            self.complete = True
            return
        self.done = self.dir / 'complete'
        if video.formats == ('local', 'local'):
            # A test source (--local): already whole.
            for f, ext in zip(self.files, ('v', 'a')):
                shutil.copyfile(Path(fetcher.a.local) / ('%s.%s' % (video.id, ext)), f)
            self.done.write_text('ok')
            self.complete = True
            return
        kept = self.kept()
        if self.done.exists() and self.files[0].exists():
            if kept.get('one') or not self.files[1].exists():
                self.files = [self.files[0], self.files[0]]
            self.complete = True
            return
        self.shape(video.formats, kept)
        threading.Thread(target=self.work, daemon=True).start()

    # ---- which files, which formats
    def kept(self):
        """The formats the files in the cache are of: only the same format goes on where it stopped."""
        try:
            return json.loads((self.dir / 'formats.json').read_text())
        except (OSError, ValueError):
            return {}

    def shape(self, formats, kept=None):
        """Halves for these formats. The files of the same formats stay as they are; others start again."""
        one = formats[0] == formats[1]
        before = {h.path.name: h for h in self.halves}
        if self.halves and (len(self.halves) == 1) != one:
            for h in self.halves:
                kill(h.process)
                h.clear()
            before, self.epoch = {}, self.epoch + 1
        paths = [self.dir / 'v.src', self.dir / 'a.src']
        self.files = [paths[0], paths[0]] if one else paths
        halves = []
        for path, fmt in zip(paths[:1] if one else paths, formats):
            h = before.get(path.name) or Half(path)
            if h.fmt is None and kept is not None:
                if kept.get(path.name) == fmt and kept.get('one', False) == one:
                    h.done = path.exists()
                else:
                    h.clear()
                h.got = h.size()
            elif h.fmt != fmt and not h.done:
                if h.size():
                    self.epoch += 1
                h.clear()
            if not (h.done and h.fmt):
                h.fmt = fmt
            halves.append(h)
        self.halves = halves
        try:
            write_json(self.dir / 'formats.json', dict({h.path.name: h.fmt for h in halves}, one=one))
        except OSError:
            pass

    # ---- the work: one thread watches both halves
    def work(self):
        try:
            self.ladder()
        except Exception as e:
            log(self.v.id, 'download broke:', type(e).__name__, str(e)[:160])
            self.give_up('download_failed')
        for h in self.halves:
            if self.stopped:
                kill(h.process)

    def give_up(self, reason):
        for h in self.halves:
            kill(h.process)
        self.reason = reason or 'download_failed'
        self.failed = True

    def ladder(self):
        v, f, step, pause, tried = self.v, self.f, 0, 0., {}
        while not self.stopped:
            idle = [h for h in self.halves if not h.done and h.process is None]
            if idle and pause <= time.monotonic():
                ways = f.ways(v.id)  # (asked each time: a way out that let us down rests, and is not in it)
                if step >= max(TRIES, len(ways)):
                    return self.give_up(v.last)
                way = f.choose(ways, tried)
                step += 1
                v.next_at = 0.
                try:
                    self.launch(way, first=step == 1)
                except Refused as r:
                    if r.reason in FINAL:
                        log(v.id, 'refused while downloading:', r.reason, r.detail.replace('\n', ' | ')[-160:])
                        return self.give_up(r.reason)
                    self.trouble(way, r.reason, r.detail, blame=False)
                    pause = self.pause(step, len(ways))
                    continue
            now = time.monotonic()
            for h in self.halves:
                if h.process is None:
                    continue
                size = h.size()
                if size != h.got:
                    v.bytes[h.way.exit.name] = v.bytes.get(h.way.exit.name, 0) + max(0, size - h.got)
                    h.got, h.moved = size, now
                    v.via = 'spare' if h.way.exit.paid else 'usual'
                    if h.fresh:
                        h.fresh, h.stuck = False, 0
                        v.phase = 'download'
                code = h.process.poll()
                if code is None:
                    if now - h.moved > (STARTUP if h.fresh else STALL):
                        kill(h.process)
                        h.process.wait()
                        h.process = None
                        self.trouble(h.way, 'stalled', '%s stood still at %d kB' % (h.path.name, h.got // 1000))
                        pause = self.pause(step, len(f.ways(v.id)))
                    continue
                h.reader.join(2)
                h.process = None
                if self.stopped:
                    return
                if code == 0 and h.path.exists() and h.path.stat().st_size > 0:
                    h.done, h.got = True, h.path.stat().st_size
                    f.tools.worked(h.way.tool)
                    h.way.exit.worked(h.way.session)
                    v.last, v.tries, step = '', 0, 1 if step else 0
                    tried.clear()
                else:
                    words = ' | '.join(h.words)[-300:]
                    self.trouble(h.way, trouble(words, f.site(v.id)), words or 'yt-dlp ended with code %s without a word' % code)
                    pause = self.pause(step, len(f.ways(v.id)))
            if self.halves and all(h.done for h in self.halves):
                self.done.write_text('ok')
                self.complete = True
                f.changed = True
                log(v.id, 'download whole: %.1f MB (%s)' % (sum(h.got for h in self.halves) / 1e6, ', '.join('%s %.1f' % (k, n / 1e6) for k, n in v.bytes.items())))
                return
            time.sleep(0.1)

    def pause(self, step, ways):
        """The first round of ways follows at once; after it, longer and longer."""
        wait = 0. if step < ways else min(20., 2. * 1.6 ** (step - ways))
        self.v.next_at = time.time() + wait if wait else 0.
        if wait:
            self.v.phase = 'wait'
        return time.monotonic() + wait

    def trouble(self, way, reason, words, blame=True):
        if blame and reason in ('site_refused', 'bot_check', 'unreachable', 'timeout', 'stalled'):
            way.exit.refused(way.session, reason)
        self.v.tries += 1
        self.v.last = reason
        self.f.changed = True
        self.f.forget(self.v.id, way)
        log(self.v.id, 'download trouble (%s, try %d): %s: %s' % (way, self.v.tries, reason, words.replace('\n', ' | ')[-220:]))

    def launch(self, way, first=False):
        """Start the missing halves by this way, each from where its file is."""
        v, f = self.v, self.f
        # The first try uses the answer the facts came with (YouTube counts requests per address; the addresses in it live
        # for hours). Later ones ask afresh.
        info, facts, way = f.answer(v.id, way, fresh=not first)
        if self.stopped:
            return
        formats = facts[3]
        known = {str(x.get('format_id')): x for x in info.get('formats') or []}
        # A half that is coming, whole, or begun and still moving on with each try keeps its format; only the others change.
        running = {h.path.name for h in self.halves if h.process is not None or h.done or h.size() and h.stuck < 3 and h.fmt in known}
        if running and (len(self.halves) == 1) == (formats[0] == formats[1]):
            keep = {h.path.name: h.fmt for h in self.halves}
            formats = tuple(keep[n] if n in running else fmt for n, fmt in zip(('v.src', 'a.src'), formats))
        self.shape(formats)
        file = self.dir / 'info.json'
        file.write_bytes(json.dumps(info).encode())
        if way.exit.paid:
            sizes = [(known.get(h.fmt) or {}).get('filesize') or math.inf for h in self.halves if not h.done and h.process is None]
            have = sum(h.size() for h in self.halves if not h.done and h.process is None)
            if sum(sizes) - have > way.exit.left_for(v.id) * .95:
                raise Refused('download_failed', 'too large for the way out "%s"' % way.exit.name)
        for i, h in enumerate(self.halves):
            if h.done or h.process is not None:
                continue
            x = known.get(h.fmt) or {}
            h.want = int(x.get('filesize') or x.get('filesize_approx') or 0)
            h.stuck += 1
            h.way, h.words, h.fresh, h.moved, h.got = way, [], True, time.monotonic(), h.size()
            h.process = spawn([way.tool, '--ignore-config'] + yt_dlp_args(f.a, f.site(v.id), way.proxy) + way.extra +
                              ['--no-playlist', '--no-warnings', '--continue', '--no-mtime', '--no-progress', '--socket-timeout', '10', '--retries', '1',
                               '--fragment-retries', '3', '--max-filesize', '3G', '-f', h.fmt, '-o', str(h.path), '--load-info-json', str(file)],
                              stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
            h.reader = threading.Thread(target=self.listen, args=(h, h.process), daemon=True)
            h.reader.start()
            self.processes[i] = h.process
            if len(self.halves) == 1:
                self.processes = [h.process, h.process]
        if self.stopped:
            self.stop()

    @staticmethod
    def listen(h, p):
        words = h.words
        with p.stderr:
            for line in p.stderr:
                words.append(line.decode('utf-8', 'replace').strip())
                del words[:-6]

    # ---- what the encoder and the plan ask
    def running(self, i):
        """More may still come into file i."""
        return not (self.complete or self.failed or self.stopped)

    def half(self, i):
        return self.halves[min(i, len(self.halves) - 1)] if self.halves else None

    def whole(self, i):
        h = self.half(i)
        return self.complete or (h is not None and h.done)

    def share(self):
        """How much of it is there, 0..1; None while the sizes are not known."""
        if self.complete:
            return 1.
        want = sum(h.want or h.got if h.done else h.want for h in self.halves)
        if not want or any(not h.want and not h.done for h in self.halves):
            return None
        return min(.99, sum(h.got for h in self.halves) / want)

    def stop(self):
        self.stopped = True
        for h in self.halves:
            kill(h.process)


class Run:
    """One ffmpeg from segment k0 on: picture segments by its segment muxer, sound as Ogg Opus on its output, cut here."""
    def __init__(self, fetcher, video, k0, limit=None):
        self.f, self.v, self.k0, self.limit = fetcher, video, k0, limit
        self.next = k0  # the next segment this run will publish
        self.serial = random.getrandbits(31)
        self.tmp = fetcher.cache / 'tmp' / ('%s-%d' % (video.key, self.serial))
        self.tmp.mkdir(parents=True, exist_ok=True)
        self.out = fetcher.cache / 'public' / video.key
        self.out.mkdir(parents=True, exist_ok=True)
        self.done_v, self.done_a, self.done_l = set(), set(), set()
        self.small = video.small
        self.stopped = False
        self.ended = None  # the return code once it is over
        self.started = time.time()
        self.last_progress = time.monotonic()
        self.first = None  # seconds to its first published segment
        dl = video.download
        self.dl, self.epoch = dl, getattr(dl, 'epoch', 0)
        pipes = not dl.complete
        self.seg = seg = video.seg
        # The run's first sample; a segment's sound is the packets from its edge to the next one's (whole 20 ms
        # packets: where seg*RATE is not a multiple of them, each segment starts at the packet nearest its time).
        self.s0 = round(k0 * seg * RATE)
        start = k0 * seg
        a = fetcher.a
        argv = [a.ffmpeg, '-nostdin', '-hide_banner', '-v', 'error']
        fds = []
        sound_skip = []
        if pipes:
            # While the download is still coming: the growing files through pipes (ffmpeg would otherwise look for the end
            # of a file that is not there yet). A pipe cannot be seeked: what is made already is read again and dropped.
            for i in range(2):
                r, w = os.pipe()
                fds.append((r, w))
                argv += ['-i', 'pipe:%d' % r]
            sound_skip = ['-ss', '%.3f' % start] if start > 0 else []
        else:
            # (No -ss at 0: ffmpeg 9 seeking an AAC source to 0 drops its first 21 ms, measured: the sound runs early.)
            # The sound is seeked a second early and cut exactly on its output: an input seek of a sound lands up to
            # a frame late (measured on the sync source: -ss 6 put every click 16 ms early and lost the first one).
            v_src, a_src = dl.files
            plex_in = getattr(video, 'plex_in', [])
            argv += (['-ss', '%.3f' % start] if start > 0 else []) + getattr(video, 'plex_hw', []) + plex_in + ['-i', str(v_src)]
            pre = max(0., start - 1.)
            argv += (['-ss', '%.3f' % pre] if pre > 0 else []) + plex_in + ['-i', str(a_src)]
            sound_skip = ['-ss', '%.3f' % (start - pre)] if start > 0 else []
        until = ['-t', '%.3f' % (limit * seg)] if limit else []
        picture_skip = sound_skip if pipes else []
        gop = 'expr:gte(t,n_forced*%g)' % seg
        look = getattr(video, 'plex_filter', None) or "scale=w='min(1280,iw)':h='min(720,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2,fps=%d,format=yuv420p" % video.fps
        if self.small:
            argv += ['-filter_complex', '[0:v:0]' + look + ",split=2[big][mid];[mid]scale=w='min(640,iw)':h='min(360,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2[small]"]

        def picture(source, kbps, threads, name):
            return picture_skip + until + source + ['-an', '-sn', '-dn', '-map_metadata', '-1',
                 '-c:v', 'libvpx', '-deadline', 'realtime', '-cpu-used', str(a.cpu_used), '-threads', str(threads),
                 '-b:v', '%dk' % kbps, '-maxrate', '%dk' % int(kbps * 1.4), '-bufsize', '%dk' % int(kbps * 2),
                 '-force_key_frames', gop, '-auto-alt-ref', '0', '-lag-in-frames', '0',
                 '-f', 'segment', '-segment_format', 'webm', '-segment_time', '%g' % seg, '-segment_start_number', str(k0), '-reset_timestamps', '1',
                 '-segment_list', str(self.tmp / (name + '.csv')), '-segment_list_type', 'csv', str(self.tmp / (name + '%05d.webm'))]
        if self.small:
            argv += picture(['-map', '[small]'], a.small_kbps, 1, 'l') + picture(['-map', '[big]'], a.video_kbps, a.threads, 'v')
        else:
            argv += picture(['-map', '0:v:0', '-vf', look], a.video_kbps, a.threads, 'v')
        argv += (sound_skip + until + ['-map', ('1:%d' % video.plex_audio) if getattr(video, 'plex_audio', None) is not None else '1:a:0', '-vn', '-sn', '-dn', '-map_metadata', '-1', '-af', 'aresample=%d' % RATE, '-ac', '2', '-ar', str(RATE),
                 '-c:a', 'libopus', '-b:a', '%dk' % a.audio_kbps, '-frame_duration', '20', '-application', 'audio', '-f', 'ogg', 'pipe:1'])
        with open(self.tmp / 'ffmpeg.log', 'wb') as errors:
            self.p = spawn(argv, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=errors, pass_fds=[r for r, _ in fds])
        for i, (r, w) in enumerate(fds):
            os.close(r)
            threading.Thread(target=self.pump, args=(i, w), daemon=True).start()
        self.cutter = threading.Thread(target=self.sound, daemon=True)
        self.cutter.start()
        threading.Thread(target=self.pictures, daemon=True).start()
        log(video.id, 'encoder from segment', k0, '(pipes)' if pipes else '(cache)', 'limit %d' % limit if limit else '')

    def pump(self, i, w):
        """Feed ffmpeg a source file as yt-dlp writes it, over every new try of the download; the end when that half is
        whole and all of it is read."""
        dl, src, at = self.dl, None, 0
        try:
            with os.fdopen(w, 'wb') as out:
                while not self.stopped:
                    whole = dl.whole(i)  # (asked before the read: what comes after it is read in the next round)
                    going = dl.running(i)
                    half = dl.half(i)
                    if src is None:
                        src = half.open() if half else open(dl.files[i], 'rb') if whole else None
                    if src is not None:
                        # yt-dlp may start the file afresh (the site does not resume): the same bytes come again, so read by place.
                        src.seek(at)
                        block = src.read(1 << 18)
                        if block:
                            out.write(block)
                            at += len(block)
                            continue
                    if whole or not going:
                        break
                    if half and src is not None and not self.same(half, src):
                        src.close()
                        src = None
                    time.sleep(0.05)
        except (BrokenPipeError, OSError):
            pass
        finally:
            if src is not None:
                src.close()

    @staticmethod
    def same(half, src):
        """The open file is still the one on the disk (a new try may have made a new one)."""
        mine = os.fstat(src.fileno()).st_ino
        for p in (half.part(), half.path):
            try:
                return p.stat().st_ino == mine
            except OSError:
                pass
        return True

    def sound(self):
        """Ogg Opus from ffmpeg, cut at the segments' edges (Run.edge), each segment written as an .opk."""
        stream, preskip, packets, k = self.p.stdout, None, [], self.k0
        pending = b''
        headers = 0
        try:
            while True:
                head = stream.read(27)
                if len(head) < 27 or head[:4] != b'OggS':
                    break
                lacing = stream.read(head[26])
                body = stream.read(sum(lacing))
                at = 0
                for n in lacing:
                    pending += body[at:at + n]
                    at += n
                    if n < 255:
                        if headers < 2:
                            if headers == 0 and pending[:8] == b'OpusHead':
                                preskip = struct.unpack_from('<H', pending, 10)[0]
                            headers += 1
                        else:
                            packets.append(pending)
                            if len(packets) == self.edge(k + 1) - self.edge(k):
                                self.write_sound(k, packets, preskip)
                                packets, k = [], k + 1
                        pending = b''
            # The last, shorter segment only when the encoder reached the end (a stopped one's would be cut short).
            if packets and self.p.wait() == 0 and not self.stopped:
                self.write_sound(k, packets, preskip)
        except Exception as e:  # a broken stream ends the run; the scheduler starts another
            log(self.v.id, 'sound cut failed:', type(e).__name__, str(e)[:120])
        finally:
            stream.close()

    def edge(self, k):
        """The run's packet that segment k's sound starts with."""
        return round((k * self.seg * RATE - self.s0) / PACKET)

    def write_sound(self, k, packets, preskip):
        if self.limit and k >= self.k0 + self.limit:
            return
        start = self.s0 + self.edge(k) * PACKET - (preskip or 0)  # the first sample of the first packet, in the video's samples
        body = struct.pack('<4sIIqqIHHI', b'RSO1', k, self.serial, start, self.s0, RATE, 2, PACKET, len(packets))
        body += b''.join(struct.pack('<H', len(p)) + p for p in packets)
        self.publish('a%05d.opk' % k, body=body)
        self.done_a.add(k)
        self.f.made(self, k)

    def pictures(self):
        """The segment muxer's list says when a picture segment is whole."""
        kinds = [['l', self.done_l, 0]] * self.small + [['v', self.done_v, 0]]
        while True:
            over = self.p.poll() is not None
            for kind in kinds:
                letter, done, seen = kind
                try:
                    lines = (self.tmp / (letter + '.csv')).read_text().splitlines()
                except FileNotFoundError:
                    lines = []
                for line in lines[seen:]:
                    name = line.split(',')[0]
                    m = re.match(r'^%s(\d{5})\.webm$' % letter, name)
                    if m:
                        k = int(m.group(1))
                        if not self.limit or k < self.k0 + self.limit:
                            self.publish(name, source=self.tmp / name)
                            done.add(k)
                            self.f.made(self, k)
                kind[2] = len(lines)
            if over:
                break
            time.sleep(0.1)
        self.ended = self.p.wait()
        self.cutter.join(10)
        self.f.run_over(self)

    def publish(self, name, body=None, source=None):
        target = self.out / name
        if target.exists():
            if source:
                source.unlink(missing_ok=True)
            return
        if source:
            os.chmod(source, 0o644)
            os.replace(source, target)
        else:
            temp = self.tmp / (name + '.tmp')
            temp.write_bytes(body)
            os.chmod(temp, 0o644)
            os.replace(temp, target)

    def stop(self):
        self.stopped = True
        kill(self.p)


def byte_range(header, total):
    """One 'bytes=a-b' or 'bytes=a-' of a file -> (start, end), () when it lies outside, None for anything else (all of it)."""
    m = re.match(r'^bytes=(\d{1,12})-(\d{0,12})$', header.strip()) if isinstance(header, str) else None
    if not m:
        return None
    start = int(m.group(1))
    end = min(total, int(m.group(2)) + 1) if m.group(2) else total
    return (start, end) if start < end else ()


class UploadPacer:
    """One schedule for all GET bodies. Only reserving a chunk takes the lock."""
    def __init__(self, mbps):
        self.rate = mbps * 125000  # decimal megabits/s to bytes/s
        self.chunk = max(1, int(min(16384, self.rate * .02)))
        self.next = 0.
        self.lock = threading.Lock()

    def write(self, stream, data):
        if not self.rate:
            stream.write(data)
            return
        view = memoryview(data)
        for offset in range(0, len(data), self.chunk):
            block = view[offset:offset + self.chunk]
            with self.lock:
                now = time.monotonic()
                when = max(now, self.next)
                self.next = when + len(block) / self.rate
            if when > now:
                time.sleep(when - now)
            stream.write(block)


class Fetcher:
    def __init__(self, a):
        self.a = a
        self.plex = PlexLibrary(getattr(a, "plex_env", None), getattr(a, "plex_read_files", False), getattr(a, "plex_sections", None))
        self.screen = Path(a.screen_dir)
        self.cache = Path(a.cache)
        for d in (self.screen, self.cache / 'public', self.cache / 'tmp', self.cache / 'src'):
            d.mkdir(parents=True, exist_ok=True)
        os.chmod(self.screen, 0o700)
        shutil.rmtree(self.cache / 'tmp', ignore_errors=True)
        (self.cache / 'tmp').mkdir()
        self.videos = {}  # id -> Video
        self.wanted = []  # [(id, screen, from)]
        self.lock = threading.RLock()
        self.run = None
        self.turn = 0  # round-robin tie breaker for screens with equal buffers
        self.handoff = None  # the ready job that displaced a stalled encoder
        self.resolving = set()
        self.stop = threading.Event()
        self.changed = True
        self.last_written = 0.
        self.times = {}  # id -> when it went on the screen, for the log's time to first segments
        self.streamable = {}  # id -> False for a source encoded only once it is whole
        self.infos = {}  # id -> (when, the way's name, yt-dlp's answer): its downloads use the answer instead of asking again
        self.asking = threading.Lock()
        self.alias = {}  # a VK page that embeds a YouTube video -> that video's id
        self.tools = Tools(a)
        self.exits = read_exits(a, self.cache / 'traffic.json')
        self.checking = False
        self.cards = Cards(self, sys.modules[Fetcher.__module__]) if Cards else None
        self.roomy = True  # the disk and the cache's cap leave room to make the queue ready whole

    # ---- the world's side
    def read_requests(self):
        try:
            data = json.loads((self.screen / 'requests.json').read_text())
            wanted, places, agains = [], {}, {}
            for w in data.get('videos', [])[:200]:
                vid = w.get('id') if isinstance(w, dict) else None
                if isinstance(vid, str) and ID.match(vid):
                    k = w.get('from')
                    wanted.append((vid, w.get('screen') is True, k if isinstance(k, int) and 0 <= k < 100000 else None))
                    place, again = w.get('place'), w.get('again')
                    places[vid] = min(places.get(vid, 9999), place if type(place) is int and 0 <= place < 9999 else 9999)
                    agains[vid] = max(agains.get(vid, 0), again if type(again) is int and 0 <= again < 1 << 31 else 0)
            if self.cards:
                only = data.get('cards')
                self.cards.wished = [v for v in only[:60] if isinstance(v, str) and ID.match(v) and not v.startswith('plex')] if isinstance(only, list) else []
        except FileNotFoundError:
            wanted, places, agains = [], {}, {}
        except Exception as e:
            log('requests.json unreadable:', type(e).__name__)
            return
        with self.lock:
            if wanted != self.wanted:
                log('wanted:', ' '.join('%s%s' % (v, '@%s' % k if s else '') for v, s, k in wanted) or '-')
                for vid, screen, _ in wanted:
                    if screen and not any(v == vid and s for v, s, _ in self.wanted):
                        self.times[vid] = time.time()
                self.wanted = wanted
                self.changed = True
            now = time.time()
            for vid, _, _ in wanted:
                if vid not in self.videos:
                    self.videos[vid] = Video(vid)
                    self.load_made(self.videos[vid])
                v = self.videos[vid]
                v.used, v.place = now, places.get(vid, 9999)
                if agains.get(vid, 0) > v.generation:
                    self.again(v, agains[vid])

    def again(self, v, generation):
        """The host's «try again»: everything known of a failed video is dropped, what is made of it stays."""
        v.generation = generation
        if v.state != 'error':
            return
        log(v.id, 'the host asks to try again')
        if v.download:
            v.download.stop()
        v.download, v.state, v.error, v.failures, v.tries, v.last, v.next_at, v.phase = None, 'resolving', '', 0, 0, '', 0., 'lookup'
        self.infos.pop(v.id, None)
        self.changed = True

    def load_made(self, v):
        if getattr(self.a, 'small_kbps', 0) and not v.id.startswith('plex'):
            v.small, v.key = True, v.id + '-v2'
        folder = self.cache / 'public' / v.key
        if folder.is_dir():
            names = {p.name for p in folder.iterdir()}
            v.have = {int(n[1:6]) for n in names if n.startswith('v') and n.endswith('.webm') and 'a%s.opk' % n[1:6] in names
                      and (not v.small or 'l' + n[1:] in names)}

    def write_status(self, force=False):
        now = time.time()
        with self.lock:
            if not force and not self.changed and now - self.last_written < 2:
                return
            videos = {}
            for vid, _, _ in self.wanted:
                if vid in videos:
                    continue  # multiple rooms, one set of published segments
                v = self.videos.get(vid)
                if not v:
                    continue
                entry = {'state': v.state, 'title': v.title, 'phase': self.phase(v), 'tries': v.tries, 'last': v.last, 'via': v.via}
                if v.next_at > now:
                    entry['next'] = int(v.next_at - now + .99)
                share = v.download.share() if v.state == 'ready' and hasattr(v.download, 'share') else None
                if share is not None:
                    entry['pct'] = int(share * 100)
                if v.state == 'error':
                    entry['error'] = v.error
                elif v.state == 'ready':
                    entry.update(duration=v.duration, key=v.key, seg=v.seg, have=ranges(v.have)[:64], small=v.small)
                videos[vid] = entry
            body = {'films': self.plex.catalog(), 'schema': 2, 'alive': now, 'base': self.a.base_url, 'bases': getattr(self.a, 'base_urls', None) or [], 'videos': videos, 'sources': ['youtube', 'vk']}
            if any(e.paid and e.spent() for e in self.exits['youtube']):
                body['spare_used'] = True
            if self.cards:
                body['cards'] = self.cards.told()
            self.changed = False
            self.last_written = now
        write_json(self.screen / 'status.json', body)

    def phase(self, v):
        if v.state != 'ready':
            return v.phase if v.state == 'resolving' else 'error'
        if v.duration and len(v.have) >= self.segments(v):
            return 'ready'
        if v.phase == 'wait' and v.next_at > time.time():
            return 'wait'
        if self.run and self.run.v is v and v.have:
            return 'convert'
        d = v.download
        return 'download' if d and not d.complete else 'convert' if self.run and self.run.v is v else 'queued'

    # ---- the ways to a video
    def site(self, vid):
        """The id the site knows it by: a VK page that only embeds a YouTube video is that YouTube video."""
        return self.alias.get(vid, vid)

    def ways(self, vid):
        """In the order they are tried. Every one is a plain use of yt-dlp without an account; only ways out the config names.
        First each way out once, in the config's order; then a fresh round with everything yt-dlp knows by the main ordinary
        one, and one more address of a paid one. A paid one is for the video on the screen and the next one only."""
        source = 'vk' if is_vk(self.site(vid)) else 'youtube'
        tools = self.tools.all()
        newest, names = tools[0], {}
        exits = []
        for e in self.exits[source]:
            if e.paid:
                names[e] = e.sessions(e.tag(vid), 2) if e.ready() and self.near(vid) and e.left_for(vid) > 2e6 else []
                exits += [e] if names[e] else []
            else:
                exits.append(e)
        plain = sorted((e for e in exits if not e.paid), key=lambda e: not e.ready())  # a resting one after the others
        order = sorted(exits, key=lambda e: not e.paid and not e.ready())
        out = [Way('first', newest, e, session=names[e][0] if e.paid else '') for e in order]
        if plain:
            main, player = plain[0], lambda clients: ['--extractor-args', 'youtube:player_client=' + clients]
            out += [Way('fresh', newest, main), Way('stream', newest, main, stream=True)]
            out += [Way('new address', newest, e, session=names[e][1]) for e in order if e.paid and len(names[e]) > 1]
            if source == 'youtube':
                out += [Way('web', newest, main, player('web_embedded,web_safari')), Way('tv', newest, main, player('tv,mweb,android_vr'), stream=True)]
            out += [Way('older yt-dlp', t, main) for t in tools[1:2]]
        return out

    def near(self, vid):
        """On a screen, or the next in the queue after it."""
        with self.lock:
            if any(v == vid and s for v, s, _ in self.wanted):
                return True
            now = max((self.videos[v].place for v, s, _ in self.wanted if s and v in self.videos), default=-1)
            queued = [(self.videos[v].place, v) for v, s, _ in self.wanted if not s and v in self.videos and self.videos[v].state != 'error']
            following = [x for x in queued if x[0] > now] or queued
            return bool(following) and min(following)[1] == vid

    @staticmethod
    def choose(ways, tried):
        """The first of the ways used least so far (the list changes when a way out rests); it counts as used."""
        way = min(ways, key=lambda w: tried.get(str(w), 0))
        tried[str(way)] = tried.get(str(way), 0) + 1
        return way

    def forget(self, vid, way):
        kept = self.infos.get(vid)
        if kept and kept[1] is way:
            self.infos.pop(vid, None)

    def answer(self, vid, way, fresh=False):
        """yt-dlp's answer about a video -> (info, facts, the way it came by: its files are fetched by that same way, for
        the site ties their addresses to it). Refused with why it cannot be had."""
        when, by, info = self.infos.get(vid, (0, way, None))
        if info is None or fresh or time.monotonic() - when > 3000:
            by = way
            try:
                info, by = self.ask(vid, way)
            except Refused as r:
                if r.reason in ('unreachable', 'timeout', 'bot_check'):
                    way.exit.refused(way.session, r.reason)
                elif r.reason == 'geo_blocked' and way.exit.paid:
                    raise Refused('unavailable', 'not in the country of the way out "%s"' % way.exit.name)
                raise
            self.infos = {vid: (time.monotonic(), by, info), **{k: x for k, x in list(self.infos.items())[:11] if k != vid}}
        return info, self.judge(self.site(vid), info, stream=by.stream, name=vid, budget=by.exit.left_for(vid) if by.exit.paid else None), by

    # ---- facts
    def resolve(self, v):
        try:
            if v.id in self.plex.catalog():
                try:
                    v.plex_file, duration, v.plex_audio = self.plex.source(v.id)
                except ValueError as e:
                    raise Refused('plex_unsupported' if 'Dolby Vision' in str(e) else 'plex_unavailable')
                v.plex_hw, v.plex_filter = self.plex.video_options(v.id)
                v.plex_in = self.plex.input_options()
                facts = (clean_title(self.plex.catalog()[v.id]), duration, 24, ('plex', 'plex'))
            elif v.id.startswith('plex'):   # the catalogue is not read yet (just started) or the film has left it
                raise Refused('plex_unavailable')
            else:
                facts = self.look_up(v)
            with self.lock:
                v.title, v.duration, v.fps, v.formats = facts
                v.tries, v.last, v.next_at, v.phase = 0, '', 0., 'queued'
                v.streamable = self.streamable.pop(v.id, True)
                v.state = 'ready'
                self.changed = True
            log(v.id, 'facts: %r, %.0f s, formats %s, %d fps' % (v.title, v.duration, '+'.join(v.formats), v.fps))
        except Refused as r:
            log(v.id, 'refused:', r.reason, r.detail.replace('\n', ' | ')[-200:])
            with self.lock:
                v.state, v.error = 'error', r.reason
                self.changed = True
        except Exception as e:
            log(v.id, 'facts failed:', type(e).__name__, str(e)[:200])
            with self.lock:
                v.state, v.error = 'error', 'failed'
                self.changed = True
        finally:
            with self.lock:
                self.resolving.discard(v.id)

    def look_up(self, v):
        """The facts, by the first way that gives them: a refusal that another way may not meet is tried again."""
        ways, step, tried, said = None, 0, {}, {}
        while True:
            try:
                ways = self.ways(v.id)
                return self.facts(v.id, self.choose(ways, tried), fresh=step > 0)
            except Refused as r:
                step += 1
                said[r.reason] = said.get(r.reason, 0) + 1
                # A video the site calls gone or for accounts only is asked for twice more, not for minutes.
                gone = r.reason in ('unavailable', 'login_required', 'no_formats') and said[r.reason] >= 3
                if r.reason in FINAL or gone or step >= len(ways) + 3 or self.stop.is_set() or not any(x == v.id for x, _, _ in self.wanted):
                    raise
                wait = 0. if step < len(ways) else 3. * (step - len(ways) + 1)
                log(v.id, 'lookup trouble (try %d): %s: %s' % (step, r.reason, r.detail.replace('\n', ' | ')[-200:]))
                with self.lock:
                    v.tries, v.last, v.phase, v.next_at = step, r.reason, 'wait' if wait else 'lookup', time.time() + wait if wait else 0.
                    self.changed = True
                self.stop.wait(wait)
                v.phase = 'lookup'

    def facts(self, vid, way=None, fresh=True):
        if self.a.local and (Path(self.a.local) / (vid + '.json')).is_file():
            # A test source: <local>/<id>.json (title, duration, fps), <id>.v and <id>.a.
            facts = json.loads((Path(self.a.local) / (vid + '.json')).read_text())
            return clean_title(facts['title']), float(facts['duration']), nice_fps(facts.get('fps')), ('local', 'local')
        return self.answer(vid, way or self.ways(vid)[0], fresh)[1]

    def ask(self, vid, way):
        """One run of yt-dlp -J by this way -> its answer and the way (another one for a VK page that embeds a YouTube video)."""
        site = self.site(vid)
        p = spawn([way.tool, '--ignore-config'] + yt_dlp_args(self.a, site, way.proxy) + way.extra + ['--no-playlist', '--no-warnings', '--socket-timeout', '15', '-J', '--', source_url(site)],
                  stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        try:
            out, err = p.communicate(timeout=50)
        except subprocess.TimeoutExpired:
            kill(p)
            p.communicate()
            raise Refused('timeout', 'no answer in 50 s')
        text = err.decode('utf-8', 'replace')
        if p.returncode != 0:
            if is_vk(site) and self.embed(vid, text):
                return self.ask(vid, self.ways(vid)[0])
            for pattern, reason in (VK_REFUSALS if is_vk(site) else []) + REFUSALS:
                if pattern.search(text):
                    raise Refused(reason, text[-300:])
            # (No connection is the way's trouble, never the video's.)
            network = trouble(text, site)
            raise Refused(network if network in ('unreachable', 'site_refused') else 'unavailable' if 'ERROR' in text else 'download_failed', text[-300:] or 'yt-dlp ended with code %s without a word' % p.returncode)
        info = json.loads(out)
        if is_vk(site) and (info.get('extractor_key') == 'Youtube' or info.get('_type') in ('url', 'url_transparent')):
            known = info.get('id') if info.get('extractor_key') == 'Youtube' else None
            if self.embed(vid, 'youtu.be/%s' % known if known else str(info.get('url'))):
                return self.ask(vid, self.ways(vid)[0])
        return info, way

    def embed(self, vid, text):
        """The YouTube video a VK page embeds, taken by its id alone (its address is built here again)."""
        m = YOUTUBE_EMBED.search(text)
        if not m:
            return False
        self.alias[vid] = m.group(1)
        log(vid, 'is the YouTube video', m.group(1))
        return True

    def judge(self, vid, info, stream=False, name=None, budget=None):
        """yt-dlp's facts of a video -> (title, duration, fps, (picture, sound)), or Refused."""
        title = clean_title(info.get('title'))
        if is_vk(vid) and ((info.get('extractor_key') or 'VK') != 'VK' or info.get('_type') in ('url', 'url_transparent', 'playlist')):
            raise Refused('unavailable', 'not a VK video: %s' % info.get('extractor_key'))
        live = info.get('live_status')
        if info.get('is_live') or live in ('is_live', 'post_live'):
            raise Refused('live')
        if live == 'is_upcoming':
            raise Refused('upcoming')
        if (info.get('age_limit') or 0) >= 18:
            raise Refused('age_restricted')
        availability = info.get('availability')
        if availability == 'private':
            raise Refused('private')
        if availability in ('premium_only', 'subscriber_only', 'needs_auth'):
            raise Refused('members_only')
        duration = float(info.get('duration') or 0)
        if duration <= 0:
            raise Refused('unavailable')
        if duration > self.a.max_minutes * 60:
            raise Refused('too_long')
        if is_vk(vid):
            formats = info.get('formats') or []
            streams = [f for f in formats if f.get('protocol') == 'm3u8_native']
            picture, sound, streamable = vk_pick(streams if stream and any(f.get('vcodec') != 'none' and f.get('acodec') != 'none' for f in streams) else formats)
            self.streamable[name or vid] = streamable
            return title, duration, nice_fps(picture.get('fps')), (str(picture['format_id']), str(sound['format_id']))
        picture, sound = youtube_pick(info.get('formats') or [], stream, budget=budget)
        return title, duration, nice_fps(picture.get('fps')), (str(picture['format_id']), str(sound['format_id']))

    # ---- what the encoder tells
    def made(self, run, k):
        with self.lock:
            v = run.v
            if k in run.done_v and k in run.done_a and (not run.small or k in run.done_l) and k not in v.have:
                v.have.add(k)
                self.changed = True
                if run.first is None:
                    run.first = time.time() - run.started
                    since = time.time() - self.times.get(v.id, run.started)
                    log(v.id, 'first segment %d after %.1f s of encoding (%.1f s since it went on the screen)' % (k, run.first, since))
                if k >= run.next:
                    run.next = k + 1
                    run.last_progress = time.monotonic()

    def run_over(self, run):
        with self.lock:
            v = run.v
            made = sorted(run.done_v & run.done_a)
            took = time.time() - run.started
            span = (made[-1] - made[0] + 1) * v.seg if made else 0
            log(v.id, 'encoder from %d over (code %s): %d segments in %.1f s (%.1fx real time)%s' % (run.k0, run.ended, len(made), took, span / max(took, .1), ' stopped' if run.stopped else ''))
            if run.ended == 0 and not run.stopped and not run.limit and run.dl.complete:
                # It reached the end: what it made is the video's length, and a half without the other is filled.
                last_v, last_a = max(run.done_v, default=-1), max(run.done_a, default=-1)
                for k in sorted(run.done_v - run.done_a):
                    run.write_sound(k, [], 0)
                end = max(last_v, 0)
                if last_v >= 0:
                    v.duration = min(v.duration, (end + 1) * v.seg) if v.duration else (end + 1) * v.seg
                    v.have = {k for k in v.have if k <= end}
                    v.ended = True
                    self.changed = True
                del last_a
            elif run.ended not in (0, None) and not run.stopped and not run.dl.failed:
                v.failures += 1
                try:
                    tail = (run.tmp / 'ffmpeg.log').read_text(errors='replace')[-300:].replace('\n', ' | ')
                except OSError:
                    tail = ''
                log(v.id, 'encoder failed:', tail[-200:])
                if v.failures >= 4:
                    v.state, v.error = 'error', 'convert_failed'
                    self.changed = True
            if self.run is run:
                self.run = None
        shutil.rmtree(run.tmp, ignore_errors=True)

    # ---- the plan, four times a second
    def segments(self, v):
        return int((v.duration + v.seg - 1e-6) // v.seg) if v.duration > 0 else 0

    def frontier(self, v, start, horizon=None):
        n = self.segments(v)
        if horizon is not None:
            n = min(n, start + horizon)
        k = start
        while k < n and k in v.have:
            k += 1
        return k if k < n else None

    def plan(self):
        with self.lock:
            # The facts at once, the one on the screen and the next ones first: a link that cannot play is known before its turn.
            for vid, _, _ in sorted(self.wanted, key=lambda w: (not w[1], self.videos[w[0]].place)):
                v = self.videos[vid]
                if v.state == 'resolving' and vid not in self.resolving and len(self.resolving) < 3:
                    self.resolving.add(vid)
                    threading.Thread(target=self.resolve, args=(v,), daemon=True).start()
            wanted = {vid for vid, _, _ in self.wanted}
            # Downloads of videos nobody wants any more stop; their files stay in the cache for a while.
            for v in self.videos.values():
                if v.id not in wanted and v.download and not v.download.complete:
                    v.download.stop()
                    v.download = None
            run = self.run
            if run and run.stopped:
                return  # wait for run_over before launching a replacement
            if run and (run.v.id not in wanted or run.v.download is not None and (getattr(run.v.download, 'epoch', 0) != getattr(run, 'epoch', 0)
                        or getattr(run, 'dl', run.v.download) is not run.v.download)):
                run.stop()  # nobody wants it any more, or its source has started again in another format
                return
            for v in self.videos.values():
                if v.id in wanted and v.state == 'ready' and v.download and v.download.failed:
                    v.state, v.error = 'error', getattr(v.download, 'reason', '') or 'download_failed'
                    self.changed = True
                    log(v.id, 'given up:', v.error)
                    if run and run.v is v and not run.stopped:
                        run.stop()  # its encoder has nothing more to read
            stalled = run and time.monotonic() - run.last_progress >= 15
            if run and not stalled and run.limit and run.next >= run.k0 + run.limit:
                return  # the final pair is published; let ffmpeg finish normally
            screens = [(self.videos[vid], k or 0) for vid, active, k in self.wanted
                       if active and self.videos[vid].state == 'ready']
            shared = len(screens) > 1
            jobs = []
            on_target = False
            for i, (v, start) in enumerate(screens):
                bounded = shared or v.formats == ('plex', 'plex')
                frontier = self.frontier(v, start, 2 * REFILL if bounded else None)
                if frontier is None:
                    continue
                ahead = frontier - start
                # Keep a run close to its target through small seeks and already-published islands.
                covered = run and run.v is v and (0 <= frontier - run.next <= 5 or
                          (run.k0 <= frontier < run.next and ahead >= SLICE))
                if covered:
                    on_target = True
                if bounded and ahead >= REFILL:
                    continue
                jobs.append(((v.id, frontier) != self.handoff, ahead, (i - self.turn) % len(screens), i, v, frontier, covered))

            if run and any(run.v is v for v, _ in screens):
                if not on_target:
                    if run.next < self.segments(run.v) or stalled:
                        run.stop()  # seek, or all remaining segments are already cached
                    return
                # Do not restart on every planner tick. A second screen can also interrupt a
                # previously unbounded run, or a source that stopped producing segments.
                if not shared or (run.next - run.k0 < SLICE and not stalled):
                    if not shared and stalled and run.v.download and run.v.download.complete and time.monotonic() - run.last_progress >= 25:
                        log(run.v.id, 'the encoder stands still: started again')
                        run.stop()
                    return

            self.handoff = None
            for _, ahead, _, i, v, frontier, covered in sorted(jobs):
                if covered:
                    if not stalled:
                        return
                    continue
                self.ensure_download(v)
                if v.download is None or v.download.failed:
                    continue
                if v.failures >= 4 or not self.reaches(v, frontier):
                    continue  # a plain MP4 needs a whole file, a seek what is not there yet; try another screen
                if run:
                    # Otherwise a stalled screen's empty buffer wins again as soon as
                    # run_over clears the old process, starving the playable one.
                    self.handoff = (v.id, frontier)
                    run.stop()  # prefetch, or another screen has had its turn
                    return
                limit = None
                if v.formats == ('plex', 'plex'):
                    limit = 2 * REFILL - ahead  # never encode beyond the 60 s horizon
                # A growing source cannot be resumed until the download is complete.
                # Leave its pipe open until another screen can actually take over.
                if shared and v.download.complete and (limit or frontier + SLICE < self.segments(v)):
                    limit = SLICE
                self.turn = i + 1
                self.run = Run(self, v, frontier, limit=limit)
                return
            # The screens have what they need. The downloads of the next in the queue go on beside the encoder.
            queued = sorted({vid for vid, active, _ in self.wanted if not active and self.videos[vid].state == 'ready'}, key=lambda x: (self.videos[x].place, x))
            queued = [self.videos[x] for x in queued if self.videos[x].failures < 4 and not any(self.videos[x] is v for v, _ in screens)]
            full = getattr(self.a, 'whole_queue', True) and self.roomy
            for v in queued[:3] if full else []:
                if v.formats != ('plex', 'plex') and len(v.have) < self.segments(v):
                    self.ensure_download(v)
            # First the start of every queued video, then each of them whole, in the queue's order.
            todo = []
            for whole in (False, True) if full else (False,):
                for v in queued:
                    n = self.segments(v) if whole and v.formats != ('plex', 'plex') else min(PREFETCH, self.segments(v))
                    k = self.frontier(v, 0, n)
                    if k is not None:
                        todo.append((v, k, n, whole))
            if run:
                # A start that is missing goes before the rest of another video.
                if not run.limit and run.next - run.k0 >= SLICE and any(not whole and v is not run.v and v.download and self.reaches(v, k) for v, k, _, whole in todo):
                    run.stop()
                return
            for v, k, n, whole in todo:
                self.ensure_download(v)
                if v.download and not v.download.failed and self.reaches(v, k):
                    self.run = Run(self, v, k, limit=None if whole else n - k)
                    return

    def reaches(self, v, k):
        """The encoder can start at segment k: the source is whole, or a stream that has come (nearly) that far."""
        d = v.download
        if d.complete:
            return True
        if not v.streamable:
            return False
        if k == 0:
            return True
        if not hasattr(d, 'share'):
            return False
        share = d.share()
        if share is None:
            return k <= PREFETCH and any(h.got for h in d.halves)
        return share * v.duration >= k * v.seg

    def ensure_download(self, v):
        if v.download is None or v.download.failed and v.failures < 4:
            if v.download is not None:
                v.failures += 1
            if v.formats != ('plex', 'plex') and self.free() < self.a.min_free_gb:
                v.state, v.error = 'error', 'no_space'
                self.changed = True
                return
            v.download = Download(self, v)

    def free(self):
        return shutil.disk_usage(str(self.cache)).free / (1 << 30)

    # ---- the cache
    def trim(self):
        """Keep the cache under its cap: the least recently wanted videos no room needs go first."""
        def size(path):
            return sum(f.stat().st_size for f in path.rglob('*') if f.is_file()) if path.exists() else 0
        with self.lock:
            wanted = {vid for vid, _, _ in self.wanted} | set(self.cards.wished if self.cards else ())
            busy = {self.run.v.id} if self.run else set()
        known = {}
        for folder in (self.cache / 'public').iterdir():
            match = re.match(r'^(%s)-[a-z0-9]{1,16}$' % IDS, folder.name)
            if folder.is_dir() and match:
                known.setdefault(match.group(1), []).append(folder)
        for folder in (self.cache / 'src').iterdir():
            if folder.is_dir() and ID.match(folder.name):
                known.setdefault(folder.name, []).append(folder)
        sizes = {vid: sum(size(f) for f in folders) for vid, folders in known.items()}
        total, cap = sum(sizes.values()), self.a.cache_gb * (1 << 30)
        self.roomy = sum(n for vid, n in sizes.items() if vid in wanted) < cap * .8 and self.free() >= self.a.min_free_gb + 1
        def last(vid):
            v = self.videos.get(vid)
            return v.used if v else min((f.stat().st_mtime for f in known[vid]), default=0)
        for vid in sorted(known, key=last):
            if total <= cap and self.free() >= self.a.min_free_gb:
                break
            if vid in wanted or vid in busy:
                continue
            for folder in known[vid]:
                shutil.rmtree(folder, ignore_errors=True)
            total -= sizes[vid]
            with self.lock:
                self.videos.pop(vid, None)
                if self.cards:
                    self.cards.forget(vid)
            log(vid, 'evicted from the cache (%.0f MB)' % (sizes[vid] / 1e6))

    def serve(self, where):
        host, port = where.rsplit(':', 1)
        public = self.cache / 'public'
        plex = self.plex
        poster_lock = threading.Lock()
        pacer = UploadPacer(getattr(self.a, 'serve_mbps', 0))

        class Segments(http.server.BaseHTTPRequestHandler):
            protocol_version = 'HTTP/1.1'
            timeout = 30  # a connection that says nothing is let go

            def answer(self, body):
                poster = re.fullmatch(r'/screen/(plex[0-9]{10})-v1/poster.jpg', self.path.split('?')[0])
                if poster:
                    path = public / (poster.group(1) + '-v1') / 'poster.jpg'
                    try:
                        with poster_lock:
                            if not path.exists() or time.time() - path.stat().st_mtime > 86400:
                                data = plex.poster(poster.group(1))
                                path.parent.mkdir(parents=True, exist_ok=True)
                                tmp = path.with_suffix('.tmp'); tmp.write_bytes(data); tmp.replace(path)
                            data = path.read_bytes()
                    except Exception:
                        self.send_response(404); self.send_header('Content-Length', '0'); self.end_headers()
                        return
                    self.send_response(200); self.send_header('Content-Type', 'image/jpeg')
                    self.send_header('Content-Length', str(len(data))); self.send_header('Cache-Control', 'public, max-age=3600'); self.end_headers()
                    if body:
                        pacer.write(self.wfile, data)
                    return
                m = SERVED.match(self.path.split('?')[0])
                path = public / m.group(1) / m.group(2) if m else None
                try:
                    total, data = path.stat().st_size if path else None, None
                    span = byte_range(self.headers.get('Range'), total) if path else None
                    if path and span != ():
                        with open(path, 'rb') as f:
                            f.seek(span[0] if span else 0)
                            data = f.read(span[1] - span[0] if span else -1)
                except OSError:
                    total = data = None
                if data is None:
                    self.send_response(416 if total else 404)
                    if total:
                        self.send_header('Content-Range', 'bytes */%d' % total)
                    self.send_header('Content-Length', '0')
                    self.send_header('Cache-Control', 'no-store')
                    self.end_headers()
                    return
                # A segment never changes once it is there: a client may take it in pieces, over as many connections as it needs.
                self.send_response(206 if span else 200)
                self.send_header('Content-Type', 'video/webm' if path.suffix == '.webm' else 'image/jpeg' if path.suffix == '.jpg' else 'application/octet-stream')
                self.send_header('Content-Length', str(len(data)))
                self.send_header('Accept-Ranges', 'bytes')
                if span:
                    self.send_header('Content-Range', 'bytes %d-%d/%d' % (span[0], span[1] - 1, total))
                self.send_header('Cache-Control', 'public, max-age=86400, immutable')
                self.end_headers()
                if body:
                    pacer.write(self.wfile, data)

            def do_GET(self):
                try:
                    self.answer(True)
                except (BrokenPipeError, ConnectionResetError, TimeoutError):
                    self.close_connection = True

            def do_HEAD(self):
                self.answer(False)

            def log_message(self, *args):
                pass
        # (Python's own listen queue is five: a room asking for a new segment together overran it, and the rest waited
        # seconds for their connection.)
        server = http.server.ThreadingHTTPServer((host, int(port)), Segments, bind_and_activate=False)
        server.request_queue_size = 512
        server.server_bind()
        server.server_activate()
        server.daemon_threads = True
        threading.Thread(target=server.serve_forever, daemon=True).start()
        log('serving', public, 'on', where)

    CHECK = 'jNQXAC9IVRw'  # a short public video, for the light check of a paid way out

    def check_paid(self):
        """Now and then, one lookup through one address of a paid way out that is not proven: never a video's business."""
        try:
            for e in {id(e): e for e in self.exits['youtube'] if e.paid}.values():
                if not e.first or e.proven or time.monotonic() < e.check_at or not e.able():
                    continue
                names = e.sessions('check', 1)
                if not names:
                    e.missed()
                    continue
                try:
                    self.ask(self.CHECK, Way('check', self.tools.all()[0], e, session=names[0]))
                    e.worked(names[0])
                except Refused as r:
                    e.refused(names[0], r.reason)
                    e.missed()
                    log('way out "%s", light check: %s; the ordinary way is used, next check in %d min' % (e.name, r.reason, (e.check_at - time.monotonic()) / 60 + .5))
        except Exception as x:
            log('check of the paid way out failed:', type(x).__name__)
        finally:
            self.checking = False

    def update_tools(self):
        try:
            new = self.tools.update()
            log('yt-dlp:', new or 'nothing newer', '(ways: %s)' % ', '.join(os.path.basename(t) for t in self.tools.all()))
        except Exception as e:
            log('yt-dlp update failed, the old one stays:', type(e).__name__, str(e)[:160])

    def main(self):
        log('screen fetcher: screen dir', self.screen, 'cache', self.cache, 'base', self.a.base_url, 'cap %g GB' % self.a.cache_gb, 'max %d min' % self.a.max_minutes)
        signal.signal(signal.SIGTERM, lambda *_: self.stop.set())
        signal.signal(signal.SIGINT, lambda *_: self.stop.set())
        if self.a.serve:
            self.serve(self.a.serve)
        trimmed, updated = 0., time.monotonic() - 86400 + 30
        while not self.stop.is_set():
            self.read_requests()
            try:
                self.plan()
            except Exception as e:
                log('plan failed:', type(e).__name__, str(e)[:200])
            if self.cards:
                try:
                    self.cards.plan()
                except Exception as e:
                    log('cards failed:', type(e).__name__, str(e)[:200])
            try:
                self.write_status()
            except OSError as e:
                log('status.json:', e)
            if time.time() - trimmed > 60:
                trimmed = time.time()
                try:
                    self.trim()
                except OSError as e:
                    log('trim:', e)
            if not self.checking and any(e.paid and e.first and not e.proven and time.monotonic() >= e.check_at for e in self.exits['youtube']):
                self.checking = True
                threading.Thread(target=self.check_paid, daemon=True).start()
            if self.tools.folder and time.monotonic() - updated > 86400 and not any(s for _, s, _ in self.wanted):
                updated = time.monotonic()
                threading.Thread(target=self.update_tools, daemon=True).start()
            self.stop.wait(0.25)
        with self.lock:
            if self.run:
                self.run.stop()
            for v in self.videos.values():
                if v.download:
                    v.download.stop()
        try:
            self.write_status(force=True)
        except OSError:
            pass


def main():
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--config', help='JSON file with any of the options below (keys with underscores)')
    p.add_argument('--screen-dir', help="the world's <state>/screen directory")
    p.add_argument('--cache', help='where the sources and the segments live (public/ is what clients fetch)')
    p.add_argument('--base-url', help='where clients fetch public/ from, ending in /screen/')
    p.add_argument('--serve', help='host:port: serve public/ over HTTP under /screen/')
    p.add_argument('--serve-mbps', type=float, help='aggregate HTTP body upload rate in Mbit/s (0 or omitted: unlimited)')
    p.add_argument('--max-minutes', type=float, default=60)
    p.add_argument('--cache-gb', type=float, default=8)
    p.add_argument('--min-free-gb', type=float, default=10)
    p.add_argument('--threads', type=int, default=4)
    p.add_argument('--cpu-used', type=int, default=8)
    p.add_argument('--video-kbps', type=int, default=1800)
    p.add_argument('--audio-kbps', type=int, default=128)
    p.add_argument('--nice', type=int, default=5, help='how far below normal the downloads and the encoder run')
    p.add_argument('--plex-env', help='server-only env file containing PLEX_TOKEN and optional PLEX_BASE_URL')
    p.add_argument('--local', help='a folder of test sources (<id>.json, <id>.v, <id>.a) used instead of YouTube for those ids')
    p.add_argument('--youtube-proxy', help='proxy URL for YouTube (e.g. socks5h://127.0.0.1:1080); empty = direct')
    p.add_argument('--vk-proxy', help='proxy URL for VK Video (e.g. socks5h://127.0.0.1:1081); empty = direct')
    p.add_argument('--yt-dlp-proxy', help=argparse.SUPPRESS)  # pre-2.30.3: used for a source whose own key is not set
    p.add_argument('--plex-read-files', action='store_true', help='read the file path Plex reports (fetcher on the same disks as Plex); default: read films from Plex over HTTP')
    p.add_argument('--plex-sections', type=lambda s: [x for x in s.split(',') if x], help='only these Plex movie library ids (comma-separated; config: a list)')
    def tool(name):
        # Homebrew first (macOS hosts as before), then the usual Linux places.
        return next((d + '/' + name for d in ('/opt/homebrew/bin', '/usr/local/bin', '/usr/bin') if os.access(d + '/' + name, os.X_OK)), '/usr/bin/' + name)
    p.add_argument('--yt-dlp', default=tool('yt-dlp'))
    p.add_argument('--yt-dlp-dir', help='a folder of its own where yt-dlp is kept current (checked; the last one that worked stays); not set: only --yt-dlp')
    p.add_argument('--js-runtime', help='absolute path of deno, which yt-dlp needs for YouTube; not set: looked for in PATH')
    p.add_argument('--youtube-fallback-proxy', help='the other permitted way out for YouTube (as --youtube-proxy), tried when the first fails; not set: none')
    p.add_argument('--vk-fallback-proxy', help='the same for VK Video')
    p.add_argument('--exits', type=json.loads, help='JSON, per source the ways out in the order to try them: {"youtube": [{"name", "login": file, "host", "port" or "ports": [first, last], "country", "minutes", "daily_gb", "total_gb", "video_mb"} | {"name", "proxy": URL or ""}], "vk": [...]}')
    p.add_argument('--base-urls', type=lambda s: [x for x in s.split(',') if x], help='every address clients may fetch public/ from, in the order to try (comma-separated; config: a list)')
    p.add_argument('--small-kbps', type=int, default=0, help='also make a 640x360 picture of about this rate for slow lines (0: no)')
    p.add_argument('--no-whole-queue', dest='whole_queue', action='store_false', help='make only the start of queued videos ahead of time')
    p.add_argument('--ffmpeg', default=tool('ffmpeg'))
    a = p.parse_args()
    if a.config:
        for k, v in json.loads(Path(a.config).read_text()).items():
            if not hasattr(a, k):
                raise SystemExit('unknown config key: ' + k)
            if getattr(a, k) is None or getattr(a, k) == p.get_default(k):
                setattr(a, k, v)
    if a.serve_mbps is None:
        a.serve_mbps = 0
    if type(a.serve_mbps) not in (int, float) or not math.isfinite(a.serve_mbps) or a.serve_mbps < 0:
        raise SystemExit('--serve-mbps must be a finite nonnegative number')
    for need in ('screen_dir', 'cache', 'base_url'):
        if not getattr(a, need):
            raise SystemExit('--' + need.replace('_', '-') + ' is required')
    if not re.match(r'^https?://[^\s"\'<>\\?#%]+/$', a.base_url):
        raise SystemExit('--base-url must be an http(s) folder ending in /')
    for url in a.base_urls or []:
        if not isinstance(url, str) or not re.match(r'^https?://[^\s"\'<>\\?#%]+/$', url):
            raise SystemExit('--base-urls: every one must be an http(s) folder ending in /')
    if a.js_runtime and not (os.path.isabs(a.js_runtime) and os.access(a.js_runtime, os.X_OK)):
        log('screen fetcher: no JavaScript runtime at', a.js_runtime)
        a.js_runtime = None
    if not a.js_runtime and not shutil.which('deno', path=ENV['PATH']):
        log('screen fetcher: WARNING: no JavaScript runtime (deno): YouTube will refuse many videos (HTTP 403)')
    for tool in (a.yt_dlp, a.ffmpeg):
        if not os.path.isabs(tool) or not os.access(tool, os.X_OK):
            raise SystemExit('not an absolute executable: ' + tool)
    global NICE
    NICE = max(0, min(19, a.nice))
    check_proxies(a)
    Fetcher(a).main()


if __name__ == '__main__':
    main()
