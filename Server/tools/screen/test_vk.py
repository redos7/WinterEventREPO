"""VK Video in the screen fetcher (2.30), without VK: the id and the address built from it, the format choice, the
refusals, and two whole runs through a stand-in yt-dlp that behaves like yt-dlp's VK extractor (one stream with the
picture and the sound; HLS written as it comes, a plain MP4 with its index at the end) into real segments.

    python3 test_vk.py            (needs ffmpeg; nothing is left behind)
"""
import json, os, re, stat, subprocess, sys, tempfile, threading, time, unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
sys.path.insert(0, str(Path(__file__).resolve().parent))
import screen_fetcher as sf

FFMPEG = next((p for p in ('/opt/homebrew/bin/ffmpeg', '/usr/local/bin/ffmpeg', '/usr/bin/ffmpeg') if os.access(p, os.X_OK)), None)
VK = 'vk-77521_162222515'
PLAIN = ['--fixup', 'never', '--hls-use-mpegts']  # what every run of yt-dlp gets

# The stand-in yt-dlp: argv goes to $VKFAKE/argv.log; -J prints $VKFAKE/info.json (or fails with $VKFAKE/error.txt);
# a download copies $VKFAKE/<format id>.media to -o in small pieces, as a download would grow.
FAKE = r'''#!/usr/bin/env python3
import json, os, sys, time
d = os.environ.get('VKFAKE') or open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'where')).read().strip()
open(os.path.join(d, 'argv.log'), 'a').write(json.dumps(sys.argv[1:]) + '\n')
a = sys.argv[1:]
if os.path.exists(os.path.join(d, 'error.txt')):
    sys.stderr.write(open(os.path.join(d, 'error.txt')).read()); sys.exit(1)
if '-J' in a:
    sys.stdout.write(open(os.path.join(d, 'info.json')).read()); sys.exit(0)
src = open(os.path.join(d, a[a.index('-f') + 1] + '.media'), 'rb').read()
with open(a[a.index('-o') + 1], 'wb') as out:
    for i in range(0, len(src), 1 << 16):
        out.write(src[i:i + (1 << 16)]); out.flush(); time.sleep(0.01)
'''


def args(root, **kw):
    a = SimpleNamespace(screen_dir=str(root / 'state'), cache=str(root / 'cache'), base_url='http://127.0.0.1:1/screen/', serve=None,
                        max_minutes=60, cache_gb=8, min_free_gb=0, threads=2, cpu_used=8, video_kbps=900, audio_kbps=96, nice=5,
                        plex_env=None, local=None, youtube_proxy=None, yt_dlp_proxy='socks5://127.0.0.1:1080', vk_proxy=None, plex_read_files=False,
                        plex_sections=None, yt_dlp=str(root / 'bin' / 'yt-dlp'), ffmpeg=FFMPEG)
    a.__dict__.update(kw)
    return a


def fake(root):
    (root / 'bin').mkdir(parents=True, exist_ok=True)
    (root / 'fake').mkdir(exist_ok=True)
    p = root / 'bin' / 'yt-dlp'
    p.write_text(FAKE)
    p.chmod(p.stat().st_mode | stat.S_IXUSR)
    (root / 'bin' / 'where').write_text(str(root / 'fake'))
    return root / 'fake'


class Ids(unittest.TestCase):
    def test_ids_paths_and_addresses(self):
        for good in (VK, 'vk5_6', 'vk205387401_165548505', 'mN0zPOpADL4', 'plex0000000042'):
            self.assertTrue(sf.ID.match(good), good)
            self.assertTrue(sf.SERVED.match('/screen/%s-v1/v00012.webm' % good), good)
        for bad in ('vk', 'vk-0_1', 'vk1_0', 'vk--1_2', 'vk1_2_3', 'vk1_2/../x', 'vk 1_2', 'vk1234567890123456_1', 'vk-1_2\n'):
            self.assertFalse(sf.ID.match(bad), bad)
        self.assertFalse(sf.SERVED.match('/screen/vk1_2-v1/../../etc/passwd'))
        self.assertEqual(sf.source_url(VK), 'https://vk.com/video-77521_162222515')
        self.assertEqual(sf.source_url('vk5_6'), 'https://vk.com/video5_6')
        self.assertEqual(sf.source_url('mN0zPOpADL4'), 'https://www.youtube.com/watch?v=mN0zPOpADL4')
        YT = 'mN0zPOpADL4'
        a = SimpleNamespace(yt_dlp_proxy='socks5://127.0.0.1:1080', vk_proxy=None)  # a pre-2.30.3 config: the old key only
        self.assertEqual(sf.yt_dlp_args(a, YT), PLAIN + ['--proxy', 'socks5://127.0.0.1:1080'])
        vk = sf.yt_dlp_args(a, VK)
        self.assertIn('--use-extractors', vk)
        self.assertEqual(vk[vk.index('--use-extractors') + 1], 'vk')
        self.assertEqual(vk[-2:], ['--proxy', 'socks5://127.0.0.1:1080'])  # the fallback covers both sources

    def test_proxy_per_source(self):
        YT = 'mN0zPOpADL4'
        def args(**kw):
            a = SimpleNamespace(**kw)
            return sf.yt_dlp_args(a, YT), sf.yt_dlp_args(a, VK)
        # both keys
        yt, vk = args(youtube_proxy='socks5h://127.0.0.1:1080', vk_proxy='socks5h://127.0.0.1:1081')
        self.assertEqual(yt, PLAIN + ['--proxy', 'socks5h://127.0.0.1:1080'])
        self.assertEqual(vk[-2:], ['--proxy', 'socks5h://127.0.0.1:1081'])
        # empty = direct, even with the old key present
        yt, vk = args(youtube_proxy='', vk_proxy='socks5h://127.0.0.1:1081', yt_dlp_proxy='socks5://127.0.0.1:1080')
        self.assertEqual(yt, PLAIN)
        self.assertEqual(vk[-2:], ['--proxy', 'socks5h://127.0.0.1:1081'])
        yt, vk = args(youtube_proxy='', vk_proxy='')
        self.assertEqual(yt, PLAIN)
        self.assertNotIn('--proxy', vk)
        # nothing set: direct
        yt, vk = args()
        self.assertEqual(yt, PLAIN)
        self.assertNotIn('--proxy', vk)
        # fallback only for the source whose own key is absent
        yt, vk = args(vk_proxy='http://proxy.example:3128', yt_dlp_proxy='socks5://127.0.0.1:1080')
        self.assertEqual(yt, PLAIN + ['--proxy', 'socks5://127.0.0.1:1080'])
        self.assertEqual(vk[-2:], ['--proxy', 'http://proxy.example:3128'])
        for ok in ('socks5://u:p@10.0.0.1:1080', 'socks4a://h:1', 'https://p.example:443/', 'socks5h://[::1]:1080'):
            self.assertEqual(sf.source_proxy(SimpleNamespace(vk_proxy=ok), 'vk'), (ok, None), ok)
        # a bad value: that source alone is refused as unreachable, the other keeps working
        for bad in ('127.0.0.1:1080', 'ftp://h:21', 'socks5://h', 'socks5://h:99999', 'socks5://h:1 x', 5, 'direct'):
            a = SimpleNamespace(youtube_proxy='', vk_proxy=bad)
            self.assertEqual(sf.source_proxy(a, 'vk')[0], None)
            self.assertIn('vk_proxy', sf.source_proxy(a, 'vk')[1])
            with self.assertRaises(sf.Refused) as c:
                sf.yt_dlp_args(a, VK)
            self.assertEqual(c.exception.args[0], 'unreachable')
            self.assertEqual(sf.yt_dlp_args(a, YT), PLAIN)
        sf.check_proxies(SimpleNamespace(youtube_proxy='socks5://u:secret@h:1', vk_proxy='nope'))  # logs, never raises


def fmt(fid, protocol, height, vcodec=None, acodec=None, **kw):
    f = {'format_id': fid, 'protocol': protocol, 'height': height, 'url': 'https://vkvd1.okcdn.ru/x'}
    if vcodec is not None: f['vcodec'] = vcodec
    if acodec is not None: f['acodec'] = acodec
    f.update(kw)
    return f


class Pick(unittest.TestCase):
    def test_formats(self):
        progressive = [fmt('url240', 'https', 240), fmt('url720', 'https', 720), fmt('url1080', 'https', 1080)]
        hls = [fmt('hls-360p', 'm3u8_native', 360, 'avc1.4d401e', 'mp4a.40.2'), fmt('hls-720p', 'm3u8_native', 720, 'avc1.64001f', 'mp4a.40.2'),
               fmt('hls-1080p', 'm3u8_native', 1080, 'avc1.640028', 'mp4a.40.2')]
        dash = [fmt('dash_sep-1', 'http_dash_segments', 480, 'avc1.4d401f', 'none'), fmt('dash_sep-2', 'http_dash_segments', 720, 'avc1.64001f', 'none'),
                fmt('dash_sep-9', 'http_dash_segments', None, 'none', 'mp4a.40.2', abr=128)]
        p, s, streamable = sf.vk_pick(progressive + hls + dash)
        self.assertEqual((p['format_id'], s['format_id'], streamable), ('dash_sep-2', 'dash_sep-9', True))
        p, s, streamable = sf.vk_pick(progressive + hls)
        self.assertEqual((p['format_id'], s['format_id'], streamable), ('hls-720p', 'hls-720p', True))
        p, s, streamable = sf.vk_pick(progressive)
        self.assertEqual((p['format_id'], s['format_id'], streamable), ('url720', 'url720', False))
        with self.assertRaises(sf.Refused) as r:
            sf.vk_pick([fmt('url1080', 'https', 1080), fmt('rtmp', 'rtmp', 720)])
        self.assertEqual(r.exception.reason, 'no_formats')


class Facts(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.d = fake(self.root)
        self.f = sf.Fetcher(args(self.root))

    def tearDown(self):
        self.temp.cleanup()

    def info(self, **kw):
        info = {'id': '-77521_162222515', 'extractor_key': 'VK', 'title': 'Клип\n в зале', 'duration': 8, 'is_live': False,
                'formats': [fmt('url480', 'https', 480), fmt('hls-480p', 'm3u8_native', 480, 'avc1.4d401f', 'mp4a.40.2', fps=25)]}
        info.update(kw)
        (self.d / 'info.json').write_text(json.dumps(info))

    def refused(self, **kw):
        with self.assertRaises(sf.Refused) as r:
            self.f.facts(VK)
        return r.exception.reason

    def test_facts_and_refusals(self):
        self.info()
        title, duration, fps, formats = self.f.facts(VK)
        self.assertEqual((title, duration, fps, formats), ('Клип в зале', 8.0, 25, ('hls-480p', 'hls-480p')))
        argv = json.loads((self.d / 'argv.log').read_text().splitlines()[-1])
        self.assertEqual(argv[-2:], ['--', 'https://vk.com/video-77521_162222515'])
        self.assertIn('vk', argv)
        self.assertEqual(argv[argv.index('--proxy') + 1], 'socks5://127.0.0.1:1080')  # the one yt-dlp proxy
        self.info(is_live=True, duration=None)
        self.assertEqual(self.refused(), 'live')
        self.info(duration=3 * 3600)
        self.assertEqual(self.refused(), 'too_long')
        self.info(duration=0)
        self.assertEqual(self.refused(), 'unavailable')
        self.info(extractor_key='Youtube')
        self.assertEqual(self.refused(), 'unavailable')
        self.info(formats=[fmt('url1080', 'https', 1080)])
        self.assertEqual(self.refused(), 'no_formats')
        # yt-dlp's VK extractor's words (vk.py, 2026.10.26) and a blocked network, as the host reads them.
        for words, reason in [
            ('ERROR: [vk] -1_2: This video is only available for registered users. Use --cookies, --cookies-from-browser or --username and --password', 'login_required'),
            ('ERROR: [vk] -1_2: Video -1_2 is only available for registered users, use --username and --password options', 'login_required'),
            ('ERROR: [vk] -1_2: Access denied to video -1_2.', 'private'),
            ('ERROR: [vk] -1_2: Video -1_2 is not available in your region.', 'geo_blocked'),
            ('ERROR: [vk] -1_2: Video -1_2 does not exist.', 'unavailable'),
            ('ERROR: [vk] -1_2: Video -1_2 is no longer available, because it has been deleted.', 'unavailable'),
            ('ERROR: [vk] -1_2: Video -1_2 has been removed from public access due to rightholder complaint.', 'unavailable'),
            ('ERROR: Unsupported URL: https://www.youtube.com/embed/abc', 'unavailable'),
            ('ERROR: [vk] -1_2: Unable to download JSON metadata: HTTP Error 404: Not Found', 'unavailable'),
            ('ERROR: [vk] -1_2: Unable to download JSON metadata: [SSL: TLSV1_UNRECOGNIZED_NAME] tlsv1 unrecognized name', 'unreachable'),
            ('ERROR: [vk] -1_2: Unable to download JSON metadata: <urlopen error timed out>', 'unreachable'),
        ]:
            (self.d / 'error.txt').write_text(words)
            self.assertEqual(self.refused(), reason, words)
        (self.d / 'error.txt').unlink()


def media(path, kind, seconds=9):
    """A source like VK's: H.264 + AAC; kind 'ts' (HLS as written with --hls-use-mpegts) or 'mp4' (index at the end)."""
    argv = [FFMPEG, '-v', 'error', '-y', '-f', 'lavfi', '-i', 'testsrc2=s=640x360:r=25:d=%d' % seconds, '-f', 'lavfi', '-i', 'sine=f=440:d=%d' % seconds,
            '-c:v', 'libx264', '-preset', 'ultrafast', '-g', '25', '-c:a', 'aac', '-b:a', '96k', '-shortest']
    argv += ['-f', 'mpegts', str(path)] if kind == 'ts' else ['-movflags', '-faststart', '-f', 'mp4', str(path)]
    subprocess.run(argv, check=True)


@unittest.skipUnless(FFMPEG, 'ffmpeg')
class Whole(unittest.TestCase):
    """requests.json asks for a VK video on the screen; status.json says ready, and every segment is made, picture and sound."""
    def run_through(self, kind):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            d = fake(root)
            fid = 'hls-360p' if kind == 'ts' else 'url360'
            media(d / (fid + '.media'), kind)
            info = {'id': '-77521_162222515', 'extractor_key': 'VK', 'title': 'VK test', 'duration': 9, 'formats': [
                fmt(fid, 'm3u8_native', 360, 'avc1.4d401e', 'mp4a.40.2', fps=25) if kind == 'ts' else fmt(fid, 'https', 360, fps=25)]}
            (d / 'info.json').write_text(json.dumps(info))
            f = sf.Fetcher(args(root))
            (root / 'state' / 'requests.json').write_text(json.dumps({'schema': 2, 'videos': [{'id': VK, 'screen': True, 'from': 0}]}))
            with patch('screen_fetcher.signal.signal'):  # (the fetcher's main sets its handlers; here it runs in a thread)
                t = threading.Thread(target=f.main, daemon=True)
                t.start()
                time.sleep(0.2)
            try:
                deadline, status = time.time() + 90, {}
                while time.time() < deadline:
                    time.sleep(0.5)
                    try:
                        status = json.loads((root / 'state' / 'status.json').read_text()).get('videos', {}).get(VK, {})
                    except (OSError, ValueError):
                        continue
                    if status.get('state') == 'error' or status.get('have') == [[0, 5]] and f.run is None:
                        break
            finally:
                f.stop.set()
                t.join(10)
            self.assertEqual(status.get('state'), 'ready', status)
            self.assertEqual(status.get('key'), VK + '-v1')
            self.assertEqual(status.get('have'), [[0, 5]], status)
            out = root / 'cache' / 'public' / (VK + '-v1')
            for k in range(5):
                self.assertGreater((out / ('v%05d.webm' % k)).stat().st_size, 500)
                self.assertGreater((out / ('a%05d.opk' % k)).stat().st_size, 100)
            downloads = [json.loads(l) for l in (d / 'argv.log').read_text().splitlines() if '-J' not in l]
            self.assertEqual(len(downloads), 1, 'one download feeds the picture and the sound')
            self.assertEqual(downloads[0][-2], '--load-info-json')
            self.assertIn('--continue', downloads[0])
            return status

    def test_hls_streams_as_it_comes(self):
        self.run_through('ts')

    def test_plain_mp4_is_encoded_once_whole(self):
        self.run_through('mp4')


if __name__ == '__main__':
    unittest.main()
