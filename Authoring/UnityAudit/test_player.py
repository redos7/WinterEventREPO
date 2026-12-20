"""Run without Unity or CrossOver. Process listings and signals are simulated."""
from pathlib import Path
import signal
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import Mock, call, patch

import player
import run


class Lifecycle(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.report = Path(temp.name) / 'report.txt'
        self.enterContext(patch.object(subprocess, 'check_output', return_value=''))

    def execute(self, code, **options):
        command = [sys.executable, '-c', 'from pathlib import Path; p=Path(' +
                   repr(str(self.report)) + '); ' + code, '-batchmode']
        run.run(command, self.report, '^PASS$', timeout=3, quit_timeout=.25, **options)

    def test_success(self):
        self.execute("p.write_text('PASS\\n')")

    def test_nonzero_after_save(self):
        with self.assertRaisesRegex(RuntimeError, 'exit status 1'):
            self.execute("p.write_text('PASS\\n'); raise SystemExit(1)")

    def test_stalled_after_save(self):
        with self.assertRaisesRegex(TimeoutError, 'shutdown'):
            self.execute("p.write_text('PASS\\n'); import time; time.sleep(30)")
        self.assertEqual(self.report.read_text(), 'PASS\n')

    def test_stall_after_failure_report(self):
        with self.assertRaisesRegex(TimeoutError, 'shutdown'):
            self.execute("p.write_text('FAILED test error\\n'); import time; time.sleep(30)")

    def test_success_marker_after_error(self):
        with self.assertRaisesRegex(RuntimeError, 'reported failure'):
            self.execute("p.write_text('ERROR partial output\\nPASS\\n')")

    def test_incomplete(self):
        with self.assertRaisesRegex(RuntimeError, 'incomplete'):
            self.execute("p.write_text('PAS')")

    def test_stale_report(self):
        self.report.write_text('PASS\n')
        with self.assertRaisesRegex(RuntimeError, 'unchanged'):
            self.execute('pass')

    def test_stale_capture(self):
        capture = self.report.with_suffix('.png')
        capture.write_bytes(b'old')
        with self.assertRaisesRegex(RuntimeError, 'unchanged'):
            self.execute("p.write_text('PASS\\n')", required=[capture])

    def test_wrapper_exits_first(self):
        with patch.object(player, 'detached_players', side_effect=[{222}, set()]) as lookup, \
                patch.object(subprocess, 'Popen') as start:
            start.return_value.poll.return_value = 0
            child = player.Player(['./REPO.exe', '-batchmode'])
            self.assertIsNone(child.poll())
            self.assertEqual(child.poll(), 0)
            self.assertEqual(lookup.call_count, 2)

    def test_only_associated_batch_game(self):
        listing = (r'111 .\REPO.exe -batchmode -cabaretAuditId other' '\n'
                   r'222 Z:\A test\REPO.exe -batchmode -logFile qa.log -cabaretAuditId token' '\n'
                   r'333 ./REPO.exe -cabaretAuditId token' '\n'
                   r'444 /winewrapper.exe --run -- ./REPO.exe -batchmode -cabaretAuditId token' '\n'
                   r'555 ./REPO.exe -batchmode -cabaretAuditId token2' '\n')
        with patch.object(sys, 'platform', 'darwin'), patch.object(subprocess, 'check_output', return_value=listing):
            self.assertEqual(player.detached_players('token'), {222})

    @unittest.skipUnless(hasattr(signal, 'SIGKILL'), 'CrossOver only')
    def test_player_ignores_terminate(self):
        with patch.object(sys, 'platform', 'darwin'), patch.object(subprocess, 'Popen'), \
                patch.object(player, 'detached_players', side_effect=[{222}, {222}, set(), set()]), \
                patch.object(player.time, 'monotonic', side_effect=[0, 6, 6, 7]), \
                patch.object(player.os, 'kill') as send:
            player.Player(['./REPO.exe', '-batchmode']).stop()
            self.assertEqual(send.call_args_list, [call(222, signal.SIGTERM), call(222, signal.SIGKILL)])

    def test_one_failure_cleans_up_both(self):
        a, b = Mock(), Mock()
        a.poll.return_value = None
        b.poll.return_value = 1
        with self.assertRaisesRegex(RuntimeError, 'exit status 1'):
            player.wait_all([a, b])
        a.stop.assert_called_once()
        b.stop.assert_called_once()


if __name__ == '__main__':
    unittest.main()
