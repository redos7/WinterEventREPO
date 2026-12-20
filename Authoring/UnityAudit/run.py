"""Run a batch audit and require fresh evidence and a clean Unity exit."""
import argparse
from pathlib import Path
import re
import subprocess
import sys

from player import Player, wait_all


def signature(path):
    try:
        st = path.stat()
        return st.st_ino, st.st_mtime_ns, st.st_size
    except FileNotFoundError:
        return None


def run(command, report, match=None, required=(), timeout=600, quit_timeout=30):
    if '-batchmode' not in command:
        raise ValueError('Use a disposable game copy with -batchmode')
    pattern = re.compile(match, re.MULTILINE) if match else None
    previous = {path: signature(path) for path in [report, *required]}

    def fresh(path):
        current = signature(path)
        return current and current != previous[path] and current[2] > 0

    def outcome():
        # Failure reports need the same short shutdown deadline as successes.
        if not fresh(report):
            return None
        if not pattern:
            return True
        try:
            text = report.read_text(errors='replace')
            if re.search(r'^(?:FAIL(?:ED)?|ERROR)\b', text, re.MULTILINE):
                return False
            if report.suffix.lower() == '.json' and re.search(r'"failed":\s*\[\s*"', text):
                return False
            return True if pattern.search(text) else None
        except (FileNotFoundError, PermissionError):
            # A writer can replace or temporarily lock the file while flushing.
            return None

    elapsed = wait_all([Player(command)], timeout, saved=lambda: outcome() is not None,
                       quit_timeout=quit_timeout)
    final = outcome()
    if final is None:
        raise RuntimeError(f'Missing, unchanged or incomplete report: {report}')
    if not final:
        raise RuntimeError(f'Audit reported failure: {report}')
    for path in required:
        if not fresh(path):
            raise RuntimeError(f'Missing, empty or unchanged audit output: {path}')
    print(f'Unity exited with status 0 after {elapsed:.1f}s', flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--report', type=Path, required=True)
    parser.add_argument('--match', help='multiline regular expression for the final report marker')
    parser.add_argument('--require', action='extend', nargs='+', type=Path, default=[])
    parser.add_argument('--timeout', type=int, default=600)
    parser.add_argument('--quit-timeout', type=int, default=30)
    parser.add_argument('command', nargs=argparse.REMAINDER)
    args = parser.parse_args()
    command = args.command[1:] if args.command[:1] == ['--'] else args.command
    try:
        run(command, args.report, args.match, args.require, args.timeout, args.quit_timeout)
    except (ValueError, OSError, RuntimeError, re.error, subprocess.SubprocessError) as error:
        sys.exit(str(error))
