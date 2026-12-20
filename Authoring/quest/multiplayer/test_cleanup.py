"""Exercise the audit launcher with a client that writes a failure and never exits."""
from contextlib import chdir
import os
from pathlib import Path
import runpy
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

HERE = Path(__file__).resolve().parent
with patch.object(sys, 'path', [str(HERE.parents[1] / 'UnityAudit'), *sys.path]):
    import player


class Cleanup(unittest.TestCase):
    def test_stalled_failure(self):
        members = []

        class StuckPlayer:
            def __init__(self, *args, **kwargs):
                members.append(self)
                self.stopped = False
                if len(members) == 4:
                    (folder / 'B.failed').write_text('Lost network session')

            def poll(self):
                return None

            def stop(self):
                self.stopped = True

        def startup_only(delay):
            self.assertEqual(delay, 4, 'Failure should abort the first supervision cycle')

        with TemporaryDirectory() as tmp, chdir(tmp):
            folder = Path(tmp) / 'run'
            folder.mkdir()
            for role in 'ABCD':
                Path(role).mkdir()
            with (
                patch.object(player, 'Player', StuckPlayer),
                patch('time.sleep', side_effect=startup_only),
                patch.dict(os.environ, AUDIT_WINE='wine'),
                patch.object(sys, 'argv', ['players.py', str(folder)]),
                self.assertRaisesRegex(RuntimeError, 'client B failed'),
            ):
                runpy.run_path(str(HERE / 'driver/players.py'), run_name='__main__')
            self.assertEqual(len(members), 4)
            self.assertTrue(all(p.stopped for p in members))
            self.assertTrue((folder / 'B.failed').exists())


if __name__ == '__main__':
    unittest.main()
