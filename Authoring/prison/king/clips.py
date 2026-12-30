"""Blender -b --factory-startup -P clips.py -- [names]: the clips named (or all) -> OUT/<name>.npz; with --blend also king.blend, skin and all keys in it."""
import importlib, pathlib, sys
HERE = pathlib.Path(__file__).resolve().parent; sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import bpy, numpy as np, stage
sys.path.insert(0, str(HERE)); __path__ = [str(HERE / 'clips')]; sys.modules['clips'] = sys.modules[__name__]
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; OUT = pathlib.Path('/Users/server/dpw-033-notes/mouse-king/work/clips'); OUT.mkdir(exist_ok=True)
names = [a for a in args if not a.startswith('--')] or sorted(p.stem for p in (HERE / 'clips').glob('*.py') if p.stem != 'pose')
rig = stage.build()
for n in names:
    m = importlib.import_module('clips.' + n); made = m.make(stage.Clip, rig, stage.hold, stage.line)
    for c in made if isinstance(made, list) else [made]: b = c.bake(); np.savez_compressed(OUT / (c.name + '.npz'), **b); print('CLIP', c.name, len(b['turns']), 'frames')
if '--blend' in args: stage.skin(rig); bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'king.blend'), compress=True)
