"""Videos that do not come at the first try (2.34.78): refused, broken off, standing still, embedded, gone; the queue made ready
whole; ranges and the listen queue of the segment server; yt-dlp kept current. A stand-in yt-dlp misbehaves as told.

    python3 test_robust.py            (needs ffmpeg; nothing is left behind)
"""
import base64, hashlib, http.client, json, os, socket, stat, subprocess, sys, tempfile, threading, time, unittest
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0, str(Path(__file__).resolve().parent))
import screen_fetcher as sf
from test_vk import args, FFMPEG, VK

YT, YT2, YT3 = 'mN0zPOpADL4', 'eRsGyueVLvQ', 'M5VE96nF_E8'
# $FAKE/plan.json: {"asks": {id: [...]}, "gets": {format: [...]}}; each run takes the next word of its list (the last one stays):
# asks: "ok" or an error text; gets: "ok", "403", "break:<bytes>", "stall:<bytes>", "slow".
FAKE = r'''#!/usr/bin/env python3
import fcntl, json, os, sys, time
d = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'where')).read().strip()
a = sys.argv[1:]
def word(kind, key):
    with open(os.path.join(d, 'lock'), 'w') as l:
        fcntl.flock(l, fcntl.LOCK_EX)
        p = os.path.join(d, 'plan.json'); plan = json.load(open(p))
        words = plan.get(kind, {}).get(key) or ['ok']
        w = words.pop(0) if len(words) > 1 else words[0]
        json.dump(plan, open(p, 'w'))
        open(os.path.join(d, 'log'), 'a').write(json.dumps([kind, key, w, time.time(), a]) + '\n')
        return w
if '-J' in a:
    vid = a[-1].split('v=')[-1].split('/video')[-1]
    w = word('asks', vid)
    if w != 'ok':
        sys.stderr.write(w); sys.exit(1)
    sys.stdout.write(open(os.path.join(d, 'info.json')).read()); sys.exit(0)
f, o = a[a.index('-f') + 1], a[a.index('-o') + 1]
w = word('gets', f)
part = o + '.part'
at = os.path.getsize(part) if os.path.exists(part) else 0
open(os.path.join(d, 'log'), 'a').write(json.dumps(['from', f, at, time.time(), []]) + '\n')
if w == '403':
    sys.stderr.write('ERROR: unable to download video data: HTTP Error 403: Forbidden\n'); sys.exit(1)
src = open(os.path.join(d, f + '.media'), 'rb').read()
how, _, n = w.partition(':')
with open(part, 'ab') as out:
    for i in range(at, len(src), 1 << 14):
        if how in ('break', 'stall') and i - at >= int(n):
            if how == 'break':
                sys.stderr.write('ERROR: Got error: 1000 bytes read, 5000 more expected\n'); sys.exit(1)
            time.sleep(600)
        out.write(src[i:i + (1 << 14)]); out.flush(); time.sleep(.2 if how == 'slow' else .004)
os.rename(part, o)
'''


class Case(unittest.TestCase):
    SECONDS = 24

    @classmethod
    def setUpClass(cls):
        cls.made = tempfile.TemporaryDirectory()
        m = Path(cls.made.name)
        run = lambda *x: subprocess.run([FFMPEG, '-v', 'error', '-y'] + list(x), check=True)
        run('-f', 'lavfi', '-i', 'testsrc2=s=640x360:r=25:d=%d' % cls.SECONDS, '-c:v', 'libx264', '-preset', 'ultrafast', '-g', '25', '-movflags', '+frag_keyframe+empty_moov', '-f', 'mp4', str(m / '136.media'))
        run('-f', 'lavfi', '-i', 'testsrc2=s=640x360:r=25:d=%d' % cls.SECONDS, '-c:v', 'libx264', '-preset', 'ultrafast', '-g', '25', '-f', 'mpegts', str(m / '232.media'))
        run('-f', 'lavfi', '-i', 'sine=f=440:d=%d' % cls.SECONDS, '-c:a', 'libopus', '-b:a', '128k', '-f', 'webm', str(m / '251.media'))
        run('-f', 'lavfi', '-i', 'sine=f=440:d=%d' % cls.SECONDS, '-c:a', 'aac', '-b:a', '96k', '-f', 'mpegts', str(m / '234.media'))

    @classmethod
    def tearDownClass(cls):
        cls.made.cleanup()

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        (self.root / 'bin').mkdir()
        self.d = self.root / 'fake'
        self.d.mkdir()
        p = self.root / 'bin' / 'yt-dlp'
        p.write_text(FAKE)
        p.chmod(p.stat().st_mode | stat.S_IXUSR)
        (self.root / 'bin' / 'where').write_text(str(self.d))
        for m in Path(self.made.name).glob('*.media'):
            os.link(m, self.d / m.name) if os.stat(m).st_dev == os.stat(self.d).st_dev else (self.d / m.name).write_bytes(m.read_bytes())
        def f(fid, protocol, v, a, **kw):
            return dict(format_id=fid, protocol=protocol, vcodec=v, acodec=a, **kw)
        size = lambda n: (self.d / (n + '.media')).stat().st_size
        (self.d / 'info.json').write_text(json.dumps({'id': YT, 'extractor_key': 'Youtube', 'title': 'Test', 'duration': self.SECONDS, 'formats': [
            f('136', 'https', 'avc1.4d401f', 'none', height=720, fps=25, filesize=size('136')), f('251', 'https', 'none', 'opus', abr=128, filesize=size('251')),
            f('232', 'm3u8_native', 'avc1.4d401f', 'none', height=720, fps=25), f('234', 'm3u8_native', 'none', None)]}))
        self.plan()

    def plan(self, **kw):
        (self.d / 'plan.json').write_text(json.dumps(kw))

    def words(self, kind):
        try:
            return [x for x in map(json.loads, (self.d / 'log').read_text().splitlines()) if x[0] == kind]
        except OSError:
            return []

    def run_until(self, videos, over, seconds=60, **kw):
        a = args(self.root, **dict({'yt_dlp_proxy': None}, **kw))
        f = self.f = sf.Fetcher(a)
        def want(videos):
            t = self.root / 'state' / 'r.tmp'
            t.write_text(json.dumps({'schema': 2, 'videos': videos}))
            os.replace(t, self.root / 'state' / 'requests.json')
        self.want = want
        want(videos)
        self.seen, status = [], {}
        with patch('screen_fetcher.signal.signal'):
            t = threading.Thread(target=f.main, daemon=True)
            t.start()
            time.sleep(.2)
        started = time.time()
        try:
            while time.time() < started + seconds:
                time.sleep(.1)
                try:
                    status = json.loads((self.root / 'state' / 'status.json').read_text())['videos']
                except (OSError, ValueError, KeyError):
                    continue
                self.seen.append((time.time() - started, status))
                if over(status):
                    return status
        finally:
            f.stop.set()
            t.join(10)
        self.fail('not in %d s: %s' % (seconds, status))

    def whole(self, *ids):
        return lambda s: all(s.get(i, {}).get('have') == [[0, self.SECONDS // 2]] for i in ids)

    def assertPlays(self, vid, key='-v1'):
        """Every segment there, the picture and the sound of the right length, nothing twice."""
        out = self.root / 'cache' / 'public' / (vid + key)
        frames = 0
        for k in range(self.SECONDS // 2):
            n = subprocess.run([FFMPEG.replace('ffmpeg', 'ffprobe'), '-v', 'error', '-count_frames', '-select_streams', 'v', '-show_entries', 'stream=nb_read_frames', '-of', 'csv=p=0', str(out / ('v%05d.webm' % k))], capture_output=True, text=True).stdout.strip()
            frames += int(n)
            self.assertAlmostEqual(int(n), 50, delta=1, msg='segment %d' % k)
            self.assertGreater((out / ('a%05d.opk' % k)).stat().st_size, 1500)
        self.assertAlmostEqual(frames, self.SECONDS * 25, delta=2)


@unittest.skipUnless(FFMPEG, 'ffmpeg')
class Trouble(Case):
    def test_refused_links_are_asked_for_again_at_once(self):
        self.plan(gets={'136': ['403', '403', 'ok'], '251': ['403', 'ok']})
        self.run_until([{'id': YT, 'screen': True, 'from': 0}], self.whole(YT))
        self.assertPlays(YT)
        gets = self.words('gets')
        self.assertLess(gets[-1][3] - gets[0][3], 6, 'the tries follow within seconds')
        self.assertIn('site_refused', {s[YT].get('last') for _, s in self.seen if YT in s}, 'the host sees why')

    def test_a_break_goes_on_where_it_stopped_and_the_encoder_never_sees_it(self):
        self.plan(gets={'136': ['break:200000', 'ok'], '251': ['break:60000', 'ok']})
        self.run_until([{'id': YT, 'screen': True, 'from': 0}], self.whole(YT))
        self.assertPlays(YT)
        self.assertGreater(max(x[2] for x in self.words('from')), 150000, 'resumed, not restarted')
        self.assertEqual(self.f.videos[YT].failures, 0)

    def test_standing_still_is_seen_and_taken_up(self):
        self.plan(gets={'136': ['stall:200000', 'ok']})
        with patch.object(sf, 'STALL', 1.5):
            self.run_until([{'id': YT, 'screen': True, 'from': 0}], self.whole(YT), 30)
        self.assertPlays(YT)
        self.assertIn('stalled', {s[YT].get('last') for _, s in self.seen if YT in s})

    def test_files_refused_for_good_come_as_a_stream(self):
        self.plan(gets={'136': ['403'], '251': ['403']})
        self.run_until([{'id': YT, 'screen': True, 'from': 0}], self.whole(YT))
        self.assertPlays(YT)
        self.assertIn('232', {x[1] for x in self.words('gets')})

    def test_nothing_helps_and_the_host_is_told_why_then_try_again_works(self):
        self.plan(gets={k: ['403'] for k in ('136', '251', '232', '234')})
        with patch.object(sf, 'TRIES', 5):
            s = self.run_until([{'id': YT, 'screen': True, 'from': 0}], lambda s: s.get(YT, {}).get('state') == 'error', 40)
        self.assertEqual(s[YT]['error'], 'site_refused')
        until = time.time() + 15
        while self.f.run is not None and time.time() < until:
            time.sleep(.05)
        self.assertEqual(self.f.run, None, 'no encoder is left waiting for a file that never comes')
        f = self.f
        f.stop.clear()
        self.plan()
        f.wanted = []
        self.want([{'id': YT, 'screen': True, 'from': 0, 'again': 1}])
        f.read_requests()
        self.assertEqual((f.videos[YT].state, f.videos[YT].tries), ('resolving', 0))
        f.read_requests()
        self.assertEqual(f.videos[YT].generation, 1)

    def test_final_refusals_are_not_tried_another_way(self):
        self.plan(asks={YT: ['ERROR: [youtube] x: Sign in to confirm your age. This video may be inappropriate for some users. Use --cookies']})
        s = self.run_until([{'id': YT, 'screen': True, 'from': 0}], lambda s: s.get(YT, {}).get('state') == 'error', 20)
        self.assertEqual(s[YT]['error'], 'age_restricted')
        self.assertEqual(len(self.words('asks')), 1)

    def test_lookup_trouble_is_tried_again(self):
        self.plan(asks={YT: ["ERROR: [youtube] x: Sign in to confirm you're not a bot. Use --cookies", 'ERROR: timed out', 'ok']})
        self.run_until([{'id': YT, 'screen': False}], lambda s: s.get(YT, {}).get('state') == 'ready', 20)
        self.assertEqual(len(self.words('asks')), 3)

    def test_no_connection_is_the_ways_trouble_not_the_videos(self):
        refused = "ERROR: [youtube] x: Unable to download API page: SocksHTTPSConnection(host='www.youtube.com', port=443): Failed to establish a new connection: [Errno 61] Connection refused (caused by TransportError('x'))"
        self.plan(asks={YT: [refused, "ERROR: Sign in to confirm you're not a bot. Use --cookies", refused, refused, refused, 'ok']})
        self.run_until([{'id': YT, 'screen': False}], lambda s: s.get(YT, {}).get('state') in ('ready', 'error'), 30)
        self.assertEqual(self.f.videos[YT].state, 'ready')
        self.assertIn('unreachable', {s[YT].get('last') for _, s in self.seen if YT in s})

    def test_a_vk_page_that_embeds_youtube_plays_that_video(self):
        self.plan(asks={'-77521_162222515': ['ERROR: No suitable extractor (Youtube) found for URL https://www.youtube.com/embed/UOxkGD8qRB4?enablejsapi=1&origin=https://vk.com']})
        self.run_until([{'id': VK, 'screen': True, 'from': 0}], self.whole(VK))
        self.assertPlays(VK)
        self.assertEqual([x[1] for x in self.words('asks')], ['-77521_162222515', 'UOxkGD8qRB4'])

    def test_the_queue_is_made_whole_in_its_order_while_nothing_waits(self):
        ids = [YT, YT3, YT2]  # (their names sort otherwise)
        self.run_until([{'id': i, 'screen': False, 'place': n} for n, i in enumerate(ids)], self.whole(*ids), 90)
        first = {}
        for t, s in self.seen:
            for i in ids:
                if self.whole(i)(s):
                    first.setdefault(i, t)
        self.assertEqual(sorted(ids, key=first.get), ids)
        for i in ids:
            self.assertPlays(i)

    def test_put_on_the_screen_while_only_its_start_is_made(self):
        """The fault of 24 December: the start was made ahead and the download thrown away, so a song stopped after 8 s."""
        self.plan(gets={'136': ['slow']})
        def begun(s):
            if s.get(YT, {}).get('have', [[0, 0]])[:1] and s.get(YT, {}).get('have', [[0, 0]])[0][1] >= 4 and not getattr(self, 'put', False):
                self.put = True
                self.want([{'id': YT, 'screen': True, 'from': 0}])
            return self.whole(YT)(s)
        self.run_until([{'id': YT, 'screen': False, 'place': 0}], begun, 90)
        self.assertPlays(YT)
        self.assertEqual(len([x for x in self.words('gets') if x[1] == '136']), 1, 'one download, never thrown away')

    def test_the_small_picture_is_beside_the_big_one(self):
        self.run_until([{'id': YT, 'screen': True, 'from': 0}], self.whole(YT), small_kbps=350)
        self.assertPlays(YT, '-v2')
        out = self.root / 'cache' / 'public' / (YT + '-v2')
        big = sum((out / ('v%05d.webm' % k)).stat().st_size for k in range(12))
        small = sum((out / ('l%05d.webm' % k)).stat().st_size for k in range(12))
        self.assertLess(small, big * .7)


class StandIn:
    """A proxy with a login like the paid one: CONNECT with `user-NAME-session-ID-sessionduration-N`, tunnels to `target`."""
    def __init__(self, target, password='right'):
        self.target, self.password, self.answer, self.users = target, password, None, []
        self.server = socket.create_server(('127.0.0.1', 0))
        self.port = self.server.getsockname()[1]
        threading.Thread(target=self.serve, daemon=True).start()

    def serve(self):
        while True:
            try:
                c, _ = self.server.accept()
            except OSError:
                return
            threading.Thread(target=self.one, args=(c,), daemon=True).start()

    def one(self, c):
        head = c.recv(8192).decode()
        user, _, password = base64.b64decode(head.split('Basic ')[1].split('\r')[0]).decode().partition(':')
        self.users.append(user)
        if self.answer or password != self.password:
            c.sendall(b'HTTP/1.1 %d No\r\n\r\n' % (self.answer or 407))
            return c.close()
        up = socket.create_connection(self.target)
        c.sendall(b'HTTP/1.1 200 Connection established\r\n\r\n')
        def pipe(a, b):
            try:
                while True:
                    d = a.recv(65536)
                    if not d:
                        break
                    b.sendall(d)
                b.shutdown(socket.SHUT_WR)
            except OSError:
                pass
        t = threading.Thread(target=pipe, args=(c, up), daemon=True)
        t.start()
        pipe(up, c)
        t.join(2)
        c.close()


class PaidWay(Case):
    def setUp(self):
        super().setUp()
        far = socket.create_server(('127.0.0.1', 0))
        self.addCleanup(far.close)
        def feed():
            while True:
                try:
                    c, _ = far.accept()
                    c.recv(100)
                    c.sendall(b'z' * 50000)
                    c.close()
                except OSError:
                    return
        threading.Thread(target=feed, daemon=True).start()
        self.proxy = StandIn(far.getsockname())
        self.addCleanup(self.proxy.server.close)
        self.login = self.root / 'login.json'
        self.write()

    def write(self, mode=0o600, **kw):
        self.login.write_text(json.dumps(dict({'host': '127.0.0.1', 'port': self.proxy.port, 'username': 'red', 'password': 'right'}, **kw)))
        self.login.chmod(mode)

    def fetcher(self, gb=5, paid={}, **kw):
        f = sf.Fetcher(args(self.root, exits={'youtube': [{'name': 'decodo', 'login': str(self.login), 'daily_gb': gb, 'minutes': 60, **paid}, {'name': 'home', 'proxy': 'socks5h://127.0.0.1:1080'},
                                                              {'name': 'warp', 'proxy': 'socks5h://127.0.0.1:1081'}, {'name': 'direct', 'proxy': ''}]}, **kw))
        f.wanted, f.videos = [(YT, True, 0)], {YT: sf.Video(YT)}
        return f

    def proven(self, f):
        f.exits['youtube'][0].proven = True
        return f

    def through(self, e, session='abc'):
        host, port = e.url(session).split('@')[1].split(':')
        s = socket.create_connection((host, int(port)), timeout=5)
        s.sendall(b'CONNECT site.example:443 HTTP/1.1\r\nProxy-Authorization: Basic ' + base64.b64encode(session.encode() + b':x') + b'\r\n\r\n')
        head = s.recv(4096)
        if b' 200 ' in head:
            s.sendall(b'hello')
        n = 0
        while True:
            d = s.recv(65536)
            if not d:
                break
            n += len(d)
        s.close()
        return head.split(b' ')[1], n

    def test_the_login_never_leaves_the_forwarder_and_bytes_are_counted(self):
        f = self.fetcher(paid={'country': 'nl'})
        self.assertEqual(str(f.ways(YT)[0]), 'home, first', 'not on trust')
        e = self.proven(f).exits['youtube'][0]
        self.assertEqual([str(w) for w in f.ways(YT)][:3], ['decodo, first', 'home, first', 'warp, first'])
        a, b = [w for w in f.ways(YT) if w.exit is e]
        self.assertNotEqual(a.session, b.session)
        for w in (a, b):
            self.assertNotIn('red', w.proxy)
            self.assertNotIn('right', w.proxy)
        self.assertEqual(self.through(e, 'abc1'), (b'200', 50000))
        self.assertEqual(self.proxy.users, ['user-red-country-nl-session-abc1-sessionduration-60'])
        time.sleep(.2)
        self.assertGreaterEqual(e.used, 50005)

    def test_no_file_open_file_and_wrong_login(self):
        self.write(mode=0o644)
        f = self.proven(self.fetcher())
        self.assertEqual(str(f.ways(YT)[0]), 'home, first')
        self.login.unlink()
        self.assertEqual(str(f.ways(YT)[0]), 'home, first')
        self.write(password='wrong')
        self.assertEqual(str(f.ways(YT)[0]), 'decodo, first', 'a login that comes later is taken without a restart')
        self.assertEqual(self.through(f.exits['youtube'][0])[0], b'502')
        self.assertEqual(str(f.ways(YT)[0]), 'home, first', '407: it rests')

    def test_fixed_addresses_rest_and_the_background_asks(self):
        """The plan of 24 December: ten fixed addresses, all of them met with "not a bot"."""
        self.login.write_text('red\nri&ght:\n')
        self.proxy.password = 'ri&ght:'
        p = self.proxy.port
        f = sf.Fetcher(args(self.root, exits={'youtube': [{'name': 'decodo', 'login': str(self.login), 'host': '127.0.0.1', 'ports': [p, p + 3]}, {'name': 'home', 'proxy': ''}]}))
        e = f.exits['youtube'][0]
        self.assertEqual(self.through(e, 'p%dxabc' % p), (b'200', 50000))
        self.assertEqual(self.proxy.users, ['red'])
        bot = "ERROR: [youtube] x: Sign in to confirm you're not a bot. Use --cookies"
        self.plan(asks={f.CHECK: [bot, 'ok']})
        f.check_paid()
        self.assertFalse(e.proven)
        f.wanted, f.videos = [(YT, True, 0)], {YT: sf.Video(YT)}
        self.assertEqual(str(f.ways(YT)[0]), 'home, first', 'no video waits for it')
        f.check_paid()
        self.assertEqual(len(self.words('asks')), 1, 'not asked again before its time')
        e.check_at = 0
        f.check_paid()
        self.assertTrue(e.proven)
        a, b = self.words('asks')
        self.assertNotEqual(a[4][a[4].index('--proxy') + 1], b[4][b[4].index('--proxy') + 1], 'another address: the refused one rests')
        # Refused there, the ordinary way goes on at once.
        f.videos[YT] = sf.Video(YT)
        self.plan(asks={YT: [bot, bot, 'ok']})
        v = sf.Video(YT)
        f.wanted, f.videos = [(YT, True, 0)], {YT: v}
        started = time.time()
        f.look_up(v)
        self.assertLess(time.time() - started, 3)
        self.assertEqual(['decodo' if '--proxy' in w[4] else 'home' for w in self.words('asks')][2:], ['decodo', 'home', 'home'])
        self.assertEqual(sum(until > time.monotonic() for until, _ in e.rest.values()), 2)

    def test_the_days_limit(self):
        f = self.proven(self.fetcher(gb=.00012))  # 120 kB
        e = f.exits['youtube'][0]
        for _ in range(3):
            self.through(e)
        time.sleep(.2)
        self.assertEqual(str(f.ways(YT)[0]), 'home, first')
        self.assertLess(e.used, 260000, 'an open connection is cut at the limit')
        self.assertEqual(str(self.proven(self.fetcher(gb=.00012)).ways(YT)[0]), 'home, first', 'kept over a restart')
        self.assertEqual(str(self.proven(self.fetcher(gb=5)).ways(YT)[0]), 'decodo, first')

    def test_as_a_spare_way_the_order_the_limits_and_who_may_use_it(self):
        """Home first, then the paid one, then the second ordinary one, then a fresh round."""
        exits = {'youtube': [{'name': 'home', 'proxy': ''}, {'name': 'decodo', 'login': str(self.login), 'daily_gb': 1, 'total_gb': .0002, 'video_mb': .1, 'country': 'nl'},
                             {'name': 'warp', 'proxy': 'socks5h://127.0.0.1:1081'}]}
        f = sf.Fetcher(args(self.root, exits=exits))
        e = f.exits['youtube'][1]
        e.video = 60e6
        f.videos = {v: sf.Video(v) for v in (YT, YT2, YT3)}
        for n, v in enumerate((YT, YT2, YT3)):
            f.videos[v].place = n
        f.wanted = [(YT, True, 0), (YT2, False, None), (YT3, False, None)]
        e.total = 1e9
        self.assertEqual([str(w) for w in f.ways(YT)][:6], ['home, first', 'decodo, first', 'warp, first', 'home, fresh', 'home, stream', 'decodo, new address'])
        self.assertIn('decodo, first', map(str, f.ways(YT2)), 'the next one')
        self.assertNotIn('decodo, first', map(str, f.ways(YT3)), 'never the whole queue')
        w = f.ways(YT)[1]
        e.video = 90e3
        self.assertEqual(self.through(e, w.session), (b'200', 50000))
        self.assertEqual(self.through(e, w.session)[0], b'200')
        time.sleep(.2)
        self.assertEqual(self.through(e, w.session)[0], b'503', 'this video has had its share')
        self.assertEqual(self.through(e, 'p0xother')[0], b'200', 'another one has not')
        time.sleep(.2)
        e.total = .0002e9
        self.through(e, 'p0xmore'), self.through(e, 'p0xmost')
        time.sleep(.2)
        self.assertTrue(e.spent())
        f.write_status(force=True)
        self.assertTrue(json.loads((self.root / 'state' / 'status.json').read_text())['spare_used'])
        self.assertTrue(sf.Fetcher(args(self.root, exits=exits)).exits['youtube'][1].spent(), 'the total outlives a restart')
        self.assertNotIn('decodo, first', map(str, f.ways(YT)))

    @unittest.skipUnless(FFMPEG, 'ffmpeg')
    def test_refused_there_the_ordinary_way_goes_on(self):
        self.plan(gets={'136': ['403', '403', 'ok'], '251': ['403', '403', 'ok']})
        start = patch.object(sf.PaidExit, '__init__', lambda e, *x, _i=sf.PaidExit.__init__, **k: (_i(e, *x, **k), setattr(e, 'proven', True))[0])
        start.start()
        self.addCleanup(start.stop)
        exits = {'youtube': [{'name': 'decodo', 'login': str(self.login)}, {'name': 'home', 'proxy': ''}]}
        self.run_until([{'id': YT, 'screen': True, 'from': 0}], self.whole(YT), exits=exits)
        self.assertPlays(YT)
        runs = self.words('gets')
        via = ['decodo' if any('127.0.0.1' in x for x in r[4]) else 'home' for r in runs]
        self.assertEqual((via[0], via[-1]), ('decodo', 'home'))
        self.assertFalse(any('right' in x or 'red' in x for r in runs + self.words('asks') for x in r[4] if x.startswith('http')))
        # One address for the lookup and the download of it.
        ask, get = self.words('asks')[0][4], runs[0][4]
        self.assertEqual(ask[ask.index('--proxy') + 1], get[get.index('--proxy') + 1])
        self.assertEqual({s[YT].get('via') for _, s in self.seen if YT in s} - {''}, {'usual'})

    def test_the_smallest_file_of_the_best_height_there(self):
        f = [dict(format_id=i, protocol='https', vcodec=v, acodec='none', height=h, fps=30, filesize=n) for i, v, h, n in
             (('136', 'avc1', 720, 40), ('247', 'vp9', 720, 27), ('135', 'avc1', 480, 9), ('137', 'avc1', 1080, 90))] + [dict(format_id='251', protocol='https', vcodec='none', acodec='opus', abr=128)]
        self.assertEqual(sf.youtube_pick(f)[0]['format_id'], '136')
        self.assertEqual(sf.youtube_pick([dict(x, filesize=x.get('filesize', 3) * 1000000) for x in f], budget=60e6)[0]['format_id'], '247')
        self.assertEqual(sf.youtube_pick([dict(x, filesize=x.get('filesize', 3) * 1000000) for x in f], budget=25e6)[0]['format_id'], '135')


class Serving(Case):
    def test_ranges_and_many_at_once(self):
        a = args(self.root)
        f = sf.Fetcher(a)
        folder = self.root / 'cache' / 'public' / (YT + '-v1')
        folder.mkdir(parents=True)
        body = os.urandom(300000)
        (folder / 'v00000.webm').write_bytes(body)
        with socket.socket() as s:
            s.bind(('127.0.0.1', 0))
            port = s.getsockname()[1]
        f.serve('127.0.0.1:%d' % port)
        path = '/screen/%s-v1/v00000.webm' % YT
        def get(span=None):
            c = http.client.HTTPConnection('127.0.0.1', port, timeout=5)
            c.request('GET', path, headers={'Range': span} if span else {})
            r = c.getresponse()
            out = r.status, r.read(), r.getheader('Content-Range')
            c.close()
            return out
        self.assertEqual(get()[:2], (200, body))
        self.assertEqual(get('bytes=0-9999'), (206, body[:10000], 'bytes 0-9999/300000'))
        self.assertEqual(get('bytes=290000-'), (206, body[290000:], 'bytes 290000-299999/300000'))
        self.assertEqual(get('bytes=299999-400000')[1], body[-1:])
        self.assertEqual(get('bytes=300000-')[0], 416)
        self.assertEqual(get('bytes=-5')[:2], (200, body))
        out, began = [], time.time()
        threads = [threading.Thread(target=lambda: out.append(get('bytes=0-9999')[0])) for _ in range(150)]
        [t.start() for t in threads]
        [t.join() for t in threads]
        self.assertEqual(out, [206] * 150)
        self.assertLess(time.time() - began, 5)


class YtDlp(Case):
    def test_update_is_checked_and_the_good_one_stays(self):
        f = sf.Fetcher(args(self.root, yt_dlp_dir=str(self.root / 'tools')))
        def release(version, sums=None):
            body = ('#!/bin/sh\necho %s\n' % version).encode()
            asset = 'yt-dlp_linux' if sys.platform.startswith('linux') else 'yt-dlp_macos'
            return lambda name: ('%s  %s\n' % (sums or hashlib.sha256(body).hexdigest(), asset)).encode() if name == 'SHA2-256SUMS' else body
        self.assertEqual(f.tools.update(release('2026.12.01')), 'yt-dlp-2026.12.01')
        self.assertIsNone(f.tools.update(release('2026.12.01')))
        f.tools.worked(f.tools.all()[0])
        self.assertEqual(f.tools.update(release('2027.01.05')), 'yt-dlp-2027.01.05')
        self.assertEqual([os.path.basename(t) for t in f.tools.all()], ['yt-dlp-2027.01.05', 'yt-dlp-2026.12.01', 'yt-dlp'])
        self.assertEqual([w.name for w in f.ways(YT)][-1], 'older yt-dlp')
        with self.assertRaises(ValueError):
            f.tools.update(release('2027.02.01', sums='0' * 64))
        with self.assertRaises(ValueError):
            f.tools.update(release('oops'))
        self.assertEqual(os.path.basename(f.tools.all()[0]), 'yt-dlp-2027.01.05')


if __name__ == '__main__':
    unittest.main()
