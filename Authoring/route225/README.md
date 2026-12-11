# Route models (2.25 route)

`build_models.py` turns eight Meshy text-to-3D models into the runtime file `Mod/Grounds/RouteModels.glb`, with its
record `Mod/Grounds/RouteModels.json`.

## Running it

    blender -b --python Authoring/route225/build_models.py -- \
        --meshy /path/to/meshy/route225b --meshy /path/to/meshy/route225b2 --meshy /path/to/meshy/route225b3 \
        [--out Mod/Grounds] [--sheet /some/where/models-sheet.jpg] [--loco-side /some/where/loco-side.jpg] [--samples 8]

`--meshy` is repeatable. Each source `<name>.glb` (`locomotive`, `log_house`, `chapel`, `bell_target`, `mail_bag`,
`villager`, `fox`, `sleigh`) is taken from the first dir that holds it. The prompts are merged from each dir's
`manifest.json`. Meshy's own files are not shipped; the default is `route225b`, `route225b2` and `route225b3` under
`/Users/server/dpw-033-notes/meshy/`. Blender 5.x. The run takes about a minute on CPU. You can run it again
whenever you like: it overwrites the GLB and JSON. Afterwards it imports the GLB again and checks node names, triangle
counts and bounds. With `--sheet` it also renders a contact sheet (8 tiles in 2 rows of 4, 3/4 front view, Workbench,
textured). `--loco-side` renders an orthographic side view of route_loco.

## What it does, model by model

1. It imports the model, joins it into one mesh, applies transforms and welds Meshy's split seams (`remove_doubles`).
2. It turns the front to +Z in Unity (Blender +Y), then scales the model and sets its pivot as shown below.
3. It decimates with COLLAPSE to the triangle budget. Its boundary-edge count is logged before and after, and it falls
   for every model, so the collapse opens no new holes.
4. It unwraps with Smart UV Project into its own square atlas cell, keeping a 1.2 % border inside the cell.
5. It bakes base colour from the full-detail original with Cycles (DIFFUSE, colour only, selected-to-active, 8 px
   margin). Meshy's metallic input is cut first, so metal does not bake black.
6. It writes one 2048×2048 JPEG atlas (q85) and one material, `Route models`, with base colour only and roughness
   0.85. The GLB is exported with Y up.

## Nodes, budgets, sizes

Values are in Unity measure: metres, Y up, front +Z. Each node sits at the origin and its mesh is laid out around its
pivot, so read it with `KitNodes.Mesh(source, name)`.

| node | source | budget | size / pivot | atlas cell (px, from bottom-left) |
|---|---|---|---|---|
| route_loco | locomotive | 7000 | fitted into the old engine box (below); base centre at rail top | 0,1024 1024² |
| route_house | log_house | 1800 | ~5.0 × 4.2 footprint (geometric-mean scale → 4.81 × 4.36), 3.76 high; base centre | 1024,1024 1024² |
| route_chapel | chapel | 2500 | 8.0 to the cross top; base centre | 0,0 1024² |
| route_bell_board | bell_target | 1200 | disc Ø 0.84; pivot at the centre of the painted face, post below, wreath stands 0.12 proud | 1024,512 512² |
| route_mail_bag | mail_bag | 700 | 0.52 high including the hook ring; pivot at its bounding-box centre | 1536,768 256² |
| route_villager | villager | 1500 | 1.70 tall; pivot at the feet centre (soles y=0); faces +Z; **right arm deleted** (below) | 1024,0 512² |
| route_fox | fox | 1000 | 0.95 nose to tail tip; pivot on the ground (lowest paw) under the area-weighted body centre; nose +Z | 1792,768 256² |
| route_sleigh | sleigh | 3500 | 4.3 long; pivot at the ground centre (runners/hooves y=0); horse toward +Z | 1536,0 512² |

(The atlas cells at 1536,512 and 1792,512, each 256², are free.)

The JSON records the exact triangle counts, taken from the GLB's index counts because the exporter drops degenerate
triangles. It also records each mesh's local bounds (min/max), the prompts, the bytes and the sha256.

## The villager's arm and the sleigh seat

A waving arm is attached at runtime, so `cut_right_arm` deletes the villager's own right arm from the shoulder down
(the hole is left open). She faces +Z. KitNodes/StaticGltf read Blender X as Unity X (Unity = (x, z, y) of Blender), so
her own right is **Unity +X**. A +Z-facing figure in left-handed Unity has its right on +X; `VILLAGER_ARM_SIDE` flips
the side. Height slices show the sleeve hanging free of the coat at 1.05–1.20 m and the hand at 0.70–0.845 m: in those
bands the arm's own islands go. At the cuff and the shoulder, where the arm touches the coat, an x limit just outside
the coat or chest parts them. The log prints the widest kept x per 5 cm on both sides. The centre of the open shoulder
rim is `fit.route_villager.right_shoulder_unity` in the JSON.

`fit.route_sleigh.seat_top_unity` is the seat top. The script takes the up-facing faces behind the middle (z < 0) and
between 0.4 and 1.6 m. It picks the 5 cm height band that holds the most area, and the point is that band's
area-weighted centre. The Meshy model has a second, empty sled body in front of the horse and a spoked wheel under the
rear sleigh.

## The locomotive's wheels

After the weld, the Meshy engine's wheels, cranks and rods are islands of their own. `strip_wheels` deletes each island
that meets all of these:
- it lies wholly below 0.85 m over the rail;
- its centre is less than 2.25 m from the middle along the length, so the buffers and plough at the ends stay;
- it is at most 0.25 m thick in x;
- it lies wholly on one side, at least 0.15 m off the centre line.

The frame, the cylinders and the footplate are wider in x, so they stay. Meshy also painted the wheels onto the frame
plates behind them. The side-facing faces there (below 0.80 m, |x| > 0.15, |z| < 2.25) are baked a flat frame black.
The counts are in `fit.route_loco`.

## The locomotive fit

The old engine is `Excursion engine` in `Authoring/starfall_express.py`, `build()`. That function loads
`Tripo/Starfall-Locomotive.glb` through `meshio_cabaret.import_feature(kind='express')`, which scales the mesh to 5.55 m
over its longest side with its base at 0. It then cuts the mesh below 0.925 and lifts it 0.022. The engine root is at
z0 = 0.174, which is rail top: the drivers have r 0.441 and their centres are at z0 + 0.441. From the Tripo bounds
(1.0 × 0.341 × 0.581), the box is 5.55 m long, 1.895 m wide and 3.246 m from rail top to the chimney top.

Cross-checks:
- `Mod/TrainVisuals.cs` puts the chimney exhaust at (0, 3.39, −1.29).
- `Mod/ExcursionTrain.cs` has the colliders: the body is 1.40 × 1.68 × 4.97 at (0, 1.08, −0.24) and the cab is
  1.43 × 1.03 × 1.50 at (0, 2.12, 1.59).

route_loco is scaled uniformly by min(5.55/L, 1.895/W, 3.246/H) = 5.796, which is limited by length. That gives
5.55 long × 1.70 wide × 2.73 high, with its base centre at rail top. **Its chimney end faces +Z, but the old engine's
chimney end is at its local −Z.** To drop it into the engine's place, give it a 180° yaw. Its own wheels are deleted
(see above), and the game draws the animated wheels and side rods.

## Sources

The models are Meshy text-to-3D, PBR, 2k, with one material each. The prompts are in `manifest.json` next to the GLBs
and are copied into `RouteModels.json` under `prompts`.

## Sounds (route pass 2)

`sounds/gen.sh` asks Unity AI (ElevenLabs Sound Effects V3, through the Unity CLI wrapper in the operator's
unity-ai-trial checkout) for five sounds; each call leaves its provenance sidecar `sounds/*.unityai.json` (40 points
in all). The runtime copies are `Audio/route-*.wav` (mono 22.05 kHz 16-bit, leading silence trimmed, peak-normalised to
-3 dBFS with ffmpeg): `route-coin-reward` (the thrower's coin), `route-cord-pull` (the whistle cord), `route-mail-grab`
(the bag off its hook), `route-sleigh-bells` (the sleigh at the level crossing), `route-fox-bark` (the fox). The level
crossing rings the estate's own `Audio/crossing.wav`.
