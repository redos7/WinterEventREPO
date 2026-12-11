# Market stall 2.25 (procedural)

`blender -b --python Authoring/stall225/build_stall.py -- --old <2.21 MarketStall.glb> [--out Mod/Grounds] [--previews DIR]`
(Blender 5.3, Cycles CPU, about 2 min). `--old` is only read for the lantern's glass and flame meshes (their UV/ramp
conventions are what `Mod/MarketStallLife.cs` expects); take it from git: `git show 09800d0:Mod/Grounds/MarketStall.glb`.

* No generated or third-party parts: every piece is a box, beam, lathe or icosahedron in the script, each with a
  procedural Cycles material (wood grain with edge wear, striped canvas, shingles, snow, ice, iron, brass, enamel,
  painted panels, goods). One 2048 atlas = baked colour x ambient occlusion; the 512 linear finish map (R=A metal /
  smoothness for Unity, G/B for glTF) is baked from per-material metal/roughness and embedded like
  `shop220/stall_finishes.py` does. **Do not run `shop220/stall_finishes.py` on this model**: its colour thresholds
  belong to the 2.21 atlas.
* Meshes: `MarketStall` (body, mesh 0, one material), `stall_bell` (swings on a sale), `stall_bulbs` (garland,
  extras `bulbs` = bulb centres in Unity measure), `stall_flame`, `stall_glass`. Markers: `lantern_light`,
  `samovar_steam`, `sign_face`, `menu_face`, `bell_ring`.
* Kept from 2.21: footprint (hut 3.0 x 1.9 m, counter 3.0 x 1.04 m, top exactly 0.75 m), the serving points, the
  display rack's place (`FestiveShop.RackOnCounter`), the menu board's place and size. Moved: lantern (left front
  post), samovar (-0.95, 0.80 behind the counter's front), sign (front gable, 1.36 x 0.34 m face).
* Colliders: `Server/export_map.py` (hut to 2.30 m, six roof steps, two counter posts, crates, easel), regenerated
  with `python3 Server/export_map.py . --props-only`.

## Pass 2 (2.25): generated goods, physics, glow

`blender -b --python Authoring/stall225/build_props.py -- --meshy <dir> [--meshy <dir> ...] (every folder holding a source: the stall225 batches plus the older ones with storm_lantern.glb and firewood_stack.glb) [--previews DIR] [--stall Mod/Grounds/MarketStall.glb]`
(about 3 min). Sources are Meshy text-to-3D models (prompts and task ids: `props-sources.json`; Meshy's GLBs are not shipped,
the storm lantern and the woodpile come from the earlier batches 1 and 7). Each is set upright, scaled to its real height,
decimated to its budget (100-1,500 triangles) and baked from the full original into one 2048 atlas (colour x AO) plus a 512
finish map; repeated goods share their part of the atlas. Output `Mod/Grounds/MarketStallProps.glb`, nodes listed in the
script's docstring; it is put on the stall's model with no transform by `Mod/StallDressing.cs`.

* `build_stall.py` now leaves the shelves, the counter's back strip and the hanging goods to the props file, bakes the
  light of the stall's own lamps into an emissive map (`glow_bake`, 1024, plus a little moonlit fill) and keeps the icicles
  as four nodes `stall_icicles_0..3` (a hit knocks a group off; they grow back).
* The chalk easel now faces the menu's normal (its lettering used to cut through the board's left half).
* Server props (`Server/data/props.json`, kinds `stall_*`): the hand bell, the cocoa tin, two mugs on the counter's ends,
  two logs by the woodpile (boxes: a lying cylinder rolls). `tidy.rs` returns them half a minute after they were left.
* Sounds: `Audio/stall-*.wav`, Unity AI (ElevenLabs SFX v3), sidecars in `sounds/`; peak-normalised and trimmed with ffmpeg.
