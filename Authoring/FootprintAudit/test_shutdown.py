"""Regression checks for the host side. No Unity installation required."""
import contextlib
import io
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import run


class SurveyShutdown(unittest.TestCase):
    def setUp(self):
        # Ordinary tests spawn a Python subprocess with no Wine wrapper.
        # Keep process enumeration mocked even on macOS.
        processes = patch.object(subprocess, 'check_output', return_value='')
        processes.start()
        self.addCleanup(processes.stop)
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.work = Path(temp.name)
        for name in ('sites.tsv', 'marks.tsv'):
            (self.work / name).write_text('id\n1\n')
        self.log = self.work / 'probe.log'
        self.log.write_text('PROGRESS finished 1 sites 1 cases\nSAVED\nREQUEST_QUIT\nQUITTING\n')

    def launch(self, code='pass'):
        with contextlib.redirect_stdout(io.StringIO()):
            run.supervise([sys.executable, '-c', code], self.work, self.work,
                          timeout=5, quit_timeout=.5)

    def test_normal_exit(self):
        self.launch()
        self.assertEqual(self.log.read_text().splitlines()[-1], 'DONE')

    def test_cannot_ignore_nonzero_exit_after_quitting(self):
        with self.assertRaisesRegex(RuntimeError, 'Player failed'):
            self.launch('raise SystemExit(1)')
        self.assertNotIn('DONE', self.log.read_text())

    def test_missing_quit_acknowledgement(self):
        self.log.write_text('SAVED\nDONE\n')
        with self.assertRaisesRegex(RuntimeError, 'Incomplete'):
            self.launch()

    def test_truncated_output(self):
        (self.work / 'marks.tsv').write_text('id\n')
        with self.assertRaisesRegex(RuntimeError, 'Truncated marks'):
            self.launch()

    def test_truncated_last_row(self):
        (self.work / 'sites.tsv').write_text('id\n1')
        with self.assertRaisesRegex(RuntimeError, 'Truncated sites'):
            self.launch()
        self.assertNotIn('DONE', self.log.read_text())

    def test_missing_progress(self):
        self.log.write_text('SAVED\nREQUEST_QUIT\nQUITTING\n')
        with self.assertRaisesRegex(RuntimeError, 'Invalid survey counts'):
            self.launch()


if __name__ == '__main__':
    unittest.main()
