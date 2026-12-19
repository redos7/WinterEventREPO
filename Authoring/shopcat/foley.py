"""Rebuild the shop effects with the recorded effects bank."""
from pathlib import Path
import sys

if __name__ == '__main__':
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    from foley import game
    game()
