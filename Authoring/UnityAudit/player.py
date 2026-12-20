"""Supervise disposable R.E.P.O. players, including CrossOver's separate game process."""
import os
import secrets
import signal
import subprocess
import sys
import time


def detached_players(token):
    if sys.platform != 'darwin':
        return set()
    # winewrapper.exe and the Windows process both carry the token. Match only
    # the game executable, including paths with spaces, never a launcher or shell.
    listing = subprocess.check_output(['ps', '-axww', '-o', 'pid=,command='],
                                      text=True, errors='replace', timeout=5)
    found = set()
    for line in listing.splitlines():
        pid, _, command = line.strip().partition(' ')
        if token not in command:
            continue
        exe, separator, args = command.partition(' -batchmode ')
        exe = exe.strip('"').replace('\\', '/')
        if not separator or ' --run -- ' in exe or exe.split('/')[-1] != 'REPO.exe':
            continue
        parts = args.split()
        if ('-cabaretAuditId', token) in zip(parts, parts[1:]):
            found.add(int(pid))
    return found


class Player:
    def __init__(self, command, **kwargs):
        self.token = secrets.token_hex(16)
        self.child = subprocess.Popen([*command, '-cabaretAuditId', self.token], **kwargs)
        self.args = self.child.args
        self.returncode = None

    def poll(self):
        if self.returncode is None:
            code = self.child.poll()
            if code is not None and not detached_players(self.token):
                self.returncode = code
        return self.returncode

    def stop(self):
        if self.returncode is not None:
            return
        try:
            if sys.platform == 'darwin':
                for sig in (signal.SIGTERM, signal.SIGKILL):
                    # Recheck the unique invocation immediately before escalation.
                    targets = detached_players(self.token)
                    if not targets:
                        break
                    for pid in targets:
                        try:
                            os.kill(pid, sig)
                        except ProcessLookupError:
                            pass
                    until = time.monotonic() + 5
                    while time.monotonic() < until and detached_players(self.token):
                        time.sleep(.2)
                else:
                    if detached_players(self.token):
                        raise RuntimeError(f'Unity did not stop for audit {self.token}')
        finally:
            if self.child.poll() is None:
                self.child.terminate()
                try:
                    self.child.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    self.child.kill()
                    self.child.wait(timeout=5)
            self.returncode = self.child.returncode


def stop_all(players):
    errors = []
    for player in players:
        try:
            player.stop()
        except (OSError, RuntimeError, subprocess.SubprocessError) as error:
            errors.append(str(error))
    if errors:
        raise RuntimeError('Failed to stop audit players: ' + ', '.join(errors))


def wait_all(players, timeout=30, *, saved=None, quit_timeout=30):
    """Wait for the whole group. Optionally switch from survey to shutdown deadline."""
    players = list(players)
    start = time.monotonic()
    deadline = start + timeout
    try:
        pending = players.copy()
        while pending:
            for p in pending.copy():
                code = p.poll()
                if code is not None:
                    if code:
                        raise RuntimeError(f'Player failed with exit status {code}')
                    pending.remove(p)
            if not pending:
                break
            now = time.monotonic()
            if saved is not None and saved():
                deadline = now + quit_timeout
                saved = None
            if now >= deadline:
                raise TimeoutError('Unity stalled during ' + ('shutdown' if saved is None else 'the audit'))
            time.sleep(.2)
    except BaseException:
        stop_all(players)
        raise
    return time.monotonic() - start
