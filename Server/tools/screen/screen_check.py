#!/usr/bin/env python3
"""Checks the screen fetcher on its own (2.19): it plays the world's part through requests.json/status.json and a
client's part over HTTP, and measures what the world and the clients depend on.

  screen_check.py --fetcher screen_fetcher.py --id <youtube id>        time to the first segments, encode speed,
                                                                       bitrate, a far seek, the cache
  screen_check.py --fetcher screen_fetcher.py --sync                   a made-up source with a flash and a click
                                                                       every second: picture and sound of every
                                                                       segment line up (offset in ms), no gaps

Everything goes to a temporary folder; nothing is left behind.
"""
import argparse, json, os, re, shutil, struct, subprocess, sys, tempfile, time, urllib.request
from pathlib import Path

FFMPEG = '/opt/homebrew/bin/ffmpeg'


def crc_table():
    table = []
    for i in range(256):
        r = i << 24
        for _ in range(8):
            r = ((r << 1) ^ 0x04C11DB7) if r & 0x80000000 else (r << 1)
        table.append(r & 0xFFFFFFFF)
    return table


CRC = crc_table()


def ogg_page(serial, seq, granule, packets, first=False, last=False):
    lacing, body = b'', b''
    for p in packets:
        n = len(p)
        lacing += b'\xff' * (n // 255) + bytes([n % 255])
        body += p
    head = struct.pack('<4sBBqIIIB', b'OggS', 0, (2 if first else 0) | (4 if last else 0), granule, serial, seq, 0, len(lacing)) + lacing
    page = bytearray(head + body)
    crc = 0
    for b in page:
        crc = ((crc << 8) & 0xFFFFFFFF) ^ CRC[((crc >> 24) ^ b) & 0xFF]
    struct.pack_into('<I', page, 22, crc)
    return bytes(page)


def read_opk(data):
    magic, k, run, start, run_start, rate, channels, packet, count = struct.unpack_from('<4sIIqqIHHI', data, 0)
    assert magic == b'RSO1', magic
    at, packets = 40, []
    for _ in range(count):
        n = struct.unpack_from('<H', data, at)[0]
        packets.append(data[at + 2:at + 2 + n])
        at += 2 + n
    assert at == len(data)
    return dict(k=k, run=run, start=start, run_start=run_start, rate=rate, channels=channels, packet=packet, packets=packets)


def opus_to_ogg(segments, path):
    """The segments' packets as one Ogg Opus stream (one run: pre-skip from the first segment's header)."""
    first = segments[0]
    preskip = first['run_start'] - first['start']
    serial, seq, pages, granule = 1234, 0, [], 0
    pages.append(ogg_page(serial, seq, 0, [b'OpusHead' + struct.pack('<BBHIhB', 1, 2, preskip, 48000, 0, 0)], first=True)); seq += 1
    pages.append(ogg_page(serial, seq, 0, [b'OpusTags' + struct.pack('<I', 4) + b'test' + struct.pack('<I', 0)])); seq += 1
    packets = [p for s in segments for p in s['packets']]
    for i in range(0, len(packets), 50):
        chunk = packets[i:i + 50]
        granule += 960 * len(chunk)
        pages.append(ogg_page(serial, seq, granule, chunk, last=i + 50 >= len(packets))); seq += 1
    Path(path).write_bytes(b''.join(pages))


class Stand:
    def __init__(self, args, tmp):
        self.tmp = tmp
        self.screen = tmp / 'screen'
        self.screen.mkdir()
        self.port = args.port
        self.base = 'http://127.0.0.1:%d/screen/' % self.port
        argv = [sys.executable, args.fetcher, '--screen-dir', str(self.screen), '--cache', str(tmp / 'cache'), '--base-url', self.base,
                '--serve', '127.0.0.1:%d' % self.port, '--min-free-gb', '10', '--cache-gb', '4']
        if args.local:
            argv += ['--local', str(args.local)]
        self.p = subprocess.Popen(argv, stdout=open(tmp / 'fetcher.log', 'wb'), stderr=subprocess.STDOUT)

    def want(self, videos):
        temp = self.screen / 'requests.tmp'
        temp.write_text(json.dumps({'schema': 2, 'videos': videos}))
        os.replace(temp, self.screen / 'requests.json')

    def status(self, vid):
        try:
            return json.loads((self.screen / 'status.json').read_text())['videos'].get(vid) or {}
        except (FileNotFoundError, json.JSONDecodeError):
            return {}

    def made_to(self, vid, k):
        """How many segments exist without a gap from segment k."""
        for a, b in self.status(vid).get('have', []):
            if a <= k < b:
                return b - k
        return 0

    def wait(self, test, limit, step=0.05):
        start = time.time()
        while time.time() - start < limit:
            value = test()
            if value:
                return time.time() - start
            time.sleep(step)
        return None

    def get(self, key, name):
        t = time.time()
        with urllib.request.urlopen(self.base + key + '/' + name, timeout=10) as r:
            data = r.read()
            return data, time.time() - t, r.headers.get('Cache-Control')

    def close(self):
        self.p.terminate()
        try:
            self.p.wait(10)
        except subprocess.TimeoutExpired:
            self.p.kill()


def youtube(args, s):
    vid = args.id
    s.want([{'id': vid, 'screen': False, 'from': None}])
    t = s.wait(lambda: s.status(vid).get('state') in ('ready', 'error'), 120)
    st = s.status(vid)
    print('facts in %.1f s: %s %r %.1f s' % (t or -1, st.get('state'), st.get('title'), st.get('duration', 0)))
    if st.get('state') != 'ready':
        return st.get('error')
    if args.prefetch:
        t = s.wait(lambda: s.made_to(vid, 0) >= 4, 120)
        print('queued: first 8 s made ahead of time in %.1f s' % (t or -1))
    shown = time.time()
    s.want([{'id': vid, 'screen': True, 'from': 0}])
    t1 = s.wait(lambda: s.made_to(vid, 0) >= 1, 120)
    t3 = s.wait(lambda: s.made_to(vid, 0) >= 3, 120)
    print('on the screen: first segment after %.1f s, 6 s ahead (the world starts the playhead) after %.1f s' % (t1 or -1, t3 or -1))
    key = st['key']
    total, took = 0, []
    for k in range(3):
        for name in ('v%05d.webm' % k, 'a%05d.opk' % k):
            data, dt, cache = s.get(key, name)
            total += len(data)
            took.append(dt)
    print('segments 0-2 over HTTP: %.0f kB, slowest %.0f ms, Cache-Control %r' % (total / 1e3, max(took) * 1e3, cache))
    # The playhead runs in real time from here: how far ahead does the encoder keep?
    start = time.time()
    leads = []
    while time.time() - start < args.play:
        pos = time.time() - start
        k = int(pos // 2)
        s.want([{'id': vid, 'screen': True, 'from': k}])
        leads.append(s.made_to(vid, k) * 2 - (pos - k * 2))
        time.sleep(1)
    print('playing %d s: made ahead of the playhead min %.1f s, at the end %.1f s' % (args.play, min(leads), leads[-1]))
    # Bitrate of what was made.
    folder = s.tmp / 'cache' / 'public' / key
    v = sorted(folder.glob('v*.webm'))
    a = sorted(folder.glob('a*.opk'))
    if v:
        vb = sum(f.stat().st_size for f in v) * 8 / (len(v) * 2) / 1e3
        ab = sum(f.stat().st_size for f in a) * 8 / (len(a) * 2) / 1e3
        print('made %d segments: picture %.0f kbit/s, sound %.0f kbit/s' % (len(v), vb, ab))
    if args.seek:
        target = int(args.seek // 2)
        t0 = time.time()
        s.want([{'id': vid, 'screen': True, 'from': target}])
        t = s.wait(lambda: s.made_to(vid, target) >= 3, 300)
        print('seek to %d s (not made): 6 s there after %.1f s' % (args.seek, t or -1))
    log = (s.tmp / 'fetcher.log').read_text(errors='replace').splitlines()
    for line in log:
        if 'first segment' in line or 'encoder from' in line or 'refused' in line or 'failed' in line:
            print('  fetcher:', line[:200])
    return None


def make_sync_source(local, seconds=20, fps=25, vid='SyncCheck01'):
    """A made-up video for the fetcher's --local: black with a white frame at every whole second, and a 10 ms click
    at every whole second (on the flash's frame)."""
    local = Path(local)
    local.mkdir(parents=True, exist_ok=True)
    subprocess.run([FFMPEG, '-v', 'error', '-y', '-f', 'lavfi', '-i', 'color=c=black:s=640x360:r=%d:d=%d' % (fps, seconds),
                    '-vf', "geq=lum='if(eq(mod(N,%d),0),235,16)':cb=128:cr=128" % fps, '-c:v', 'libx264', '-g', '50', '-f', 'mp4', str(local / (vid + '.v'))], check=True)
    subprocess.run([FFMPEG, '-v', 'error', '-y', '-f', 'lavfi', '-i', "aevalsrc='if(lt(mod(t,1),0.01),0.8*sin(2*PI*1000*t),0)':s=48000:d=%d" % seconds,
                    '-ac', '2', '-c:a', 'aac', '-b:a', '192k', '-f', 'mp4', str(local / (vid + '.a'))], check=True)
    (local / (vid + '.json')).write_text(json.dumps({'title': 'Проверка синхронности', 'duration': seconds, 'fps': fps}))


def sync(args, s, tmp):
    """A flash and a click every second (the click on the flash's frame); the segments must carry them together."""
    local = tmp / 'local'
    vid, seconds, fps = 'SyncCheck01', args.length, 25
    make_sync_source(local, seconds, fps, vid)
    s.want([{'id': vid, 'screen': True, 'from': args.start // 2}])
    n = (seconds + 1) // 2
    first = args.start // 2
    if s.wait(lambda: s.made_to(vid, first) >= n - first, 120) is None:
        print('not made in time')
        return 'timeout'
    key = s.status(vid)['key']
    flashes, segs = [], []
    for k in range(first, n):
        data, _, _ = s.get(key, 'v%05d.webm' % k)
        (tmp / 'seg.webm').write_bytes(data)
        out = subprocess.run([FFMPEG, '-v', 'error', '-i', str(tmp / 'seg.webm'), '-vf', 'scale=8:8,format=gray', '-f', 'rawvideo', '-'], capture_output=True, check=True).stdout
        frames = [out[i:i + 64] for i in range(0, len(out), 64)]
        for i, f in enumerate(frames):
            if sum(f) / 64 > 120:
                flashes.append(k * 2 + i / fps)
        segs.append(read_opk(s.get(key, 'a%05d.opk' % k)[0]))
    runs = {x['run'] for x in segs}
    opus_to_ogg(segs, tmp / 'sound.ogg')
    pcm = subprocess.run([FFMPEG, '-v', 'error', '-i', str(tmp / 'sound.ogg'), '-ac', '1', '-f', 's16le', '-'], capture_output=True, check=True).stdout
    samples = struct.unpack('<%dh' % (len(pcm) // 2), pcm)
    origin = segs[0]['run_start'] / 48000  # the first decoded sample after the pre-skip
    clicks, last = [], -1
    for i, x in enumerate(samples):
        if abs(x) > 6000 and (last < 0 or i - last > 24000):
            clicks.append(origin + i / 48000)
            last = i
    pairs = [(f, min(clicks, key=lambda c: abs(c - f))) for f in flashes]
    offsets = [(c - f) * 1e3 for f, c in pairs]
    print('sync from %d s: %d segments, %d encoder run(s), %d flashes, %d clicks' % (args.start, n - first, len(runs), len(flashes), len(clicks)))
    print('flash times %s ...' % ', '.join('%.3f' % f for f in flashes[:4]))
    if args.verbose:
        print('flashes', ['%.3f' % f for f in flashes]); print('clicks', ['%.3f' % c for c in clicks])
    print('click - flash: mean %+.1f ms, worst %+.1f ms (a frame is %.0f ms)' % (sum(offsets) / len(offsets), max(offsets, key=abs), 1e3 / fps))
    starts = [x['start'] for x in segs]
    steps = {b - a for a, b in zip(starts, starts[1:])}
    print('sound segments: starts step by %s samples, packets %s, decoded %.3f s for %.3f s of video' % (sorted(steps), sorted({len(x['packets']) for x in segs})[:3], len(samples) / 48000, seconds - first * 2))
    bad = [o for o in offsets if abs(o) > 1e3 / fps]
    return 'offset' if bad or not flashes else None


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--fetcher')
    p.add_argument('--make-sync-source', metavar='DIR', help='only write the flash-and-click source (SyncCheck01) into DIR')
    p.add_argument('--id')
    p.add_argument('--sync', action='store_true')
    p.add_argument('--length', type=int, default=20)
    p.add_argument('--start', type=int, default=0, help='--sync: where the screen is put (a seek: the encoder starts there)')
    p.add_argument('--play', type=int, default=30)
    p.add_argument('--seek', type=float)
    p.add_argument('--prefetch', action='store_true')
    p.add_argument('--port', type=int, default=28095)
    p.add_argument('--keep', action='store_true')
    p.add_argument('--verbose', action='store_true')
    args = p.parse_args()
    if args.make_sync_source:
        make_sync_source(args.make_sync_source, args.length)
        return
    tmp = Path(tempfile.mkdtemp(prefix='screen-check-', dir='/tmp'))
    args.local = tmp / 'local' if args.sync else None
    if args.sync:
        args.local.mkdir()
    s = Stand(args, tmp)
    try:
        time.sleep(0.5)
        if args.sync:
            shutil.rmtree(args.local)
            failure = sync(args, s, tmp)
        else:
            failure = youtube(args, s)
    finally:
        s.close()
        if not args.keep:
            shutil.rmtree(tmp, ignore_errors=True)
        else:
            print('kept', tmp)
    print('RESULT', 'ok' if failure is None else 'FAIL ' + str(failure))
    sys.exit(0 if failure is None else 1)


if __name__ == '__main__':
    main()
