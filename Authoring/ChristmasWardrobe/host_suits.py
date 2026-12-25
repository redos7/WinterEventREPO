"""The four suits of the host's: 1 the angel, 2 the demon (host_wings.py), 3 the king, 4 the lady (host_gowns.py).
Tools: brass_suit.py and estate_suits.py. Surfaces: Authoring/HostSuitShader.

blender -b --factory-startup --python-exit-code 1 -P host_suits.py -- rig.json out-dir [1,2,3,4]
rig.json is the local dump of the player's rest pose the other suits are fitted on. It is not distributed.
"""
import json, os, sys, tempfile
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import brass_suit as b
import estate_suits as e
import host_wings, host_gowns

ARGV = sys.argv[sys.argv.index('--') + 1:]


def grey(kind):
    """What stands in for one that is not modelled yet: a grey coat and one, two, three or four studs on its chest."""
    b.F['grey'] = ('8c9099', 0., .4, 0, 1)
    coat = e.Cloth(lambda t: e.radians(150), lambda a, t: .322 + .03 * t + .08 * t * t, lambda p: .46, 7, lambda p, t: .004 + .02 * t)
    b.state['socket'] = 'Head Top'
    b.lathe([(.27, 1.60), (.285, 1.62), (.27, 1.64)], 'grey')
    b.state['socket'] = 'Body Top'
    b.lathe([(.20, .58), (.32, .59), (.325, .9), (.325, 1.2), (.25, 1.235)], 'grey')
    coat.sheet(49 if e.near() else 21, 8 if e.near() else 4, 'grey')
    for i in range(kind):
        b.ball(((i - (kind - 1) / 2) * .09, 1.0, .33), .03, 'gold')
    for s, side in ((-1, 'Left'), (1, 'Right')):
        e.arm(s, 'Arm ' + side, 'grey', 'grey', 'grey', bracelet='grey')
        e.leg(s, 'Leg ' + side, 'grey', 'grey', 'grey', trim='grey')


def shade(rig):
    """Wings, tail and flame move: like the cloth they throw no lasting shade."""
    kept = [q['motion'] for q in b.parts]
    for q in b.parts:
        q['motion'] = b.CLOAK if q['motion'] else 0
    b.occlusion(rig)
    for q, m in zip(b.parts, kept):
        q['motion'] = m


MAKERS = {1: getattr(host_wings, 'angel', None), 2: getattr(host_wings, 'demon', None), 3: getattr(host_gowns, 'king', None), 4: getattr(host_gowns, 'lady', None)}

if __name__ == '__main__':
    rig = json.loads(Path(ARGV[0]).read_text())
    for kind in [int(k) for k in (ARGV[2] if len(ARGV) > 2 else '1,2,3,4').split(',')]:
        make = MAKERS[kind] or (lambda: grey(kind))
        b.parts.clear()
        b.Q = 1.
        make()
        shade(rig)
        close = list(b.parts)
        b.parts[:] = []
        b.Q = .45
        make()
        for q in b.parts:
            q['fine'] = 2
        shade(rig)
        b.parts[:0] = close
        with tempfile.NamedTemporaryFile('w', suffix='.json', delete=False) as f:
            f.write('{}')
        b.ARGV = [ARGV[0], f.name]
        b.OUT = Path(ARGV[1]) / f'suit{kind}.bin'
        print('---- suit', kind)
        b.write(rig)
        os.unlink(f.name)
