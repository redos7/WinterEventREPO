#!/usr/bin/env python3
"""A TCP proxy that behaves like the bad lines of our players, for tests of the hall screen's video.

    fault_proxy.py <listen port> <target host:port> [freeze=16384] [kbps=800] [loss=0.05] [cut=0.02] [dark=25:20] [delay=80] [file=PATH] [dead]

freeze=N   each connection stops for ever after N bytes to the client (the provider-side filter seen in Russia)
kbps=N     everything together at most N kbit/s to the client
loss=P     each 1400 bytes with probability P comes 0.2-1.2 s late, as a lost packet sent again
cut=P      each connection is reset at a random moment with probability P per 16 kB
dark=A:B   from second A for B seconds nothing passes, neither old nor new connections
delay=MS   the round trip: once for the connection, once for each request
file=PATH  dark while this file is there
dead       connections are accepted by nobody (nothing answers)
"""
import os, random, socket, sys, threading, time


def main():
    port, target = int(sys.argv[1]), sys.argv[2].rsplit(':', 1)
    opt = dict((x.split('=') + ['1'])[:2] for x in sys.argv[3:])
    freeze, kbps, loss, cut = int(opt.get('freeze', 0)), float(opt.get('kbps', 0)), float(opt.get('loss', 0)), float(opt.get('cut', 0))
    delay = float(opt.get('delay', 0)) / 1000
    dark = [float(x) for x in opt['dark'].split(':')] if 'dark' in opt else None
    began, lock, clock = time.monotonic(), threading.Lock(), [0.]
    count = {'connections': 0, 'frozen': 0, 'bytes': 0}

    def is_dark():
        return dark and dark[0] <= time.monotonic() - began < dark[0] + dark[1] or 'file' in opt and os.path.exists(opt['file'])

    def one(c):
        try:
            while is_dark() or 'dead' in opt:
                time.sleep(.2)
            time.sleep(delay)
            up = socket.create_connection((target[0], int(target[1])), timeout=10)
        except OSError:
            return c.close()
        def forward():
            try:
                while True:
                    d = c.recv(65536)
                    if not d:
                        break
                    while is_dark():
                        time.sleep(.1)
                    time.sleep(delay)
                    up.sendall(d)
            except OSError:
                pass
            try:
                up.shutdown(socket.SHUT_WR)
            except OSError:
                pass
        threading.Thread(target=forward, daemon=True).start()
        sent = 0
        try:
            while True:
                d = up.recv(1400)
                if not d:
                    break
                if freeze and sent + len(d) > freeze:
                    count['frozen'] += 1
                    time.sleep(30)
                    break
                if loss and random.random() < loss:
                    time.sleep(random.uniform(.2, 1.2))
                if cut and random.random() < cut * 1400 / 16384:
                    break
                while is_dark():
                    time.sleep(.1)
                if kbps:
                    with lock:
                        now = time.monotonic()
                        clock[0] = max(clock[0], now) + len(d) * 8 / (kbps * 1000)
                        wait = clock[0] - now
                    if wait > .001:
                        time.sleep(wait)
                c.sendall(d)
                sent += len(d)
                count['bytes'] += len(d)
        except OSError:
            pass
        for s in (c, up):
            s.close()

    server = socket.socket()
    server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    server.bind(('127.0.0.1', port))
    server.listen(512)
    print('fault proxy on', port, opt, file=sys.stderr, flush=True)
    try:
        while True:
            c, _ = server.accept()
            c.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            count['connections'] += 1
            threading.Thread(target=one, args=(c,), daemon=True).start()
    except KeyboardInterrupt:
        pass


if __name__ == '__main__':
    main()
