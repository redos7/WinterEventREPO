#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Starlight Cabaret server panel: one dependency-free Python service, server-rendered page + small JS.

It talks to the adapter (red-luxon-native) only through files: control/state.json (the adapter writes it four times a
second) and the inbox/outbox RPC. No shell commands are accepted by this API.

Access
- No panel password configured (default): LAN/loopback only, as before. Binding to a public or wildcard address is
  refused, requests from outside loopback and the bind address's private /24 (or --allow-net) are refused, and the Host
  header must be the bind address (DNS-rebinding guard). Reach it from elsewhere through an SSH tunnel.
- Panel password configured (`panel.py set-password`, a salted PBKDF2 record in a 0600 file): a login page, a session
  cookie (HttpOnly, SameSite=Strict, Secure with --secure-cookie), lockout after failed logins. Only then may it bind to
  a non-private address, and it should still sit behind a TLS reverse proxy (--public-origin https://name).
- Every mutation is a POST with the page's CSRF token and a same-origin Origin header. Nothing changes on GET.
"""
import argparse
import getpass
import hashlib
import hmac
import ipaddress
import json
import os
import re
import secrets
import subprocess
import sys
import threading
import time
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs

ROOT = Path(os.environ.get("REPOMODS_LUXON_ROOT", str(Path(__file__).resolve().parents[1]))).resolve()
CONTROL = ROOT / "control"
CSRF = secrets.token_urlsafe(32)          # LAN mode: one token per panel process, embedded in the page
LOCK = threading.Lock()
NATIVE_APP, NATIVE_VERSION = "99515094-45b7-4c98-ab70-a448c548c83d", "v0.5.4.net3.native1"
STARTED = time.time()
ROLES = ("guest", "dj", "operator", "host")
# Room passwords: the adapter verifies on its event loop, so the rounds are bounded (native_password.hpp: 5000 ≈ 5 ms).
ROOM_KDF_ROUNDS = 5000
PANEL_KDF_ROUNDS = 200_000                # the panel's own login: checked here, in a request thread


# ---------------------------------------------------------------- adapter RPC and state
def rpc(request):
    # One mutation at a time; transport timeout never blindly resubmits an action.
    with LOCK:
        ident = uuid.uuid4().hex
        inbox, outbox = CONTROL / "inbox", CONTROL / "outbox"
        if not inbox.is_dir():
            raise RuntimeError("Luxon control service is not ready")
        temp = inbox / (ident + ".tmp")
        target = inbox / (ident + ".json")
        fd = os.open(temp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)   # may carry a password hash: private
        with os.fdopen(fd, "w") as f:
            f.write(json.dumps(request))
        temp.replace(target)
        response = outbox / target.name
        for _ in range(100):
            if response.exists():
                result = json.loads(response.read_text())
                response.unlink()
                return result
            time.sleep(.05)
        raise TimeoutError("Luxon did not acknowledge the command. Refresh state before retrying.")


def snapshot():
    # (The pre-native Unity "game worker" backend and its controls were removed in panel 2: native rooms only.)
    return json.loads((CONTROL / "state.json").read_text())


_ticks = {}        # room -> [(wall, tick), ...] for the measured tick rate
_cache = {}


def cached(key, seconds, make):
    hit = _cache.get(key)
    if hit and time.time() - hit[0] < seconds:
        return hit[1]
    value = make()
    _cache[key] = (time.time(), value)
    return value


def etime_seconds(text):
    # ps etime: [[dd-]hh:]mm:ss
    days, _, rest = text.strip().rpartition("-")
    parts = [int(x) for x in rest.split(":")]
    while len(parts) < 3:
        parts.insert(0, 0)
    return (int(days) if days else 0) * 86400 + parts[0] * 3600 + parts[1] * 60 + parts[2]


def processes():
    """Uptime of the world and the adapter (ps, no shell). Several worlds on one machine (test stands): the oldest."""
    def make():
        found, mine = {}, {}
        try:
            out = subprocess.run(["ps", "-A", "-o", "etime=,command="], capture_output=True, text=True, timeout=3).stdout
        except (OSError, subprocess.SubprocessError):
            return found
        for line in out.splitlines():
            parts = line.strip().split(None, 1)
            if len(parts) != 2:
                continue
            for name in ("red-native-world", "red-luxon-native"):
                if name in parts[1].split(" ", 1)[0]:
                    try:
                        seconds = etime_seconds(parts[0])
                    except ValueError:
                        continue
                    found[name] = max(found.get(name, 0), seconds)
                    if str(ROOT) in parts[1]:     # this installation's own process (its paths are in the command line)
                        mine[name] = max(mine.get(name, 0), seconds)
        return {**found, **mine}
    return cached("ps", 10, make)


def binaries():
    def make():
        out = {}
        for name in ("red-native-world", "red-luxon-native", "panel.py"):
            path = ROOT / "bin" / name
            if path.is_file():
                try:
                    out[name] = hashlib.sha256(path.read_bytes()).hexdigest()[:12]
                except OSError:
                    pass
        return out
    return cached("bin", 60, make)


def checkpoint_age():
    for folder in (os.environ.get("REPOMODS_WORLD_DIR"), ROOT / "world", ROOT / "runtime"):
        if folder and (Path(folder) / "worlds.json").is_file():
            return int(time.time() - (Path(folder) / "worlds.json").stat().st_mtime)
    return None


def tick_rate(room, tick):
    now = time.time()
    samples = _ticks.setdefault(room, [])
    if not samples or samples[-1][1] != tick:
        samples.append((now, tick))
    while len(samples) > 2 and now - samples[1][0] > 6:
        samples.pop(0)
    if len(samples) < 2 or samples[-1][0] - samples[0][0] < 1:
        return None
    (t0, k0), (t1, k1) = samples[0], samples[-1]
    return round((k1 - k0) / (t1 - t0), 1) if k1 >= k0 else None


def summary():
    """A compact view of state.json for the page (state.json itself is ~100 KB of world state)."""
    state = snapshot()
    age = max(0, int(time.time() - state.get("timestamp", 0)))
    procs, bins = processes(), binaries()
    rooms = []
    for r in state["rooms"]:
        w = r.get("native_world") or {}
        quest = w.get("quest") or {}
        teams = quest.get("teams") or []
        team_of = {}
        for t in teams:
            for actor in t.get("members") or []:
                team_of[actor] = t.get("name") or ("#%s" % t.get("id"))
        quest_rooms = quest.get("rooms") or []
        world_players = {p.get("actor"): p for p in (w.get("players") or [])}
        players = []
        for p in r.get("players") or []:
            wp = world_players.get(p.get("actor"), {})
            wing = wp.get("wing")
            place = quest_rooms[wing]["id"] if isinstance(wing, int) and 0 <= wing < len(quest_rooms) else None
            players.append({"actor": p.get("actor"), "name": p.get("name") or "", "server": bool(p.get("server")),
                            "role": (wp.get("role") or {}).get("kind", "guest") if wp else None,
                            "team": team_of.get(p.get("actor")), "place": place, "in_world": bool(wp)})
        hunt = quest.get("hunt") or None
        screen = w.get("screen") or {}
        play = w.get("screen_play") or None
        stage = w.get("stage_roles") or {}
        lights = w.get("hall_lights") or {}
        track = stage.get("dj_track")
        rooms.append({
            "room": r["room"], "app": r.get("app"), "version": r.get("version"), "backend": r.get("backend"),
            "open": bool(r.get("open")), "ready": bool(r.get("worker_connected")), "persistent": bool(r.get("persistent")),
            "password": r.get("password"),           # None: this adapter has no room passwords
            "capacity": r.get("capacity") or w.get("capacity"), "count": len([p for p in players if not p["server"]]),
            "tick": w.get("tick"), "tick_rate": tick_rate(r["room"], w.get("tick")) if isinstance(w.get("tick"), int) else None,
            "paused_empty": w.get("paused_empty"), "map_commit": (w.get("map") or {}).get("source_commit"),
            "players": players,
            "evening": {"difficulty": quest.get("difficulty"), "solved": quest.get("solved"), "goal": quest.get("goal"),
                        "teams": [{"name": t.get("name"), "members": len(t.get("members") or []), "place": t.get("place")} for t in teams],
                        "hunt": {"running": hunt.get("running"), "remaining": hunt.get("remaining")} if isinstance(hunt, dict) else None},
            "stage": {"playing": {"title": play.get("title"), "playing": play.get("playing"), "waiting": play.get("waiting"),
                                  "owner": play.get("owner")} if isinstance(play, dict) else None,
                      "queue": [{"title": q.get("title"), "state": q.get("state"), "source": q.get("source") if isinstance(q.get("source"), str) else None}
                                for q in (screen.get("queue") or [])][:12],
                      "films": len(screen.get("films")) if isinstance(screen.get("films"), (list, dict)) else screen.get("films"), "fetcher": screen.get("fetcher"),
                      "dj_track": track if isinstance(track, (str, int)) or track is None else (track.get("title") if isinstance(track, dict) else None),
                      "lights": lights.get("scene"), "brightness": lights.get("brightness")},
        })
    return {"ok": True, "backend": state.get("backend"), "age": age, "connections": state.get("connections"),
            "world_up": procs.get("red-native-world"), "adapter_up": procs.get("red-luxon-native"),
            "panel_up": int(time.time() - STARTED), "binaries": bins, "checkpoint_age": checkpoint_age(),
            "rooms": rooms}


def room_password_record(password):
    salt = secrets.token_bytes(16)
    digest = hashlib.pbkdf2_hmac("sha256", password.encode(), salt, ROOM_KDF_ROUNDS, 32)
    return {"kdf": "pbkdf2-sha256", "iterations": ROOM_KDF_ROUNDS, "salt": salt.hex(), "hash": digest.hex()}


# ---------------------------------------------------------------- the panel's own login
def read_panel_password(path):
    if not path or not Path(path).is_file():
        return None
    record = json.loads(Path(path).read_text())
    if record.get("kdf") != "pbkdf2-sha256" or len(bytes.fromhex(record["hash"])) != 32:
        raise SystemExit("Invalid panel password file " + str(path))
    if Path(path).stat().st_mode & 0o077:
        raise SystemExit("Panel password file %s must not be readable by others (chmod 600)" % path)
    return record


def check_panel_password(record, given):
    digest = hashlib.pbkdf2_hmac("sha256", given.encode(), bytes.fromhex(record["salt"]), int(record["iterations"]), 32)
    return hmac.compare_digest(digest, bytes.fromhex(record["hash"]))


def set_panel_password(path):
    first = getpass.getpass("New panel password (12+ characters): ")
    if len(first) < 12:
        raise SystemExit("Too short: use at least 12 characters")
    if getpass.getpass("Again: ") != first:
        raise SystemExit("The two entries differ")
    salt = secrets.token_bytes(16)
    record = {"kdf": "pbkdf2-sha256", "iterations": PANEL_KDF_ROUNDS, "salt": salt.hex(),
              "hash": hashlib.pbkdf2_hmac("sha256", first.encode(), salt, PANEL_KDF_ROUNDS, 32).hex()}
    tmp = Path(str(path) + ".tmp")
    fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as f:
        json.dump(record, f)
    tmp.replace(path)
    print("Panel password stored (salted PBKDF2-SHA256) in", path, "- restart the panel to apply.")


class Logins:
    """Sessions in memory (a restart logs everyone out) and lockouts: 5 failures per client address, then 15 min;
    30 failures from anywhere within 15 min lock every login for 15 min."""
    def __init__(self):
        self.sessions, self.fails, self.recent, self.lock = {}, {}, [], threading.Lock()

    def locked(self, who):
        now = time.time()
        with self.lock:
            self.recent = [t for t in self.recent if now - t < 900]
            if len(self.recent) >= 30:
                return int(900 - (now - self.recent[-30]))
            count, last = self.fails.get(who, (0, 0))
            if count >= 5 and now - last < 900:
                return int(900 - (now - last))
        return 0

    def failed(self, who):
        now = time.time()
        with self.lock:
            count, last = self.fails.get(who, (0, 0))
            self.fails[who] = ((count if now - last < 900 else 0) + 1, now)
            self.recent.append(now)

    def open(self, who):
        with self.lock:
            self.fails.pop(who, None)
            token, csrf = secrets.token_urlsafe(32), secrets.token_urlsafe(32)
            self.sessions[token] = (time.time() + 12 * 3600, csrf)
            return token, csrf

    def get(self, token):
        with self.lock:
            hit = self.sessions.get(token or "")
            if not hit or hit[0] < time.time():
                self.sessions.pop(token or "", None)
                return None
            return hit[1]

    def close(self, token):
        with self.lock:
            self.sessions.pop(token or "", None)


# ---------------------------------------------------------------- page
STYLE = r'''
:root{--bg:#0e1419;--panel:#151f27;--panel2:#1b2832;--line:#2d3e4b;--text:#e6edf3;--muted:#a3b3c2;--accent:#7fd6c4;--ok:#7fd99a;--warn:#f0c46c;--bad:#ff9d91;--btn:#22323e;--btnh:#2c4252;--focus:#ffd479}
*{box-sizing:border-box}html{-webkit-text-size-adjust:100%}body{margin:0;background:var(--bg);color:var(--text);font:16px/1.45 system-ui,-apple-system,"Segoe UI",Roboto,sans-serif}
a{color:var(--accent)}main{max-width:1180px;margin:0 auto;padding:0 16px 40px}
header.top{position:sticky;top:0;z-index:5;background:rgba(14,20,25,.96);border-bottom:1px solid var(--line);backdrop-filter:blur(6px)}
.top .in{max-width:1180px;margin:0 auto;padding:10px 16px;display:flex;gap:12px;align-items:center;flex-wrap:wrap}
.top h1{font-size:19px;margin:0;flex:1 1 auto;min-width:0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.pill{display:inline-flex;align-items:center;gap:6px;border-radius:999px;padding:4px 11px;font-size:14px;border:1px solid var(--line);background:var(--panel2);white-space:nowrap}
.pill::before{content:"";width:9px;height:9px;border-radius:50%;background:var(--muted)}
.pill.ok::before{background:var(--ok)}.pill.warn::before{background:var(--warn)}.pill.bad::before{background:var(--bad)}
.lang{display:flex;gap:4px}.lang button{min-height:44px;min-width:48px;padding:4px 10px;font-size:14px}
.lang button[aria-pressed=true]{background:var(--accent);color:#06221d;border-color:var(--accent)}
.banner{margin:14px 0 0;border-radius:12px;padding:12px 14px;border:1px solid #7a5a2b;background:#2a2216;color:#ffe2ad}
.banner[hidden]{display:none}
.cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(160px,1fr));gap:10px;margin:16px 0}
.card{background:var(--panel);border:1px solid var(--line);border-radius:12px;padding:10px 12px;min-width:0}
.card .k{font-size:13px;color:var(--muted);text-transform:uppercase;letter-spacing:.04em}.card .v{font-size:22px;font-weight:650;margin-top:2px;overflow-wrap:anywhere}
.card .s{font-size:13px;color:var(--muted);overflow-wrap:anywhere}
.v.ok{color:var(--ok)}.v.warn{color:var(--warn)}.v.bad{color:var(--bad)}
h2{font-size:18px;margin:22px 0 10px}h3{font-size:16px;margin:0 0 8px}
.tabs{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:12px}
.tab{display:flex;flex-direction:column;align-items:flex-start;gap:2px;text-align:left;min-width:150px}
.tab[aria-selected=true]{border-color:var(--accent);box-shadow:inset 0 0 0 1px var(--accent)}
.tab small{color:var(--muted)}
section.box,.box{background:var(--panel);border:1px solid var(--line);border-radius:14px;padding:14px;margin:0 0 12px;min-width:0}
.grid2{display:grid;grid-template-columns:1fr 1fr;gap:12px}
.row{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.row>p{flex-basis:100%;margin:0}
.badge{display:inline-block;border-radius:6px;padding:2px 8px;font-size:13px;font-weight:600;background:var(--panel2);border:1px solid var(--line)}
.badge.ok{color:var(--ok);border-color:#2f5b3d}.badge.bad{color:var(--bad);border-color:#6b3a35}.badge.warn{color:var(--warn);border-color:#6b5631}
button,input,select{font:inherit;color:inherit;background:var(--btn);border:1px solid #47606f;border-radius:10px;padding:10px 14px;min-height:48px}
button{cursor:pointer}button:hover:not(:disabled){background:var(--btnh)}button:disabled{opacity:.45;cursor:not-allowed}
button.primary{background:#1e5a4f;border-color:#3c9a86}button.primary:hover:not(:disabled){background:#246b5e}
button.danger{border-color:#b0655d;color:#ffd0ca}button.danger:hover:not(:disabled){background:#4a2723}
:focus-visible{outline:3px solid var(--focus);outline-offset:2px}
input[type=checkbox]{width:24px;height:24px;min-height:0;padding:0;margin:0;accent-color:var(--accent);flex:none}
label.check{display:inline-flex;gap:10px;align-items:center;min-height:44px;margin:4px 0 0;cursor:pointer;color:var(--text)}
input{width:100%;min-width:0;background:#101a21}label{display:block;font-size:14px;color:var(--muted);margin-bottom:6px}
.field{flex:1 1 220px;min-width:0}
.status{min-height:1.4em;font-size:14px;margin-top:6px}.status.ok{color:var(--ok)}.status.bad{color:var(--bad)}.status.busy{color:var(--muted)}
.muted{color:var(--muted)}.small{font-size:14px}
.players{display:grid;gap:0}
.prow{display:grid;grid-template-columns:minmax(0,1.6fr) minmax(0,1fr) minmax(0,1fr) 150px auto;gap:10px;align-items:center;padding:8px 0;border-top:1px solid var(--line)}
.prow.head{border-top:0;color:var(--muted);font-size:13px;text-transform:uppercase;letter-spacing:.04em;padding-top:0}
.prow .name{font-weight:600;overflow-wrap:anywhere}.prow select{width:100%}
.prow .rs{grid-column:1/-1;margin:0}
.empty{color:var(--muted);padding:8px 0}
details.danger{border-color:#5a3531}details.danger summary{cursor:pointer;font-weight:600;color:#ffc2bb;min-height:44px;display:flex;align-items:center}
ul.plain{list-style:none;padding:0;margin:0}ul.plain li{padding:5px 0;border-top:1px solid var(--line);overflow-wrap:anywhere}ul.plain li:first-child{border-top:0}
dialog{background:var(--panel);color:var(--text);border:1px solid var(--line);border-radius:14px;max-width:min(520px,92vw);padding:18px}
dialog::backdrop{background:rgba(0,0,0,.6)}dialog h3{margin-top:0}
.login{max-width:420px;margin:12vh auto;padding:0 16px}
footer{margin-top:26px;color:var(--muted);font-size:14px}
@media (max-width:760px){
 .grid2{grid-template-columns:1fr}
 .prow{grid-template-columns:1fr 1fr;gap:6px 10px}.prow.head{display:none}
 .prow .name{grid-column:1/-1}.prow .meta{font-size:14px;color:var(--muted)}
 .prow .act button{width:100%}
 .tab{flex:1 1 100%}
 .card .v{font-size:19px}
 .top h1{font-size:17px}
 .row>button{flex:1 1 auto}
}
'''

PAGE = r'''<!doctype html><html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark"><title>Starlight Cabaret · управление сервером</title><style nonce="__NONCE__">__STYLE__</style></head>
<body><header class="top"><div class="in"><h1 id="title">Starlight Cabaret · управление сервером</h1>
<span id="conn" class="pill" role="status" aria-live="polite">…</span>
<div class="lang" role="group" aria-label="Language"><button type="button" data-lang="ru">RU</button><button type="button" data-lang="en">EN</button></div>
__LOGOUT__</div></header>
<main><div id="stale" class="banner" role="alert" hidden></div>
<div id="cards" class="cards" aria-label="health"></div>
<h2 id="rooms-h"></h2><div id="tabs" class="tabs" role="tablist"></div><div id="room"></div>
<section class="box" id="create-box"><h3 id="create-h"></h3><p class="muted small" id="create-note"></p>
<form id="create" class="row" autocomplete="off"><div class="field"><label for="create-name" id="create-label"></label><input id="create-name" name="room" maxlength="80" required></div>
<button class="primary" id="create-btn"></button></form><div class="status" id="create-status" role="status" aria-live="polite"></div></section>
<footer id="foot"></footer></main>
<dialog id="confirm"><h3 id="confirm-h"></h3><p id="confirm-t"></p><div class="row"><button type="button" id="confirm-no"></button><button type="button" class="danger" id="confirm-yes"></button></div></dialog>
<script nonce="__NONCE__">
"use strict";
const CSRF='__CSRF__';
const T={ru:{
 title:'Starlight Cabaret · управление сервером',live:'на связи',stale:'нет свежих данных',offline:'нет связи',
 staleText:s=>'Нет свежих данных от сервера уже '+s+' с. Показано последнее известное состояние; действия недоступны.',
 offlineText:'Панель не получает ответ. Проверьте сервер и туннель; страница переподключится сама.',
 server:'Сервер',up:'работает',down:'не отвечает',tick:'Тик мира',tickNote:'норма 50/с',players:'Игроки',conns:'соединений',
 uptime:'Работает',worldAdapter:'мир / адаптер',checkpoint:'Сохранение',ago:' назад',never:'нет файла',version:'Версия',map:'карта',
 rooms:'Комнаты',noRooms:'Комнат нет. Создайте комнату ниже.',open:'Вход открыт',closed:'Вход закрыт',locked:'Пароль',notReady:'Мир не готов',
 openBtn:'Открыть вход',closeBtn:'Закрыть вход',closeQ:'Закрыть вход?',closeT:r=>'В «'+r+'» больше никто не сможет войти. Те, кто уже внутри, остаются.',
 access:'Вход в комнату',openNote:'Новые игроки могут войти (с паролем, если он задан).',closedNote:'Новые игроки не могут войти; кто внутри — остаются.',password:'Пароль комнаты',pwNone:'Пароля нет: войти может любой, пока вход открыт.',pwSet:'Пароль задан: игроки вводят его в игре.',
 pwNew:'Новый пароль (4–128 символов)',pwSave:'Задать пароль',pwChange:'Сменить пароль',pwClear:'Убрать пароль',pwClearQ:'Убрать пароль?',pwClearT:r=>'«'+r+'» станет открытой для всех, пока вход открыт.',
 pwNote:'Смена или снятие пароля никого не выгоняет: кто уже внутри, остаётся. Пароль хранится на сервере только в виде хеша; панель его не показывает.',
 pwOld:'Этот адаптер не поддерживает пароли комнат (нужно обновить сервер).',pwShow:'Показать',
 playersH:'Игроки',name:'Игрок',role:'Роль',team:'Команда',place:'Где',noPlayers:'В комнате никого.',hall:'зал',
 roles:{guest:'Гость',dj:'DJ',operator:'Оператор',host:'Ведущий'},kick:'Отключить',kickQ:'Отключить игрока?',kickT:n=>'«'+n+'» будет отключён. Он сможет зайти снова, пока вход открыт (это не бан).',
 roleOk:(n,r)=>'«'+n+'»: роль «'+r+'»',evening:'Вечер',difficulty:'Сложность',solved:'Пройдено',teams:'Команды',noTeams:'Команд пока нет.',hunt:'Поиск',left:'осталось',
 diff:{easy:'лёгкая',normal:'обычная',hard:'сложная'},stage:'Сцена',nowPlaying:'Сейчас',nothing:'ничего не идёт',paused:'пауза',waiting:'ждёт загрузки',
 queue:'Очередь',empty:'пусто',films:'Фильмов в каталоге',fetcher:'сборщик фильмов',seen:'на связи',unseen:'не отвечает',noFilms:'Фильмы для сцены не настроены (сборщик фильмов не запущен) — это необязательно.',dj:'DJ-трек',lights:'Свет',
 danger:'Опасные действия',resetBtn:'Начать мир заново',resetQ:'Начать мир комнаты заново?',resetT:r=>'Всё, что накоплено в «'+r+'» (вечер, результаты, предметы), будет стёрто, все игроки комнаты отключатся. Отменить нельзя.',
 deleteBtn:'Удалить комнату',deleteQ:'Удалить комнату?',deleteT:r=>'«'+r+'» будет удалена вместе с её сохранением, все её игроки отключатся. Отменить нельзя.',
 create:'Новая комната',createNote:'Комната создаётся закрытой и сохраняется после выхода всех игроков. Откройте вход, когда будете готовы.',createLabel:'Название',createBtn:'Создать комнату',
 cancel:'Отмена',yes:'Да, выполнить',done:'Готово',busy:'Выполняется…',failed:'Не выполнено: ',session:'Сессия истекла — войдите снова.',
 foot:'Панель видна только из локальной сети, через проброс порта по SSH или через прокси с паролем. Photon ID гостей не подтверждают личность Steam — постоянный бан по ним не предлагается.',
 sec:'с',min:'мин',h:'ч',d:'д',capacity:'мест',logout:'Выйти'
},en:{
 title:'Starlight Cabaret · server control',live:'live',stale:'stale',offline:'offline',
 staleText:s=>'No fresh data from the server for '+s+' s. Showing the last known state; actions are disabled.',
 offlineText:'The panel gets no answer. Check the server and the tunnel; the page reconnects by itself.',
 server:'Server',up:'running',down:'not answering',tick:'World tick',tickNote:'normal 50/s',players:'Players',conns:'connections',
 uptime:'Uptime',worldAdapter:'world / adapter',checkpoint:'Save',ago:' ago',never:'no file',version:'Version',map:'map',
 rooms:'Rooms',noRooms:'No rooms. Create one below.',open:'Entry open',closed:'Entry closed',locked:'Password',notReady:'World not ready',
 openBtn:'Open entry',closeBtn:'Close entry',closeQ:'Close entry?',closeT:r=>'Nobody else can enter “'+r+'”. Players already inside stay.',
 access:'Room entry',openNote:'New players can enter (with the password, if one is set).',closedNote:'New players cannot enter; players inside stay.',password:'Room password',pwNone:'No password: anyone can enter while entry is open.',pwSet:'Password set: players type it in the game.',
 pwNew:'New password (4–128 characters)',pwSave:'Set password',pwChange:'Change password',pwClear:'Remove password',pwClearQ:'Remove the password?',pwClearT:r=>'“'+r+'” becomes open to everyone while entry is open.',
 pwNote:'Changing or removing the password kicks nobody: players already inside stay. The server keeps only a hash; the panel never shows it.',
 pwOld:'This adapter has no room passwords (update the server).',pwShow:'Show',
 playersH:'Players',name:'Player',role:'Role',team:'Team',place:'Where',noPlayers:'Nobody in the room.',hall:'hall',
 roles:{guest:'Guest',dj:'DJ',operator:'Operator',host:'Host'},kick:'Disconnect',kickQ:'Disconnect player?',kickT:n=>'“'+n+'” will be disconnected. They can come back while entry is open (this is not a ban).',
 roleOk:(n,r)=>'“'+n+'”: role “'+r+'”',evening:'Evening',difficulty:'Difficulty',solved:'Solved',teams:'Teams',noTeams:'No teams yet.',hunt:'Hunt',left:'left',
 diff:{easy:'easy',normal:'normal',hard:'hard'},stage:'Stage',nowPlaying:'Now',nothing:'nothing on',paused:'paused',waiting:'loading',
 queue:'Queue',empty:'empty',films:'Films in the library',fetcher:'film fetcher',seen:'connected',unseen:'not answering',noFilms:'Stage films are not set up (no film fetcher running) — that is optional.',dj:'DJ track',lights:'Lights',
 danger:'Dangerous actions',resetBtn:'Start the world over',resetQ:'Start this room’s world over?',resetT:r=>'Everything kept in “'+r+'” (evening, results, items) is wiped and every player in the room is disconnected. This cannot be undone.',
 deleteBtn:'Delete room',deleteQ:'Delete room?',deleteT:r=>'“'+r+'” is deleted with its save and every player in it is disconnected. This cannot be undone.',
 create:'New room',createNote:'A room starts closed and is kept after everyone leaves. Open entry when you are ready.',createLabel:'Name',createBtn:'Create room',
 cancel:'Cancel',yes:'Yes, do it',done:'Done',busy:'Working…',failed:'Failed: ',session:'Session expired — log in again.',
 foot:'The panel is reachable only from the local network, through SSH port forwarding or a password-protected proxy. Guest Photon IDs do not prove a Steam identity, so no permanent ban is offered.',
 sec:'s',min:'min',h:'h',d:'d',capacity:'places',logout:'Log out'
}};
let lang=localStorage.getItem('panel-lang')||'ru';let L=T[lang]||T.ru;
const $=id=>document.getElementById(id);
function h(tag,attrs,...kids){const e=document.createElement(tag);for(const [k,v] of Object.entries(attrs||{})){if(v===false||v==null)continue;if(k==='class')e.className=v;else if(k.startsWith('on'))e.addEventListener(k.slice(2),v);else if(k==='text')e.textContent=v;else e.setAttribute(k,v===true?'':v)}for(const c of kids.flat()){if(c==null||c===false)continue;e.append(c.nodeType?c:document.createTextNode(String(c)))}return e}
function dur(s){if(s==null)return '—';if(s<90)return s+' '+L.sec;if(s<5400)return Math.round(s/60)+' '+L.min;if(s<172800)return Math.round(s/3600)+' '+L.h;return Math.round(s/86400)+' '+L.d}
let data=null,selected=localStorage.getItem('panel-room'),failures=0,lastOk=0,keys={};
const STAT={};
function status(el,kind,text){el.className='status '+kind;el.textContent=text;if(el.dataset.key)STAT[el.dataset.key]={kind,text,at:Date.now()}}
function sbox(key,extra){const e=h('div',{class:'status'+(extra?' '+extra:''),role:'status','aria-live':'polite','data-key':key});const s=STAT[key];if(s&&(s.kind!=='ok'||Date.now()-s.at<15000)&&Date.now()-s.at<60000){e.className+=' '+s.kind;e.textContent=s.text}return e}
async function post(body,el){if(el)status(el,'busy',L.busy);try{const r=await fetch('/api/command',{method:'POST',headers:{'Content-Type':'application/json','X-Admin-Token':CSRF},body:JSON.stringify(body)});if(r.status===401){location.reload();return false}let j={};try{j=await r.json()}catch(e){}if(!r.ok||!j.ok)throw Error(j.error||('HTTP '+r.status));if(el)status(el,'ok','✓ '+L.done);refresh(true);return true}catch(e){if(el)status(el,'bad',L.failed+e.message);return false}}
function ask(title,text,yes){return new Promise(res=>{const d=$('confirm');$('confirm-h').textContent=title;$('confirm-t').textContent=text;$('confirm-yes').textContent=yes||L.yes;$('confirm-no').textContent=L.cancel;const done=v=>{d.close();$('confirm-yes').onclick=$('confirm-no').onclick=null;res(v)};$('confirm-yes').onclick=()=>done(true);$('confirm-no').onclick=()=>done(false);d.oncancel=()=>done(false);d.showModal();$('confirm-no').focus()})}
function ident(r){return {app:r.app,version:r.version,room:r.room}}
function swap(id,key,make){const box=$(id);if(keys[id]===key)return;const a=document.activeElement;if(a&&box.contains(a)&&(a.tagName==='SELECT'||a.tagName==='INPUT'))return;keys[id]=key;box.replaceChildren(...[].concat(make()))}
function card(k,v,s,cls){return h('div',{class:'card'},h('div',{class:'k',text:k}),h('div',{class:'v '+(cls||''),text:v}),s?h('div',{class:'s',text:s}):null)}
function renderCards(){const d=data;const rooms=d.rooms;const live=d.age<=10;const up=live&&rooms.some(r=>r.ready);const rate=rooms.map(r=>r.tick_rate).filter(x=>x!=null);const tr=rate.length?Math.min(...rate):null;const count=rooms.reduce((a,r)=>a+r.count,0),cap=rooms.reduce((a,r)=>a+(r.capacity||0),0);
 const b=d.binaries||{};const ver=[b['red-native-world']?'world '+b['red-native-world'].slice(0,7):null,b['red-luxon-native']?'adapter '+b['red-luxon-native'].slice(0,7):null].filter(Boolean).join(' · ');const mc=rooms.find(r=>r.map_commit)?.map_commit;
 swap('cards',JSON.stringify([lang,live,up,tr,count,cap,d.connections,Math.round((d.world_up||0)/60),Math.round((d.adapter_up||0)/60),Math.round((d.checkpoint_age||0)/30),ver,mc]),()=>[
  card(L.server,up?L.up:L.down,null,up?'ok':'bad'),
  card(L.tick,tr==null?'—':tr+'/'+L.sec,L.tickNote,tr==null?'':tr>=45?'ok':tr>=30?'warn':'bad'),
  card(L.players,count+' / '+cap,(d.connections??'—')+' '+L.conns),
  card(L.uptime,dur(d.world_up),L.worldAdapter+': '+dur(d.world_up)+' / '+dur(d.adapter_up)),
  card(L.checkpoint,d.checkpoint_age==null?L.never:dur(d.checkpoint_age)+L.ago,null,d.checkpoint_age!=null&&d.checkpoint_age>900?'warn':''),
  card(L.version,ver||'—',mc?L.map+' '+String(mc).slice(0,10):null)])}
function renderTabs(){const rooms=data.rooms;if(!rooms.find(r=>r.room===selected))selected=rooms[0]?.room;swap('tabs',JSON.stringify([lang,selected,rooms.map(r=>[r.room,r.open,r.password,r.count,r.capacity,r.ready])]),()=>rooms.length?rooms.map(r=>h('button',{type:'button',class:'tab',role:'tab','aria-selected':String(r.room===selected),onclick:()=>{selected=r.room;localStorage.setItem('panel-room',selected);render()}},h('span',{text:r.room}),h('small',{text:(r.ready?(r.open?L.open:L.closed):L.notReady)+(r.password?' · 🔒 '+L.locked:'')+' · '+r.count+'/'+(r.capacity||'—')}))):[h('p',{class:'empty',text:L.noRooms})])}
function renderRoom(){const r=data.rooms.find(x=>x.room===selected);const box=$('room');if(!r){box.replaceChildren();keys.room=null;return}
 const live=data.age<=10;
 swap('room',JSON.stringify([lang,live,r]),()=>{
  const out=[];
  // entry + password
  const st=sbox('access:'+r.room);
  const access=h('section',{class:'box'},h('h3',{text:L.access}),h('div',{class:'row'},
    h('span',{class:'badge '+(r.open?'ok':'bad'),text:r.open?L.open:L.closed}),r.password?h('span',{class:'badge warn',text:'🔒 '+L.locked}):null,
    h('p',{class:'muted small',text:r.open?L.openNote:L.closedNote}),
    r.open?h('button',{type:'button',disabled:!live,onclick:async()=>{if(await ask(L.closeQ,L.closeT(r.room),L.closeBtn))post({action:'close',...ident(r)},st)}},L.closeBtn)
          :h('button',{type:'button',class:'primary',disabled:!live||!r.ready,onclick:()=>post({action:'open',...ident(r)},st)},L.openBtn)),st);
  const pst=sbox('pw:'+r.room);
  let pw;
  if(r.password==null)pw=h('section',{class:'box'},h('h3',{text:L.password}),h('p',{class:'muted',text:L.pwOld}));
  else{const inp=h('input',{id:'pw-new',type:'password',minlength:'4',maxlength:'128',autocomplete:'new-password',spellcheck:'false'});
   const show=h('input',{id:'pw-show',type:'checkbox',onchange:e=>{inp.type=e.target.checked?'text':'password'}});show.className='';
   pw=h('section',{class:'box'},h('h3',{text:L.password}),h('p',{class:r.password?'':'muted',text:r.password?L.pwSet:L.pwNone}),
    h('form',{class:'row',autocomplete:'off',onsubmit:async e=>{e.preventDefault();if(inp.value.length<4)return status(pst,'bad',L.failed+L.pwNew);const v=inp.value;if(await post({action:'password',password:v,...ident(r)},pst))inp.value=''}},
      h('div',{class:'field'},h('label',{for:'pw-new',text:L.pwNew}),inp,h('label',{class:'check small'},show,L.pwShow)),
      h('button',{class:'primary',disabled:!live},r.password?L.pwChange:L.pwSave),
      r.password?h('button',{type:'button',class:'danger',disabled:!live,onclick:async()=>{if(await ask(L.pwClearQ,L.pwClearT(r.room),L.pwClear))post({action:'password_clear',...ident(r)},pst)}},L.pwClear):null),
    pst,h('p',{class:'muted small',text:L.pwNote}))}
  out.push(h('div',{class:'grid2'},access,pw));
  // players
  const rows=[h('div',{class:'prow head'},h('span',{text:L.name}),h('span',{text:L.team}),h('span',{text:L.place}),h('span',{text:L.role}),h('span'))];
  const ps=sbox('players:'+r.room);
  for(const p of r.players.filter(p=>!p.server)){const rs=sbox('row:'+r.room+':'+p.actor,'rs');const nm=p.name||('#'+p.actor);
   const sel=h('select',{'aria-label':L.role+': '+nm,disabled:!live||p.role==null},...['guest','dj','operator','host'].map(v=>{const o=h('option',{value:v,text:L.roles[v]});if(v===(p.role||'guest'))o.selected=true;return o}));
   sel.addEventListener('change',async()=>{const v=sel.value;if(await post({action:'role',actor:p.actor,role:v,...ident(r)},rs))status(rs,'ok','✓ '+L.roleOk(nm,L.roles[v]));sel.blur()});
   rows.push(h('div',{class:'prow'},h('span',{class:'name',text:nm}),h('span',{class:'meta',text:p.team||'—'}),h('span',{class:'meta',text:p.place||L.hall}),sel,
     h('span',{class:'act'},h('button',{type:'button',class:'danger',disabled:!live,onclick:async()=>{if(await ask(L.kickQ,L.kickT(nm),L.kick)){if(await post({action:'kick',actor:p.actor,...ident(r)},ps))status(ps,'ok','✓ '+L.kick+': '+nm)}}},L.kick)),rs))}
  out.push(h('section',{class:'box'},h('h3',{text:L.playersH+' · '+r.count+' / '+(r.capacity||'—')}),ps,rows.length>1?h('div',{class:'players'},rows):h('p',{class:'empty',text:L.noPlayers})));
  // evening + stage
  const e=r.evening||{};const s=r.stage||{};
  const ev=h('section',{class:'box'},h('h3',{text:L.evening}),h('ul',{class:'plain'},
    h('li',{},L.difficulty+': '+(L.diff[e.difficulty]||e.difficulty||'—')),h('li',{},L.solved+': '+(e.solved??'—')+' / '+(e.goal??'—')),
    e.hunt?h('li',{},L.hunt+': '+(e.hunt.running?(L.left+' '+dur(e.hunt.remaining)):'—')):null,
    h('li',{},L.teams+': '+(e.teams&&e.teams.length?e.teams.map(t=>t.name+' ('+t.members+', '+(t.place==='hall'?L.hall:t.place)+')').join(' · '):L.noTeams))));
  const np=s.playing?((s.playing.title||'—')+(s.playing.waiting?' · '+L.waiting:s.playing.playing?'':' · '+L.paused)):L.nothing;
  const sg=h('section',{class:'box'},h('h3',{text:L.stage}),h('ul',{class:'plain'},h('li',{},L.nowPlaying+': '+np),
    h('li',{},L.queue+': '+(s.queue&&s.queue.length?s.queue.map(q=>(q.title||'—')+(q.state?' ['+q.state+']':'')).join(' · '):L.empty)),
    s.fetcher||s.films||(s.queue&&s.queue.length)?h('li',{},L.films+': '+(s.films??'—')+' · '+L.fetcher+': '+(s.fetcher?L.seen:L.unseen)):h('li',{class:'muted'},L.noFilms),
    s.dj_track?h('li',{},L.dj+': '+s.dj_track):null,h('li',{},L.lights+': '+(s.lights||'—')+(s.brightness!=null?' · '+s.brightness+'%':''))));
  out.push(h('div',{class:'grid2'},ev,sg));
  // danger zone
  const dst=sbox('danger:'+r.room);
  out.push(h('details',{class:'box danger'},h('summary',{text:L.danger}),h('div',{class:'row'},
    r.backend==='rust_native'?h('button',{type:'button',class:'danger',disabled:!live||!r.ready,onclick:async()=>{if(await ask(L.resetQ,L.resetT(r.room),L.resetBtn))post({action:'reset',...ident(r)},dst)}},L.resetBtn):null,
    h('button',{type:'button',class:'danger',disabled:!live,onclick:async()=>{if(await ask(L.deleteQ,L.deleteT(r.room),L.deleteBtn))post({action:'delete',...ident(r)},dst)}},L.deleteBtn)),dst));
  return out})}
function renderConn(){const c=$('conn'),b=$('stale');const age=data?data.age:null;let cls='ok',txt=L.live,ban='';
 if(failures>0){cls='bad';txt=L.offline;ban=L.offlineText}else if(age>10){cls='warn';txt=L.stale;ban=L.staleText(age)}
 c.className='pill '+cls;c.textContent=txt;b.hidden=!ban;b.textContent=ban}
function texts(){document.documentElement.lang=lang;document.title=L.title;$('title').textContent=L.title;$('rooms-h').textContent=L.rooms;$('create-h').textContent=L.create;$('create-note').textContent=L.createNote;$('create-label').textContent=L.createLabel;$('create-btn').textContent=L.createBtn;$('foot').textContent=L.foot;
 for(const b of document.querySelectorAll('[data-lang]'))b.setAttribute('aria-pressed',String(b.dataset.lang===lang));const lo=$('logout');if(lo)lo.textContent=L.logout}
function render(){texts();renderConn();if(!data)return;renderCards();renderTabs();renderRoom()}
let inflight=false;
async function refresh(force){if(inflight&&!force)return;inflight=true;try{const r=await fetch('/api/summary',{cache:'no-store'});if(r.status===401){location.reload();return}const j=await r.json();if(!r.ok)throw Error(j.error||r.status);data=j;failures=0;lastOk=Date.now()}catch(e){failures++}finally{inflight=false;render()}}
for(const b of document.querySelectorAll('[data-lang]'))b.onclick=()=>{lang=b.dataset.lang;L=T[lang];localStorage.setItem('panel-lang',lang);keys={};render()};
$('create').onsubmit=async e=>{e.preventDefault();const n=$('create-name').value.trim();if(!n)return;if(await post({action:'create',room:n,app:'__APP__',version:'__VERSION__'},$('create-status'))){$('create-name').value='';selected=n;localStorage.setItem('panel-room',n)}};
const lo=$('logout');if(lo)lo.onclick=async()=>{await fetch('/logout',{method:'POST',headers:{'X-Admin-Token':CSRF}});location.reload()};
render();refresh();setInterval(refresh,2500);
</script></body></html>'''

LOGIN = r'''<!doctype html><html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="dark">
<title>Starlight Cabaret · вход в панель</title><style nonce="__NONCE__">__STYLE__</style></head><body><main class="login">
<h1>Starlight Cabaret</h1><p class="muted">Вход в панель управления сервером · Server panel login</p>
<form method="post" action="/login" class="box"><label for="pw">Пароль панели · Panel password</label>
<input id="pw" name="password" type="password" autocomplete="current-password" required autofocus>
<p><button class="primary">Войти · Log in</button></p><p class="status bad" role="alert">__ERROR__</p></form></main></body></html>'''


def esc(text):
    return str(text).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")


# ---------------------------------------------------------------- server
def main(argv=None):
    parser = argparse.ArgumentParser(description="Starlight Cabaret server panel")
    parser.add_argument("command", nargs="?", choices=("serve", "set-password", "clear-password"), default="serve")
    parser.add_argument("--host", default="127.0.0.1", help="bind address: 127.0.0.1 (default; reach it through SSH port forwarding), a private LAN address of this machine, or a public one with a panel password")
    parser.add_argument("--port", type=int, default=5090)
    parser.add_argument("--password-file", default=os.environ.get("REPOMODS_PANEL_PASSWORD_FILE", str(ROOT / "panel-password.json")),
                        help="panel login record made by `set-password`; absent = LAN-only mode")
    parser.add_argument("--allow-net", action="append", default=[], help="extra client network allowed in LAN mode (CIDR)")
    parser.add_argument("--public-origin", action="append", default=[], help="origin of a reverse proxy, e.g. https://panel.example.org")
    parser.add_argument("--trust-proxy", action="store_true", help="take the client address from X-Forwarded-For (only behind your own proxy)")
    parser.add_argument("--secure-cookie", action="store_true", help="mark the session cookie Secure (the browser reaches the panel over https)")
    args = parser.parse_args(argv)
    if args.command == "set-password":
        return set_panel_password(Path(args.password_file))
    if args.command == "clear-password":
        Path(args.password_file).unlink(missing_ok=True)
        print("Panel password removed; the panel is LAN-only again after a restart.")
        return
    record = read_panel_password(args.password_file)
    bind = ipaddress.ip_address(args.host)
    wildcard = bind.is_unspecified
    lan_bind = (bind.is_private or bind.is_loopback) and not wildcard
    if record is None and not lan_bind:
        raise SystemExit("Refusing a public/wildcard bind without a panel password: run `panel.py set-password` first, "
                         "or bind 127.0.0.1 and use an SSH tunnel")
    if record is not None and not bind.is_loopback:
        print("NOTE: panel password set and bound to %s - put a TLS reverse proxy in front; a plain-http login "
              "travels in clear text on that network." % args.host, flush=True)
    nets = [ipaddress.ip_network(n, strict=False) for n in args.allow_net]
    if lan_bind and not bind.is_loopback:
        nets.append(ipaddress.ip_network(f"{args.host}/24", strict=False))
    hostport = f"[{args.host}]:{args.port}" if bind.version == 6 else f"{args.host}:{args.port}"
    origins = set(o.rstrip("/") for o in args.public_origin)
    public_hosts = {o.split("://", 1)[1] for o in origins}
    logins = Logins()
    style = STYLE

    class Handler(BaseHTTPRequestHandler):
        server_version = "panel"
        sys_version = ""

        def client(self):
            if args.trust_proxy and self.headers.get("X-Forwarded-For"):
                return self.headers["X-Forwarded-For"].split(",")[-1].strip()
            return self.client_address[0]

        def host_ok(self):
            host = self.headers.get("Host", "")
            if host == hostport or host in public_hosts:
                return True
            # Loopback bind (SSH tunnel to any local port): IP-literal or localhost Host only - a DNS name could rebind.
            if bind.is_loopback:
                name = host.rsplit(":", 1)[0] if not host.startswith("[") else host.split("]")[0] + "]"
                return name in ("127.0.0.1", "localhost", "[::1]")
            return False

        def net_ok(self):
            if record is not None:
                return True
            try:
                address = ipaddress.ip_address(self.client_address[0])
            except ValueError:
                return False
            return address.is_loopback or any(address in n for n in nets)

        def origin_ok(self):
            origin = (self.headers.get("Origin") or "").rstrip("/")
            if origin in ("", "null"):
                # A plain form POST (the login form) can arrive with "Origin: null" or none at all, depending on the
                # browser and the referrer policy. Sec-Fetch-Site is set by the browser itself and cannot be forged by
                # a page: "same-origin" proves the request came from this panel's own page.
                return self.headers.get("Sec-Fetch-Site", "") == "same-origin"
            return origin in origins or origin == "http://" + self.headers.get("Host", "") or \
                (args.secure_cookie and origin == "https://" + self.headers.get("Host", ""))

        def session(self):
            if record is None:
                return CSRF
            for part in (self.headers.get("Cookie") or "").split(";"):
                k, _, v = part.strip().partition("=")
                if k == "panel_session":
                    return logins.get(v)
            return None

        def token(self):
            for part in (self.headers.get("Cookie") or "").split(";"):
                k, _, v = part.strip().partition("=")
                if k == "panel_session":
                    return v
            return None

        def respond(self, status, body, kind="application/json", nonce=None, extra=()):
            data = body if isinstance(body, bytes) else body.encode() if isinstance(body, str) else json.dumps(body).encode()
            self.send_response(status)
            self.send_header("Content-Type", kind + "; charset=utf-8")
            self.send_header("Content-Length", str(len(data)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.send_header("X-Frame-Options", "DENY")
            self.send_header("Referrer-Policy", "same-origin")
            src = f"'nonce-{nonce}'" if nonce else "'none'"
            self.send_header("Content-Security-Policy", f"default-src 'none'; connect-src 'self'; script-src {src}; style-src {src}; img-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'")
            for k, v in extra:
                self.send_header(k, v)
            self.end_headers()
            self.wfile.write(data)

        def gate(self):
            if not self.host_ok() or not self.net_ok():
                self.respond(403, {"error": "Trusted LAN access only"})
                return False
            return True

        def login_page(self, error="", status=200):
            nonce = secrets.token_urlsafe(16)
            page = LOGIN.replace("__STYLE__", style).replace("__NONCE__", nonce).replace("__ERROR__", esc(error))
            self.respond(status, page, "text/html", nonce)

        def do_GET(self):
            if not self.gate():
                return
            path = self.path.split("?", 1)[0]
            csrf = self.session()
            if path == "/":
                if csrf is None:
                    return self.login_page()
                nonce = secrets.token_urlsafe(16)
                logout = '<button type="button" id="logout">Выйти</button>' if record is not None else ''
                page = (PAGE.replace("__STYLE__", style).replace("__NONCE__", nonce).replace("__CSRF__", csrf)
                        .replace("__LOGOUT__", logout).replace("__APP__", NATIVE_APP).replace("__VERSION__", NATIVE_VERSION))
                return self.respond(200, page, "text/html", nonce)
            if path in ("/api/state", "/api/summary"):
                if csrf is None:
                    return self.respond(401, {"error": "Login required"})
                try:
                    return self.respond(200, snapshot() if path == "/api/state" else summary())
                except (OSError, ValueError, KeyError):
                    return self.respond(503, {"error": "Luxon control service is not ready"})
            return self.respond(404, {"error": "Not found"})

        def body(self, limit=16384):
            length = int(self.headers.get("Content-Length", "0"))
            if not 0 <= length <= limit:
                raise ValueError("Invalid request length")
            return self.rfile.read(length)

        def do_POST(self):
            if not self.gate() or not self.origin_ok():
                return self.respond(403, {"error": "Same-origin admin request required"})
            path = self.path.split("?", 1)[0]
            if path == "/login" and record is not None:
                who = self.client()
                wait = logins.locked(who)
                if wait:
                    return self.login_page("Слишком много попыток, подождите %d мин. · Too many attempts, wait %d min." % ((wait + 59) // 60, (wait + 59) // 60), 429)
                try:
                    given = parse_qs(self.body(4096).decode("utf-8", "replace")).get("password", [""])[0]
                except ValueError:
                    given = ""
                if given and check_panel_password(record, given):
                    token, _ = logins.open(who)
                    print(time.strftime("%Y-%m-%d %H:%M:%S"), "panel login from", who, flush=True)
                    cookie = "panel_session=%s; Path=/; HttpOnly; SameSite=Strict; Max-Age=43200%s" % (token, "; Secure" if args.secure_cookie else "")
                    self.send_response(303)
                    self.send_header("Location", "/")
                    self.send_header("Set-Cookie", cookie)
                    self.send_header("Content-Length", "0")
                    self.send_header("Cache-Control", "no-store")
                    self.end_headers()
                    return
                logins.failed(who)
                print(time.strftime("%Y-%m-%d %H:%M:%S"), "panel login FAILED from", who, flush=True)
                return self.login_page("Неверный пароль · Wrong password", 401)
            csrf = self.session()
            if csrf is None:
                return self.respond(401, {"error": "Login required"})
            if not secrets.compare_digest(self.headers.get("X-Admin-Token", ""), csrf):
                return self.respond(403, {"error": "Same-origin admin request required"})
            if path == "/logout":
                logins.close(self.token())
                self.send_response(204)
                self.send_header("Set-Cookie", "panel_session=; Path=/; HttpOnly; SameSite=Strict; Max-Age=0")
                self.send_header("Content-Length", "0")
                self.end_headers()
                return
            if path != "/api/command":
                return self.respond(404, {"error": "Not found"})
            try:
                req = json.loads(self.body())
                if not isinstance(req, dict) or req.get("action") not in ("create", "open", "close", "delete", "kick", "role", "reset",
                                                                          "password", "password_clear"):
                    raise ValueError("Unknown command")
                action = req["action"]
                if action == "role" and req.get("role") not in ROLES:
                    raise ValueError("Unknown role")
                if action == "create" and not (isinstance(req.get("room"), str) and 0 < len(req["room"].strip()) <= 80):
                    raise ValueError("Room name: 1-80 characters")
                if action == "reset" and snapshot().get("backend") != "rust_native":
                    raise ValueError("Native world reset is not available on the legacy backend")
                if action == "password":
                    password = req.pop("password", None)
                    if not isinstance(password, str) or not 4 <= len(password) <= 128 or any(ord(c) < 32 for c in password):
                        raise ValueError("Password: 4-128 characters, no control characters")
                    req["record"] = room_password_record(password)   # only the salted hash leaves the panel
                    del password
                result = rpc(req)
                self.respond(200 if result.get("ok") else 409, {"ok": bool(result.get("ok")), "error": result.get("error", "")})
            except (ValueError, KeyError, OSError, RuntimeError, subprocess.SubprocessError) as exc:
                self.respond(400, {"ok": False, "error": str(exc)})

        def log_message(self, fmt, *a):
            # Request lines only (paths carry no secrets: passwords travel in POST bodies, never logged).
            print(time.strftime("%Y-%m-%d %H:%M:%S"), self.client(), fmt % a, flush=True)

    server = ThreadingHTTPServer((args.host, args.port), Handler)
    server.daemon_threads = True
    print("panel on http://%s/ (%s)" % (hostport, "password login" if record else "LAN-only, no login"), flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
