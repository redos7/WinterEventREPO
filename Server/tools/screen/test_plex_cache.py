import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from screen_fetcher import Fetcher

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

if __name__ == '__main__':
    unittest.main()
