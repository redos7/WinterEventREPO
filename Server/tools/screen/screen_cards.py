"""Cards (2.37): the title and a small picture of every YouTube and VK video the world names, before anything of the video itself.

For the queue and for what the guests only suggest (requests.json `cards`): of a suggestion there is the card and nothing
else, no download. A card is told in status.json `cards` (title, author, duration, poster, error) and its picture is
<cache>/public/<id>-card/poster.jpg: at most 640x360 and 80 KB, made anew by ffmpeg, never the file that came.

YouTube: oembed (title, author; it does not say how long a video is) and i.ytimg.com, without yt-dlp and never through a way
out that is paid by the gigabyte. VK: yt-dlp's answer (the queue's own is used where there is one), which also says why a video
cannot be shown. Addresses are built here from the checked id; a picture's address from VK's answer has to be on one of VK's
own hosts. No redirects, https only, limits on size, pixels and time.

A card that fails is no error for anybody: a few tries, then the video goes without one. The fetcher runs without this file
as well (no `cards` in its status then).
"""
import json, os, subprocess, threading, time, urllib.parse
from pathlib import Path

CURL = next((p for p in ('/usr/bin/curl', '/opt/homebrew/bin/curl', '/usr/local/bin/curl') if os.access(p, os.X_OK)), None)
YOUTUBE_HOSTS = ('www.youtube.com', 'i.ytimg.com')
VK_HOSTS = ('.userapi.com', '.vkuserphoto.ru', '.vkuser.net', '.vkvideo.ru', '.vk.com', '.vk.ru', '.mycdn.me', '.okcdn.ru')
AT_ONCE = 2
MOST = 80_000  # bytes of a finished picture
RAW = 6_000_000  # and of one as it comes
KEPT = 7 * 86400.  # a card in the cache is believed this long
PAUSES = (3., 10., 30.)  # between the tries; then it goes without for LATER
LATER = 900.
# What a suggestion is refused for; anything else is this server's trouble and not said of the video.
SAID = {'live', 'upcoming', 'age_restricted', 'private', 'members_only', 'too_long', 'geo_blocked', 'unavailable', 'login_required', 'no_formats'}


class NoCard(Exception):
    """This try brought nothing; `gone`: the site knows no such video."""
    def __init__(self, why, gone=False):
        super().__init__(why)
        self.gone = gone


class Card:
    def __init__(self):
        self.title, self.author, self.duration, self.poster, self.error = '', '', 0., False, ''
        self.done, self.tries, self.next = False, 0, 0.

    def told(self):
        return {k: v for k, v in (('title', self.title), ('author', self.author), ('duration', self.duration), ('poster', self.poster), ('error', self.error)) if v}


class Cards:
    def __init__(self, fetcher, base):
        """`base`: the fetcher's own module (its helpers; it may be running as __main__)."""
        self.f, self.b = fetcher, base
        self.cards, self.busy, self.wished = {}, set(), []

    # ---- the plan, with the fetcher's own (four times a second)
    def order(self):
        """On a screen, then the queue, then what is suggested. (id, only suggested)"""
        f = self.f
        with f.lock:
            queue = sorted({v for v, _, _ in f.wanted if not v.startswith('plex')}, key=lambda v: (not any(x == v and s for x, s, _ in f.wanted), f.videos[v].place, v))
        return [(v, False) for v in queue] + [(v, True) for v in self.wished if v not in queue]

    def plan(self):
        now = time.monotonic()
        for vid, wished in self.order():
            if len(self.busy) >= AT_ONCE:
                return
            card = self.cards.setdefault(vid, Card())
            if vid in self.busy or card.done or now < card.next:
                continue
            answer = None
            if self.b.is_vk(vid) and not wished:
                # (The queue asks VK itself: its answer is used, no second question.)
                answer = self.f.infos.get(vid)
                if answer is None:
                    continue
            self.busy.add(vid)
            threading.Thread(target=self.work, args=(vid, card, answer[2] if answer else None), daemon=True).start()

    def told(self):
        return {vid: self.cards[vid].told() for vid, _ in self.order() if vid in self.cards and self.cards[vid].told()}

    def forget(self, vid):
        self.cards.pop(vid, None)

    def work(self, vid, card, info):
        try:
            if not self.kept(vid, card):
                self.make(vid, card, info)
                self.keep(vid, card)
            card.done = True
        except Exception as e:
            card.tries += 1
            gone = getattr(e, 'gone', False)
            if gone or card.tries > len(PAUSES):
                card.next, card.tries = time.monotonic() + LATER, 0
            else:
                card.next = time.monotonic() + PAUSES[card.tries - 1]
            self.b.log(vid, 'card: %s%s' % (type(e).__name__ + ' ' if not isinstance(e, NoCard) else '', str(e).replace('\n', ' ')[:160]))
        finally:
            self.busy.discard(vid)
            self.f.changed = True

    # ---- one card
    def folder(self, vid):
        return self.f.cache / 'public' / (vid + '-card')

    def kept(self, vid, card):
        try:
            path = self.folder(vid) / 'card.json'
            if time.time() - path.stat().st_mtime > KEPT:
                return False
            d = json.loads(path.read_text())
            card.title, card.author, card.duration = self.b.clean_title(d.get('title')), self.b.clean_title(d.get('author')), float(d.get('duration') or 0)
            card.poster = (self.folder(vid) / 'poster.jpg').is_file()
            return card.poster and bool(card.title)
        except (OSError, ValueError, TypeError, AttributeError):
            return False

    def keep(self, vid, card):
        if card.poster and card.title:
            self.b.write_json(self.folder(vid) / 'card.json', {'title': card.title, 'author': card.author, 'duration': card.duration})

    def make(self, vid, card, info):
        if self.b.is_vk(vid):
            addresses = self.vk(vid, card, info)
        else:
            addresses = self.youtube(vid, card)
        self.f.changed = True  # (the words are there before the picture)
        if card.error:
            return
        last = NoCard('no picture')
        for address, hosts, crop in addresses:
            try:
                self.publish(vid, self.picture(self.fetch(vid, address, RAW, hosts), crop))
                card.poster = True
                break
            except NoCard as e:
                last = e
        if not card.poster or not card.title:
            raise last if not card.poster else NoCard('no title')

    def youtube(self, vid, card):
        """Title and author; the pictures' addresses, the large one first (it is not there for every video)."""
        page = urllib.parse.quote('https://www.youtube.com/watch?v=' + vid, safe='')
        try:
            d = json.loads(self.fetch(vid, 'https://www.youtube.com/oembed?format=json&url=' + page, 200_000, YOUTUBE_HOSTS))
            card.title, card.author = self.b.clean_title(d.get('title')), self.b.clean_title(d.get('author_name'))
        except NoCard as e:
            if e.gone:
                card.error = 'unavailable'
                return []
            # (401 and 403 are said of videos that merely must not be embedded: no reason to refuse one.)
        except (ValueError, AttributeError):
            pass
        return self.stills(vid)

    @staticmethod
    def stills(site):
        return [('https://i.ytimg.com/vi/%s/%s.jpg' % (site, name), YOUTUBE_HOSTS, True) for name in ('maxresdefault', 'hqdefault')]

    def vk(self, vid, card, info):
        f = self.f
        if info is None:
            way = next((w for w in f.ways(vid) if not w.exit.paid), None)
            if way is None:
                raise NoCard('no way out')
            try:
                info, by = f.ask(vid, way)
                f.judge(f.site(vid), info, name=vid)
            except self.b.Refused as r:
                if r.reason not in SAID:
                    raise NoCard(r.reason)
                card.error = r.reason
        if info is None:
            return []
        card.title, card.author = self.b.clean_title(info.get('title')), self.b.clean_title(info.get('uploader'))
        card.duration = round(float(info.get('duration') or 0), 3)
        site = f.site(vid)
        if site != vid:
            return self.stills(site)
        found = [t for t in info.get('thumbnails') or [] if isinstance(t, dict) and t.get('url')]
        # The smallest that is large enough, else the largest.
        found.sort(key=lambda t: ((t.get('width') or 0) < 640, abs((t.get('width') or 0) - 640)))
        urls = [t['url'] for t in found[:2]] + ([info['thumbnail']] if info.get('thumbnail') else [])
        return [(u, VK_HOSTS, False) for u in dict.fromkeys(urls)]

    # ---- the net
    def exits(self, vid):
        """The ordinary ways out of this id's source, never a paid one: proxy addresses, '' = direct."""
        source = 'vk' if self.b.is_vk(self.f.site(vid)) else 'youtube'
        out = []
        for e in sorted((e for e in self.f.exits[source] if not e.paid), key=lambda e: not e.ready()):
            url, bad = (e.proxy, None) if e.proxy is not None else self.b.source_proxy(self.f.a, source)
            if not bad and (url or '') not in out:
                out.append(url or '')
        return out

    def fetch(self, vid, address, most, hosts):
        last = NoCard('no way out')
        for proxy in self.exits(vid)[:2]:
            try:
                return self.get(address, proxy, most, hosts)
            except NoCard as e:
                last = e
                if e.gone:
                    break
        raise last

    def get(self, address, proxy, most, hosts):
        """One GET: https, a known host, no redirect, no more than `most` bytes, twenty seconds."""
        u = urllib.parse.urlsplit(address if isinstance(address, str) else '')
        host = (u.hostname or '').lower()
        if u.scheme != 'https' or '@' in u.netloc or ':' in u.netloc or not any(host == h or h.startswith('.') and host.endswith(h) for h in hosts) or any(ord(c) <= 32 or ord(c) > 126 for c in address):
            raise NoCard('an address that is not fetched: %s' % host[:60])
        if not CURL:
            raise NoCard('no curl')
        p = self.b.spawn([CURL, '-q', '--silent', '--globoff', '--proto', '=https', '--connect-timeout', '8', '--max-time', '20', '--max-filesize', str(most),
                          '--write-out', '%{stderr}%{http_code}'] + (['--proxy', proxy] if proxy else []) + ['--url', address],
                         stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        alarm = threading.Timer(25, self.b.kill, (p,))
        alarm.start()
        try:
            data = p.stdout.read(most + 1)
            if len(data) > most:
                self.b.kill(p)
                raise NoCard('too large')
            code = p.stderr.read(200).decode('latin1').strip()[-3:]
            p.wait()
        finally:
            alarm.cancel()
            p.stdout.close()
            p.stderr.close()
        if p.returncode or code != '200':
            raise NoCard('%s answered %s' % (host, code if code != '000' else 'nothing (curl %s)' % p.returncode), gone=host == 'www.youtube.com' and code in ('400', '404'))
        return data

    # ---- the picture
    def picture(self, data, crop):
        """What came -> a JPEG of our own. `crop`: YouTube's 4:3 stills have black bars above and below."""
        kind = 'jpeg_pipe' if data[:3] == b'\xff\xd8\xff' else 'png_pipe' if data[:8] == b'\x89PNG\r\n\x1a\n' else 'webp_pipe' if data[:4] == b'RIFF' and data[8:12] == b'WEBP' else None
        if not kind:
            raise NoCard('not a picture')
        look = ("crop=w=iw:h='min(ih,trunc(iw*9/32)*2)'," if crop else '') + "scale=w='min(640,iw)':h='min(360,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2,setsar=1,format=yuvj420p"
        for quality in (4, 8, 14, 24):
            p = self.b.spawn([self.f.a.ffmpeg, '-nostdin', '-hide_banner', '-v', 'error', '-protocol_whitelist', 'pipe', '-threads', '1', '-max_pixels', '20000000', '-f', kind, '-i', 'pipe:0',
                              '-map', '0:v:0', '-frames:v', '1', '-map_metadata', '-1', '-vf', look, '-c:v', 'mjpeg', '-q:v', str(quality), '-f', 'image2pipe', 'pipe:1'],
                             stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
            try:
                out, _ = p.communicate(data, timeout=20)
            except subprocess.TimeoutExpired:
                self.b.kill(p)
                p.communicate()
                raise NoCard('the picture took too long')
            if p.returncode or out[:3] != b'\xff\xd8\xff' or len(out) < 300:
                raise NoCard('the picture does not open')
            if len(out) <= MOST:
                return out
        raise NoCard('the picture stays too large')

    def publish(self, vid, data):
        folder = self.folder(vid)
        folder.mkdir(parents=True, exist_ok=True)
        os.chmod(folder, 0o755)
        temp = folder / 'poster.tmp'
        temp.write_bytes(data)
        os.chmod(temp, 0o644)
        os.replace(temp, folder / 'poster.jpg')
