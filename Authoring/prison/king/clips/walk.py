"""An important little walk: belly first, short quick steps, all of him rolling over the foot that stands. One round is two steps; the floor runs back under him by STEP each."""
from clips.pose import *
STEP, ROUND = 105, 20


def make(Clip, rig, hold, line):
    c = Clip(rig, 'walk', ROUND, loop=True); c.step = STEP / 1000; h = ROUND // 2
    def feet(name, keys, mirror=lambda v: v): c.key(name + 'L', keys); return keys
    y0, y1 = -STEP / 2, -STEP / 2 + STEP / h * 11
    for s, k, o in (('L', 1, 0), ('R', -1, h)):
        def put(name, keys, o=o):  # one round, begun at the foot's own touch-down; repeated before and after so that the seam is smooth
            rows = {t + o + r: v for r in (-ROUND, 0, ROUND) for t, v in keys.items()}; c.key(name, rows)
        put(f'step{s}.at', {0: line((-15 * k, y0, 0)), 11: (-15 * k, y1, 3), 12: (-14 * k, y1 - 2, 12), 13: (-13 * k, y1 - 8, 20), 15.5: (-9 * k, 2, 29), 18: (-13 * k, y0 - 7, 13)}); put('step' + s, {0: (-15, 0, 9 * k), 2: (0, 0, 9 * k), 10: (0, 0, 9 * k), 12: (10, 0, 5 * k), 14: (20, 0, 4 * k), 17.5: (-15, 0, 8 * k)}); put('ball' + s, {2: (0, 0, 0), 6: (0, 0, 0), 11: (34, 0, 0), 13.5: (12, 0, 0), 16: (0, 0, 0)}); put('toes' + s, {0: (-12, 0, 0), 2: (0, 0, 0), 11: (0, 0, 0), 13: (14, 0, 0), 17: (-14, 0, 0)})
        put('arm' + s, {1: (22, 12 * k, 0), 11: (-32, 14 * k, 6 * k), 6: (-6, 17 * k, 0), 16: (-6, 17 * k, 0)}); put('fore' + s, {3: (-26, 0, -4 * k), 13: (-58, 0, -16 * k)}); put('hand' + s, {4: (-16, 4 * k, 0), 9: (4, 4 * k, 0), 14: (12, 4 * k, 0), 19: (-6, 4 * k, 0)}); put('clav' + s, {1: (0, -2 * k, 5 * k), 6: (0, 4 * k, 0), 11: (0, -2 * k, -7 * k), 16: (0, 4 * k, 0)})
    wave = lambda name, keys, lag=0: c.key(name, {t + lag + r: v for r in (-ROUND, 0, ROUND) for t, v in keys.items()})
    wave('hips.at', {0: (0, 0, -7), 2: (6, 1, -10), 5: (13, 0, 0), 7: (11, -1, 5), 10: (0, 0, -7), 12: (-6, 1, -10), 15: (-13, 0, 0), 17: (-11, -1, 5)}); wave('hips', {0: (-1, 0, -10), 3: (1, -5, -6), 6: (-1, -4, 1), 10: (-1, 0, 10), 13: (1, 5, 6), 16: (-1, 4, -1)})
    wave('waist', {0: (-3, 0, 4), 5: (-4, 6, 0), 10: (-3, 0, -4), 15: (-4, -6, 0)}, 1); wave('chest', {0: (-6, 0, 13), 5: (-8, 7, 0), 10: (-6, 0, -13), 15: (-8, -7, 0)}, 1); wave('neck', {0: (4, 0, -4), 5: (3, -4, 0), 10: (4, 0, 4), 15: (3, 4, 0)}, 2)
    wave('head', {0: (3, 0, -4), 2.5: (6, -2, -2), 5: (2, -4, 0), 7.5: (-1, -2, 2), 10: (3, 0, 4), 12.5: (6, 2, 2), 15: (2, 4, 0), 17.5: (-1, 2, -2)}, 2.5)
    wave('belly.at', {0: (0, 0, 2), 2: (-2, 0, -5), 5: (-6, 0, 0), 7: (-5, 0, 4), 10: (0, 0, 2), 12: (2, 0, -5), 15: (6, 0, 0), 17: (5, 0, 4)}, 2.5)
    for s, k in (('L', 1), ('R', -1)): wave('earA' + s, {0: (0, 3 * k, 0), 2.5: (0, 7 * k, 2 * k), 7.5: (0, -6 * k, 0), 10: (0, 3 * k, 0), 12.5: (0, 7 * k, 2 * k), 17.5: (0, -6 * k, 0)}, 2.2); wave('earB' + s, {0: (0, 2 * k, 0), 2.5: (0, 8 * k, 4 * k), 7.5: (0, -8 * k, -2 * k), 10: (0, 2 * k, 0), 12.5: (0, 8 * k, 4 * k), 17.5: (0, -8 * k, -2 * k)}, 3.8 + (k < 0) * .5); wave('whisk' + s, {2.5: (0, 3 * k, 0), 7.5: (0, -3 * k, 0), 12.5: (0, 3 * k, 0), 17.5: (0, -3 * k, 0)}, 3)
    for i in range(8): wave(f'tail{i + 1}', {0: (7 - 2 * i, 0, (9 + 1.4 * i)), 5: (9 - 2 * i, 0, 0), 10: (7 - 2 * i, 0, -(9 + 1.4 * i)), 15: (9 - 2 * i, 0, 0)}, 1 + 1.5 * i)
    c.lids({0: (4, 4), ROUND: (4, 4)}); c.foot('L', [(0, 11)]).foot('R', [(0, 1), (10, 20)]); c.mark(0, 'step', .6).mark(h, 'step', .6)
    c.track('look', {0: .8, 20: .8})  # how far his eyes and head may follow whoever stands there
    return c
