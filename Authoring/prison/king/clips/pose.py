"""How he stands and how he sits: every movement begins and ends in one of these."""
# seat: the bench's edge lies .240 behind the middle of him when he stands before it, its top .220 above the floor
EDGE, SEAT = 240, 220
STAND = {'waist': (-1, 0, 0), 'chest': (-3, 0, 0), 'neck': (2, 0, 0), 'head': (2, 0, 0)}
ARM, FORE, HAND = (-8, 24, 0), (-26, 0, -8), (-6, 4, 0)        # left arm hanging, a little bent (the right one mirrored)
SIT_HIPS, SIT_STEP, SIT_FOOT = (0, 283, 112), (5, 189, 151), (9, 0, 13)
SIT_ARM, SIT_FORE, SIT_HAND = (-26, -8, 18), (-62, 0, 58), (-4, 0, 16)   # the right paw on his belly; the left one leans on the edge
SIT_PALM, SIT_PALM_TURN = (-16, 292, -6), (-26, 0, 20)
TAIL_UP = (62, 0, -6)
TAIL_ON = [.95, .22, .02, -.08, -.17, -.20, -.22, -.22]     # how a lift of the tail is shared: up at the root, level behind


def at(frames, v):
    """The same value at several frames."""
    return {f: v for f in frames}
mir = lambda v: (v[0], -v[1], -v[2])
SHARE = [.95, .30, .12, .02, -.10, -.22, -.30, -.30]


def again(start, every, times, keys):
    """A few keys, again and again."""
    return {start + i * every + t: v for i in range(times) for t, v in keys.items()}


def react(c, hits, last, ear=(0, 0, 0)):
    """What hangs on him answers a blow or a stop: ears, belly, crown, cheeks and whiskers, each in its own time. hits: (frame, strength: + he came down, - he went up)."""
    A, B, L, K, Q, W = {0: ear}, {0: ear}, {0: (0, 0, 0)}, {0: (0, 0, 0)}, {0: (0, 0, 0)}, {0: (0, 0, 0)}; e = lambda y, z=0: (ear[0], ear[1] + y, ear[2] + z)
    for t, s in hits:
        A.update({t: e(-3 * s), t + 3: e(13 * s, 4 * s), t + 7: e(-7 * s, -2 * s), t + 11: e(3 * s), t + 15: ear}); B.update({t + 1: e(-3 * s), t + 5: e(16 * s, 6 * s), t + 10: e(-10 * s, -4 * s), t + 14: e(5 * s, 2 * s), t + 19: ear}); L.update({t: (0, 0, 0), t + 2: (0, -4 * s, -8 * s), t + 6: (0, -1 * s, 5 * s), t + 10: (0, 0, -2 * s), t + 14: (0, 0, 0)}); K.update({t: (0, 0, 0), t + 3: (0, 0, 4 * abs(s)), t + 6: (0, 0, 0)}); Q.update({t: (0, 0, 0), t + 2: (0, 0, -3 * s), t + 6: (0, 0, 2 * s), t + 10: (0, 0, 0)}); W.update({t: (0, 0, 0), t + 3: (0, 8 * s, 0), t + 7: (0, -4 * s, 0), t + 12: (0, 0, 0)})
    c.both('earA*', A); c.both('earB*', B, off=1); c.key('belly.at', L); c.key('crown.at', K); c.both('cheek*.at', Q); c.both('whisk*', W)


def stand(c, last, **but):
    """Everything as he stands, at the beginning and at the end; what a movement needs is keyed over it."""
    for n, v in STAND.items():
        if n not in but: c.key(n, {0: v, last: v})
    c.key('armL', {0: ARM, last: ARM}); c.key('foreL', {0: FORE, last: FORE}); c.key('handL', {0: HAND, last: HAND}); c.key('armR', {0: mir(ARM), last: mir(ARM)}); c.key('foreR', {0: mir(FORE), last: mir(FORE)}); c.key('handR', {0: mir(HAND), last: mir(HAND)})
    for s in 'LR': c.key('fingA' + s, {0: (-10, 0, 0), last: (-10, 0, 0)}); c.key('fingB' + s, {0: (-12, 0, 0), last: (-12, 0, 0)})
    c.lids({0: (4, 4), last: (4, 4)}); c.gaze({0: (0, 0), last: (0, 0)}); c.tail({0: (2, 0, 3), last: (2, 0, 3)}, share=[1, 0, 0, 0, 0, 0, 0, 0])


def seated(c, last):
    """Everything as he sits; what a movement needs is keyed over it."""
    c.key('hips.at', {0: SIT_HIPS, last: SIT_HIPS}); c.key('hips', {0: (-5, 0, 0), last: (-5, 0, 0)}); c.key('waist', {0: (-3, 0, 0), last: (-3, 0, 0)}); c.key('chest', {0: (-6, 0, 0), last: (-6, 0, 0)}); c.key('neck', {0: (-2, 0, 0), last: (-2, 0, 0)}); c.key('head', {0: (-3, 0, 0), last: (-3, 0, 0)})
    for s, k in (('L', 1), ('R', -1)):
        c.key(f'step{s}.at', {0: (5 * k, *SIT_STEP[1:]), last: (5 * k, *SIT_STEP[1:])}); c.key('step' + s, {0: (9, 0, 13 * k), last: (9, 0, 13 * k)}); c.key(f'knee{s}.at', {0: (0, 60, 170)}); c.key(f'palm{s}.at', {0: (SIT_PALM[0] * k, *SIT_PALM[1:])}); c.key('palm' + s, {0: (-26, 0, 20 * k)}); c.grip(s, {0: 1 if k > 0 else 0, last: 1 if k > 0 else 0})
        c.key('fingA' + s, {0: (12, 0, 0) if k > 0 else (-12, 0, 0), last: (12, 0, 0) if k > 0 else (-12, 0, 0)}); c.key('fingB' + s, {0: (8, 0, 0) if k > 0 else (-14, 0, 0), last: (8, 0, 0) if k > 0 else (-14, 0, 0)}); c.key('thumb' + s, {0: (-6, 0, 0), last: (-6, 0, 0)}); c.key('hand' + s, {0: (-12, 6, 0) if k > 0 else SIT_HAND, last: (-12, 6, 0) if k > 0 else SIT_HAND})
    c.key('armL', {0: (34, 34, 0), last: (34, 34, 0)}); c.key('foreL', {0: (-6, 0, 0), last: (-6, 0, 0)}); c.key('armR', {0: SIT_ARM, last: SIT_ARM}); c.key('foreR', {0: SIT_FORE, last: SIT_FORE}); c.tail({0: (13, 0, 0), last: (13, 0, 0)}, share=TAIL_ON); c.key('belly.at', {0: (0, -3, 0), last: (0, -3, 0)}); c.lids({0: (4, 4), last: (4, 4)}); c.gaze({0: (0, 0), last: (0, 0)})


def crown_to(x, y, z):
    """Where the crown's foot is to be, in millimetres of the room of his clip -> as its handle wants it."""
    import stage
    a = stage.AT['crown'] * 1000; return (x - a.x, y - a.y, z - a.z)


def paw_to(side, x, y, z):
    import stage
    a = stage.AT['hand' + side] * 1000; return (x - a.x, y - a.y, z - a.z)
