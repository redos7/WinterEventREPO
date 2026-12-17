"""VK through a proxy that takes addresses only (--vk-dns doh, the server's Cloudflare WARP), without VK or WARP:
the name allowlist, DoH answers, the relay against a stand-in upstream SOCKS5 proxy, and the host's word when it fails.

    python3 test_vk_relay.py            (nothing leaves this machine; nothing is left behind)
"""
import json, socket, struct, sys, tempfile, threading, unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import screen_fetcher as sf
from test_vk import VK, args, fake


class Names(unittest.TestCase):
    def test_vk_family_only(self):
        for ok in ('vk.com', 'VK.com.', 'm.vk.com', 'vkvideo.ru', 'api.vkvideo.ru', 'vk.ru', 'vkvd641.okcdn.ru', 'sun9-1.userapi.com',
                   'vkvd1.mycdn.me', 'pp.vk.me', 'x.vkuser.net', 'vkontakte.ru'):
            self.assertTrue(sf.vk_host(ok), ok)
        for bad in ('evilvk.com', 'vk.com.evil.net', 'vk.co', 'okcdn.ru.example.org', 'localhost', '127.0.0.1', '87.240.132.67',
                    'vk.com:443', 'a..vk.com', '-x.vk.com', '', None, 'vk.com/x', 'vk.com\x00.evil', 'xn--vk.com.example'):
            self.assertFalse(sf.vk_host(bad), bad)


def answer(*records, status=0):
    return json.dumps({'Status': status, 'Answer': [dict(zip(('name', 'type', 'TTL', 'data'), r)) for r in records]})


class Doh(unittest.TestCase):
    def test_answers(self):
        self.assertEqual(sf.doh_answer(answer(('vk.com', 1, 567, '87.240.132.67'), ('vk.com', 1, 300, '93.186.225.194')), 'vk.com'),
                         (['87.240.132.67', '93.186.225.194'], 300))
        # a CNAME first, then its addresses; a short TTL is raised to a minute
        self.assertEqual(sf.doh_answer(answer(('vkvd1.okcdn.ru', 5, 10, 'x.okcdn.ru.'), ('x.okcdn.ru', 1, 5, '5.61.23.1')), 'vkvd1.okcdn.ru'),
                         (['5.61.23.1'], 60))
        # private, loopback, link-local and malformed answers are dropped (the relay never dials into this machine's networks)
        self.assertEqual(sf.doh_answer(answer(('vk.com', 1, 60, '127.0.0.1'), ('vk.com', 1, 60, '198.51.100.83'), ('vk.com', 1, 60, '169.254.1.1'),
                                              ('vk.com', 1, 60, 'nope'), ('vk.com', 28, 60, '::1'), ('vk.com', 1, 60, '87.240.137.164')), 'vk.com')[0],
                         ['87.240.137.164'])
        for body in (answer(status=3), answer(('vk.com', 1, 60, '10.0.0.1')), answer(), 'not json', '[]', '{"Status": 0}'):
            with self.assertRaises(OSError):
                sf.doh_answer(body, 'vk.com')


class Upstream:
    """A stand-in SOCKS5 proxy like WARP's: no login, CONNECT by IPv4 address only, then echoes what it gets."""
    def __init__(self):
        self.asked = []
        self.s = socket.socket()
        self.s.bind(('127.0.0.1', 0))
        self.s.listen(8)
        self.url = 'socks5://127.0.0.1:%d' % self.s.getsockname()[1]
        threading.Thread(target=self.run, daemon=True).start()

    def run(self):
        while True:
            try:
                c, _ = self.s.accept()
            except OSError:
                return
            with c:
                try:
                    c.recv(3)
                    c.sendall(b'\x05\x00')
                    head = c.recv(4)
                    if head[3] != 1:  # a name: WARP's proxy just drops the connection
                        self.asked.append(('name', None))
                        continue
                    ip, port = socket.inet_ntoa(c.recv(4)), struct.unpack('>H', c.recv(2))[0]
                    self.asked.append((ip, port))
                    c.sendall(b'\x05\x00\x00\x01' + bytes(6))
                    while True:
                        b = c.recv(4096)
                        if not b:
                            break
                        c.sendall(b'echo:' + b)
                except OSError:
                    pass


def ask(relay, name, port=443, user=None, password=None, atyp=3):
    """A socks5h client: -> (reply code, connected socket or None)."""
    c = socket.create_connection(('127.0.0.1', int(relay.url.rsplit(':', 1)[1])), timeout=10)
    c.sendall(b'\x05\x01\x02')
    if c.recv(2) != b'\x05\x02':
        return None, None
    u, p = (user or relay.user).encode(), (password or relay.password).encode()
    c.sendall(b'\x01' + bytes([len(u)]) + u + bytes([len(p)]) + p)
    if c.recv(2) != b'\x01\x00':
        c.close()
        return 'login', None
    addr = bytes([len(name)]) + name.encode() if atyp == 3 else socket.inet_aton(name)
    c.sendall(b'\x05\x01\x00' + bytes([atyp]) + addr + struct.pack('>H', port))
    reply = c.recv(10)
    if reply[1] != 0:
        c.close()
        return reply[1], None
    return 0, c


class Relay(unittest.TestCase):
    def setUp(self):
        self.up = Upstream()
        self.looked = []
        def resolver(name):
            self.looked.append(name)
            if name == 'gone.vk.com':
                raise OSError('dns: gone.vk.com not found (status 3)')
            return ['87.240.132.67', '93.186.225.194'], 300
        self.relay = sf.VkRelay(self.up.url, resolver)

    def tearDown(self):
        self.relay.server.close()
        self.up.s.close()

    def test_vk_name_goes_out_by_address(self):
        self.assertTrue(self.relay.url.startswith('socks5h://') and '@127.0.0.1:' in self.relay.url)
        code, c = ask(self.relay, 'vkvd641.okcdn.ru')
        self.assertEqual(code, 0)
        with c:
            c.sendall(b'hello')
            self.assertEqual(c.recv(100), b'echo:hello')
        self.assertEqual(self.up.asked, [('87.240.132.67', 443)])
        code, c = ask(self.relay, 'vkvd641.okcdn.ru')  # cached: DoH is asked once per name
        c.close()
        self.assertEqual(self.looked, ['vkvd641.okcdn.ru'])

    def test_not_an_open_proxy(self):
        self.assertEqual(ask(self.relay, 'example.com')[0], 2)
        self.assertEqual(ask(self.relay, 'vk.com.evil.net')[0], 2)
        self.assertEqual(ask(self.relay, 'vk.com', port=22)[0], 2)
        self.assertEqual(ask(self.relay, '127.0.0.1', atyp=1)[0], 8)
        self.assertEqual(ask(self.relay, 'vk.com', password='wrong')[0], 'login')
        c = socket.create_connection(('127.0.0.1', int(self.relay.url.rsplit(':', 1)[1])), timeout=10)
        c.sendall(b'\x05\x01\x00')  # no login offered
        self.assertEqual(c.recv(2), b'\x05\xff')
        c.close()
        self.assertEqual(self.up.asked, [])
        self.assertEqual(self.looked, [])

    def test_unresolvable_or_dead_upstream(self):
        self.assertEqual(ask(self.relay, 'gone.vk.com')[0], 4)
        dead = sf.VkRelay('socks5://127.0.0.1:1', lambda name: (['87.240.132.67'], 60))
        self.assertEqual(ask(dead, 'vk.com')[0], 4)
        dead.server.close()


class HostWord(unittest.TestCase):
    def test_relay_in_argv_and_failure_reads_unreachable(self):
        with tempfile.TemporaryDirectory() as t:
            root = Path(t)
            d = fake(root)
            f = sf.Fetcher(args(root, vk_proxy='socks5://127.0.0.1:1', vk_dns='doh'))
            # yt-dlp's own words when the relay answers "host unreachable" (measured with a dead upstream)
            (d / 'error.txt').write_text("ERROR: [vk] -77521_162222515: Unable to download JSON metadata: ('[Errno 4] Host unreachable', "
                                         "Socks5Error(4, 'Host unreachable')) (caused by ProxyError(...)); please report this issue\n")
            with self.assertRaises(sf.Refused) as r:
                f.facts(VK)
            self.assertEqual(r.exception.reason, 'unreachable')  # the host reads «сервер не может связаться с сайтом видео»
            argv = json.loads((d / 'argv.log').read_text().splitlines()[-1])
            proxy = argv[argv.index('--proxy') + 1]
            self.assertRegex(proxy, r'^socks5h://[0-9a-f]{16}:[0-9a-f]{32}@127\.0\.0\.1:[0-9]+$')
            self.assertEqual(proxy, f.a._vk_relay.url)  # one relay per fetcher
            f.a._vk_relay.server.close()
            # YouTube never goes through the relay
            self.assertNotIn(proxy, sf.yt_dlp_args(f.a, 'dQw4w9WgXcQ'))
            # without vk_dns the proxy is passed as it is (a normal socks5h proxy on a rented box)
            plain = args(root, vk_proxy='socks5h://127.0.0.1:18431')
            self.assertEqual(sf.yt_dlp_args(plain, VK)[-2:], ['--proxy', 'socks5h://127.0.0.1:18431'])


if __name__ == '__main__':
    unittest.main()
