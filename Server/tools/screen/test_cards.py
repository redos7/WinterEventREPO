"""Cards (2.37): titles and pictures before the video, with a net that is made up: YouTube's oembed and stills, VK by a stand-in
yt-dlp, pictures that are none, refusals, what is kept, and that nothing of a mere suggestion is downloaded.

    python3 test_cards.py            (needs ffmpeg; nothing is left behind)
"""
import http.client, json, socket, subprocess, sys, tempfile, threading, time, unittest
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0, str(Path(__file__).resolve().parent))
import screen_cards as sc
import screen_fetcher as sf
from test_vk import args, fake, fmt, FFMPEG, VK

YT, YT2 = 'mN0zPOpADL4', 'eRsGyueVLvQ'


def still(w=1280, h=720, kind='mjpeg', noise=False):
    """A picture as a site would send it."""
    source = 'testsrc2=s=%dx%d' % (w, h) + (',noise=alls=100:allf=t' if noise else '')
    return subprocess.run([FFMPEG, '-v', 'error', '-f', 'lavfi', '-i', source, '-frames:v', '1', '-c:v', kind, '-q:v', '2', '-metadata', 'comment=secret', '-f', 'image2pipe', '-'], check=True, stdout=subprocess.PIPE).stdout


def size(jpeg):
    p = subprocess.run([FFMPEG, '-hide_banner', '-f', 'jpeg_pipe', '-i', 'pipe:0', '-f', 'null', '-'], input=jpeg, stderr=subprocess.PIPE)
    import re
    return tuple(map(int, re.search(rb'Video: mjpeg.*?, (\d+)x(\d+)', p.stderr).groups()))


@unittest.skipUnless(FFMPEG, 'ffmpeg')
class CardCase(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.d = fake(self.root)
        self.net, self.asked = {}, []
        self.f = self.fetcher()

    def fetcher(self, **kw):
        f = sf.Fetcher(args(self.root, **dict({'youtube_proxy': 'socks5h://127.0.0.1:1', 'vk_proxy': 'socks5h://127.0.0.1:2'}, **kw)))
        f.cards.get = self.get
        return f

    def get(self, address, proxy, most, hosts):
        """The made-up net: address -> bytes, or a status code."""
        self.asked.append((address, proxy))
        found = self.net.get(address, 404)
        if isinstance(found, int):
            raise sc.NoCard('answered %d' % found, gone='oembed' in address and found in (400, 404))
        return found

    def tube(self, vid, title='A title', stills=('maxresdefault',), data=None):
        self.net['https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3D' + vid] = json.dumps({'title': title, 'author_name': 'Some\nbody'}).encode()
        for s in stills:
            self.net['https://i.ytimg.com/vi/%s/%s.jpg' % (vid, s)] = data or still(*((480, 360) if s == 'hqdefault' else (1280, 720)))

    def want(self, videos=(), cards=()):
        (self.root / 'state' / 'requests.json').write_text(json.dumps({'schema': 2, 'videos': [dict({'screen': False, 'from': None, 'place': i, 'again': 0}, id=v) for i, v in enumerate(videos)], 'cards': list(cards)}))
        self.f.read_requests()

    def turn(self, seconds=10):
        """Cards until nothing is being made."""
        self.f.cards.plan()
        end = time.time() + seconds
        while (self.f.cards.busy or any(not c.done and c.next == 0 for c in self.f.cards.cards.values())) and time.time() < end:
            time.sleep(.02)
            self.f.cards.plan()
        self.f.write_status(force=True)
        return json.loads((self.root / 'state' / 'status.json').read_text())['cards']

    def poster(self, vid):
        return self.f.cache / 'public' / (vid + '-card') / 'poster.jpg'


class YouTube(CardCase):
    def test_a_suggestion_gets_a_card_and_nothing_else(self):
        self.tube(YT, title='Title\x07 of  <b>it</b>')
        self.want(cards=[YT])
        self.assertEqual(self.turn(), {YT: {'title': 'Title of <b>it</b>', 'author': 'Some body', 'poster': True}})
        data = self.poster(YT).read_bytes()
        self.assertEqual(size(data), (640, 360))
        self.assertLess(len(data), 80_000)
        self.assertNotIn(b'secret', data)
        self.f.plan()
        self.assertEqual((self.f.videos, self.f.resolving), ({}, set()), 'the video itself is nobody\'s business yet')
        self.assertFalse((self.d / 'argv.log').exists(), 'no yt-dlp for YouTube')
        self.assertEqual({p for _, p in self.asked}, {'socks5h://127.0.0.1:1'}, 'the ordinary way out')
        # Asked once: the card stands, over a restart too.
        n = len(self.asked)
        self.turn()
        self.f = self.fetcher()
        self.want(cards=[YT])
        self.assertEqual(self.turn()[YT]['title'], 'Title of <b>it</b>')
        self.assertEqual(len(self.asked), n)

    def test_the_queue_gets_them_as_well_the_screen_first(self):
        self.tube(YT), self.tube(YT2)
        self.want(videos=[YT, YT2, 'plex0000000042'])
        self.f.wanted[1] = (YT2, True, 0)
        self.assertEqual([v for v, _ in self.f.cards.order()], [YT2, YT])
        self.assertEqual(set(self.turn()), {YT, YT2})

    def test_the_small_still_loses_its_black_bars(self):
        self.tube(YT, stills=('hqdefault',))
        self.want(cards=[YT])
        self.turn()
        self.assertEqual(size(self.poster(YT).read_bytes()), (480, 270))

    def test_gone_forbidden_and_silent(self):
        # 404: there is no such video. 401: it only must not be embedded: the still is shown, the title is the client's word.
        self.net['https://i.ytimg.com/vi/%s/hqdefault.jpg' % YT2] = still(480, 360)
        self.net['https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3D' + YT2] = 401
        self.want(cards=[YT, YT2])
        self.assertEqual(self.turn(), {YT: {'error': 'unavailable'}, YT2: {'poster': True}})
        self.assertFalse(self.f.cards.cards[YT2].done, 'the title is tried again')

    def test_what_is_no_picture_is_never_published(self):
        bomb = still(6000, 6000, 'png')
        for data in (b'<html>no</html>' * 100, b'\xff\xd8\xff' + b'junk' * 500, still()[:900], b'RIFF\0\0\0\0WEBP' + b'\0' * 200, bomb):
            self.f.cards.cards.clear()
            self.tube(YT, data=data)
            self.want(cards=[YT])
            told = self.turn()
            if data[:900] != still()[:900]:
                self.assertEqual(told, {YT: {'title': 'A title', 'author': 'Some body'}})
                self.assertFalse(self.poster(YT).exists(), data[:12])

    def test_a_noisy_one_is_pressed_under_the_limit(self):
        data = self.f.cards.picture(still(noise=True), True)
        self.assertLess(len(data), 80_000)
        for kind in ('png', 'mjpeg'):
            self.assertEqual(size(self.f.cards.picture(still(360, 640, kind), False)), (202, 360))

    def test_tries_are_spaced_and_end(self):
        self.want(cards=[YT])
        self.net['https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3D' + YT] = 500
        for _ in range(4):
            self.assertEqual(self.turn(), {}, 'nothing is said of our own trouble')
            card = self.f.cards.cards[YT]
            self.assertGreater(card.next, time.monotonic() + 2)
            waits, card.next = card.next - time.monotonic(), 0.
        self.assertGreater(waits, 600)

    def test_never_a_paid_way_out(self):
        login = self.root / 'login'
        login.write_text('user\npass\n')
        login.chmod(0o600)
        self.f = self.fetcher(exits={'youtube': [{'name': 'paid', 'login': str(login), 'host': '127.0.0.1', 'port': 9}, {'name': 'home', 'proxy': 'socks5h://127.0.0.1:7'}, {'name': 'other', 'proxy': ''}]})
        self.assertEqual(self.f.cards.exits(YT), ['socks5h://127.0.0.1:7', ''])
        self.want(cards=[YT])
        self.net['https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3D' + YT] = 500
        self.turn()
        self.assertEqual({p for _, p in self.asked}, {'socks5h://127.0.0.1:7', ''}, 'the second way when the first brings nothing')


class Vk(CardCase):
    THUMB = 'https://sun9-12.userapi.com/x/%s.jpg?size=1'

    def info(self, **kw):
        d = {'id': '-77521_162222515', 'extractor_key': 'VK', 'title': 'Клип\n в зале', 'uploader': 'Группа', 'duration': 195, 'thumbnail': self.THUMB % 'big',
             'thumbnails': [{'url': self.THUMB % 'small', 'width': 130, 'height': 96}, {'url': self.THUMB % 'mid', 'width': 800, 'height': 450}, {'url': self.THUMB % 'big', 'width': 1280, 'height': 720}],
             'formats': [fmt('hls-480p', 'm3u8_native', 480, 'avc1.4d401f', 'mp4a.40.2', fps=25)]}
        d.update(kw)
        (self.d / 'info.json').write_text(json.dumps(d))
        for name in ('small', 'mid', 'big'):
            self.net[self.THUMB % name] = still(640, 360)

    def asks(self):
        try:
            return (self.d / 'argv.log').read_text().count('\n')
        except OSError:
            return 0

    def test_a_suggestion_by_yt_dlps_facts(self):
        self.info()
        self.want(cards=[VK])
        self.assertEqual(self.turn(), {VK: {'title': 'Клип в зале', 'author': 'Группа', 'duration': 195.0, 'poster': True}})
        self.assertEqual(self.asked, [(self.THUMB % 'mid', 'socks5h://127.0.0.1:2')])
        self.assertNotIn(VK, self.f.infos, 'the queue\'s answers are not pushed out')
        self.assertEqual(self.asks(), 1)

    def test_reasons_are_told(self):
        for words, reason in (('ERROR: [vk] -1_2: Access denied to video -1_2.', 'private'), ('ERROR: [vk] -1_2: Video -1_2 does not exist.', 'unavailable')):
            self.f.cards.cards.clear()
            (self.d / 'error.txt').write_text(words)
            self.want(cards=[VK])
            self.assertEqual(self.turn(), {VK: {'error': reason}})
        (self.d / 'error.txt').unlink()
        for kw, reason in ((dict(is_live=True), 'live'), (dict(age_limit=18), 'age_restricted'), (dict(duration=9 * 3600), 'too_long')):
            self.f.cards.cards.clear()
            self.info(**kw)
            self.want(cards=[VK])
            self.assertEqual(self.turn()[VK]['error'], reason)
            self.assertFalse(self.poster(VK).exists(), 'no picture of what is refused')
        # No connection says nothing of the video.
        self.f.cards.cards.clear()
        (self.d / 'error.txt').write_text('ERROR: [vk] -1_2: Unable to download JSON metadata: <urlopen error timed out>')
        self.assertEqual(self.turn(), {})

    def test_the_queue_is_not_asked_twice(self):
        self.info()
        self.want(videos=[VK])
        self.assertEqual(self.turn(1), {}, 'it waits for the queue\'s own answer')
        self.f.plan()
        end = time.time() + 10
        while self.f.videos[VK].state != 'ready' and time.time() < end:
            time.sleep(.02)
        n = self.asks()
        self.assertEqual(self.turn()[VK]['poster'], True)
        self.assertEqual(self.asks(), n)
        if self.f.videos[VK].download:
            self.f.videos[VK].download.stop()

    def test_only_vks_own_hosts(self):
        self.f.cards.get = sc.Cards.get.__get__(self.f.cards)
        with patch.object(sf, 'spawn') as spawn:
            for bad in ('http://sun9-12.userapi.com/x.jpg', 'https://userapi.com.evil.example/x.jpg', 'https://eviluserapi.com/x', 'https://127.0.0.1/x', 'https://sun9.userapi.com:8443/x', 'https://a@sun9.userapi.com/x', 'file:///etc/passwd', 'https://sun9.userapi.com/x y', '', None):
                with self.assertRaises(sc.NoCard):
                    self.f.cards.get(bad, '', 1000, sc.VK_HOSTS)
            spawn.assert_not_called()


class Beside(CardCase):
    def test_served_with_its_own_type_and_the_old_ways_untouched(self):
        self.tube(YT)
        self.want(cards=[YT])
        self.turn()
        with socket.socket() as s:
            s.bind(('127.0.0.1', 0))
            port = s.getsockname()[1]
        self.f.serve('127.0.0.1:%d' % port)
        c = http.client.HTTPConnection('127.0.0.1', port, timeout=5)
        for path, code in (('/screen/%s-card/poster.jpg' % YT, 200), ('/screen/%s-card/card.json' % YT, 404), ('/screen/%s-card/../../x' % YT, 404), ('/screen/%s-card/poster.jpg' % YT2, 404)):
            c.request('GET', path)
            r = c.getresponse()
            body = r.read()
            self.assertEqual(r.status, code, path)
            if code == 200:
                self.assertEqual((r.getheader('Content-Type'), body), ('image/jpeg', self.poster(YT).read_bytes()))

    def test_without_the_module_the_fetcher_is_as_it_was(self):
        with patch.object(sf, 'Cards', None):
            f = sf.Fetcher(args(self.root))
        (self.root / 'state' / 'requests.json').write_text(json.dumps({'schema': 2, 'videos': [], 'cards': [YT]}))
        f.read_requests()
        f.write_status(force=True)
        f.trim()
        self.assertNotIn('cards', json.loads((self.root / 'state' / 'status.json').read_text()))

    def test_a_suggestion_is_not_evicted_and_a_card_that_was_comes_again(self):
        self.tube(YT)
        self.want(cards=[YT])
        self.turn()
        self.f.a.cache_gb = 0
        self.f.trim()
        self.assertTrue(self.poster(YT).exists())
        self.want()
        self.f.trim()
        self.assertFalse(self.poster(YT).exists())
        self.want(cards=[YT])
        self.assertTrue(self.turn()[YT]['poster'])

    def test_nonsense_in_the_request(self):
        for cards in ('x', {'a': 1}, [1, None, '../../etc', 'plex0000000042', YT + '\n'], [YT] * 500):
            (self.root / 'state' / 'requests.json').write_text(json.dumps({'schema': 2, 'videos': [], 'cards': cards}))
            self.f.read_requests()
            self.assertLessEqual(len(self.f.cards.wished), 60)
            self.assertLessEqual(set(self.f.cards.wished), {YT})


if __name__ == '__main__':
    unittest.main()
