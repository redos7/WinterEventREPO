"""Semitones above concert A. A repeated shop note brings the player back for the finale."""
PITCHES = (5, 9, 12, 17, 14)  # tea, clock, shop, post, arch
ROUTE = (0, 1, 2, 3, 4, 2)
THEME = tuple(PITCHES[i] for i in ROUTE)
BEAT = .74
