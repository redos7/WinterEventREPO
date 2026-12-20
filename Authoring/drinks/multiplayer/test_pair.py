"""Exercise both coordinators without starting a game, server or Wine process."""
from contextlib import nullcontext, redirect_stdout
import io
from itertools import count
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, patch

import run as relay
import paired
import launch as photon


class SpillPair(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.pair = self.root / "pair"
        self.players = []
        self.codes = [0, 0]
        self.reports = ["SAVED\nREQUEST_QUIT\nQUITTING\n"] * 2
        self.enterContext(redirect_stdout(io.StringIO()))
        self.enterContext(patch.object(paired, "Player", side_effect=self.player))
        self.enterContext(patch("time.sleep"))

    def player(self, command, *, cwd, **kwargs):
        index = len(self.players)
        if index >= len(self.codes):
            raise OSError("second launch failed")
        p = Mock(args=command)
        self.players.append(p)
        (cwd / "events.txt").write_text("0 READY version\n")
        if "-spillActor" in command:
            (cwd / "complete").write_text("6")

        def poll():
            if not (cwd / "stop").exists():
                return None
            self.assertTrue(all((self.pair / role / "stop").exists() for role in "AB"))
            (cwd / "shutdown.log").write_text(self.reports[index])
            return self.codes[index]

        p.poll.side_effect = poll
        return p

    def files(self):
        for role in "AB":
            (self.pair / role).mkdir(parents=True)

    def run_relay(self, status=0):
        self.files()
        with patch.object(subprocess, "run") as trial, patch.object(relay, "compare", return_value=status):
            result = relay.relay(self.pair, self.root, 360, ["--follow-b"])
            self.assertIn("--follow-b", trial.call_args.args[0])
            return result

    def run_photon(self, status=0, extra=0, guest_status=0):
        def command(args, **kwargs):
            if args[:2] == ["cp", "-cR"]:
                args[-1].mkdir()
            return subprocess.CompletedProcess(args, status if args[1] == self.root / "verify.py" else 0)

        def guests(args, **kwargs):
            self.assertEqual(args[-1], str(extra))
            (self.pair / "crowd-ready").touch()
            guest = Mock()
            guest.poll.return_value = None

            def wait(timeout):
                self.assertTrue((self.pair / "crowd-stop").exists())
                self.assertTrue(all((self.pair / role / "go").exists() for role in "AB"))
                self.assertFalse(any((self.pair / role / "stop").exists() for role in "AB"))
                guest.poll.return_value = guest_status
                return guest_status

            guest.wait.side_effect = wait
            return guest

        with patch.object(photon, "ROOT", self.root), patch.object(photon, "digest", return_value="hash"), \
                patch.object(photon, "host", return_value=nullcontext(())), \
                patch.object(photon, "links", return_value=nullcontext()), \
                patch.object(subprocess, "Popen", side_effect=guests), \
                patch.object(subprocess, "run", side_effect=command), patch.object(photon, "compare", return_value=0):
            return photon.pairing("pair", "far", 360, "latest", extra, warmup=0)

    def test_relay_preserves_b_stall_and_pulse(self):
        self.assertEqual(self.run_relay(), 0)
        a, b = self.players
        self.assertIn("-spillRelay", a.args)
        self.assertNotIn("-spillPulse", a.args)
        self.assertNotIn("-spillStallMs", a.args)
        self.assertIn("-spillPulse", b.args)
        self.assertEqual(b.args[b.args.index("-spillStallMs") + 1], "360")
        self.assertTrue((self.pair / "DONE").exists())

    def test_photon_keeps_roles_and_delay_routes(self):
        self.assertEqual(self.run_photon(extra=58), 0)
        for role, p, port in zip("AB", self.players, ("38942", "38952")):
            self.assertEqual(p.args[p.args.index("-spillActor") + 1], role)
            self.assertEqual(p.args[p.args.index("-spillGamePort") + 1], port)
            self.assertNotIn("-spillRelay", p.args)
        self.assertTrue((self.pair / "DONE").exists())

    def test_failed_guests_prevent_completion_and_reap_players(self):
        with self.assertRaises(RuntimeError):
            self.run_photon(extra=18, guest_status=1)
        self.assertTrue(all(p.stop.called for p in self.players))
        self.assertFalse((self.pair / "DONE").exists())

    def test_photon_nonzero_after_save_fails_pair(self):
        self.codes[1] = 1
        with self.assertRaises(RuntimeError):
            self.run_photon()
        self.assertTrue(all(p.stop.called for p in self.players))
        self.assertFalse((self.pair / "DONE").exists())

    def test_relay_truncated_ack_fails_pair(self):
        self.reports[0] = self.reports[0].rstrip()
        with self.assertRaisesRegex(RuntimeError, "shutdown"):
            self.run_relay()
        self.assertFalse((self.pair / "DONE").exists())

    def test_one_stalled_player_cannot_pass_after_writing_a_complete_log(self):
        self.codes[1] = None
        with patch("time.monotonic", side_effect=count(0, 31)), self.assertRaises(TimeoutError):
            self.run_relay()
        self.assertTrue(all(p.stop.called for p in self.players))
        self.assertFalse((self.pair / "DONE").exists())

    def test_interrupted_launch_reaps_first_player(self):
        self.codes = [0]
        with self.assertRaises(OSError):
            self.run_relay()
        self.players[0].stop.assert_called_once()

    def test_timing_failure_has_no_completion_marker(self):
        self.assertEqual(self.run_relay(1), 1)
        self.assertFalse((self.pair / "DONE").exists())

    def test_photon_verification_failure_has_no_completion_marker(self):
        self.assertEqual(self.run_photon(1), 1)
        self.assertFalse((self.pair / "DONE").exists())

    def test_comparison_rejects_truncated_and_failed_reports(self):
        self.files()
        trace = "0 READY version\n"
        for i in range(1, 7):
            trace += f"10 captured {i} 0\n"
            trace += "".join(f"10 {key} {i}\n" for key in ("received", "empty", "effect", "visible", "rendered"))
        trace += "20 DONE 6\n"
        for role in "AB":
            (self.pair / role / "events.txt").write_text(trace)
        self.assertEqual(paired.compare(self.pair, 0), 0)
        for invalid in (trace.rstrip(), "0 ERROR disconnect\n" + trace):
            (self.pair / "B/events.txt").write_text(invalid)
            self.assertNotEqual(paired.compare(self.pair, 0), 0)
