import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from screen_fetcher import Fetcher, Video
from unittest.mock import patch

class PlexCacheTests(unittest.TestCase):
    def test_queued_film_is_kept_and_unqueued_film_is_evicted(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            fetcher = Fetcher(SimpleNamespace(screen_dir=str(root/'state'), cache=str(root/'cache'), plex_env=None, cache_gb=0, min_free_gb=0))
            vid = 'plex0000000042'
            folder = root/'cache/public'/ (vid+'-v1')
            folder.mkdir()
            (folder/'v00000.webm').write_bytes(b'frame')
            fetcher.wanted = [(vid, True, 0)]
            fetcher.trim()
            self.assertTrue(folder.exists())
            fetcher.wanted = []
            fetcher.trim()
            self.assertFalse(folder.exists())

    def test_film_encoder_stays_inside_sixty_second_horizon(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            f = Fetcher(SimpleNamespace(screen_dir=str(root/'state'), cache=str(root/'cache'), plex_env=None, cache_gb=0, min_free_gb=0))
            v = Video('plex0000000042')
            v.state, v.duration, v.formats = 'ready', 7200, ('plex', 'plex')
            v.have = set(range(90))
            v.download = SimpleNamespace(complete=True, failed=False)
            f.videos[v.id] = v
            f.wanted = [(v.id, True, 64)]
            with patch('screen_fetcher.Run') as run:
                f.plan()
                run.assert_not_called()
                f.wanted = [(v.id, True, 80)]
                f.plan()
                run.assert_called_once_with(f, v, 90, limit=20)

if __name__ == '__main__':
    unittest.main()
