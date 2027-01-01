#!/usr/bin/env python3
"""Tests for the panel's login, path prefix, cookies, CSRF and the public status and photo APIs (stdlib only).

    python3 ServerHost/panel/test_panel.py

The HTTP tests start panel.py on a free loopback port against a fake installation (a temporary REPOMODS_LUXON_ROOT
with control/state.json), the way the web server runs it: --base-path /admin --public-api --trust-proxy --secure-cookie.
"""
import http.client
import importlib.util
import json
import math
import os
import re
import socket
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from unittest.mock import patch
from pathlib import Path

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("panel", HERE / "panel.py")
panel = importlib.util.module_from_spec(spec)
spec.loader.exec_module(panel)

ORIGIN = "https://203.0.113.10"


def fake_state(open_=True, players=("Petya", "Masha"), teams=True, timestamp=None):
    actors = [{"actor": i + 1, "name": n, "server": False} for i, n in enumerate(players)]
    return {"backend": "rust_native", "timestamp": time.time() if timestamp is None else timestamp, "connections": 3,
            "rooms": [{"room": "Closed one", "open": False, "worker_connected": True, "players": [], "capacity": 60},
                      {"room": "Starlight Cabaret", "open": open_, "worker_connected": True, "password": False, "capacity": 60,
                       "players": actors + [{"actor": 99, "name": "server", "server": True}],
                       "native_world": {"capacity": 60, "players": [{"actor": 1, "role": {"kind": "host"}, "wing": 2}],
                                        "quest": {"teams": [{"id": 1, "name": "Owls", "members": [1, 2], "place": "train"}] if teams else [],
                                                  "scores": [{"actor": 1, "name": "Petya", "points": 12}]},
                                        "screen_play": {"title": "secret film", "source": "plex"}}}]}


class Passwords(unittest.TestCase):
    def test_generated_format_and_strength(self):
        seen = set()
        for _ in range(200):
            pw = panel.generate_password()
            self.assertRegex(pw, r"^[0-9a-hjkmnp-tv-z]{5}(-[0-9a-hjkmnp-tv-z]{5}){3}$")
            seen.add(pw)
        self.assertEqual(len(seen), 200)
        self.assertEqual(len(set(panel.PASSWORD_ALPHABET)), 32)
        self.assertGreaterEqual(20 * math.log2(len(panel.PASSWORD_ALPHABET)), 100)
        self.assertFalse(set("ilou") & set(panel.PASSWORD_ALPHABET))

    def test_grouped_record_is_forgiving_but_exact(self):
        pw = panel.generate_password()
        record = panel.password_record(pw, grouped=True)
        self.assertEqual(record["kdf"], "pbkdf2-sha256")
        self.assertEqual(record["iterations"], panel.PANEL_KDF_ROUNDS)
        self.assertEqual(record["normalize"], "grouped")
        self.assertNotIn(pw.replace("-", ""), json.dumps(record))
        self.assertTrue(panel.check_panel_password(record, pw))
        self.assertTrue(panel.check_panel_password(record, " " + pw.upper().replace("-", " ") + " "))
        self.assertTrue(panel.check_panel_password(record, pw.replace("-", "")))
        wrong = ("1" if pw[0] != "1" else "2") + pw[1:]
        self.assertFalse(panel.check_panel_password(record, wrong))
        self.assertFalse(panel.check_panel_password(record, ""))

    def test_crockford_misreadings(self):
        record = panel.password_record("0a1b1-c0000-00000-00000", grouped=True)
        self.assertTrue(panel.check_panel_password(record, "OA1BL-C0000-00000-0000o"))

    def test_typed_record_stays_exact(self):
        record = panel.password_record("Correct Horse 1", grouped=False)
        self.assertNotIn("normalize", record)
        self.assertTrue(panel.check_panel_password(record, "Correct Horse 1"))
        self.assertFalse(panel.check_panel_password(record, "correcthorse1"))

    def test_record_file_mode(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "pw.json"
            panel.write_record(path, panel.password_record("x" * 12))
            self.assertEqual(path.stat().st_mode & 0o777, 0o600)
            self.assertIsNotNone(panel.read_panel_password(path))


class TickHealth(unittest.TestCase):
    def setUp(self):
        panel._ticks.clear()
        self.addCleanup(panel._ticks.clear)

    def test_compact_snapshot_falls_back_without_affecting_full_diagnostics(self):
        with tempfile.TemporaryDirectory() as tmp, patch.object(panel, "CONTROL", Path(tmp)):
            (panel.CONTROL / "state.json").write_text('{"full":true}')
            compact = panel.CONTROL / "summary.json"
            self.assertEqual(panel.snapshot(compact=True), {"full": True})
            compact.write_text('{"small":true}')
            self.assertEqual(panel.snapshot(compact=True), {"small": True})
            self.assertEqual(panel.snapshot(), {"full": True})
            os.utime(compact, (1, 1))
            self.assertEqual(panel.snapshot(compact=True), {"full": True})
            compact.write_text("broken")
            self.assertEqual(panel.snapshot(compact=True), {"full": True})

    def test_legacy_adapter_stops_reporting_old_rate(self):
        with patch.object(panel.time, "time", side_effect=[0, 2.5, 5, 7.5, 10, 20, 30]):
            readings = [panel.tick_rate("hall", tick) for tick in (50, 175, 300, 300, 300, 300, 300)]
        self.assertEqual(readings, [None, 50, 50, 0, 0, 0, 0])

    def test_tick_clock_uses_file_time_and_resets_on_transitions(self):
        with patch.object(panel.time, "time", return_value=20):
            self.assertEqual(panel.tick_health("hall", 1, captured_ms=18500, epoch=5), ("sampling", None, 1500))
            self.assertEqual(panel.tick_health("hall", 51, captured_ms=19500, epoch=5), ("running", 50, 500))
            self.assertEqual(panel.tick_health("hall", 52, captured_ms=19750, epoch=6), ("sampling", None, 250))
            self.assertEqual(panel.tick_health("hall", 52, paused=True, epoch=6), ("paused", None, None))
            self.assertEqual(panel.tick_health("hall", 53, epoch=6), ("sampling", None, 0))
            self.assertEqual(panel.tick_health("hall", 53, connected=False), ("offline", None, None))

    def test_summary_distinguishes_pause_stall_and_stale_snapshot(self):
        state = fake_state()
        state.update(timestamp=19, timestamp_ms=19800)
        for r in state["rooms"]:
            r.update(tick_age_ms=2800, native_world={"tick": 1000, "paused_empty": not r["players"]})
        with patch.object(panel, "snapshot", return_value=state), patch.object(panel, "processes", return_value={}), \
             patch.object(panel, "binaries", return_value={}), patch.object(panel.time, "time", return_value=20):
            paused, stalled = panel.summary()["rooms"]
            self.assertEqual(paused["tick_status"], "paused")
            self.assertIsNone(paused["tick_rate"])
            self.assertEqual((stalled["tick_status"], stalled["tick_rate"], stalled["tick_age_ms"]), ("stalled", 0, 3000))
            state["timestamp_ms"] = 15000
            state["rooms"][1]["tick_age_ms"] = 0
            self.assertEqual(panel.summary()["rooms"][1]["tick_age_ms"], 5000)


class RateLimits(unittest.TestCase):
    def test_bucket(self):
        r = panel.RateLimit(rate=1.0, burst=3)
        self.assertEqual([r.allow("a", 100) for _ in range(4)], [True, True, True, False])
        self.assertTrue(r.allow("b", 100))
        self.assertTrue(r.allow("a", 101.1))
        self.assertFalse(r.allow("a", 101.2))


class CommandOutcome(unittest.TestCase):
    """What a command that gets no answer is called: withdrawn, or not known. Never «failed» and then carried out."""
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.control = Path(self.tmp.name)
        for name in ("inbox", "outbox"):
            (self.control / name).mkdir()
        for target, value in (("CONTROL", self.control), ("TAKE_SECONDS", .3), ("REPLY_SECONDS", .5)):
            patcher = patch.object(panel, target, value)
            patcher.start()
            self.addCleanup(patcher.stop)

    def adapter(self, after=0., reply=None, reply_after=0.):
        """Takes the first command the way native_control.hpp does: renamed to .pending, answered in the outbox."""
        self.taken = []

        def run():
            until = time.monotonic() + 3
            time.sleep(after)
            while time.monotonic() < until:
                for path in (self.control / "inbox").glob("*.json"):
                    path.rename(path.with_suffix(".pending"))
                    self.taken.append(path.name)
                    time.sleep(reply_after)
                    if reply is not None:
                        temp = self.control / "outbox" / (path.name + ".tmp")
                        temp.write_text(json.dumps(reply))
                        temp.rename(self.control / "outbox" / path.name)
                    return
                time.sleep(.01)
        import threading
        thread = threading.Thread(target=run, daemon=True)
        thread.start()
        return thread

    def test_answered(self):
        self.adapter(reply={"ok": True})
        self.assertEqual(panel.rpc({"action": "create"}), {"ok": True})
        self.adapter(reply={"ok": False, "error": "Room already exists"})
        self.assertEqual(panel.rpc({"action": "create"})["error"], "Room already exists")

    def test_not_taken_is_withdrawn_and_never_runs(self):
        with self.assertRaises(panel.NotTaken):
            panel.rpc({"action": "delete"})
        self.assertEqual(list((self.control / "inbox").iterdir()), [])
        # The adapter back a moment later finds nothing to do.
        thread = self.adapter(reply={"ok": True})
        time.sleep(.3)
        self.assertEqual(self.taken, [])
        thread.join(4)

    def test_taken_without_an_answer_is_unknown(self):
        self.adapter()
        with self.assertRaises(panel.ResultUnknown):
            panel.rpc({"action": "reset"})

    def test_a_late_answer_still_counts(self):
        self.adapter(after=.1, reply={"ok": True}, reply_after=.4)
        self.assertEqual(panel.rpc({"action": "kick"}), {"ok": True})

    def test_the_adapters_own_timeouts_are_unknown_too(self):
        for text in ("Native command timed out; refresh state, do not blindly repeat",
                     "Previous command interrupted; refresh state before deciding whether to repeat"):
            self.adapter(reply={"ok": False, "error": text})
            with self.assertRaises(panel.ResultUnknown):
                panel.rpc({"action": "role"})


class Roles(unittest.TestCase):
    def test_every_role_can_be_picked_and_is_named_in_both_languages(self):
        self.assertIn("jury", panel.ROLES)
        self.assertIn("bartender", panel.ROLES)
        picker = re.search(r"\.\.\.\[([^\]]*)\]\.map\(v=>\{const o=h\('option'", panel.PAGE).group(1)
        self.assertEqual(sorted(re.findall(r"'(\w+)'", picker)), sorted(panel.ROLES))
        names = re.findall(r"roles:\{([^}]*)\}", panel.PAGE)
        self.assertEqual(len(names), 2)
        for table in names:
            self.assertEqual(sorted(re.findall(r"(\w+):'", table)), sorted(panel.ROLES))

    def test_the_site_knows_every_role(self):
        web = HERE.parent / "web/assets"
        script = (web / "js/site.js").read_text()
        for name in ("ROLE_KEYS", "rank"):
            table = re.search(r"var " + name + r" = \{([^}]*)\}", script).group(1)
            self.assertEqual(sorted(re.findall(r"(\w+):", table)), sorted(panel.ROLES), name)
        for lang in ("ru", "en"):
            strings = json.loads((web / f"i18n/{lang}.json").read_text())
            self.assertFalse([r for r in panel.ROLES if not strings.get("role." + r)], lang)
        css = (web / "css/site.css").read_text()
        self.assertFalse([r for r in panel.ROLES if r != "guest" and ".badge--" + r not in css])


class PageControls(unittest.TestCase):
    def test_every_command_control_is_gated(self):
        """A control that sends a command is made with cmd() (or carries data-cmd), so busy and stale switch it off."""
        script = panel.PAGE[panel.PAGE.index("<script"):]
        self.assertNotIn("disabled:!live", script)
        self.assertIn('id="create-btn" data-cmd="1" disabled', panel.PAGE)
        room = script[script.index("function renderRoom"):script.index("function renderConn")]
        self.assertEqual(len(re.findall(r"h\('(?:button|select)',", room)), len(re.findall(r"h\('(?:button|select)',cmd\(", room)))


class NewYear(unittest.TestCase):
    """The test run of New Year: what the page is told, and how the command travels (Server/src/new_year.rs, engine.rs RoleWord)."""
    NOW = 1_798_700_000

    def rooms(self, compact, full=None):
        with tempfile.TemporaryDirectory() as tmp:
            control = Path(tmp)
            if full is not None:
                (control / "state.json").write_text(json.dumps(full))
            panel.YEARS.update(seen=None, rooms={})
            with patch.object(panel, "CONTROL", control), patch.object(panel, "snapshot", return_value=compact), patch.object(panel, "processes", return_value={}), \
                 patch.object(panel, "binaries", return_value={}), patch.object(panel, "checkpoint_age", return_value=1), patch.object(panel.time, "time", return_value=self.NOW):
                return [r["new_year"] for r in panel.summary()["rooms"]]

    def state(self, told):
        state = fake_state(timestamp=self.NOW)
        state["rooms"][1]["native_world"]["new_year"] = told
        return state

    def test_the_moment_is_told_by_the_worlds_own_word(self):
        self.assertEqual(self.rooms(self.state([5, 2027, True, 0, False, self.NOW + 22320.04, ""])), [None, {"left": 22320.0, "year": 2027, "on": True, "test": False, "why": ""}])
        self.assertEqual(self.rooms(self.state([5, 2027, True, 0, True, self.NOW - 12, "new_year_test_runs"]))[1], {"left": -12, "year": 2027, "on": True, "test": True, "why": "new_year_test_runs"})

    def test_a_world_without_it_has_no_box(self):
        # A newer world tells one thing more at the end (the year that is shown): nothing here minds.
        self.assertEqual(self.rooms(self.state([5, 2027, True, 0, False, self.NOW + 60, "", 2026]))[1], {"left": 60, "year": 2027, "on": True, "test": False, "why": ""})
        for told in (None, [5, 2027, True, 0], [0, 0, True, 0, False, 0, ""], "x", {}, [1, 2, 3, 4, 5, None, 7]):
            self.assertEqual(self.rooms(self.state(told)), [None, None], told)
        self.assertEqual(self.rooms(fake_state(timestamp=self.NOW)), [None, None], "and no full state either")

    def test_the_quick_summary_leaves_it_to_the_full_state(self):
        self.assertEqual(self.rooms(fake_state(timestamp=self.NOW), full=self.state([5, 2027, True, 0, False, self.NOW + 60, "new_year_near"]))[1]["why"], "new_year_near")

    def test_every_reason_has_words_in_both_languages(self):
        world = (HERE.parents[1] / "Server" / "src" / "new_year.rs").read_text()
        reasons = set(re.findall(r'"(new_year_[a-z_]+)"', world[world.index("fn year_test_refused"):world.index("fn year_test_over")]))
        self.assertEqual(reasons, {"new_year_near", "new_year_off", "new_year_nobody", "new_year_test_runs"})
        for words in re.findall(r"\n err:\{([^}]*)\}", panel.PAGE):
            self.assertEqual(set(re.findall(r"(\w+):'", words)), reasons)
        self.assertEqual(len(re.findall(r"\n err:\{", panel.PAGE)), 2)

    def test_the_two_words_are_the_engines(self):
        engine = (HERE.parents[1] / "Server" / "src" / "engine.rs").read_text()
        for word in ("new_year_test:on", "new_year_test:off"):
            self.assertIn('rename = "%s"' % word, engine)
            self.assertIn('"%s"' % word, (HERE / "panel.py").read_text())
            self.assertNotIn(word, panel.ROLES)


class PublicStatus(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        (root / "control").mkdir()
        panel.CONTROL = root / "control"
        panel._cache.clear()
        self.web = root / "web.json"
        self.web.write_text(json.dumps({"display_name": "Night", "address": "203.0.113.10", "public_names": True,
                                        "site": "javascript:alert(1)", "discord": "https://discord.gg/example"}))

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, state):
        (panel.CONTROL / "state.json").write_text(json.dumps(state))
        panel._cache.clear()

    def test_online_shape_is_the_contract(self):
        self.write(fake_state())
        s = panel.public_status(self.web)
        self.assertEqual(set(s), {"schema", "server", "players", "evening", "generated_at"})
        self.assertEqual(set(s["server"]), {"name", "address", "port", "room", "version", "online", "uptime_s", "capacity",
                                            "password_protected"})
        self.assertEqual(set(s["server"]["version"]), {"mod", "world"})
        sv = {k: v for k, v in s["server"].items() if k not in ("version", "uptime_s")}
        self.assertEqual(sv, {"name": "Night", "address": "203.0.113.10", "port": 27000, "room": "Starlight Cabaret",
                              "online": True, "capacity": 60, "password_protected": False})
        owls = {"name": "Owls", "color": "#e3b55b"}
        self.assertEqual(s["players"], {"count": 2, "names_public": True, "list": [
            {"name": "Petya", "role": "host", "team": owls, "where": "train", "score": 12},
            {"name": "Masha", "role": "guest", "team": owls, "where": "train", "score": 0}]})
        # The host's titles: only of those in the room, as text, never more than the contract's two keys.
        state = fake_state()
        actors = [p["actor"] for p in state["rooms"][1]["players"] if not p.get("server")]
        world = state["rooms"][1]["native_world"]
        world.setdefault("stage_roles", {})["titles"] = [
            [actors[0], "Petya", "<b>King\u202e \"&", 3], [actors[1], "Masha", "x" * 40, 99], [0, "Gone", "Away", 1], "junk", [7], [actors[1], "Masha", 5, 0]]
        self.write(state)
        people = panel.public_status(self.web)["players"]["list"]
        self.assertEqual([p.get("title") for p in people], [{"text": 'bKing "&', "color": "#f2adbf"}, {"text": "x" * 24, "color": "#ffd675"}])
        self.assertNotIn("Away", json.dumps(panel.public_status(self.web)))
        self.assertEqual([p["title"]["text"] for p in panel.summary()["rooms"][1]["players"] if not p["server"]], ['bKing "&', "x" * 24])
        settings = json.loads(self.web.read_text())
        self.web.write_text(json.dumps({**settings, "public_names": False}))
        panel._cache.clear()
        self.assertNotIn("King", json.dumps(panel.public_status(self.web)))
        self.web.write_text(json.dumps(settings))
        world["stage_roles"]["titles"] = {"not": "a list"}
        self.write(state)
        self.assertNotIn("title", panel.public_status(self.web)["players"]["list"][0])
        self.assertEqual(s["evening"]["running"], True)
        self.assertRegex(s["evening"]["started_at"], r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")
        self.assertEqual(s["evening"]["teams"], [{"name": "Owls", "color": "#e3b55b", "score": 12}])
        self.assertEqual(s["evening"]["screen"], {"source": "plex", "title": "secret film"})
        self.assertRegex(s["generated_at"], r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")
        text = json.dumps(s)
        for leak in ("actor", "Closed one", "members", "/tmp", "/opt", "server\"}"):
            self.assertNotIn(leak, text, leak)

    def test_a_juror_is_shown_as_one(self):
        state = fake_state()
        state["rooms"][1]["native_world"]["players"][0]["role"]["kind"] = "jury"
        self.write(state)
        self.assertEqual(panel.public_status(self.web)["players"]["list"][0]["role"], "jury")

    def test_where(self):
        state = fake_state()
        state["rooms"][1]["native_world"]["quest"]["teams"][0]["place"] = None
        self.write(state)
        where = [p["where"] for p in panel.public_status(self.web)["players"]["list"]]
        self.assertEqual(where, ["room", "hall"])

    def test_names_hidden(self):
        self.write(fake_state())
        self.web.write_text(json.dumps({"public_names": False}))
        panel._cache.clear()
        s = panel.public_status(self.web)
        self.assertEqual(s["players"], {"count": 2, "names_public": False})
        self.assertNotIn("Petya", json.dumps(s))
        self.assertNotIn("Masha", json.dumps(s))

    def test_offline_when_stale_or_missing(self):
        s = panel.public_status(self.web)
        self.assertFalse(s["server"]["online"])
        self.assertIsNone(s["evening"])
        self.assertEqual(s["players"]["count"], 0)
        self.write(fake_state(timestamp=time.time() - 60))
        self.assertFalse(panel.public_status(self.web)["server"]["online"])
        (panel.CONTROL / "state.json").write_text("{broken")
        panel._cache.clear()
        self.assertFalse(panel.public_status(self.web)["server"]["online"])

    def test_no_evening_and_closed_rooms(self):
        self.write(fake_state(open_=False, teams=False, players=()))
        s = panel.public_status(self.web)
        self.assertEqual(s["evening"]["running"], False)
        self.assertIsNone(s["evening"]["started_at"])
        self.assertEqual(s["players"], {"count": 0, "names_public": True, "list": []})

    def test_names_are_cleaned(self):
        self.write(fake_state(players=("A\x00\x1b[31mB" + "x" * 80,)))
        name = panel.public_status(self.web)["players"]["list"][0]["name"]
        self.assertNotIn("\x00", name)
        self.assertNotIn("\x1b", name)
        self.assertLessEqual(len(name), 32)

    def test_info_sanitises_links(self):
        info = panel.public_info(self.web)
        self.assertEqual(info["site"], "")
        self.assertEqual(info["discord"], "https://discord.gg/example")
        self.assertEqual(info["display_name"], "Night")
        self.assertEqual(set(info), {"schema", "display_name", "description_ru", "description_en", "public_names", "discord", "site"})

    def test_bad_privacy_settings_fail_closed(self):
        for text in ('{"public_photos":"false","public_names":1}', '{broken', '[]'):
            self.web.write_text(text)
            panel._cache.clear()
            settings = panel.web_settings(self.web)
            self.assertFalse(settings["public_names"])
            self.assertFalse(settings["public_photos"])


def free_port():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def fake_ledger():
    """The world's side file (Server/src/score_ledger.rs): one room, a room solve, the host's hand, karaoke, a name that
    would be a spreadsheet formula."""
    e = lambda seq, name, team, delta, total, kind, detail="", by="": {"seq": seq, "at": 1766140000 + seq, "tick": seq * 50, "solved": 1,
                                                                    "actor": seq, "name": name, "team": team, "delta": delta, "total": total,
                                                                    "kind": kind, "detail": detail, "by": by}
    return {"schema": 1, "rooms": {"Starlight Cabaret": {"seq": 5, "entries": [
        e(1, "Petya", 1, 40, 40, "quest", "Зеркала", "Owls"), e(2, "Masha", 1, 40, 40, "quest", "Зеркала", "Owls"),
        e(3, "Petya", 1, 5, 45, "host", "+5", "Anna"), e(4, "=cmd()", 0, 12, 12, "karaoke", "Jingle", "3"),
        e(5, "Masha", 1, -40, 0, "reset", "scores", "Anna")]}}}


class Ledger(unittest.TestCase):
    """The history as the panel reads it from the side file: filters, newest first, CSV safe for spreadsheets."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        world = Path(self.tmp.name)
        (world / "worlds.json").write_text("{}")
        (world / "worlds.ledger.json").write_text(json.dumps(fake_ledger()))
        self.old = os.environ.get("REPOMODS_WORLD_DIR")
        os.environ["REPOMODS_WORLD_DIR"] = str(world)
        self.world = world

    def tearDown(self):
        if self.old is None:
            os.environ.pop("REPOMODS_WORLD_DIR", None)
        else:
            os.environ["REPOMODS_WORLD_DIR"] = self.old
        self.tmp.cleanup()

    def test_newest_first_and_filters(self):
        q = panel.ledger_query({})
        self.assertTrue(q["available"])
        self.assertEqual(q["room"], "Starlight Cabaret")
        self.assertEqual([e["seq"] for e in q["entries"]], [5, 4, 3, 2, 1])
        self.assertEqual([e["seq"] for e in panel.ledger_query({"name": ["petya"]})["entries"]], [3, 1])
        self.assertEqual([e["seq"] for e in panel.ledger_query({"kind": ["host"]})["entries"]], [3])
        self.assertEqual([e["seq"] for e in panel.ledger_query({"team": ["1"], "limit": ["2"]})["entries"]], [5, 3])
        self.assertEqual(panel.ledger_query({"team": ["1"], "limit": ["2"]})["total"], 4)
        self.assertEqual(panel.ledger_query({"team": ["x; drop"]})["total"], 5, "a bad number is no filter")
        self.assertEqual(panel.ledger_query({"room": ["nope"]})["entries"], [])

    def test_csv_is_safe_and_complete(self):
        text = panel.ledger_csv({})
        self.assertTrue(text.startswith("\ufeffseq,time_utc,"))
        lines = text.strip().split("\r\n")
        self.assertEqual(len(lines), 6)
        self.assertIn("'=cmd()", lines[2], "a formula-looking name is quoted")
        self.assertIn(",Petya,3,1,5,45,host,'+5,Anna", lines[3])

    def test_no_side_file_or_broken_one(self):
        (self.world / "worlds.ledger.json").write_text("{broken")
        self.assertEqual(panel.ledger_query({})["entries"], [])
        self.assertFalse(panel.ledger_query({})["available"])
        (self.world / "worlds.ledger.json").unlink()
        self.assertFalse(panel.ledger_query({})["available"])


# The world verifies the compressed scan. Here we exercise the panel's size and signature checks.
JPEG = b"\xff\xd8\xff\xe0\x00\x10JFIF\x00" + b"\x01\x01\x00\x00\x01\x00\x01\x00\x00\xff\xd9"
CAPTION = {"names": ["Снег", 'Guest "A"'], "taken_at": 1700000000}
POSITIONED_CAPTION = {**CAPTION, "heads": [[372, 222], [1107, 185]]}
PHOTO = "portrait-1700000000123456789-2048"


def write_pair(folder, ident=PHOTO, caption=CAPTION, image=JPEG):
    (folder / (ident + ".jpg")).write_bytes(image)
    (folder / (ident + ".json")).write_text(json.dumps(caption))


class Photos(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.folder = Path(self.tmp.name) / "photos"
        self.folder.mkdir()
        self.old = os.environ.get("REPOMODS_WORLD_DIR")
        os.environ["REPOMODS_WORLD_DIR"] = self.tmp.name
        panel._cache.clear()

    def tearDown(self):
        if self.old is None:
            os.environ.pop("REPOMODS_WORLD_DIR", None)
        else:
            os.environ["REPOMODS_WORLD_DIR"] = self.old
        panel._cache.clear()

    def test_rejects_invalid_pairs_and_links(self):
        for i, caption in enumerate([None, {}, {**CAPTION, "actor": 7}, {**CAPTION, "taken_at": True},
                                     {**CAPTION, "taken_at": -1}, {**CAPTION, "names": []},
                                     {**CAPTION, "names": [1]}, {**CAPTION, "names": ["x" * 65]},
                                     {**CAPTION, "names": ["\u202etest"]}, {**CAPTION, "names": ["<script>"]}]):
            write_pair(self.folder, f"portrait-123-{i+1}", caption)
        for i, image in enumerate([b"not a jpeg", JPEG[:-1], JPEG[:-2] + bytes(512 * 1024) + JPEG[-2:]]):
            write_pair(self.folder, f"portrait-124-{i+1}", image=image)
        for ident in ("other-1-1", "portrait-125-0", "portrait-125-2049", "portrait-125-01"):
            write_pair(self.folder, ident)
        for i, extension in enumerate((".json", ".jpg")):
            ident = f"portrait-126-{i+1}"
            write_pair(self.folder, ident)
            member = self.folder / (ident + extension)
            target = member.rename(self.folder.parent / ("outside" + extension))
            member.symlink_to(target)
            self.assertIsNone(panel.photo_image("/api/public/photos/" + ident + ".jpg"))
        self.assertEqual(panel.photo_index(), [])
        write_pair(self.folder)
        self.assertEqual(panel.photo_index(), [{"id": PHOTO, **CAPTION}])
        outside = self.folder.rename(self.folder.parent / "outside")
        self.folder.symlink_to(outside)
        self.assertEqual(panel.photo_index(), [])
        self.assertIsNone(panel.photo_image("/api/public/photos/" + PHOTO + ".jpg"))

    def test_file_size_limits_and_regular_files_only(self):
        path = "/api/public/photos/" + PHOTO + ".jpg"
        self.assertEqual(panel.photo_index(), [])
        image = JPEG[:-2] + bytes(512 * 1024 - len(JPEG)) + JPEG[-2:]
        write_pair(self.folder, image=image)
        self.assertEqual(panel.photo_image(path), image)
        member = self.folder / (PHOTO + ".json")
        member.write_text(json.dumps(CAPTION) + " " * 65536)
        self.assertIsNone(panel.photo_image(path))
        member.unlink()
        os.mkfifo(member)
        self.assertIsNone(panel.photo_image(path))
        member.unlink()
        member.mkdir()
        self.assertIsNone(panel.photo_image(path))

    def test_head_positions_match_names_and_stay_in_image(self):
        path = "/api/public/photos/" + PHOTO + ".jpg"
        invalid = [None, {}, [], [[0, 0]], [[0, 0], [1, 1], [2, 2]]]
        for point in (None, "xy", [0], [0, 1, 2], [1.0, 0], [0, "1"], [True, 0], [1, False],
                      [-1, 0], [0, -1], [1600, 0], [0, 1200]):
            invalid.append([[0, 0], point])
        for heads in invalid:
            with self.subTest(heads=heads):
                write_pair(self.folder, caption={**CAPTION, "heads": heads})
                self.assertEqual(panel.photo_index(), [])
                self.assertIsNone(panel.photo_image(path))
        corners = {**CAPTION, "heads": [[0, 0], [1599, 1199]]}
        write_pair(self.folder, caption=corners)
        self.assertEqual(panel.public_photos("", True)["photos"], [{"id": PHOTO, **corners}])
        self.assertEqual(panel.photo_image(path), JPEG)
        self.assertEqual(panel.public_photos("", False)["photos"],
                         [{"id": PHOTO, "names": [], "taken_at": CAPTION["taken_at"]}])
        self.assertEqual(panel.public_photos("", True)["photos"], [{"id": PHOTO, **corners}])

    def test_pagination_by_exposure_time_and_name_mask_on_cached_page(self):
        for n in range(1, 14):
            write_pair(self.folder, f"portrait-{n}-1", {**CAPTION, "taken_at": 1700000000 - n})
        first = panel.public_photos("", False)
        self.assertEqual(first["next"], "portrait-12-1")
        self.assertEqual([p["names"] for p in first["photos"]], [[]] * 12)
        second = panel.public_photos("before=" + first["next"], True)
        self.assertEqual(second["photos"], [{"id": "portrait-13-1", **CAPTION, "taken_at": 1699999987}])
        self.assertIsNone(second["next"])
        self.assertEqual(panel.public_photos("", True)["photos"][0]["names"], CAPTION["names"])


class PanelServer(unittest.TestCase):
    """The panel as the web server runs it, spoken to like Caddy does (Host, X-Forwarded-For, https Origin)."""
    privacy = {}

    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        root = Path(cls.tmp.name)
        (root / "control" / "inbox").mkdir(parents=True)
        (root / "control" / "outbox").mkdir()
        (root / "control" / "state.json").write_text(json.dumps(fake_state()))
        (root / "web.json").write_text(json.dumps({"display_name": "Night", "address": "203.0.113.10", **cls.privacy}))
        (root / "world").mkdir()
        cls.photos = root / "world" / "photos"
        cls.photos.mkdir()
        write_pair(cls.photos, caption=POSITIONED_CAPTION)
        (root / "world" / "worlds.json").write_text("{}")
        (root / "world" / "worlds.ledger.json").write_text(json.dumps(fake_ledger()))
        env = dict(os.environ, REPOMODS_LUXON_ROOT=str(root))
        env.pop("REPOMODS_WORLD_DIR", None)
        pwfile = root / "panel-password.json"
        cls.password = subprocess.run([sys.executable, str(HERE / "panel.py"), "generate-password", "--password-file", str(pwfile)],
                                      env=env, capture_output=True, text=True, check=True).stdout.strip()
        cls.port = free_port()
        cls.proc = subprocess.Popen([sys.executable, str(HERE / "panel.py"), "--port", str(cls.port), "--password-file", str(pwfile),
                                     "--base-path", "/admin", "--public-api", "--trust-proxy", "--secure-cookie",
                                     "--web-config", str(root / "web.json"), "--public-origin", ORIGIN],
                                    env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        for _ in range(100):
            try:
                socket.create_connection(("127.0.0.1", cls.port), timeout=.2).close()
                break
            except OSError:
                time.sleep(.05)

    @classmethod
    def tearDownClass(cls):
        cls.proc.terminate()
        cls.proc.wait()
        cls.tmp.cleanup()

    def req(self, method, path, body=None, headers=None, client="198.51.100.7", host="203.0.113.10"):
        h = {"Host": host, "X-Forwarded-For": client}
        h.update(headers or {})
        if isinstance(body, str):
            body = body.encode()
            h.setdefault("Content-Type", "application/x-www-form-urlencoded")
        conn = http.client.HTTPConnection("127.0.0.1", self.port, timeout=10)
        conn.request(method, path, body=body, headers=h)
        r = conn.getresponse()
        data = r.read()
        conn.close()
        return r, data

    def login(self, password, client):
        return self.req("POST", "/admin/login", "password=" + password, {"Origin": ORIGIN}, client=client)


class DisabledPhotos(PanelServer):
    privacy = {"public_photos": False}

    def test_photos_disabled(self):
        for suffix in ("", "/" + PHOTO + ".jpg"):
            self.assertEqual(self.req("GET", "/api/public/photos" + suffix)[0].status, 404)


class AnonymousPhotos(PanelServer):
    privacy = {"public_names": False}

    def test_names_and_head_positions_hidden(self):
        r, data = self.req("GET", "/api/public/photos")
        self.assertEqual(r.status, 200)
        self.assertEqual(json.loads(data), {"schema": 1, "names_public": False, "next": None,
                                            "photos": [{"id": PHOTO, "taken_at": CAPTION["taken_at"], "names": []}]})
        self.assertEqual(self.req("GET", "/api/public/photos/" + PHOTO + ".jpg")[1], JPEG)


class Http(PanelServer):
    def test_prefix_and_login_page(self):
        r, _ = self.req("GET", "/admin")
        self.assertEqual((r.status, r.getheader("Location")), (308, "/admin/"))
        r, body = self.req("GET", "/admin/")
        self.assertEqual(r.status, 200)
        self.assertIn(b'action="/admin/login"', body)
        self.assertIn(b"Starlight Cabaret", body)
        self.assertIn("frame-ancestors 'none'", r.getheader("Content-Security-Policy"))
        r, _ = self.req("GET", "/admin/api/summary")
        self.assertEqual(r.status, 401)
        r, _ = self.req("GET", "/elsewhere")
        self.assertEqual(r.status, 404)

    def test_host_check(self):
        r, _ = self.req("GET", "/admin/", host="evil.example")
        self.assertEqual(r.status, 403)
        r, _ = self.req("POST", "/admin/login", "password=x", {"Origin": "https://evil.example"})
        self.assertEqual(r.status, 403)

    def test_wrong_then_lockout_per_client(self):
        for i in range(5):
            r, body = self.login("wrong-password", "198.51.100.20")
            self.assertEqual(r.status, 401, i)
        r, body = self.login(self.password, "198.51.100.20")
        self.assertEqual(r.status, 429, "the right password does not help while locked")
        r, _ = self.login(self.password, "198.51.100.21")
        self.assertEqual(r.status, 303, "another address is not locked")

    def test_login_cookie_csrf_logout(self):
        r, _ = self.login(self.password.upper().replace("-", " "), "198.51.100.30")
        self.assertEqual(r.status, 303)
        self.assertEqual(r.getheader("Location"), "/admin/")
        cookie = r.getheader("Set-Cookie")
        for attr in ("Path=/admin/", "HttpOnly", "SameSite=Strict", "Secure", "Max-Age=43200"):
            self.assertIn(attr, cookie)
        jar = {"Cookie": cookie.split(";", 1)[0]}
        r, page = self.req("GET", "/admin/", headers=jar, client="198.51.100.30")
        self.assertEqual(r.status, 200)
        self.assertIn(b"const BASE='/admin'", page)
        csrf = re.search(rb"const CSRF='([^']+)'", page).group(1).decode()
        r, data = self.req("GET", "/admin/api/summary", headers=jar)
        self.assertEqual(r.status, 200)
        self.assertTrue(json.loads(data)["ok"])
        cmd = json.dumps({"action": "open", "room": "x"})
        r, _ = self.req("POST", "/admin/api/command", cmd, dict(jar, Origin=ORIGIN, **{"Content-Type": "application/json"}))
        self.assertEqual(r.status, 403, "no CSRF token")
        r, _ = self.req("POST", "/admin/api/command", cmd, dict(jar, Origin=ORIGIN, **{"X-Admin-Token": "nope", "Content-Type": "application/json"}))
        self.assertEqual(r.status, 403, "wrong CSRF token")
        r, _ = self.req("POST", "/admin/api/command", cmd, dict(jar, Origin="https://evil.example", **{"X-Admin-Token": csrf}))
        self.assertEqual(r.status, 403, "cross-origin")
        r, _ = self.req("POST", "/admin/api/command", json.dumps({"action": "rm -rf"}), dict(jar, Origin=ORIGIN, **{"X-Admin-Token": csrf}))
        self.assertEqual(r.status, 400, "token accepted, unknown command refused")
        # The test run of New Year goes out as a role for nobody; nobody can send such a role himself.
        inbox, outbox = Path(self.tmp.name) / "control" / "inbox", Path(self.tmp.name) / "control" / "outbox"
        sent = []

        def adapter(answer):
            for _ in range(200):
                for f in inbox.glob("*.json"):
                    sent.append(json.loads(f.read_text()))
                    f.unlink()
                    (outbox / f.name).write_text(json.dumps(answer))
                    return
                time.sleep(.02)

        def command(body, answer=None):
            t = threading.Thread(target=adapter, args=(answer,)) if answer else None
            if t:
                t.start()
            r, data = self.req("POST", "/admin/api/command", json.dumps(body), dict(jar, Origin=ORIGIN, **{"X-Admin-Token": csrf}))
            if t:
                t.join()
            return r.status, json.loads(data)
        who = {"room": "x", "app": "a", "version": "v"}
        self.assertEqual(command({"action": "new_year_test", "on": True, "actor": 7, **who}, {"ok": True}), (200, {"ok": True, "error": ""}))
        self.assertEqual(command({"action": "new_year_test", "on": False, **who}, {"ok": False, "error": "new_year_near"}), (409, {"ok": False, "error": "new_year_near"}))
        self.assertEqual(sent, [{"action": "role", "actor": 0, "role": "new_year_test:on", **who}, {"action": "role", "actor": 0, "role": "new_year_test:off", **who}])
        for bad in ({"action": "new_year_test"}, {"action": "new_year_test", "on": 1}, {"action": "new_year_test", "on": "true"}, {"action": "role", "actor": 0, "role": "new_year_test:on"}):
            self.assertEqual(command({**bad, **who})[0], 400, bad)
        self.assertEqual((len(sent), list(inbox.iterdir())), (2, []))
        r, _ = self.req("POST", "/admin/logout", "", dict(jar, Origin=ORIGIN, **{"X-Admin-Token": csrf}))
        self.assertEqual(r.status, 204)
        self.assertIn("Max-Age=0", r.getheader("Set-Cookie"))
        r, _ = self.req("GET", "/admin/api/summary", headers=jar)
        self.assertEqual(r.status, 401, "session closed")

    def test_ledger_needs_login_then_json_and_csv(self):
        r, _ = self.req("GET", "/admin/api/ledger")
        self.assertEqual(r.status, 401)
        r, _ = self.req("GET", "/admin/api/ledger.csv")
        self.assertEqual(r.status, 401)
        r, _ = self.login(self.password, "198.51.100.31")
        jar = {"Cookie": r.getheader("Set-Cookie").split(";", 1)[0]}
        r, data = self.req("GET", "/admin/api/ledger?name=Masha", headers=jar)
        self.assertEqual(r.status, 200)
        self.assertEqual([e["seq"] for e in json.loads(data)["entries"]], [5, 2])
        r, data = self.req("GET", "/admin/api/ledger.csv?kind=quest", headers=jar)
        self.assertEqual(r.status, 200)
        self.assertTrue(r.getheader("Content-Type").startswith("text/csv"))
        self.assertIn("attachment;", r.getheader("Content-Disposition"))
        self.assertEqual(len(data.decode("utf-8-sig").strip().split("\r\n")), 3)
        r, page = self.req("GET", "/admin/", headers=jar)
        self.assertIn(b'id="ledger-box"', page)
        # The page's script must parse (a stray bracket once left the whole page without its script).
        import shutil
        node = shutil.which("node")
        if node:
            script = re.findall(rb"<script[^>]*>(.*?)</script>", page, re.S)[-1]
            with tempfile.NamedTemporaryFile("wb", suffix=".js", delete=False) as f:
                f.write(script)
            try:
                check = subprocess.run([node, "--check", f.name], capture_output=True, text=True)
                self.assertEqual(check.returncode, 0, check.stderr[-400:])
            finally:
                os.unlink(f.name)

    def test_public_status(self):
        r, data = self.req("GET", "/api/public/status", client="198.51.100.40", host="anything.example")
        self.assertEqual(r.status, 200)
        self.assertEqual(r.getheader("Cache-Control"), "public, max-age=2")
        self.assertEqual(r.getheader("Content-Type"), "application/json; charset=utf-8")
        s = json.loads(data)
        self.assertEqual(s["server"]["online"], True)
        self.assertEqual(s["players"]["count"], 2)
        r, data = self.req("GET", "/api/public/info", client="198.51.100.40")
        self.assertEqual(json.loads(data)["display_name"], "Night")
        r, _ = self.req("GET", "/api/public/nope", client="198.51.100.40")
        self.assertEqual(r.status, 404)

    def test_public_rate_limit(self):
        codes = [self.req("GET", "/api/public/status", client="198.51.100.50")[0].status for _ in range(25)]
        self.assertEqual(codes[0], 200)
        self.assertIn(429, codes)
        self.assertEqual(self.req("GET", "/api/public/status", client="198.51.100.51")[0].status, 200)

    def test_public_photos(self):
        def get(suffix):
            return self.req("GET", "/api/public/photos" + suffix, client="198.51.100.52")
        self.assertEqual(self.req("POST", "/api/public/photos", "{}", {"Origin": ORIGIN})[0].status, 404)
        r, data = get("")
        self.assertEqual(r.status, 200)
        self.assertEqual(json.loads(data), {"schema": 1, "names_public": True, "next": None,
                                            "photos": [{"id": PHOTO, **POSITIONED_CAPTION}]})
        for query in ("?before=../", "?before=", "?before=portrait-3-2", "?before=" + PHOTO + "&before=" + PHOTO):
            self.assertEqual(get(query)[0].status, 400)
        for suffix in ("/../worlds.json", "/%2e%2e%2fworlds.json", "/" + PHOTO + ".json", "/x/" + PHOTO + ".jpg"):
            self.assertEqual(get(suffix)[0].status, 404)
        image = "/" + PHOTO + ".jpg"
        r, data = get(image)
        self.assertEqual((r.status, data), (200, JPEG))
        self.assertEqual(r.getheader("Content-Type"), "image/jpeg")
        self.assertEqual(r.getheader("X-Content-Type-Options"), "nosniff")
        self.assertEqual(r.getheader("Cross-Origin-Resource-Policy"), "same-origin")
        self.assertEqual(r.getheader("Cache-Control"), "no-store")
        # Image requests have a separate budget and recheck publication even with a cached index.
        for _ in range(20):
            self.assertEqual(get(image)[0].status, 200)
        self.assertEqual(get("")[0].status, 200)
        caption = self.photos / (PHOTO + ".json")
        caption.unlink()
        self.assertEqual(get(image)[0].status, 404)
        caption.write_text("{invalid")
        self.assertEqual(get(image)[0].status, 404)
        caption.unlink()
        caption.symlink_to(self.photos.parent / "worlds.json")
        self.assertEqual(get(image)[0].status, 404)
        caption.unlink()
        write_pair(self.photos, caption=POSITIONED_CAPTION)


class LanModeUnchanged(unittest.TestCase):
    """No password, no prefix, no public API: the panel behaves as before (loopback, SSH tunnel)."""

    def test_root_page_and_no_public_api(self):
        with tempfile.TemporaryDirectory() as tmp:
            (Path(tmp) / "control").mkdir()
            (Path(tmp) / "control" / "state.json").write_text(json.dumps(fake_state()))
            port = free_port()
            proc = subprocess.Popen([sys.executable, str(HERE / "panel.py"), "--port", str(port), "--password-file", str(Path(tmp) / "none.json")],
                                    env=dict(os.environ, REPOMODS_LUXON_ROOT=tmp), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            try:
                for _ in range(100):
                    try:
                        socket.create_connection(("127.0.0.1", port), timeout=.2).close()
                        break
                    except OSError:
                        time.sleep(.05)
                def get(path, host="127.0.0.1:%d" % port):
                    c = http.client.HTTPConnection("127.0.0.1", port, timeout=5)
                    c.request("GET", path, headers={"Host": host})
                    r = c.getresponse()
                    return r.status, r.read()
                status, page = get("/")
                self.assertEqual(status, 200)
                self.assertIn(b"const BASE='';", page)
                self.assertEqual(get("/api/summary")[0], 200)
                self.assertEqual(get("/api/public/status")[0], 404)
                self.assertEqual(get("/api/public/photos")[0], 404)
                self.assertEqual(get("/api/public/photos/" + PHOTO + ".jpg")[0], 404)
                self.assertEqual(get("/", host="rebind.example")[0], 403)
            finally:
                proc.terminate()
                proc.wait()


if __name__ == "__main__":
    unittest.main(verbosity=1)
