#!/usr/bin/env python3
"""Local preview of the landing without a game server (stdlib only).

    python3 ServerHost/web/tools/dev-server.py [--port 8099] [--mode evening|quiet|hidden|offline|error|down] [--no-info]
                                               [--art <folder with manifest.json>] [--album]

Serves ServerHost/web/ like the real web server (Caddy) would, plus fakes:
  GET /api/public/status  → tools/fake/status-<mode>.json (an evening with 20 players by default)
                            mode "error" answers 503 {"error": "unavailable"}; mode "down" drops the connection
  GET /api/public/info    → tools/fake/info.json (or 404 with --no-info)
  GET /admin/             → a stub page standing in for the panel login
Switch the mode while it runs: open /__dev/mode?set=offline (any mode name). Listens on 127.0.0.1 only.
"""
import argparse
import json
import random
from http import HTTPStatus
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

WEB = Path(__file__).resolve().parents[1]
FAKE = Path(__file__).resolve().parent / 'fake'
MODES = ('evening', 'quiet', 'hidden', 'offline', 'error', 'down')
STATE = {'mode': 'evening', 'info': True, 'art': None, 'album': False}


class Handler(SimpleHTTPRequestHandler):
    def __init__(self, *a, **kw):
        super().__init__(*a, directory=str(WEB), **kw)

    def log_message(self, fmt, *args):  # quiet: one line per API hit is enough
        if '/api/' in (self.path or ''):
            super().log_message(fmt, *args)

    def send_json(self, code, obj, cache='max-age=2'):
        body = json.dumps(obj, ensure_ascii=False).encode()
        self.send_response(code)
        self.send_header('Content-Type', 'application/json; charset=utf-8')
        self.send_header('Cache-Control', cache)
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def end_headers(self):
        self.send_header('X-Content-Type-Options', 'nosniff')
        super().end_headers()

    def do_GET(self):
        url = urlparse(self.path)
        if url.path == '/api/public/status':
            mode = STATE['mode']
            if mode == 'down':
                self.close_connection = True
                return
            if mode == 'error':
                return self.send_json(503, {'error': 'unavailable'}, 'no-store')
            data = json.loads((FAKE / f'status-{mode}.json').read_text())
            if data['server'].get('online') and data['players'].get('list'):
                random.shuffle(data['players']['list'])
            return self.send_json(200, data)
        if url.path == '/api/public/photos':
            photos = []
            if STATE['album']:
                # --album: two made-up album entries; the picture is one of the page's own game screenshots
                names = STATE['mode'] != 'hidden'
                photos = [{'id': 'portrait-1797800000-1', 'taken_at': 1797800000, 'heads': [[520, 430], [1010, 400]],
                           'names': ['Kaspar_fan ✦ Мастер снежных крепостей', 'Мармеладка ✦ <b>Друг</b> & ""'] if names else []},
                          {'id': 'portrait-1797790000-2', 'taken_at': 1797790000, 'heads': [[800, 380]],
                           'names': ['snow_bandit'] if names else []}]
            return self.send_json(200, {'schema': 1, 'names_public': STATE['mode'] != 'hidden', 'photos': photos, 'next': None})
        if STATE['album'] and url.path.startswith('/api/public/photos/portrait-') and url.path.endswith('.jpg'):
            body = (WEB / 'assets' / 'art' / 'screen-karaoke-hall.jpg').read_bytes()
            self.send_response(200)
            self.send_header('Content-Type', 'image/jpeg')
            self.send_header('Content-Length', str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return
        if url.path == '/api/public/info':
            if not STATE['info']:
                return self.send_json(404, {'error': 'not found'}, 'no-store')
            return self.send_json(200, json.loads((FAKE / 'info.json').read_text()), 'max-age=60')
        if url.path == '/__dev/mode':
            want = parse_qs(url.query).get('set', [''])[0]
            if want in MODES:
                STATE['mode'] = want
            return self.send_json(200, {'mode': STATE['mode'], 'modes': MODES}, 'no-store')
        if STATE['art'] and url.path.startswith('/assets/art/'):
            f = (STATE['art'] / url.path[len('/assets/art/'):]).resolve()
            if STATE['art'] in f.parents and f.is_file():
                body = f.read_bytes()
                ctype = {'.json': 'application/json', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.png': 'image/png'}.get(f.suffix, 'application/octet-stream')
                self.send_response(200)
                self.send_header('Content-Type', ctype)
                self.send_header('Content-Length', str(len(body)))
                self.end_headers()
                self.wfile.write(body)
                return
            self.send_error(404)
            return
        if url.path.rstrip('/') == '/admin':
            body = ('<!doctype html><meta charset="utf-8"><title>Admin (dev stub)</title>'
                    '<body style="font:16px system-ui;background:#0a1330;color:#eef2fb;padding:3rem">'
                    '<h1>Admin login</h1><p>The real panel login is served here by the web server. '
                    '<a style="color:#f0c96b" href="/">Back</a></p>').encode()
            self.send_response(HTTPStatus.OK)
            self.send_header('Content-Type', 'text/html; charset=utf-8')
            self.send_header('Content-Length', str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return
        return super().do_GET()


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--port', type=int, default=8099)
    ap.add_argument('--mode', choices=MODES, default='evening')
    ap.add_argument('--no-info', action='store_true', help='/api/public/info answers 404 (operator set nothing)')
    ap.add_argument('--art', type=Path, help='serve /assets/art/ from this folder instead (e.g. the art agent\'s output)')
    ap.add_argument('--album', action='store_true', help='the guest album has two made-up photos (names hidden in mode hidden)')
    a = ap.parse_args()
    STATE['mode'], STATE['info'] = a.mode, not a.no_info
    STATE['art'] = a.art.resolve() if a.art else None
    STATE['album'] = a.album
    srv = ThreadingHTTPServer(('127.0.0.1', a.port), Handler)
    print(f'landing preview: http://127.0.0.1:{a.port}/  (mode {a.mode}; switch: /__dev/mode?set=offline)')
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == '__main__':
    main()
