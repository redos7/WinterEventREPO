#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Starlight Cabaret server panel: one dependency-free Python service, server-rendered page + small JS.

The adapter publishes control/summary.json four times a second and control/state.json about once a second.
Commands go through the inbox/outbox RPC. No shell commands are accepted by this API.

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
import stat
import subprocess
import sys
import threading
import time
import uuid
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs

ROOT = Path(os.environ.get("REPOMODS_LUXON_ROOT", str(Path(__file__).resolve().parents[1]))).resolve()
CONTROL = ROOT / "control"
CSRF = secrets.token_urlsafe(32)          # LAN mode: one token per panel process, embedded in the page
LOCK = threading.Lock()
NATIVE_APP, NATIVE_VERSION = "99515094-45b7-4c98-ab70-a448c548c83d", "v0.5.4.net3.native1"
STARTED = time.time()
ROLES = ("guest", "jury", "bartender", "dj", "operator", "host")
# Room passwords: the adapter verifies on its event loop, so the rounds are bounded (native_password.hpp: 5000 ≈ 5 ms).
ROOM_KDF_ROUNDS = 5000
PANEL_KDF_ROUNDS = 200_000                # the panel's own login: checked here, in a request thread


# ---------------------------------------------------------------- adapter RPC and state
TAKE_SECONDS, REPLY_SECONDS = 5, 5     # the adapter takes a command within one tick and answers within 4 s of taking it


class NotTaken(RuntimeError):
    """The adapter never took the command; it has been withdrawn and will not run later."""


class ResultUnknown(RuntimeError):
    """The adapter took the command and what came of it is not known: it may have been carried out."""


# The adapter's own «I do not know»: it stopped waiting for the world, or was restarted in the middle.
UNKNOWN_REPLIES = ("Native command timed out", "Previous command interrupted")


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

        def answer(seconds):
            until = time.monotonic() + seconds
            while True:
                if response.exists():
                    result = json.loads(response.read_text())
                    response.unlink()
                    if not result.get("ok") and str(result.get("error", "")).startswith(UNKNOWN_REPLIES):
                        raise ResultUnknown(result["error"])
                    return result
                if time.monotonic() >= until:
                    return None
                time.sleep(.05)

        result = answer(TAKE_SECONDS)
        if result is None:
            # The adapter takes a request by renaming it, so exactly one of the two gets the file. Withdrawn here, it can
            # never run later; already gone, it was taken and its answer is still on the way, or lost.
            try:
                target.unlink()
            except FileNotFoundError:
                result = answer(REPLY_SECONDS)
                if result is None:
                    raise ResultUnknown("The server took the command and did not answer") from None
            else:
                raise NotTaken("The server is not taking commands now; the command was withdrawn")
        return result


def snapshot(compact=False):
    if compact:
        try:
            path = CONTROL / "summary.json"
            if time.time() - path.stat().st_mtime < 2:
                return json.loads(path.read_text())
        except (OSError, ValueError):
            pass  # An older adapter only publishes the full file.
    return json.loads((CONTROL / "state.json").read_text())


_ticks = {}        # room -> (world epoch, [(sample time, tick), ...])
_tick_lock = threading.Lock()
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


# ---------------------------------------------------------------- score history (2.31, the world's score ledger)
# The world keeps every change of points with its source in a side file next to its save (world/worlds.ledger.json,
# written with the checkpoint every few seconds; see Server/src/score_ledger.rs). Read here only, never written.
LEDGER_KINDS = ("quest", "hunt", "karaoke", "host", "coins", "title", "reset", "restore")  # coins (2.34): the wallet by the host's hand, delta/total in coins
LEDGER_FIELDS = ("seq", "at", "solved", "room", "name", "actor", "team", "delta", "total", "kind", "detail", "by")


def ledger_file():
    for folder in (os.environ.get("REPOMODS_WORLD_DIR"), ROOT / "world", ROOT / "runtime"):
        if folder and (Path(folder) / "worlds.json").is_file():
            return Path(folder) / "worlds.ledger.json"
    return None


_ledger_cache = {}


def ledger_rooms():
    """{room: [entries oldest first]} from the side file (cached by mtime); {} when there is none or it is unreadable."""
    path = ledger_file()
    try:
        stat = path.stat() if path else None
    except OSError:
        stat = None
    if stat is None or stat.st_size > 64 * 1024 * 1024:
        return {}
    key = (str(path), stat.st_mtime_ns, stat.st_size)
    if _ledger_cache.get("key") != key:
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
            rooms = {str(name): [e for e in (r.get("entries") or []) if isinstance(e, dict)]
                     for name, r in (data.get("rooms") or {}).items() if isinstance(r, dict)}
        except (OSError, ValueError, AttributeError):
            rooms = {}
        _ledger_cache.update(key=key, rooms=rooms)
    return _ledger_cache["rooms"]


def ledger_query(query):
    """Filtered history, newest first: room, name (exact, case-insensitive), team (number), kind, limit (<= 5000)."""
    one = lambda k: (query.get(k) or [""])[0].strip()
    rooms = ledger_rooms()
    room = one("room") or (sorted(rooms)[0] if rooms else "")
    name, kind = one("name").casefold(), one("kind")
    digits = lambda k, d: int(one(k)) if one(k).isdigit() and len(one(k)) < 7 else d
    team = digits("team", 0)
    limit = max(1, min(5000, digits("limit", 500)))
    rows = []
    for e in reversed(rooms.get(room, [])):
        if name and str(e.get("name", "")).casefold() != name:
            continue
        if kind and e.get("kind") != kind and not (kind == "reset" and e.get("kind") == "restore"):
            continue
        if team and int_or(e.get("team"), 0) != team:
            continue
        rows.append({"seq": int_or(e.get("seq")), "at": int_or(e.get("at")), "solved": int_or(e.get("solved")), "room": room,
                     "name": clean_text(e.get("name")), "actor": int_or(e.get("actor")), "team": int_or(e.get("team")),
                     "delta": int_or(e.get("delta")), "total": int_or(e.get("total")), "kind": clean_text(e.get("kind"), 16),
                     "detail": clean_text(e.get("detail"), 80), "by": clean_text(e.get("by"), 64)})
    total = len(rows)
    names = sorted({clean_text(e.get("name")) for e in rooms.get(room, [])}, key=str.casefold)
    return {"ok": True, "available": ledger_file() is not None and bool(rooms), "rooms": sorted(rooms), "room": room,
            "names": names, "kinds": list(LEDGER_KINDS), "total": total, "entries": rows[:limit]}


def csv_cell(value):
    text = str(value)
    # A name typed in the game must not become a formula in a spreadsheet.
    if isinstance(value, str) and text[:1] in ("=", "+", "-", "@", "\t", "\r"):
        text = "'" + text
    return text


def ledger_csv(query):
    import csv
    import io
    result = ledger_query(dict(query, limit=["5000"]))
    out = io.StringIO()
    w = csv.writer(out, lineterminator="\r\n")
    w.writerow(("seq", "time_utc", "evening_rooms_solved", "room", "player", "actor", "team", "delta", "total", "source", "detail", "by"))
    for e in result["entries"]:
        when = time.strftime("%Y-%m-%d %H:%M:%S", time.gmtime(e["at"])) if e["at"] else ""
        w.writerow((e["seq"], when, e["solved"], csv_cell(e["room"]), csv_cell(e["name"]), e["actor"], e["team"], e["delta"],
                    e["total"], e["kind"], csv_cell(e["detail"]), csv_cell(e["by"])))
    return "\ufeff" + out.getvalue()


def tick_health(room, tick, *, epoch=None, connected=True, paused=False, captured_ms=None, tick_age_ms=None):
    """Use adapter observation time when available. Older adapters rely on panel polling."""
    with _tick_lock:
        now = time.time()
        if not connected or paused or not isinstance(tick, int):
            _ticks.pop(room, None)
            return ("offline" if not connected else "paused" if paused else "sampling"), None, None
        captured = min(now, captured_ms / 1000) if isinstance(captured_ms, int) else now
        previous_epoch, samples = _ticks.get(room, (epoch, []))
        if previous_epoch != epoch or (samples and (tick < samples[-1][1] or captured < samples[-1][0])):
            samples = []
        _ticks[room] = (epoch, samples)
        if not samples or samples[-1][1] != tick:
            if samples and captured - samples[-1][0] > 6:
                samples.clear()
            samples.append((captured, tick))
        # The adapter samples every 250 ms, even with no browser open.
        # Add the age of the file itself so a frozen writer cannot report 50 Hz.
        age = max(0, round((now - samples[-1][0]) * 1000))
        if isinstance(tick_age_ms, int):
            age = max(age, tick_age_ms + round((now - captured) * 1000))
        if age >= 2000:
            return "stalled", 0.0, age
        while len(samples) > 2 and captured - samples[1][0] > 6:
            samples.pop(0)
        (t0, k0), (t1, k1) = samples[0], samples[-1]
        if t1 - t0 < 1:
            return "sampling", None, age
        return "running", round((k1 - k0) / (t1 - t0), 1), age


YEARS = {"seen": None, "rooms": {}}


def new_years(state):
    """What each room's world says of New Year (Server/src/new_year.rs, year_told). The quick summary.json leaves it out and no
    adapter was changed for it: then it is read from the full state, once for every time that is written."""
    here = {r["room"]: (r.get("native_world") or {}).get("new_year") for r in state["rooms"]}
    if any(here.values()):
        return here
    try:
        path = CONTROL / "state.json"
        seen = path.stat().st_mtime_ns
        if YEARS["seen"] != seen:
            full = json.loads(path.read_text())
            YEARS.update(seen=seen, rooms={r["room"]: (r.get("native_world") or {}).get("new_year") for r in full["rooms"]})
        return YEARS["rooms"]
    except (OSError, ValueError, KeyError, TypeError, AttributeError):
        return {}


def new_year_of(told):
    """[tick, year, by itself, .., a test run, the moment in seconds since 1970, why no test run just now]; None: a world that knows no test run."""
    if not isinstance(told, list) or len(told) < 7 or not isinstance(told[5], (int, float)) or told[5] <= 0:
        return None
    return {"left": round(told[5] - time.time(), 1), "year": told[1], "on": bool(told[2]), "test": bool(told[4]), "why": str(told[6])}


def tick_rate(room, tick):
    return tick_health(room, tick)[1]


def summary():
    """A compact view of state.json for the page (state.json itself is ~100 KB of world state)."""
    state = snapshot(compact=True)
    age = max(0, int(time.time() - state.get("timestamp", 0)))
    procs, bins = processes(), binaries()
    years = new_years(state)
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
        titles = titles_of(w)
        players = []
        for p in r.get("players") or []:
            wp = world_players.get(p.get("actor"), {})
            wing = wp.get("wing")
            place = quest_rooms[wing]["id"] if isinstance(wing, int) and 0 <= wing < len(quest_rooms) else None
            players.append({"actor": p.get("actor"), "name": p.get("name") or "", "server": bool(p.get("server")),
                            "role": (wp.get("role") or {}).get("kind", "guest") if wp else None,
                            "team": team_of.get(p.get("actor")), "place": place, "in_world": bool(wp),
                            "title": titles.get(p.get("actor"))})
        hunt = quest.get("hunt") or None
        screen = w.get("screen") or {}
        play = w.get("screen_play") or None
        stage = w.get("stage_roles") or {}
        lights = w.get("hall_lights") or {}
        track = stage.get("dj_track")
        tick_status, rate, tick_age = tick_health(
            r["room"], w.get("tick"), epoch=w.get("epoch"), connected=r.get("worker_connected"),
            paused=w.get("paused_empty"), captured_ms=state.get("timestamp_ms"), tick_age_ms=r.get("tick_age_ms"))
        rooms.append({
            "room": r["room"], "app": r.get("app"), "version": r.get("version"), "backend": r.get("backend"),
            "open": bool(r.get("open")), "ready": bool(r.get("worker_connected")), "persistent": bool(r.get("persistent")),
            "password": r.get("password"),           # None: this adapter has no room passwords
            "capacity": r.get("capacity") or w.get("capacity"), "count": len([p for p in players if not p["server"]]),
            "tick": w.get("tick"), "tick_rate": rate, "tick_status": tick_status, "tick_age_ms": tick_age,
            "paused_empty": w.get("paused_empty"), "map_commit": (w.get("map") or {}).get("source_commit"),
            "players": players, "new_year": new_year_of(years.get(r["room"])),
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


# ---------------------------------------------------------------- public, read-only status for the landing page
# Contract v1 (docs/HOSTING.md, «Web»): GET /api/public/status and /api/public/info. Built from the same state.json the
# panel reads; never secrets, player addresses, actor ids or file paths. One copy per 2 s for everyone, so a crowd of
# visitors costs one state.json parse every two seconds.
WEB_DEFAULTS = {"display_name": "Starlight Cabaret", "description_ru": "", "description_en": "", "public_names": True,
                "public_photos": True,
                "discord": "", "site": "", "address": "", "port": 27000}


def iso(t=None):
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() if t is None else t))


def clean_text(value, limit=64):
    """A player-/operator-supplied string, made safe to hand to anyone: no control characters, bounded length."""
    if not isinstance(value, str):
        return ""
    return "".join(c for c in value if c >= " " and c != "\x7f").strip()[:limit]


def web_settings(path):
    def make():
        out = dict(WEB_DEFAULTS)
        try:
            raw = json.loads(Path(path).read_text()) if path else {}
        except FileNotFoundError:
            raw = {}
        except (OSError, ValueError, RecursionError):
            raw = None
        if not isinstance(raw, dict):
            return {**out, "public_photos": False, "public_names": False}
        for key, default in WEB_DEFAULTS.items():
            value = raw.get(key, default)
            if isinstance(default, bool):
                out[key] = value is True
            elif isinstance(default, int):
                out[key] = value if isinstance(value, int) and not isinstance(value, bool) and 0 < value < 65536 else default
            else:
                value = clean_text(value, 600 if key.startswith("description") else 200)
                if key in ("discord", "site") and value and not re.match(r"https://[^\s\"'<>]+$", value):
                    value = ""          # links on the landing: https only, nothing a page could turn into script
                out[key] = value
        return out
    return cached("web:" + str(path), 5, make)


def public_info(path):
    w = web_settings(path)
    return {"schema": 1, **{k: w[k] for k in ("display_name", "description_ru", "description_en", "public_names", "discord", "site")}}


# The host's titles for players (the world's player_titles.rs): stage_roles.titles = [[actor, name, title, colour], ...],
# actor 0 for somebody who has left. The world's six colours, for the dark pages.
TITLE_COLORS = ("#ffd675", "#badbf2", "#a1e0b8", "#f2adbf", "#c9b5f5", "#f2b580")


def titles_of(world):
    """{actor: {"text", "color"}} of everybody in the room who has a title; {} from a world without them."""
    stage = world.get("stage_roles") if isinstance(world.get("stage_roles"), dict) else {}
    out = {}
    for row in stage.get("titles") if isinstance(stage.get("titles"), list) else []:
        if not isinstance(row, list) or len(row) < 4 or int_or(row[0]) <= 0:
            continue
        text = UNSAFE_NAME.sub("", clean_text(row[2]))[:24].strip()
        if text:
            out[row[0]] = {"text": text, "color": TITLE_COLORS[int_or(row[3]) if 0 <= int_or(row[3]) < len(TITLE_COLORS) else 0]}
    return out


TEAM_COLORS = ("#e3b55b", "#6fb7ff", "#ff7a8a", "#7fd99a", "#c49bff", "#ffb36b", "#5fd6d0", "#f2f2f2")
_evening_since = {}       # room -> when the panel first saw its evening running (the world keeps no wall clock for it)


def mod_version():
    """version.json next to the binaries, written by build-linux.sh: the mod version and the world's commit."""
    def make():
        try:
            v = json.loads((ROOT / "version.json").read_text())
            return {"mod": clean_text(v.get("mod"), 32) or None, "world": clean_text(v.get("world"), 16) or None}
        except (OSError, ValueError, AttributeError):
            return {"mod": None, "world": None}
    return cached("version", 60, make)


def team_color(team, index):
    number = team.get("id") if isinstance(team.get("id"), int) else index + 1
    return TEAM_COLORS[(number - 1) % len(TEAM_COLORS)]


def int_or(value, default=0):
    return value if isinstance(value, int) and not isinstance(value, bool) else default


def public_status(settings_path, now=None):
    """Contract v1. Player names (and with them roles, teams, places, scores) only when public_names allows it."""
    now = time.time() if now is None else now
    web = web_settings(settings_path)
    names = bool(web["public_names"])
    server = {"name": web["display_name"], "address": web["address"], "port": web["port"], "room": None,
              "version": mod_version(), "online": False, "uptime_s": None, "capacity": None, "password_protected": False}
    result = {"schema": 1, "server": server, "players": {"count": 0, "names_public": names}, "evening": None,
              "generated_at": iso(now)}
    try:
        state = snapshot(compact=True)
        rooms = [r for r in state.get("rooms") or [] if isinstance(r, dict)]
        fresh = now - float(state.get("timestamp") or 0) <= 15
    except (OSError, ValueError, TypeError, AttributeError):
        return result
    if not rooms or not fresh:
        return result                    # no fresh state: the adapter (or the world behind it) is not running
    # The room shown: the first one with entry open (that is where a newcomer lands), else the first one.
    room = next((r for r in rooms if r.get("open")), rooms[0])
    w = room.get("native_world") if isinstance(room.get("native_world"), dict) else {}
    quest = w.get("quest") if isinstance(w.get("quest"), dict) else {}
    teams = [t for t in quest.get("teams") or [] if isinstance(t, dict)]
    points = {s.get("actor"): int_or(s.get("points")) for s in quest.get("scores") or [] if isinstance(s, dict)}
    team_of = {}
    for i, t in enumerate(teams):
        for actor in t.get("members") or []:
            team_of[actor] = ({"name": clean_text(t.get("name"), 40), "color": team_color(t, i)}, t.get("place"))
    world_players = {p.get("actor"): p for p in w.get("players") or [] if isinstance(p, dict)}
    titles = titles_of(w)
    people = []
    for p in room.get("players") or []:
        if not isinstance(p, dict) or p.get("server"):
            continue
        wp = world_players.get(p.get("actor")) or {}
        role = wp.get("role").get("kind") if isinstance(wp.get("role"), dict) else None
        team, place = team_of.get(p.get("actor"), (None, None))
        # "outside" is in the contract, but the world does not label the grounds yet: hall covers everything else.
        where = "train" if place == "train" else "room" if isinstance(wp.get("wing"), int) else "hall"
        people.append({"name": clean_text(p.get("name"), 32) or "?", "role": role if role in ROLES else "guest",
                       "team": team, "where": where, "score": points.get(p.get("actor"), 0)})
        if p.get("actor") in titles:
            people[-1]["title"] = titles[p.get("actor")]
    hunt = quest.get("hunt") if isinstance(quest.get("hunt"), dict) else {}
    running = bool(teams) or bool(hunt.get("running"))
    name = clean_text(room.get("room"), 80)
    if running:
        _evening_since.setdefault(name, iso(now))
    else:
        _evening_since.pop(name, None)
    play = w.get("screen_play") if isinstance(w.get("screen_play"), dict) else None
    screen = None
    if play and play.get("title"):
        source = play.get("source") if play.get("source") in ("youtube", "vk", "plex") else "none"
        screen = {"source": source, "title": clean_text(play.get("title"), 120)}
    procs = processes()
    capacity = room.get("capacity") or w.get("capacity")
    server.update({"room": name, "online": bool(room.get("worker_connected")),
                   "uptime_s": procs.get("red-native-world") or procs.get("red-luxon-native"),
                   "capacity": capacity if isinstance(capacity, int) else None,
                   "password_protected": bool(room.get("password"))})
    result["players"]["count"] = len(people)
    if names:
        result["players"]["list"] = people
    result["evening"] = {"running": running, "started_at": _evening_since.get(name),
                         "teams": [{"name": clean_text(t.get("name"), 40), "color": team_color(t, i),
                                    "score": sum(points.get(a, 0) for a in t.get("members") or [])} for i, t in enumerate(teams)],
                         "screen": screen}
    return result


# ---------------------------------------------------------------- public photo booth gallery
# The native archive validates the JPEG before writing it and publishes its matching caption last.
# A bare JPEG (including older, private saves) must never be listed or downloadable.
PHOTO_PATH = "/api/public/photos"
PHOTO_ID = re.compile(r"portrait-([1-9][0-9]{0,19})-([1-9][0-9]{0,3})")
PHOTO_COUNT, PHOTO_PAGE, PHOTO_BYTES = 2048, 12, 512 * 1024
PHOTO_LOCK = threading.Lock()
UNSAFE_NAME = re.compile(r"[<>\x00-\x1f\x7f-\x9f\u061c\u200b\u200e\u200f\u2028-\u202e\u2060-\u206f\ud800-\udfff\ufeff]")


@contextmanager
def photo_directory():
    world = os.environ.get("REPOMODS_WORLD_DIR") or ROOT / "world"
    flags = os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW
    parent = os.open(world, flags)
    try:
        directory = os.open("photos", flags, dir_fd=parent)
    finally:
        os.close(parent)
    try:
        yield directory
    finally:
        os.close(directory)


def read_photo_file(directory, filename, limit, markers_only=False):
    fd = os.open(filename, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK, dir_fd=directory)
    try:
        info = os.fstat(fd)
        if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or not 0 < info.st_size <= limit:
            raise ValueError("Invalid archive file")
        # Indexing a full gallery should not require loading a gigabyte of image data.
        if markers_only:
            return os.pread(fd, 11, 0) + os.pread(fd, 2, info.st_size - 2)
        data = os.pread(fd, info.st_size, 0)
        if len(data) != info.st_size:
            raise ValueError("Incomplete archive file")
        return data
    finally:
        os.close(fd)


def photo_pair(directory, ident, image=False):
    """Validate both members, including on direct image requests, without following links."""
    match = PHOTO_ID.fullmatch(ident)
    if not match or int(match[2]) > PHOTO_COUNT:
        return None
    try:
        caption = json.loads(read_photo_file(directory, ident + ".json", 65536).decode("utf-8"))
        if not isinstance(caption, dict) or caption.keys() not in ({"names", "taken_at"}, {"names", "taken_at", "heads"}):
            return None
        names, taken = caption["names"], caption["taken_at"]
        if type(taken) is not int or not 0 < taken <= 253402300799 or not isinstance(names, list) or not 1 <= len(names) <= 250:
            return None
        if any(not isinstance(n, str) or not 1 <= len(n) <= 64 or n.strip() != n or UNSAFE_NAME.search(n) for n in names):
            return None
        # Older captions have no coordinates. New ones pair each name with a pixel in the 1600×1200 image.
        if "heads" in caption:
            heads = caption["heads"]
            if not isinstance(heads, list) or len(heads) != len(names):
                return None
            for point in heads:
                if not isinstance(point, list) or len(point) != 2:
                    return None
                x, y = point
                if type(x) is not int or type(y) is not int or not (0 <= x < 1600 and 0 <= y < 1200):
                    return None
        jpeg = read_photo_file(directory, ident + ".jpg", PHOTO_BYTES, markers_only=not image)
        if not jpeg.startswith(b"\xff\xd8\xff\xe0\x00\x10JFIF\x00") or not jpeg.endswith(b"\xff\xd9"):
            return None
        return jpeg if image else {"id": ident, **caption}
    except (OSError, ValueError, RecursionError):
        return None


def photo_image(path):
    if path.endswith(".jpg"):
        try:
            with photo_directory() as directory:
                return photo_pair(directory, path[len(PHOTO_PATH) + 1:-4], image=True)
        except OSError:
            pass
    return None


def photo_index():
    photos = []
    try:
        with photo_directory() as directory, os.scandir(directory) as entries:
            for i, entry in enumerate(entries):
                if i >= PHOTO_COUNT * 2 or len(photos) >= PHOTO_COUNT:
                    break
                if entry.name.endswith(".json"):
                    photo = photo_pair(directory, entry.name[:-5])
                    if photo:
                        photos.append(photo)
    except OSError:
        return []
    photos.sort(key=lambda p: (p["taken_at"], int(p["id"].split("-")[1]), p["id"]), reverse=True)
    return photos


def public_photos(query, names_public):
    # Cache a single bounded index shared by all cursors. Mask names and coordinates after the cache lookup.
    with PHOTO_LOCK:
        photos = cached("photo-index", 2, photo_index)
    start = 0
    if query:
        key, _, cursor = query.partition("=")
        if key != "before" or not PHOTO_ID.fullmatch(cursor):
            return None
        start = next((i + 1 for i, p in enumerate(photos) if p["id"] == cursor), None)
        if start is None:
            return None
    page = photos[start:start + PHOTO_PAGE]
    if not names_public:
        page = [{"id": p["id"], "taken_at": p["taken_at"], "names": []} for p in page]
    return {"schema": 1, "names_public": names_public, "photos": page,
            "next": page[-1]["id"] if start + PHOTO_PAGE < len(photos) else None}


class RateLimit:
    """Per-address token bucket for the public endpoints: `rate` requests per second sustained, `burst` at once."""
    def __init__(self, rate=1.0, burst=20):
        self.rate, self.burst, self.buckets, self.lock = rate, burst, {}, threading.Lock()

    def allow(self, who, now=None):
        now = time.time() if now is None else now
        with self.lock:
            if len(self.buckets) > 20000:          # bounded memory under a spray of addresses
                self.buckets = {k: v for k, v in self.buckets.items() if now - v[1] < 60}
            tokens, last = self.buckets.get(who, (self.burst, now))
            tokens = min(self.burst, tokens + (now - last) * self.rate)
            if tokens < 1:
                self.buckets[who] = (tokens, now)
                return False
            self.buckets[who] = (tokens - 1, now)
            return True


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


# Installer-made passwords: 4 groups of 5 from a 32-symbol alphabet without i, l, o, u (Crockford base32, lower case):
# exactly 100 bits. People retype them, so the login ignores case, spaces and dashes for such a record ("grouped").
PASSWORD_ALPHABET = "0123456789abcdefghjkmnpqrstvwxyz"


def generate_password(groups=4, size=5):
    return "-".join("".join(secrets.choice(PASSWORD_ALPHABET) for _ in range(size)) for _ in range(groups))


def normalize_grouped(text):
    text = re.sub(r"[\s\-]", "", text).lower()
    return text.translate(str.maketrans("ilo", "110"))      # Crockford: misread letters map to the digits


def password_record(password, grouped=False):
    salt = secrets.token_bytes(16)
    secret = normalize_grouped(password) if grouped else password
    record = {"kdf": "pbkdf2-sha256", "iterations": PANEL_KDF_ROUNDS, "salt": salt.hex(),
              "hash": hashlib.pbkdf2_hmac("sha256", secret.encode(), salt, PANEL_KDF_ROUNDS, 32).hex()}
    if grouped:
        record["normalize"] = "grouped"
    return record


def write_record(path, record):
    tmp = Path(str(path) + ".tmp")
    fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as f:
        json.dump(record, f)
    tmp.replace(path)


def check_panel_password(record, given):
    if record.get("normalize") == "grouped":
        given = normalize_grouped(given)
    digest = hashlib.pbkdf2_hmac("sha256", given.encode(), bytes.fromhex(record["salt"]), int(record["iterations"]), 32)
    return hmac.compare_digest(digest, bytes.fromhex(record["hash"]))


def set_panel_password(path):
    first = getpass.getpass("New panel password (12+ characters): ")
    if len(first) < 12:
        raise SystemExit("Too short: use at least 12 characters")
    if getpass.getpass("Again: ") != first:
        raise SystemExit("The two entries differ")
    write_record(path, password_record(first))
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
.status{min-height:1.4em;font-size:14px;margin-top:6px}.status.ok{color:var(--ok)}.status.bad{color:var(--bad)}.status.busy{color:var(--muted)}.status.unknown{color:var(--warn)}
.muted{color:var(--muted)}.small{font-size:14px}
.players{display:grid;gap:0}
.prow{display:grid;grid-template-columns:minmax(0,1.6fr) minmax(0,1fr) minmax(0,1fr) 150px auto;gap:10px;align-items:center;padding:8px 0;border-top:1px solid var(--line)}
.prow.head{border-top:0;color:var(--muted);font-size:13px;text-transform:uppercase;letter-spacing:.04em;padding-top:0}
.prow .name{font-weight:600;overflow-wrap:anywhere}.prow select{width:100%}
.prow .ttl{display:block;font-weight:400;font-size:13px;color:var(--muted)}
.prow .rs{grid-column:1/-1;margin:0}
.empty{color:var(--muted);padding:8px 0}
.lg-narrow{flex:0 1 170px}.lg-narrow select{width:100%}
.lg-csv{display:inline-flex;align-items:center;min-height:48px;padding:0 14px;border:1px solid #47606f;border-radius:10px;background:var(--btn);color:inherit;text-decoration:none;align-self:flex-end}
.lg-wrap{max-height:520px;overflow:auto;margin-top:8px;border-top:1px solid var(--line)}
table.lg{width:100%;border-collapse:collapse;font-size:14px}table.lg th{position:sticky;top:0;background:var(--panel);color:var(--muted);font-weight:600;text-align:left;font-size:13px;text-transform:uppercase;letter-spacing:.04em;padding:6px 8px}
table.lg td{padding:6px 8px;border-top:1px solid var(--line);overflow-wrap:anywhere}table.lg td.n,table.lg th.n{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}table.lg td.t{white-space:nowrap;font-variant-numeric:tabular-nums}
td.plus{color:var(--ok)}td.minus{color:var(--bad)}.kind{display:inline-block;border-radius:6px;padding:1px 7px;font-size:12px;border:1px solid var(--line)}
.kind.quest{color:#8cc8ff}.kind.hunt{color:#9be89b}.kind.karaoke{color:#f39ae6}.kind.host{color:#ffd66b}.kind.reset,.kind.restore{color:#ff9a90}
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
<section class="box" id="ledger-box"><h3 id="ledger-h"></h3><p class="muted small" id="ledger-note"></p>
<form id="ledger-filter" class="row" autocomplete="off"><div class="field"><label for="lg-name" id="lg-name-l"></label><input id="lg-name" list="lg-names" maxlength="64"><datalist id="lg-names"></datalist></div>
<div class="field lg-narrow"><label for="lg-team" id="lg-team-l"></label><input id="lg-team" inputmode="numeric" maxlength="2"></div>
<div class="field lg-narrow"><label for="lg-kind" id="lg-kind-l"></label><select id="lg-kind"></select></div>
<a id="lg-csv" class="lg-csv" href="#"></a></form><div class="status" id="ledger-count" role="status" aria-live="polite"></div><div id="ledger" class="lg-wrap"></div></section>
<section class="box" id="create-box"><h3 id="create-h"></h3><p class="muted small" id="create-note"></p>
<form id="create" class="row" autocomplete="off"><div class="field"><label for="create-name" id="create-label"></label><input id="create-name" name="room" maxlength="80" required></div>
<button class="primary" id="create-btn" data-cmd="1" disabled></button></form><div class="status" id="create-status" role="status" aria-live="polite"></div></section>
<footer id="foot"></footer></main>
<dialog id="confirm"><h3 id="confirm-h"></h3><p id="confirm-t"></p><div class="row"><button type="button" id="confirm-no"></button><button type="button" class="danger" id="confirm-yes"></button></div></dialog>
<script nonce="__NONCE__">
"use strict";
const CSRF='__CSRF__';const BASE='__BASE__';
const T={ru:{
 title:'Starlight Cabaret · управление сервером',live:'на связи',stale:'нет свежих данных',offline:'нет связи',
 staleText:s=>'Нет свежих данных от сервера уже '+s+' с. Показано последнее известное состояние; действия недоступны.',
 offlineText:'Панель не получает ответ. Проверьте сервер и туннель; страница переподключится сама.',
 server:'Сервер',up:'работает',down:'не отвечает',tick:'Тик мира',tickNote:'норма 50/с',stalled:'нет тиков',lastTick:'Последний тик',players:'Игроки',conns:'соединений',
 uptime:'Работает',worldAdapter:'мир / адаптер',checkpoint:'Сохранение',ago:' назад',never:'нет файла',version:'Версия',map:'карта',
 rooms:'Комнаты',noRooms:'Комнат нет. Создайте комнату ниже.',open:'Вход открыт',closed:'Вход закрыт',locked:'Пароль',notReady:'Мир не готов',
 openBtn:'Открыть вход',closeBtn:'Закрыть вход',closeQ:'Закрыть вход?',closeT:r=>'В «'+r+'» больше никто не сможет войти. Те, кто уже внутри, остаются.',
 access:'Вход в комнату',openNote:'Новые игроки могут войти (с паролем, если он задан).',closedNote:'Новые игроки не могут войти; кто внутри — остаются.',password:'Пароль комнаты',pwNone:'Пароля нет: войти может любой, пока вход открыт.',pwSet:'Пароль задан: игроки вводят его в игре.',
 pwNew:'Новый пароль (4–128 символов)',pwSave:'Задать пароль',pwChange:'Сменить пароль',pwClear:'Убрать пароль',pwClearQ:'Убрать пароль?',pwClearT:r=>'«'+r+'» станет открытой для всех, пока вход открыт.',
 pwNote:'Смена или снятие пароля никого не выгоняет: кто уже внутри, остаётся. Пароль хранится на сервере только в виде хеша; панель его не показывает.',
 pwOld:'Этот адаптер не поддерживает пароли комнат (нужно обновить сервер).',pwShow:'Показать',
 playersH:'Игроки',name:'Игрок',role:'Роль',team:'Команда',place:'Где',noPlayers:'В комнате никого.',hall:'зал',
 roles:{guest:'Гость',jury:'Жюри',bartender:'Бармен',dj:'DJ',operator:'Оператор',host:'Ведущий'},kick:'Отключить',kickQ:'Отключить игрока?',kickT:n=>'«'+n+'» будет отключён. Он сможет зайти снова, пока вход открыт (это не бан).',
 roleOk:(n,r)=>'«'+n+'»: роль «'+r+'»',evening:'Вечер',difficulty:'Сложность',solved:'Пройдено',teams:'Команды',noTeams:'Команд пока нет.',hunt:'Поиск',left:'осталось',
 diff:{easy:'лёгкая',normal:'обычная',hard:'сложная'},stage:'Сцена',nowPlaying:'Сейчас',nothing:'ничего не идёт',paused:'пауза',waiting:'ждёт загрузки',
 queue:'Очередь',empty:'пусто',films:'Фильмов в каталоге',fetcher:'сборщик фильмов',seen:'на связи',unseen:'не отвечает',noFilms:'Фильмы для сцены не настроены (сборщик фильмов не запущен) — это необязательно.',dj:'DJ-трек',lights:'Свет',
 ny:'Новый год',nyLeft:'До полуночи по Москве',nyCame:y=>'Новый '+y+' год наступил',nyTest:'Идёт прогон: до полуночи',nyFinale:'Идёт прогон: финал у ёлки',nyEnds:'Прогон заканчивается',nyBtn:'Тестовый прогон (полночь через 90 секунд)',nyStop:'Остановить прогон',
 nyQ:'Начать тестовый прогон?',nyT:n=>'Через 90 секунд в комнате наступит Новый год: предупреждение, таймер, отсчёт, финал у ёлки и поздравление. '+(n%10===1&&n%100!==11?'Это увидит '+n+' игрок':'Это увидят все игроки ('+n+')')+'. Настоящая полночь от этого не изменится.',nyYes:'Начать прогон',
 nyNote:'Всё как в саму ночь: видят и слышат все, кто в комнате. Через 75 секунд после полуночи прогон кончается сам, ёлка становится прежней; ничего не выдаётся и не засчитывается.',
 err:{new_year_near:'настоящий Новый год слишком близко (нельзя за 20 минут до него и 5 минут после)',new_year_off:'Новый год выключен на пульте ведущего',new_year_nobody:'в комнате никого нет, её мир стоит',new_year_test_runs:'прогон уже идёт'},
 danger:'Опасные действия',resetBtn:'Начать мир заново',resetQ:'Начать мир комнаты заново?',resetT:r=>'Всё, что накоплено в «'+r+'» (вечер, результаты, предметы), будет стёрто, все игроки комнаты отключатся. Отменить нельзя.',
 deleteBtn:'Удалить комнату',deleteQ:'Удалить комнату?',deleteT:r=>'«'+r+'» будет удалена вместе с её сохранением, все её игроки отключатся. Отменить нельзя.',
 create:'Новая комната',createNote:'Комната создаётся закрытой и сохраняется после выхода всех игроков. Откройте вход, когда будете готовы.',createLabel:'Название',createBtn:'Создать комнату',
 cancel:'Отмена',yes:'Да, выполнить',done:'Готово',busy:'Выполняется…',failed:'Не выполнено: ',
 unknown:'Результат неизвестен: команда ушла, но ответа нет. Проверьте состояние на странице, прежде чем повторять.',
 notTaken:'сервер сейчас не принимает команды. Команда отменена и позже не выполнится.',notSent:'нет свежих данных от сервера, команда не отправлена.',
 grantQ:r=>'Дать роль «'+r+'»?',grantT:{host:n=>'«'+n+'» получит пульт ведущего: комнаты, очки, монеты, экран и право выгонять игроков.',operator:n=>'«'+n+'» получит пульт оператора: полёт, невидимость и вывод своей камеры на экран сцены.'},grantBtn:'Дать роль',session:'Сессия истекла — войдите снова.',
 foot:'Панель видна только из локальной сети, через проброс порта по SSH или через прокси с паролем. Photon ID гостей не подтверждают личность Steam — постоянный бан по ним не предлагается.',
 sec:'с',min:'мин',h:'ч',d:'д',capacity:'мест',logout:'Выйти',
 lgH:'История очков',lgNote:'Каждое начисление и списание очков в мире и откуда оно: комнаты, находки, караоке, ведущий, сбросы. Новые сверху; файл обновляется вместе с сохранением.',
 lgName:'Игрок',lgTeam:'Команда (номер)',lgKind:'Источник',lgAll:'все',lgCsv:'Скачать CSV',lgNone:'Истории пока нет (на этом сервере старый мир или ещё никто не получал очков).',lgEmpty:'Под этот фильтр ничего не подходит.',
 lgCount:(n,t)=>'Показано '+n+' из '+t,lgCols:['Время','Решено','Игрок','Ком.','±','Итог','Источник','Подробно','Кто'],lgSolvedT:'Сколько комнат вечера было решено к этому моменту (часы до полуночи)',
 lgKinds:{quest:'комната',hunt:'находка',karaoke:'караоке',host:'ведущий',coins:'монеты (ведущий)',reset:'сброс',restore:'из сохранения'},lgReset:{scores:'очки',scores_records:'очки и рекорды',room_reset:'мир заново',checkpoint:'сохранение'},lgVotes:'голосов: '
},en:{
 title:'Starlight Cabaret · server control',live:'live',stale:'stale',offline:'offline',
 staleText:s=>'No fresh data from the server for '+s+' s. Showing the last known state; actions are disabled.',
 offlineText:'The panel gets no answer. Check the server and the tunnel; the page reconnects by itself.',
 server:'Server',up:'running',down:'not answering',tick:'World tick',tickNote:'normal 50/s',stalled:'stalled',lastTick:'Last tick',players:'Players',conns:'connections',
 uptime:'Uptime',worldAdapter:'world / adapter',checkpoint:'Save',ago:' ago',never:'no file',version:'Version',map:'map',
 rooms:'Rooms',noRooms:'No rooms. Create one below.',open:'Entry open',closed:'Entry closed',locked:'Password',notReady:'World not ready',
 openBtn:'Open entry',closeBtn:'Close entry',closeQ:'Close entry?',closeT:r=>'Nobody else can enter “'+r+'”. Players already inside stay.',
 access:'Room entry',openNote:'New players can enter (with the password, if one is set).',closedNote:'New players cannot enter; players inside stay.',password:'Room password',pwNone:'No password: anyone can enter while entry is open.',pwSet:'Password set: players type it in the game.',
 pwNew:'New password (4–128 characters)',pwSave:'Set password',pwChange:'Change password',pwClear:'Remove password',pwClearQ:'Remove the password?',pwClearT:r=>'“'+r+'” becomes open to everyone while entry is open.',
 pwNote:'Changing or removing the password kicks nobody: players already inside stay. The server keeps only a hash; the panel never shows it.',
 pwOld:'This adapter has no room passwords (update the server).',pwShow:'Show',
 playersH:'Players',name:'Player',role:'Role',team:'Team',place:'Where',noPlayers:'Nobody in the room.',hall:'hall',
 roles:{guest:'Guest',jury:'Jury',bartender:'Bartender',dj:'DJ',operator:'Operator',host:'Host'},kick:'Disconnect',kickQ:'Disconnect player?',kickT:n=>'“'+n+'” will be disconnected. They can come back while entry is open (this is not a ban).',
 roleOk:(n,r)=>'“'+n+'”: role “'+r+'”',evening:'Evening',difficulty:'Difficulty',solved:'Solved',teams:'Teams',noTeams:'No teams yet.',hunt:'Hunt',left:'left',
 diff:{easy:'easy',normal:'normal',hard:'hard'},stage:'Stage',nowPlaying:'Now',nothing:'nothing on',paused:'paused',waiting:'loading',
 queue:'Queue',empty:'empty',films:'Films in the library',fetcher:'film fetcher',seen:'connected',unseen:'not answering',noFilms:'Stage films are not set up (no film fetcher running) — that is optional.',dj:'DJ track',lights:'Lights',
 ny:'New Year',nyLeft:'Until midnight in Moscow',nyCame:y=>'New Year '+y+' has come',nyTest:'Test run: until midnight',nyFinale:'Test run: the finale at the tree',nyEnds:'The test run is ending',nyBtn:'Test run (midnight in 90 seconds)',nyStop:'Stop the test run',
 nyQ:'Begin a test run?',nyT:n=>'In 90 seconds New Year comes in this room: the notice, the timer, the count, the finale at the tree and the greeting. '+(n===1?'1 player sees it':'All '+n+' players see it')+'. The real midnight does not change.',nyYes:'Begin the test run',
 nyNote:'All of it as in the night itself: everybody in the room sees and hears it. It ends by itself 75 seconds after midnight, the tree is as it was before; nothing is given out or counted.',
 err:{new_year_near:'the real New Year is too close (not within 20 minutes before it and 5 minutes after)',new_year_off:'New Year is switched off on the host’s desk',new_year_nobody:'nobody is in the room, its world stands still',new_year_test_runs:'a test run is going on already'},
 danger:'Dangerous actions',resetBtn:'Start the world over',resetQ:'Start this room’s world over?',resetT:r=>'Everything kept in “'+r+'” (evening, results, items) is wiped and every player in the room is disconnected. This cannot be undone.',
 deleteBtn:'Delete room',deleteQ:'Delete room?',deleteT:r=>'“'+r+'” is deleted with its save and every player in it is disconnected. This cannot be undone.',
 create:'New room',createNote:'A room starts closed and is kept after everyone leaves. Open entry when you are ready.',createLabel:'Name',createBtn:'Create room',
 cancel:'Cancel',yes:'Yes, do it',done:'Done',busy:'Working…',failed:'Failed: ',
 unknown:'Result unknown: the command was sent but no answer came back. Check the state on this page before repeating it.',
 notTaken:'the server is not taking commands now. The command was withdrawn and will not run later.',notSent:'no fresh data from the server, the command was not sent.',
 grantQ:r=>'Give the role “'+r+'”?',grantT:{host:n=>'“'+n+'” gets the host desk: rooms, points, coins, the screen and the right to remove players.',operator:n=>'“'+n+'” gets the operator desk: flight, invisibility and their camera on the stage screen.'},grantBtn:'Give the role',session:'Session expired — log in again.',
 foot:'The panel is reachable only from the local network, through SSH port forwarding or a password-protected proxy. Guest Photon IDs do not prove a Steam identity, so no permanent ban is offered.',
 sec:'s',min:'min',h:'h',d:'d',capacity:'places',logout:'Log out',
 lgH:'Score history',lgNote:'Every point given or taken in the world and where it came from: rooms, finds, karaoke, the host, resets. Newest first; the file is updated with the save.',
 lgName:'Player',lgTeam:'Team (number)',lgKind:'Source',lgAll:'all',lgCsv:'Download CSV',lgNone:'No history yet (an older world on this server, or nobody has scored yet).',lgEmpty:'Nothing matches this filter.',
 lgCount:(n,t)=>'Showing '+n+' of '+t,lgCols:['Time','Solved','Player','Team','±','Total','Source','Detail','By'],lgSolvedT:'How many rooms of the evening were solved by then (the clock to midnight)',
 lgKinds:{quest:'room',hunt:'find',karaoke:'karaoke',host:'host',coins:'coins (host)',reset:'reset',restore:'from save'},lgReset:{scores:'points',scores_records:'points and records',room_reset:'world restarted',checkpoint:'save'},lgVotes:'votes: '
}};
let lang=localStorage.getItem('panel-lang')||'ru';let L=T[lang]||T.ru;
const $=id=>document.getElementById(id);
function h(tag,attrs,...kids){const e=document.createElement(tag);for(const [k,v] of Object.entries(attrs||{})){if(v===false||v==null)continue;if(k==='class')e.className=v;else if(k.startsWith('on'))e.addEventListener(k.slice(2),v);else if(k==='text')e.textContent=v;else e.setAttribute(k,v===true?'':v)}for(const c of kids.flat()){if(c==null||c===false)continue;e.append(c.nodeType?c:document.createTextNode(String(c)))}return e}
function dur(s){if(s==null)return '—';if(s<90)return s+' '+L.sec;if(s<5400)return Math.round(s/60)+' '+L.min;if(s<172800)return Math.round(s/3600)+' '+L.h;return Math.round(s/86400)+' '+L.d}
let data=null,selected=localStorage.getItem('panel-room'),failures=0,lastOk=0,keys={};
const STAT={};
// (A refresh may have drawn the section again while a command ran: the line now on the page is the one to write.)
function status(el,kind,text){const key=el.dataset.key;if(key){STAT[key]={kind,text,at:Date.now()};el=[...document.querySelectorAll('[data-key]')].find(e=>e.dataset.key===key)||el}el.className='status '+(el.classList.contains('rs')?'rs ':'')+kind;el.textContent=text}
function sbox(key,extra){const e=h('div',{class:'status'+(extra?' '+extra:''),role:'status','aria-live':'polite','data-key':key});const s=STAT[key];if(s&&(s.kind!=='ok'||Date.now()-s.at<15000)&&Date.now()-s.at<60000){e.className+=' '+s.kind;e.textContent=s.text}return e}
// Every control that sends a command carries data-cmd; data-no marks one that its room's state forbids. One command at a
// time, and none on data the page can no longer vouch for.
let busy=false;
function age(){return data?data.age+Math.floor((Date.now()-lastOk)/1000):null}
function usable(){return !!data&&failures===0&&age()<=10}
function gate(){const off=busy||!usable();for(const e of document.querySelectorAll('[data-cmd]')){const d=off||e.dataset.no==='1';if(e.disabled!==d)e.disabled=d}}
function cmd(off,attrs){return {...attrs,'data-cmd':'1','data-no':off?'1':'0',disabled:off||busy||!usable()}}
async function post(body,el){if(busy)return false;if(!usable()){if(el)status(el,'bad',L.failed+L.notSent);return false}
 busy=true;gate();if(el)status(el,'busy',L.busy);let kind='unknown',text=L.unknown;
 try{const r=await fetch(BASE+'/api/command',{method:'POST',headers:{'Content-Type':'application/json','X-Admin-Token':CSRF},body:JSON.stringify(body)});if(r.status===401){location.reload();return false}
  let j=null;try{j=await r.json()}catch(e){}
  if(j&&j.ok){kind='ok';text='✓ '+L.done}else if(j&&j.code==='not_taken'){kind='bad';text=L.failed+L.notTaken}else if(j&&j.code!=='unknown'&&j.error){kind='bad';text=L.failed+(L.err[j.error]||j.error)}
 }catch(e){/* the connection broke after the command was sent: nobody can say */}
 finally{busy=false}
 if(el)status(el,kind,text);await refresh(true);return kind==='ok'}
function ask(title,text,yes){return new Promise(res=>{const d=$('confirm');$('confirm-h').textContent=title;$('confirm-t').textContent=text;$('confirm-yes').textContent=yes||L.yes;$('confirm-no').textContent=L.cancel;const done=v=>{d.close();$('confirm-yes').onclick=$('confirm-no').onclick=null;res(v)};$('confirm-yes').onclick=()=>done(true);$('confirm-no').onclick=()=>done(false);d.oncancel=()=>done(false);d.showModal();$('confirm-no').focus()})}
function ident(r){return {app:r.app,version:r.version,room:r.room}}
function swap(id,key,make){const box=$(id);if(keys[id]===key)return;const a=document.activeElement;if(a&&box.contains(a)&&(a.tagName==='SELECT'||a.tagName==='INPUT'))return;keys[id]=key;box.replaceChildren(...[].concat(make()))}
function card(k,v,s,cls){return h('div',{class:'card'},h('div',{class:'k',text:k}),h('div',{class:'v '+(cls||''),text:v}),s?h('div',{class:'s',text:s}):null)}
function renderCards(){const d=data;const rooms=d.rooms;const live=d.age<=10;const up=live&&rooms.some(r=>r.ready);const rate=rooms.map(r=>r.tick_rate).filter(x=>x!=null);const tr=rate.length?Math.min(...rate):null;const paused=up&&rooms.filter(r=>r.ready).every(r=>r.tick_status==='paused');const count=rooms.reduce((a,r)=>a+r.count,0),cap=rooms.reduce((a,r)=>a+(r.capacity||0),0);
 const b=d.binaries||{};const ver=[b['red-native-world']?'world '+b['red-native-world'].slice(0,7):null,b['red-luxon-native']?'adapter '+b['red-luxon-native'].slice(0,7):null].filter(Boolean).join(' · ');const mc=rooms.find(r=>r.map_commit)?.map_commit;
 swap('cards',JSON.stringify([lang,live,up,tr,paused,count,cap,d.connections,Math.round((d.world_up||0)/60),Math.round((d.adapter_up||0)/60),Math.round((d.checkpoint_age||0)/30),ver,mc]),()=>[
  card(L.server,up?L.up:L.down,null,up?'ok':'bad'),
  card(L.tick,paused?L.paused:tr===0?L.stalled:tr==null?'—':tr+'/'+L.sec,L.tickNote,tr==null?'':tr>=45?'ok':tr>=30?'warn':'bad'),
  card(L.players,count+' / '+cap,(d.connections??'—')+' '+L.conns),
  card(L.uptime,dur(d.world_up),L.worldAdapter+': '+dur(d.world_up)+' / '+dur(d.adapter_up)),
  card(L.checkpoint,d.checkpoint_age==null?L.never:dur(d.checkpoint_age)+L.ago,null,d.checkpoint_age!=null&&d.checkpoint_age>900?'warn':''),
  card(L.version,ver||'—',mc?L.map+' '+String(mc).slice(0,10):null)])}
function renderTabs(){const rooms=data.rooms;if(!rooms.find(r=>r.room===selected))selected=rooms[0]?.room;swap('tabs',JSON.stringify([lang,selected,rooms.map(r=>[r.room,r.open,r.password,r.count,r.capacity,r.ready])]),()=>rooms.length?rooms.map(r=>h('button',{type:'button',class:'tab',role:'tab','aria-selected':String(r.room===selected),onclick:()=>{selected=r.room;localStorage.setItem('panel-room',selected);render()}},h('span',{text:r.room}),h('small',{text:(r.ready?(r.open?L.open:L.closed):L.notReady)+(r.password?' · 🔒 '+L.locked:'')+' · '+r.count+'/'+(r.capacity||'—')}))):[h('p',{class:'empty',text:L.noRooms})])}
// Seconds are counted on between two looks at the server.
function yearText(ny){const left=ny.left-(Date.now()-lastOk)/1000,s=Math.max(0,Math.ceil(left)),two=n=>String(n).padStart(2,'0');
 if(ny.test)return left>0?L.nyTest+' '+Math.floor(s/60)+':'+two(s%60):left>-47?L.nyFinale:L.nyEnds;
 if(left<=0)return L.nyCame(ny.year);const d=Math.floor(s/86400),hh=Math.floor(s%86400/3600),m=Math.floor(s%3600/60);
 return L.nyLeft+': '+(d?d+' '+L.d+' ':'')+(d||hh?hh+' '+L.h+' ':'')+m+' '+L.min+(d||hh?'':' '+s%60+' '+L.sec)}
function yearTick(){const e=$('ny-clock'),r=data&&data.rooms.find(x=>x.room===selected);if(e&&r&&r.new_year)e.textContent=yearText(r.new_year)}
function renderRoom(){const r=data.rooms.find(x=>x.room===selected);const box=$('room');if(!r){box.replaceChildren();keys.room=null;return}
 swap('room',JSON.stringify([lang,r]),()=>{
  const out=[];
  // entry + password
  if(r.tick_status==='paused')out.push(h('p',{class:'muted',text:L.tick+' · '+L.paused}));
  if(r.tick_age_ms!=null)out.push(h('p',{class:r.tick_status==='stalled'?'bad':'muted',text:L.lastTick+' · '+(r.tick_age_ms/1000).toFixed(1)+' '+L.sec+L.ago}));
  const st=sbox('access:'+r.room);
  const access=h('section',{class:'box'},h('h3',{text:L.access}),h('div',{class:'row'},
    h('span',{class:'badge '+(r.open?'ok':'bad'),text:r.open?L.open:L.closed}),r.password?h('span',{class:'badge warn',text:'🔒 '+L.locked}):null,
    h('p',{class:'muted small',text:r.open?L.openNote:L.closedNote}),
    r.open?h('button',cmd(false,{type:'button',onclick:async()=>{if(await ask(L.closeQ,L.closeT(r.room),L.closeBtn))post({action:'close',...ident(r)},st)}}),L.closeBtn)
          :h('button',cmd(!r.ready,{type:'button',class:'primary',onclick:()=>post({action:'open',...ident(r)},st)}),L.openBtn)),st);
  const pst=sbox('pw:'+r.room);
  let pw;
  if(r.password==null)pw=h('section',{class:'box'},h('h3',{text:L.password}),h('p',{class:'muted',text:L.pwOld}));
  else{const inp=h('input',{id:'pw-new',type:'password',minlength:'4',maxlength:'128',autocomplete:'new-password',spellcheck:'false'});
   const show=h('input',{id:'pw-show',type:'checkbox',onchange:e=>{inp.type=e.target.checked?'text':'password'}});show.className='';
   pw=h('section',{class:'box'},h('h3',{text:L.password}),h('p',{class:r.password?'':'muted',text:r.password?L.pwSet:L.pwNone}),
    h('form',{class:'row',autocomplete:'off',onsubmit:async e=>{e.preventDefault();if(inp.value.length<4)return status(pst,'bad',L.failed+L.pwNew);const v=inp.value;if(await post({action:'password',password:v,...ident(r)},pst))inp.value=''}},
      h('div',{class:'field'},h('label',{for:'pw-new',text:L.pwNew}),inp,h('label',{class:'check small'},show,L.pwShow)),
      h('button',cmd(false,{class:'primary'}),r.password?L.pwChange:L.pwSave),
      r.password?h('button',cmd(false,{type:'button',class:'danger',onclick:async()=>{if(await ask(L.pwClearQ,L.pwClearT(r.room),L.pwClear))post({action:'password_clear',...ident(r)},pst)}}),L.pwClear):null),
    pst,h('p',{class:'muted small',text:L.pwNote}))}
  out.push(h('div',{class:'grid2'},access,pw));
  // players
  const rows=[h('div',{class:'prow head'},h('span',{text:L.name}),h('span',{text:L.team}),h('span',{text:L.place}),h('span',{text:L.role}),h('span'))];
  const ps=sbox('players:'+r.room);
  for(const p of r.players.filter(p=>!p.server)){const rs=sbox('row:'+r.room+':'+p.actor,'rs');const nm=p.name||('#'+p.actor);
   const sel=h('select',cmd(p.role==null,{'aria-label':L.role+': '+nm}),...['guest','jury','bartender','dj','operator','host'].map(v=>{const o=h('option',{value:v,text:L.roles[v]});if(v===(p.role||'guest'))o.selected=true;return o}));
   sel.addEventListener('change',async()=>{const v=sel.value,grant=L.grantT[v];if(grant&&!await ask(L.grantQ(L.roles[v]),grant(nm),L.grantBtn)){sel.value=p.role||'guest';sel.blur();return}
    if(await post({action:'role',actor:p.actor,role:v,...ident(r)},rs))status(rs,'ok','✓ '+L.roleOk(nm,L.roles[v]));else sel.value=p.role||'guest';sel.blur()});
   rows.push(h('div',{class:'prow'},h('span',{class:'name'},nm,p.title?h('span',{class:'ttl',text:p.title.text}):null),h('span',{class:'meta',text:p.team||'—'}),h('span',{class:'meta',text:p.place||L.hall}),sel,
     h('span',{class:'act'},h('button',cmd(false,{type:'button',class:'danger',onclick:async()=>{if(await ask(L.kickQ,L.kickT(nm),L.kick)){if(await post({action:'kick',actor:p.actor,...ident(r)},ps))status(ps,'ok','✓ '+L.kick+': '+nm)}}}),L.kick)),rs))}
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
  // New Year: the moment as the world has it, and a test run of it (a world that knows none has no box)
  const ny=r.new_year;if(ny){const yst=sbox('year:'+r.room);const why=!r.ready?L.notReady:r.count<1?L.err.new_year_nobody:ny.why?L.err[ny.why]||ny.why:'';
   out.push(h('section',{class:'box'},h('h3',{text:L.ny}),h('div',{class:'row'},h('p',{id:'ny-clock',class:ny.test?'warn':'',text:yearText(ny)}),
    ny.test?h('button',cmd(!r.ready,{type:'button',class:'danger',onclick:()=>post({action:'new_year_test',on:false,...ident(r)},yst)}),L.nyStop)
           :h('button',cmd(!!why,{type:'button',onclick:async()=>{if(await ask(L.nyQ,L.nyT(r.count),L.nyYes))post({action:'new_year_test',on:true,...ident(r)},yst)}}),L.nyBtn)),
    !ny.test&&why?h('p',{class:'muted small',text:why[0].toUpperCase()+why.slice(1)}):null,yst,h('p',{class:'muted small',text:L.nyNote})))}
  // danger zone
  const dst=sbox('danger:'+r.room);
  out.push(h('details',{class:'box danger'},h('summary',{text:L.danger}),h('div',{class:'row'},
    r.backend==='rust_native'?h('button',cmd(!r.ready,{type:'button',class:'danger',onclick:async()=>{if(await ask(L.resetQ,L.resetT(r.room),L.resetBtn))post({action:'reset',...ident(r)},dst)}}),L.resetBtn):null,
    h('button',cmd(false,{type:'button',class:'danger',onclick:async()=>{if(await ask(L.deleteQ,L.deleteT(r.room),L.deleteBtn))post({action:'delete',...ident(r)},dst)}}),L.deleteBtn)),dst));
  return out})}
function renderConn(){const c=$('conn'),b=$('stale');const old=age();let cls='ok',txt=L.live,ban='';
 if(failures>0){cls='bad';txt=L.offline;ban=L.offlineText}else if(old>10){cls='warn';txt=L.stale;ban=L.staleText(old)}
 c.className='pill '+cls;c.textContent=txt;b.hidden=!ban;b.textContent=ban}
function texts(){document.documentElement.lang=lang;document.title=L.title;$('title').textContent=L.title;$('rooms-h').textContent=L.rooms;$('create-h').textContent=L.create;$('create-note').textContent=L.createNote;$('create-label').textContent=L.createLabel;$('create-btn').textContent=L.createBtn;$('foot').textContent=L.foot;
 for(const b of document.querySelectorAll('[data-lang]'))b.setAttribute('aria-pressed',String(b.dataset.lang===lang));const lo=$('logout');if(lo)lo.textContent=L.logout}
function render(){texts();renderConn();ledgerTexts();if(data){renderCards();renderTabs();renderRoom()}gate()}
let ledgerData=null,ledgerKey='',ledgerBusy=false;
function ledgerQuery(){const p=new URLSearchParams();if(selected)p.set('room',selected);const n=$('lg-name').value.trim(),t=$('lg-team').value.trim(),k=$('lg-kind').value;if(n)p.set('name',n);if(/^[0-9]+$/.test(t))p.set('team',t);if(k)p.set('kind',k);return p}
function ledgerTexts(){$('ledger-h').textContent=L.lgH;$('ledger-note').textContent=L.lgNote;$('lg-name-l').textContent=L.lgName;$('lg-team-l').textContent=L.lgTeam;$('lg-kind-l').textContent=L.lgKind;$('lg-csv').textContent=L.lgCsv;
 const sel=$('lg-kind'),v=sel.value;sel.replaceChildren(h('option',{value:''},L.lgAll),...['quest','hunt','karaoke','host','coins','reset'].map(k=>h('option',{value:k},L.lgKinds[k])));sel.value=v;
 const q=ledgerQuery();$('lg-csv').href=BASE+'/api/ledger.csv?'+q.toString();$('lg-csv').setAttribute('download','');renderLedger()}
function ledgerDetail(e){if(e.kind==='coins')return e.detail.replace(/ all$/,lang==='ru'?' всем':' to everyone');if(e.kind==='host')return e.detail.startsWith('=')?'= '+e.detail.slice(1):e.detail;if(e.kind==='reset'||e.kind==='restore')return L.lgReset[e.detail]||e.detail;if(e.kind==='karaoke')return e.detail;return e.detail}
function ledgerBy(e){if(e.kind==='karaoke')return e.by?L.lgVotes+e.by:'';if(e.kind==='reset'&&e.detail==='room_reset')return '';return e.by}
function renderLedger(){const box=$('ledger'),cnt=$('ledger-count');const d=ledgerData;if(!d){box.replaceChildren();cnt.textContent='';return}
 $('lg-names').replaceChildren(...(d.names||[]).map(n=>h('option',{value:n})));
 if(!d.available){box.replaceChildren(h('p',{class:'empty'},L.lgNone));cnt.textContent='';return}
 if(!d.entries.length){box.replaceChildren(h('p',{class:'empty'},L.lgEmpty));cnt.textContent='';return}
 cnt.className='status';cnt.textContent=L.lgCount(d.entries.length,d.total);
 const time=s=>s?new Date(s*1000).toLocaleTimeString(lang==='ru'?'ru-RU':'en-GB',{hour:'2-digit',minute:'2-digit',second:'2-digit'}):'—';
 box.replaceChildren(h('table',{class:'lg'},h('thead',{},h('tr',{},...L.lgCols.map((c,i)=>h('th',{scope:'col',class:[1,3,4,5].includes(i)?'n':null,title:i===1?L.lgSolvedT:null},c)))),h('tbody',{},...d.entries.map(e=>h('tr',{},
  h('td',{class:'t',title:e.at?new Date(e.at*1000).toLocaleString():''},time(e.at)),h('td',{class:'n'},String(e.solved)),h('td',{},e.name),h('td',{class:'n'},e.team?String(e.team):''),
  h('td',{class:'n '+(e.delta>0?'plus':e.delta<0?'minus':'')},(e.delta>0?'+':e.delta<0?'−':'')+Math.abs(e.delta)),h('td',{class:'n'},String(e.total)),
  h('td',{},h('span',{class:'kind '+e.kind},L.lgKinds[e.kind]||e.kind)),h('td',{},ledgerDetail(e)),h('td',{},ledgerBy(e)))))))}
async function refreshLedger(force){if(ledgerBusy&&!force)return;ledgerBusy=true;const q=ledgerQuery();q.set('limit','400');try{const r=await fetch(BASE+'/api/ledger?'+q.toString(),{cache:'no-store'});if(r.ok){ledgerData=await r.json();renderLedger()}}catch(e){}finally{ledgerBusy=false}$('lg-csv').href=BASE+'/api/ledger.csv?'+ledgerQuery().toString()}
$('ledger-filter').addEventListener('submit',e=>{e.preventDefault();refreshLedger(true)});for(const id of ['lg-name','lg-team','lg-kind'])$(id).addEventListener(id==='lg-kind'?'change':'input',()=>refreshLedger(true));
let inflight=false;
async function refresh(force){if(inflight&&!force)return;inflight=true;try{const r=await fetch(BASE+'/api/summary',{cache:'no-store'});if(r.status===401){location.reload();return}const j=await r.json();if(!r.ok)throw Error(j.error||r.status);data=j;failures=0;lastOk=Date.now()}catch(e){failures++}finally{inflight=false;render()}}
for(const b of document.querySelectorAll('[data-lang]'))b.onclick=()=>{lang=b.dataset.lang;L=T[lang];localStorage.setItem('panel-lang',lang);keys={};render()};
$('create').onsubmit=async e=>{e.preventDefault();const n=$('create-name').value.trim();if(!n)return;if(await post({action:'create',room:n,app:'__APP__',version:'__VERSION__'},$('create-status'))){$('create-name').value='';selected=n;localStorage.setItem('panel-room',n)}};
const lo=$('logout');if(lo)lo.onclick=async()=>{await fetch(BASE+'/logout',{method:'POST',headers:{'X-Admin-Token':CSRF}});location.reload()};
render();refresh();setInterval(refresh,2500);setInterval(()=>{renderConn();gate();yearTick()},1000);refreshLedger(true);setInterval(()=>refreshLedger(false),5000);
</script></body></html>'''

# The login page alone is styled like the public landing (ServerHost/web: --night-0/2/3, --gold/--gold-2, --ink).
# Only the colours below need to change to follow a new landing palette; the panel page keeps its own look.
LOGIN_STYLE = r'''
:root{--night:#060b1e;--night2:#101c44;--line:#18275a;--gold:#d9a441;--gold2:#f0c96b;--text:#eef2fb;--muted:#a3b0d0;--bad:#ff9d91;--focus:#f6d27d}
*{box-sizing:border-box}html{-webkit-text-size-adjust:100%}
body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;color:var(--text);
 font:16px/1.5 system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;
 background:radial-gradient(1200px 600px at 50% -10%,#18275a 0%,transparent 60%),radial-gradient(900px 500px at 50% 110%,#3a2a12 0%,transparent 55%),var(--night)}
main{width:min(420px,92vw);padding:24px 0}
.crest{text-align:center;margin-bottom:18px}
.crest .star{font-size:34px;color:var(--gold);text-shadow:0 0 18px rgba(227,181,91,.55)}
h1{margin:4px 0 2px;font:600 30px/1.15 Georgia,"Times New Roman",serif;letter-spacing:.02em;color:var(--gold2)}
.sub{margin:0;color:var(--muted);font-size:15px}
form{background:linear-gradient(180deg,rgba(16,28,68,.92),rgba(6,11,30,.92));border:1px solid var(--line);border-radius:16px;
 padding:22px;box-shadow:0 18px 50px rgba(0,0,0,.45),inset 0 1px 0 rgba(246,213,142,.12)}
label{display:block;font-size:14px;color:var(--muted);margin-bottom:8px}
input{width:100%;font:inherit;font-size:18px;letter-spacing:.06em;color:var(--text);background:#081022;border:1px solid #3b4c74;border-radius:10px;padding:12px 14px;min-height:50px}
button{width:100%;margin-top:16px;font:inherit;font-weight:650;color:#1b1406;background:linear-gradient(180deg,var(--gold2),var(--gold));
 border:1px solid #f0c977;border-radius:10px;min-height:50px;cursor:pointer}
button:hover{filter:brightness(1.06)}
:focus-visible{outline:3px solid var(--focus);outline-offset:2px}
.err{min-height:1.5em;margin:12px 0 0;color:var(--bad);font-size:15px}
.back{display:block;text-align:center;margin-top:16px;color:var(--gold);font-size:15px}
.note{text-align:center;color:var(--muted);font-size:13px;margin-top:10px}
'''

LOGIN = r'''<!doctype html><html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="dark">
<meta name="robots" content="noindex"><title>Starlight Cabaret · вход · log in</title><style nonce="__NONCE__">__STYLE__</style></head><body><main>
<div class="crest"><div class="star" aria-hidden="true">✦</div><h1>Starlight Cabaret</h1><p class="sub">Вход администратора · Administrator login</p></div>
<form method="post" action="__BASE__/login"><label for="pw">Пароль · Password</label>
<input id="pw" name="password" type="password" autocomplete="current-password" autocapitalize="none" spellcheck="false" required autofocus>
<button>Войти · Log in</button><p class="err" role="alert">__ERROR__</p></form>
__BACK__<p class="note">5 ошибок — пауза 15 мин · 5 wrong tries lock this address for 15 min</p></main></body></html>'''


def esc(text):
    return str(text).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")


# ---------------------------------------------------------------- server
def main(argv=None):
    parser = argparse.ArgumentParser(description="Starlight Cabaret server panel")
    parser.add_argument("command", nargs="?", choices=("serve", "set-password", "generate-password", "clear-password"), default="serve")
    parser.add_argument("--host", default="127.0.0.1", help="bind address: 127.0.0.1 (default; reach it through SSH port forwarding), a private LAN address of this machine, or a public one with a panel password")
    parser.add_argument("--port", type=int, default=5090)
    parser.add_argument("--password-file", default=os.environ.get("REPOMODS_PANEL_PASSWORD_FILE", str(ROOT / "panel-password.json")),
                        help="panel login record made by `set-password`; absent = LAN-only mode")
    parser.add_argument("--allow-net", action="append", default=[], help="extra client network allowed in LAN mode (CIDR)")
    parser.add_argument("--public-origin", action="append", default=[], help="origin of a reverse proxy, e.g. https://panel.example.org")
    parser.add_argument("--trust-proxy", action="store_true", help="take the client address from X-Forwarded-For (only behind your own proxy)")
    parser.add_argument("--secure-cookie", action="store_true", help="mark the session cookie Secure (the browser reaches the panel over https)")
    parser.add_argument("--base-path", default="", help="serve the panel under this path, e.g. /admin (behind the web server)")
    parser.add_argument("--public-api", action="store_true", help="also serve read-only landing page status, info and photos")
    parser.add_argument("--web-config", default="/etc/starlight/web.json", help="landing settings: display name, descriptions, public_names, public_photos")
    args = parser.parse_args(argv)
    base = "/" + args.base_path.strip("/") if args.base_path.strip("/") else ""
    if not re.match(r"^(/[A-Za-z0-9._-]+)*$", base):
        raise SystemExit("--base-path: letters, digits, . _ - and / only")
    if args.command == "set-password":
        return set_panel_password(Path(args.password_file))
    if args.command == "generate-password":
        # For the installer and `starlight-admin reset-password`: the only place the password exists is this stdout.
        password = generate_password()
        write_record(Path(args.password_file), password_record(password, grouped=True))
        print(password)
        return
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
    limiter = RateLimit()
    image_limiter = RateLimit(rate=12, burst=36)
    style = STYLE

    class Handler(BaseHTTPRequestHandler):
        server_version = "panel"
        sys_version = ""

        def proxied(self):
            # X-Forwarded-* count only when the TCP peer is this machine (the web server); anyone else could forge them.
            try:
                return args.trust_proxy and ipaddress.ip_address(self.client_address[0]).is_loopback
            except ValueError:
                return False

        def client(self):
            if self.proxied() and self.headers.get("X-Forwarded-For"):
                return self.headers["X-Forwarded-For"].split(",")[-1].strip()
            return self.client_address[0]

        def public(self, path):
            if not self.client_ok_public():
                return
            bucket = image_limiter if path.startswith(PHOTO_PATH + "/") else limiter
            if not bucket.allow(self.client()):
                return self.respond(429, {"error": "Too many requests"}, extra=(("Retry-After", "5"),))
            try:
                if path == "/api/public/status":
                    body = cached("public-status", 2, lambda: json.dumps(public_status(args.web_config)).encode())
                elif path == "/api/public/info":
                    body = cached("public-info", 2, lambda: json.dumps(public_info(args.web_config)).encode())
                else:
                    settings = web_settings(args.web_config)
                    if not settings["public_photos"]:
                        return self.respond(404, {"error": "Not found"})
                    if path == PHOTO_PATH:
                        body = public_photos(self.path.partition("?")[2], settings["public_names"])
                        if body is None:
                            return self.respond(400, {"error": "Invalid photo cursor"})
                    else:
                        image = photo_image(path)
                        if image is None:
                            return self.respond(404, {"error": "Not found"})
                        return self.respond(200, image, "image/jpeg", extra=(("Cross-Origin-Resource-Policy", "same-origin"),))
            except Exception:          # noqa: BLE001 - a public endpoint never shows a traceback or a path
                return self.respond(503, {"error": "Status unavailable"})
            self.respond(200, body, public=True)

        def client_ok_public(self):
            return True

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

        def respond(self, status, body, kind="application/json", nonce=None, extra=(), public=False):
            data = body if isinstance(body, bytes) else body.encode() if isinstance(body, str) else json.dumps(body).encode()
            self.send_response(status)
            self.send_header("Content-Type", kind if kind == "image/jpeg" else kind + "; charset=utf-8")
            self.send_header("Content-Length", str(len(data)))
            self.send_header("Cache-Control", "public, max-age=2" if public else "no-store")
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
            back = '<a class="back" href="/">← На главную · Back to the server page</a>' if args.public_api else ""
            page = (LOGIN.replace("__STYLE__", LOGIN_STYLE).replace("__NONCE__", nonce).replace("__ERROR__", esc(error))
                    .replace("__BASE__", base).replace("__BACK__", back))
            self.respond(status, page, "text/html", nonce)

        def route(self):
            """The path inside the panel, or None (already answered). With --base-path everything lives below it."""
            path = self.path.split("?", 1)[0]
            if not base:
                return path
            if path == base or (path == "/" and self.command == "GET"):
                self.send_response(308)
                self.send_header("Location", base + "/")
                self.send_header("Content-Length", "0")
                self.end_headers()
                return None
            if path.startswith(base + "/"):
                return path[len(base):]
            self.respond(404, {"error": "Not found"})
            return None

        def do_HEAD(self):
            self.respond(405, {"error": "Method not allowed"}, extra=(("Allow", "GET, POST"),))

        def do_GET(self):
            raw = self.path.split("?", 1)[0]
            if args.public_api and (raw in ("/api/public/status", "/api/public/info", PHOTO_PATH) or raw.startswith(PHOTO_PATH + "/")):
                return self.public(raw)
            if not self.gate():
                return
            path = self.route()
            if path is None:
                return
            csrf = self.session()
            if path == "/":
                if csrf is None:
                    return self.login_page()
                nonce = secrets.token_urlsafe(16)
                logout = '<button type="button" id="logout">Выйти</button>' if record is not None else ''
                page = (PAGE.replace("__STYLE__", style).replace("__NONCE__", nonce).replace("__CSRF__", csrf).replace("__BASE__", base)
                        .replace("__LOGOUT__", logout).replace("__APP__", NATIVE_APP).replace("__VERSION__", NATIVE_VERSION))
                return self.respond(200, page, "text/html", nonce)
            if path in ("/api/state", "/api/summary"):
                if csrf is None:
                    return self.respond(401, {"error": "Login required"})
                try:
                    return self.respond(200, snapshot() if path == "/api/state" else summary())
                except (OSError, ValueError, KeyError):
                    return self.respond(503, {"error": "Luxon control service is not ready"})
            if path in ("/api/ledger", "/api/ledger.csv"):
                if csrf is None:
                    return self.respond(401, {"error": "Login required"})
                query = parse_qs(self.path.split("?", 1)[1] if "?" in self.path else "")
                if path == "/api/ledger":
                    return self.respond(200, ledger_query(query))
                stamp = time.strftime("%Y%m%d-%H%M")
                return self.respond(200, ledger_csv(query), "text/csv",
                                    extra=(("Content-Disposition", f'attachment; filename="score-history-{stamp}.csv"'),))
            return self.respond(404, {"error": "Not found"})

        def body(self, limit=16384):
            length = int(self.headers.get("Content-Length", "0"))
            if not 0 <= length <= limit:
                raise ValueError("Invalid request length")
            return self.rfile.read(length)

        def do_POST(self):
            if not self.gate() or not self.origin_ok():
                return self.respond(403, {"error": "Same-origin admin request required"})
            path = self.route()
            if path is None:
                return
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
                    cookie = "panel_session=%s; Path=%s/; HttpOnly; SameSite=Strict; Max-Age=43200%s" % (token, base, "; Secure" if args.secure_cookie else "")
                    self.send_response(303)
                    self.send_header("Location", base + "/")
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
                self.send_header("Set-Cookie", "panel_session=; Path=%s/; HttpOnly; SameSite=Strict; Max-Age=0%s" % (base, "; Secure" if args.secure_cookie else ""))
                self.send_header("Content-Length", "0")
                self.end_headers()
                return
            if path != "/api/command":
                return self.respond(404, {"error": "Not found"})
            try:
                req = json.loads(self.body())
                if not isinstance(req, dict) or req.get("action") not in ("create", "open", "close", "delete", "kick", "role", "reset",
                                                                          "password", "password_clear", "new_year_test"):
                    raise ValueError("Unknown command")
                action = req["action"]
                if action == "role" and req.get("role") not in ROLES:
                    raise ValueError("Unknown role")
                if action == "new_year_test":
                    if not isinstance(req.get("on"), bool):
                        raise ValueError("A test run is switched on or off")
                    # It travels as a role for nobody (actor 0): every adapter hands that on unread (Server/src/engine.rs, RoleWord).
                    req = {**{k: req[k] for k in ("room", "app", "version") if k in req},
                           "action": "role", "actor": 0, "role": "new_year_test:on" if req["on"] else "new_year_test:off"}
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
            except NotTaken as exc:
                self.respond(503, {"ok": False, "code": "not_taken", "error": str(exc)})
            except ResultUnknown as exc:
                # 200: a proxy in front must not put its own error page in place of the answer.
                self.respond(200, {"ok": False, "code": "unknown", "error": str(exc)})
            except (ValueError, KeyError, OSError, RuntimeError, subprocess.SubprocessError) as exc:
                self.respond(400, {"ok": False, "error": str(exc)})

        def log_message(self, fmt, *a):
            # Request lines only (paths carry no secrets: passwords travel in POST bodies, never logged).
            print(time.strftime("%Y-%m-%d %H:%M:%S"), self.client(), fmt % a, flush=True)

    server = ThreadingHTTPServer((args.host, args.port), Handler)
    server.daemon_threads = True
    print("panel on http://%s%s/ (%s%s)" % (hostport, base, "password login" if record else "LAN-only, no login",
                                             ", public status API" if args.public_api else ""), flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
