"""Run with python3 -B test_bind_wardrobe.py. All files are temporary."""

import contextlib
import copy
import fcntl
import io
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import bind_wardrobe as bind


# Fixed vectors computed independently for two 256-byte public-key samples.
ROOM = "雪ée"
A = "40aff2e9d2d8922e47afd4648e6967497158785fbd1da870e7110266bf944880"
B = "9bc038d0a0fb391f3b33618dcf08b6553560ef0ae0f7ad557871598f27b7194b"
OLD_A, NEW_A = 14218901263599451548, 14909332566194407068
OLD_B, NEW_B = 13536808931184375234, 6973718517819079378
MAX = 18446744073709551615


def room(a, b):
    return {
        "finery": {"who": a, "at": MAX, "taken": True, "on": True},
        "fineries": [None, {"who": b, "at": OLD_A, "taken": False}, {"who": MAX, "at": 0}, None],
        "gears": [MAX, a],
        "tree": [{"who": a, "colour": 255, "spot": 239}, {"who": MAX, "colour": 0, "spot": 0}],
        "glass": [{"who": b, "colour": 10, "spot": 95}],
        "flowers": [{"who": b, "colour": 2, "spot": 119}],
        "film": 15, "valves": [20, 40], "night": {"called": None, "step": 0},
        "figure": {"hour": OLD_B, "links": [[0, 1, 33]]},
    }


class Wardrobe(unittest.TestCase):
    def setUp(self):
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.state = Path(root.name) / "world"
        self.state.mkdir(mode=0o700)
        self.lock = self.state / "owner.lock"
        self.lock.touch(mode=0o600)
        self.main = self.state / "worlds.json"
        self.save = self.state / bind.ESTATE
        self.mapping = Path(root.name) / "confirmed.json"
        self.confirm({"  Mira\u00a0": A.upper(), "Гость": B})
        self.main.write_text(json.dumps({"schema": 1, "map_sha256": "a" * 64, "rooms": [
            {"room": name, "open": True, "stamp": 0, "tick": 50} for name in (ROOM, "Hall")
        ]}))
        self.doc = {"schema": 1, "rooms": {ROOM: room(OLD_A, OLD_B), "Hall": room(OLD_A, OLD_B)}}
        self.save.write_text(json.dumps(self.doc, indent=2))
        self.main.chmod(0o600)
        self.save.chmod(0o600)

    def confirm(self, value):
        self.mapping.write_text(value if isinstance(value, str) else json.dumps(value))
        self.mapping.chmod(0o600)

    def cli(self, *args):
        return subprocess.run([sys.executable, "-B", bind.__file__, self.state, ROOM, self.mapping, *args],
                              text=True, capture_output=True)

    def refuse(self, room_name=ROOM):
        original = self.save.read_bytes()
        entries = set(self.state.iterdir())
        with self.assertRaises((ValueError, OSError)):
            bind.migrate(self.state, room_name, self.mapping, apply=True)
        self.assertEqual(original, self.save.read_bytes())
        self.assertEqual(entries, set(self.state.iterdir()))

    def test_default_dry_run_apply_backup_and_rebind_guard(self):
        before = {p: p.read_bytes() for p in self.state.iterdir()}
        dry = self.cli()
        self.assertEqual(dry.returncode, 0, dry.stderr)
        self.assertIn("Dry run", dry.stdout)
        self.assertIn("Brass, gear, tree", dry.stdout)
        self.assertIn("Water, glass, flowers", dry.stdout)
        self.assertEqual(before, {p: p.read_bytes() for p in self.state.iterdir()})
        applied = self.cli("--apply")
        self.assertEqual(applied.returncode, 0, applied.stderr)
        backup, = self.state.glob("worlds.estate.json.*.bak")
        self.assertEqual(backup.read_bytes(), before[self.save])
        self.assertEqual(self.main.read_bytes(), before[self.main])
        self.assertEqual(self.lock.read_bytes(), before[self.lock])
        for p in (backup, self.save):
            self.assertEqual(stat.S_IMODE(p.stat().st_mode), 0o600)
        expected = copy.deepcopy(self.doc)
        expected["rooms"][ROOM] = room(NEW_A, NEW_B)
        self.assertEqual(json.loads(self.save.read_bytes()), expected)
        self.assertEqual(set(self.state.iterdir()), set(before) | {backup})
        self.refuse()
        self.confirm({"Mira": "a" * 64})
        self.refuse()

    def test_partial_batch_only_changes_confirmed_owners(self):
        self.confirm({"Mira": A})
        result = self.cli("--apply")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(json.loads(self.save.read_bytes())["rooms"][ROOM], room(NEW_A, OLD_B))
        self.confirm({"Гость": B})
        result = self.cli("--apply")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(json.loads(self.save.read_bytes())["rooms"][ROOM], room(NEW_A, NEW_B))
        self.assertEqual(len(list(self.state.glob("*.bak"))), 2)

    def test_personal_keepsake_only_and_multiple_legacy_suits(self):
        self.doc["rooms"][ROOM]["fineries"] = [None, None, None, None, {"who": OLD_A, "at": 36}]
        self.save.write_text(json.dumps(self.doc))
        result = self.cli("--apply")
        self.assertEqual(result.returncode, 0, result.stderr)
        saved = json.loads(self.save.read_bytes())["rooms"][ROOM]
        self.assertEqual(saved["finery"]["who"], NEW_A)
        self.assertEqual(saved["fineries"][4], {"who": NEW_A, "at": 36})
        self.assertEqual(saved["flowers"][0]["who"], NEW_B)

    def test_sentinel_survives_binding_on_the_seventh_stand(self):
        self.doc["rooms"][ROOM]["fineries"].extend([None, {"who": OLD_B, "at": 42, "taken": True, "on": True}])
        self.save.write_text(json.dumps(self.doc))
        result = self.cli("--apply")
        self.assertEqual(result.returncode, 0, result.stderr)
        saved = json.loads(self.save.read_bytes())["rooms"][ROOM]
        self.assertEqual(saved["fineries"][4:], [None, {"who": NEW_B, "at": 42, "taken": True, "on": True}])

    def test_reject_bad_batches_as_a_whole(self):
        for bad in ({}, [], {"Mira": A, "Гос": B}, {"Mira": A, "Mira ": B}, {"Mira": A, "Гость": A.upper()},
                    {"Mira": 123}, {"Mira": "x" * 64}, {"Mira": B[:-1]}, {"Mira": B + "\n"},
                    {" ": A}, {"Mira\t": A}, '{"Mira":"' + A + '","Mira":"' + B + '"}', "null"):
            with self.subTest(mapping=bad):
                self.confirm(bad)
                self.refuse()

    def test_reject_existing_target_even_when_only_a_decoration(self):
        self.doc["rooms"][ROOM]["tree"][1]["who"] = NEW_B
        self.save.write_text(json.dumps(self.doc))
        self.refuse()

    def test_owner_number_collisions_block_the_entire_batch(self):
        with patch.object(bind, "profile_owner", return_value=123):
            self.refuse()
        with patch.object(bind, "legacy_owner", return_value=OLD_A):
            self.refuse()

    def test_reject_invalid_ownership_or_save_data(self):
        for bad in ({"finery": {"who": v, "at": 0}} for v in (True, -1, MAX + 1, 0.1, "4", None)):
            doc = copy.deepcopy(self.doc)
            doc["rooms"][ROOM].update(bad)
            self.save.write_text(json.dumps(doc))
            self.refuse()
        for bad in ({"fineries": [None] * 7}, {"gears": [OLD_A, OLD_A]}, {"tree": [None]},
                    {"flowers": [{"who": OLD_B, "spot": 120, "colour": 1}]},
                    {"finery": {"who": OLD_A, "at": MAX, "taken": 1}}, {"owl_sent": 51}):
            doc = copy.deepcopy(self.doc)
            doc["rooms"][ROOM].update(bad)
            self.save.write_text(json.dumps(doc))
            self.refuse()
        for raw in ('{"schema":1,"schema":1,"rooms":{}}', '{"schema":1,"rooms":{"Hall":NaN}}',
                    json.dumps(dict(self.doc, schema=2)), "{" * 10, "a" * (bind.LIMIT + 1)):
            self.save.write_text(raw)
            self.refuse()

    def test_wrong_room_or_stale_checkpoint(self):
        self.refuse(ROOM + "x")
        self.main.write_text('{"schema":1,"rooms":[{"room":"Hall","tick":30}]}')
        self.refuse()

    def test_real_server_lock_blocks_even_dry_run(self):
        with self.lock.open("rb+") as lock:
            fcntl.flock(lock, fcntl.LOCK_EX)
            for options in ((), ("--apply",)):
                result = self.cli(*options)
                self.assertEqual(result.returncode, 1)
                self.assertIn("owner.lock is held", result.stderr)
        self.assertEqual(json.loads(self.save.read_bytes()), self.doc)

    def test_refuse_unsafe_paths_and_permissions(self):
        for path in (self.lock, self.main, self.save, self.mapping):
            real = self.state.parent / "real"
            path.rename(real)
            path.symlink_to(real)
            self.refuse()
            path.unlink()
            os.link(real, path)
            self.refuse()
            real.unlink()
        self.state.chmod(0o755)
        self.refuse()
        self.state.chmod(0o700)
        self.lock.unlink()
        self.refuse()

    def test_interrupted_publication_keeps_original_and_private_backup(self):
        before = self.save.read_bytes()
        with patch.object(bind.os, "replace", side_effect=OSError("write interrupted")):
            with self.assertRaisesRegex(OSError, "interrupted"), contextlib.redirect_stdout(io.StringIO()):
                bind.migrate(self.state, ROOM, self.mapping, apply=True)
        backup, = self.state.glob("*.bak")
        self.assertEqual(backup.read_bytes(), before)
        self.assertEqual(self.save.read_bytes(), before)
        self.assertFalse(list(self.state.glob("*.tmp")))

    def test_refuse_to_replace_a_save_changed_during_publication(self):
        before = self.save.read_bytes()
        newer = before + b"\n"
        create = bind.create

        def concurrent_change(directory, name, data):
            create(directory, name, data)
            if name.endswith(".tmp"):
                self.save.write_bytes(newer)

        with patch.object(bind, "create", side_effect=concurrent_change):
            with self.assertRaisesRegex(ValueError, "state changed"), contextlib.redirect_stdout(io.StringIO()):
                bind.migrate(self.state, ROOM, self.mapping, apply=True)
        backup, = self.state.glob("*.bak")
        self.assertEqual(backup.read_bytes(), before)
        self.assertEqual(self.save.read_bytes(), newer)
        self.assertFalse(list(self.state.glob("*.tmp")))


if __name__ == "__main__":
    unittest.main()
