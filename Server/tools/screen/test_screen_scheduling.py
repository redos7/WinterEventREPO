import io
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import Mock, patch

import screen_fetcher as sf


class StubRun:
    def __init__(self, fetcher, video, k0, limit=None):
        self.v, self.k0, self.next, self.limit = video, k0, k0, limit
        self.stopped = False
        self.last_progress = sf.time.monotonic()

    def publish(self, count):
        self.v.have.update(range(self.next, self.next + count))
        self.next += count

    def stop(self):
        self.stopped = True


class ScreenSchedulingTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        self.f = sf.Fetcher(SimpleNamespace(screen_dir=root/'state', cache=root/'cache', min_free_gb=0, serve_mbps=2))
        stub = patch.object(sf, 'Run', StubRun)
        stub.start()
        self.addCleanup(stub.stop)

    def video(self, digit, start=0, buffered=0, screen=True):
        v = sf.Video('plex%010d' % digit)
        v.state, v.duration, v.formats = 'ready', 1200, ('plex', 'plex')
        v.have.update(range(start, start + buffered))
        v.download = SimpleNamespace(complete=True, failed=False)
        self.f.videos[v.id] = v
        self.f.wanted.append((v.id, screen, start))
        return v

    def test_cached_paused_and_blocked_screens_yield_to_playable_screen(self):
        cached = self.video(1, buffered=600)
        paused = self.video(2, start=200, buffered=15)
        cached.download = paused.download = None
        partial = self.video(3)
        partial.streamable = partial.download.complete = False
        seeking = self.video(4, start=100)
        seeking.download.complete = False
        ready = self.video(5, start=50, buffered=2)
        with patch.object(sf, 'Download') as download:
            self.f.plan()
            download.assert_not_called()
        self.assertIs(self.f.run.v, ready)
        self.assertEqual(self.f.run.k0, 52)

    def test_limit_work_and_rotate_equal_buffers_without_restart_churn(self):
        first, second, third = self.video(1), self.video(2), self.video(3)
        for expected in (first, second, third, first, second, third):
            self.f.plan()
            current = self.f.run
            self.assertIs(current.v, expected)
            self.assertEqual(current.limit, sf.SLICE)
            for _ in range(sf.SLICE):
                current.publish(1)
                self.f.plan()
                self.assertIs(current, self.f.run)
                self.assertFalse(current.stopped)
            self.f.run = None

    def test_underbuffered_second_room_preempts_long_run_after_a_batch(self):
        first = self.video(1)
        self.f.plan()
        run = self.f.run
        self.assertEqual(run.limit, 30)
        second = self.video(2)
        run.publish(sf.SLICE - 1)
        self.f.plan()
        self.assertFalse(run.stopped)
        run.publish(1)
        self.f.plan()
        self.assertTrue(run.stopped)
        self.f.run = None
        self.f.plan()
        self.assertIs(self.f.run.v, second)
        self.assertEqual(len(first.have), sf.SLICE)

    def test_same_film_other_playhead_and_urgent_seek(self):
        film = self.video(1, start=110, buffered=16)
        self.f.wanted.append((film.id, True, 330))
        self.f.plan()
        self.assertEqual(self.f.run.k0, 330)
        self.f.wanted[-1] = (film.id, True, 20)
        self.f.plan()
        self.assertTrue(self.f.run.stopped)
        self.f.run = None
        self.f.plan()
        self.assertEqual(self.f.run.k0, 20)

    def test_prefetch_only_queued_items_after_playback_is_buffered(self):
        self.video(1, start=200, buffered=18)
        self.video(2, start=80, buffered=17)
        queued = self.video(3, screen=False)
        self.f.plan()
        self.assertIs(self.f.run.v, queued)
        self.assertEqual(self.f.run.limit, sf.PREFETCH)
        self.f.plan()
        self.assertFalse(self.f.run.stopped)

    def test_growing_stream_keeps_pipe_until_another_source_is_playable(self):
        growing, waiting = self.video(1), self.video(2)
        growing.formats = ('x', 'y')
        growing.download.complete = waiting.download.complete = waiting.streamable = False
        self.f.plan()
        run = self.f.run
        self.assertIs(run.v, growing)
        self.assertIsNone(run.limit)
        run.publish(sf.SLICE)
        self.f.plan()
        self.assertFalse(run.stopped)
        waiting.download.complete = True
        self.f.plan()
        self.assertTrue(run.stopped)

    def test_stalled_encoder_yields_even_before_its_first_segment(self):
        self.video(1)
        second = self.video(2, buffered=2)
        self.f.plan()
        self.f.run.last_progress -= 20
        self.f.plan()
        self.assertTrue(self.f.run.stopped)
        self.f.run = None
        self.f.plan()
        self.assertIs(self.f.run.v, second)

    def test_segment_and_poster_gets_use_same_pacer_and_head_costs_nothing(self):
        v = self.video(1)
        folder = self.f.cache/'public'/v.key
        folder.mkdir()
        (folder/'poster.jpg').write_bytes(b'poster')
        (folder/'v00000.webm').write_bytes(b'segment')
        with patch.object(sf.http.server, 'ThreadingHTTPServer') as server, patch.object(sf, 'UploadPacer') as pacing:
            self.f.serve('localhost:0')
            handler = server.call_args[0][1]
            request = Mock()
            for name in ('poster.jpg', 'v00000.webm'):
                request.path = '/screen/%s/%s' % (v.key, name)
                handler.answer(request, True)
                handler.answer(request, False)
            pacing.assert_called_once_with(2)
            self.assertEqual([c.args[1] for c in pacing.return_value.write.call_args_list], [b'poster', b'segment'])


class UploadPacerTests(unittest.TestCase):
    def test_disabled_writes_once_without_clock_or_sleep(self):
        output = Mock()
        with patch.object(sf.time, 'monotonic') as clock, patch.object(sf.time, 'sleep') as sleep:
            sf.UploadPacer(0).write(output, b'payload')
        output.write.assert_called_once_with(b'payload')
        clock.assert_not_called()
        sleep.assert_not_called()

    def test_pacing_shared_between_clients_without_sleep_or_io_under_lock(self):
        pacer = sf.UploadPacer(.08)  # 10,000 bytes/sec in 200-byte chunks
        now = [0.]
        def sleep(seconds):
            self.assertFalse(pacer.lock.locked())
            now[0] += seconds
        def send(block):
            self.assertFalse(pacer.lock.locked())
            self.assertLessEqual(len(block), 200)
        first, second = Mock(), io.BytesIO()
        first.write.side_effect = send
        with patch.object(sf.time, 'monotonic', side_effect=lambda: now[0]), patch.object(sf.time, 'sleep', side_effect=sleep):
            pacer.write(first, b'a' * 550)
            pacer.write(second, b'b' * 400)
        self.assertEqual(second.getvalue(), b'b' * 400)
        self.assertAlmostEqual(now[0], .075)
        self.assertAlmostEqual(pacer.next, .095)


if __name__ == '__main__':
    unittest.main()
