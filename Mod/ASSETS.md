# Starlight Cabaret — asset provenance and AI disclosure

**AI-generated content.** This mod contains assets made with generative AI tools.

## The author's statement (redos7, 16 Dec 2026)

- **3D models** were generated with **Meshy** and **Tripo**.
- **Sounds** were generated with **Unity AI** (Unity's generative audio tools).

This is the author's own statement about how the assets were made.

## Package icon

OpenAI ImageGen created the illustration in `Mod/icon.png` using the project's cover art (`hero-wide.jpg` and `hero-portrait.jpg` in `ServerHost/web/assets/art/`) and costume portraits (`Mod/HostSuits/portrait1.png` through `portrait3.png`) as references. The three robots wear the Angel, King and Demon costumes.

## Garden of the First Sun

The tree, bridges, night sky, flowers, animated Firebird and costume are original procedural models. The authoring scripts are `Authoring/dawn.py`, `dawn_bird.py` and `firebird_suit.py`. Blender renders the wardrobe portrait with `firebird_portrait.py`. The garden uses the existing Still Water and High Road shaders. The five bell tones and the bird's music are synthesized in `Mod/DawnSound.cs`.

## Kuzma and Varya’s postcard

`Mod/Places/KuzmaAndVarya.jpg` is an original illustrated winter postcard generated with OpenAI ImageGen. The project’s Alba and Bram costume renders supplied the robot silhouettes. Kuzma wears a railway cap and Varya carries a lantern outside the hut. The loose card and the reading panel use the same image.

## Grinch costume

`Authoring/ChristmasWardrobe/grinch.py` builds the wearable geometry in Blender using a user-supplied image of the 2018 character as a visual reference. The menu portrait and gallery card show the exported costume fitted to the game avatar.

## Cat biscuit

`Mod/CatTreatArt.cs` generates the fish-shaped biscuit mesh and its baked crust texture at runtime. The market icon and the feeding animation use the same model.

## Portable bonfire

`Mod/BonfireArt.cs` generates the stone ring, logs, coals and surface textures at runtime. The shader source and Windows bundle builder are in `Authoring/Bonfire`. The fire uses the estate’s existing flame, smoke, spark and crackling sound effects.

## Estate ambience

`Authoring/Foley/cavern.py` synthesizes the two original 24 kHz PCM loops
`Audio/foley-tide-air.wav` and `Audio/foley-tide-glass.wav` from filtered noise and
tuned partials using the Python standard library. No external samples are used.

## Quest sound in 2.33.1

The four `Audio/quest_*.wav` scores and the three `Audio/foley-choir-*.wav` cues are original synthesized recordings.
The scores in `Authoring/quest_music.py` use Python and NumPy. The percussion and response cues in
`Authoring/choir_cues.py` use Python’s standard library. Both scripts render directly to PCM without external samples.

## Notification cards

`Authoring/notice_chimes.py` synthesizes the four `Audio/foley-notice-*.wav` chimes with the Python standard library.
`Authoring/notice_art.py` draws `Authoring/NoticeArt/*.svg` and renders them to `Mod/NoticeArt/*.png` with headless Chrome.
The engine, wheels, steam, glow and clock hands are the loading screen's (`Mod/LoadingArt/`), and the wagons share its chassis.
The semibot and the lettering are the game's own, looked up at runtime. No external samples or images are used.

## The prison

`Authoring/prison/room.py` and `bake.py` build and light the mine (`Map/Prison.glb`) in Blender with no outside models.
The Nutcracker and the Mouse King (`Mod/Prison/*.bin`) are 3D models made with Tripo through Unity AI from drawings made with
Unity AI (`gpt-image-2-6-flare`); `Authoring/prison/characters.py` cuts and rigs them. `Authoring/prison/sounds.py` cuts the
14 `Audio/foley-prison-*.wav` from Unity AI takes. The records are in `Authoring/prison/sources/` and `Authoring/Foley/Takes/`.

The digging in it (`Map/PrisonMine.glb`, `Map/PrisonDeep.glb`) is built, lit and baked by `Authoring/prison/dig*.py` in Blender: rails,
cart, hoist, shelf, the four walls, the heart of the mountain, lumps, crystals, shining coal, the three better picks, key, spoon, sprats
and four of the Mouse King's crowns are modelled there by hand. Eleven finds come from 3D models made with Meshy (text to 3D,
`meshy-t2.5`), baked again into the mine's own sheet: amber, bauble, tin soldier, bell, mitten, gingerbread, horseshoe, skate (its blade is
made by hand), star and two crowns (forks, forest). Their reduced sources, task ids and prompts are in `Authoring/prison/sources/finds/`
(`tasks.json` also lists the eight Meshy models that are not used).
The sounds of the digging (`Audio/foley-prison-blow*`, `tap`, `fall`, `crumbs`, `load`, `roll`, `stop`, `tip`, `collapse`, `tremble`) are cut and laid
together by `Authoring/prison/dig_sounds.py` and `dig_more.py` from ElevenLabs Sound Effects V3 takes made through Unity AI
(`Authoring/Foley/Takes/mine-*.wav`, a record beside each) and the project's older takes. `step-1` to `step-8`, `clean`, `glint-find`, `hum`,
`charged` and the notes in `collapse`, `pick-1` to `pick-3` and `heart` are synthesised there.
The work tune (`Audio/foley-prison-tune*.wav`) was composed for the mod and is synthesised by `Authoring/prison/dig_tune.py`, with no samples.

Visits and dice (`Map/PrisonLife.glb`): dice box, dice, cup, hatch shelf, the guests' door, the biscuit tin and the gingerbread men are modelled, lit
and baked by `Authoring/prison/life.py` in Blender, with no outside models or pictures. Their sounds (`Audio/foley-prison-dice-*`, `hatch-*`, `bite-*`,
`robe-*`, `cloth-*`, `visit-door`) are cut and laid together by `Authoring/prison/life_sounds.py` from ElevenLabs Sound Effects V3 takes made through
Unity AI (`Authoring/Foley/Takes/life-*.wav`, a record beside each) and the project's older take `bite.wav`; box, tin, thumps and dust are synthesised there.

The way out (`Audio/foley-prison-scoop-*`, `toss-*`, `tug-*`, `stoneout`, `board`, `through`, `draught`, `under`, `burst`, `alarm`, `whistle-*`) comes from the
same script: `Authoring/Foley/Takes/escape-*.wav` (Unity AI, ElevenLabs Sound Effects V3, a record beside each), the older takes `bronze.wav` and
`mine-coal-c.wav`, and synthesis; `bauble-*` is synthesised alone.
Its models (`Map/PrisonEscape.glb`, `Map/PrisonDrift.glb`) are made by `Authoring/prison/escape.py` and `drift.py` in Blender, the picture of frozen earth by
`Authoring/prison/earth.py` (NumPy); no outside models or pictures.

Two more ways out (`Map/PrisonWays.glb`, `Map/PrisonYard.glb`): the shelf that swings, boards, nail, cleft, cellar, coal cover, truck, tunnel, cellar door
and siding are modelled, lit and baked by `Authoring/prison/ways.py` and `yard.py` in Blender, with no outside models or pictures.
The grain of the chalk strokes (`Mod/Prison/ChalkGrain.png`) is computed by `Authoring/prison/chalk_grain.py` (NumPy).
The block for two, its wedge, slate, chalk and rag and the big finds behind the block (`Map/PrisonDuo.glb`) are made the same way by `Authoring/prison/duo.py`.
Two parts of them come from 3D models made with Meshy (text to 3D, `meshy-t2.5`), baked again into the file's own sheet: the rocking horse (its runners are
made by hand) and the skating pair of the music box. Reduced sources, task ids and prompts: `Authoring/prison/sources/big/` (`tasks.json` also lists the
two horses that are not used).
Their sounds (`Audio/foley-prison-shelf-*`, `nail-*`, `board-off-*`, `cleft`, `hatch-bang`, `ride-*`, `hoist-stop`, `truck-bump`, `wedge-*`, `dzing-*`, `grind`,
`blockcrack-*`, `blockfall`, `box-wind`, `horse`, `shipbell`, `chalk-*`, `rag`) are cut and laid together by `Authoring/prison/ways_sounds.py` from ElevenLabs
Sound Effects V3 takes made through Unity AI (`Authoring/Foley/Takes/ways-*.wav`, `ride-*.wav`, `duo-*.wav`, a record beside each) and older takes of the
project, with synthesis. `box-tune` (the work tune's own melody), `box-end`, `bigfind`, `star-switch`, `horn-1` to `horn-3` and `chalk-end` are synthesised alone.

What one grows into in the mine (`Map/PrisonGrowth.glb`: charms, workbench, the pick of the heart, lamp, firecracker, canary, what the cart grows) is modelled,
lit and baked by `Authoring/prison/growth.py` in Blender, with no outside models or pictures. Its sounds (`Audio/foley-prison-canary-*`, `charm-ring`, `charm-tick`,
`cart-bell-*`) are made of tones by `Authoring/prison/growth_sounds.py` (NumPy); nothing in them is recorded.

The prisoner's robe (`Mod/HostSuits/suit5.bin`, `tex-5`, `digits.png`, `Map/PrisonBauble.glb`) is sculpted, painted and rigged by
`Authoring/ChristmasWardrobe/prisoner.py` after a drawing made with an image model; the drawing itself is not in the mod. The digits are set in
PT Sans Narrow Bold (SIL Open Font License, `Mod/FestiveFonts`), rounded and distressed.

## What the repository's own records show

The repository keeps provenance records for part of the assets. They cover fewer files than the statement above, so the
numbers here are what the records cover, not more:

- Models: 94 model files (GLB) are embedded in the DLL. `Authoring/README.md` lists 17 Tripo task ids (plus one study),
  and `Tripo/` holds 22 original Tripo exports. One model (the shop cat) has a Unity AI record that names Meshy
  (`Mod/Grounds/StallCat.glb.unityai.json`, model `model3d-meshy-7-5-text-to-3d`). The venue, the estate, the quest
  wings and the costumes are put together by the repository's own Blender/Python scripts (`Authoring/`) around those
  generated props.
- Sounds: The mod embeds 365 WAV files from `Audio/` and a joining sound from `Mod/JoinArt/`. 7 have a Unity AI record next to them (`Audio/*.unityai.json`), and
  79 more Unity AI source takes live under `Authoring/*/`. Unity AI made them with ElevenLabs sound and music models
  (`elevenlabs-sound-effects-v3`, `elevenlabs-music-v2-5`). Other sounds, including footsteps and some effects, have
  no per-file record.
- Images: the mechanical stationmaster figure's picture (`Mod/Quest/stationmaster.bin`) was made with Unity AI
  (`gpt-image-2-6-flare`). The other 106 embedded PNGs (procedural surface textures, fire, sky, loading-screen and
  menu art, costume portraits) have no provenance records. The author's statement does not cover them.
- Fonts: eight Google Fonts under the SIL Open Font License 1.1, unmodified. Full texts are in `LICENSES-fonts.txt`.
- Not embedded: films, film posters and YouTube videos on the stage screen. The event server you connect to fetches
  those at run time, and its operator is responsible for them.

## Attribution

- Some models were created with [Meshy](https://www.meshy.ai/). Meshy asks free-plan users to credit it, and outputs
  made on a free plan are under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- Some models were created with [Tripo](https://www.tripo3d.ai/).
- Some sounds and one image were created with Unity AI (ElevenLabs and OpenAI image models through Unity).

The terms of those services apply in addition to the MIT licence (see `LICENSE` and `THIRD_PARTY_NOTICES.md`).
R.E.P.O. and its assets belong to semiwork and are not covered by anything in this package.

## Midnight Chimes

The clock plaza, snowy skyline and ticking parcel are original procedural meshes. Rebuild with `python3 -B Authoring/midnight_chimes.py` (uses `midnight_geo.py`). The second hand and shell trajectories are drawn by MidnightDial and MidnightSky. MidnightSound composes the bells, clockwork and New Year waltz at runtime. The uniform and portrait are made by `Authoring/nutcracker_suit.py` and `Authoring/nutcracker_portrait.py`. The older midnight train still uses its own `Authoring/midnight.py`.

Rebuild the enamel and uniform shaders from the repository root with `python3 Authoring/Midnight/build.py /path/to/Unity`. Use the Unity 6000.3.28f1 editor executable with Windows Mono build support. A temporary Built-in Pipeline project produces `Mod/Midnight/midnight-d3d11` and `build.json`. Packaging checks the editor version and hashes of both shader sources, the editor script and the bundle.

ClockEnamel reads the material number from the first UV channel and emission from vertex alpha. It shares one clipped planar reflection across the dial, limited to half the camera resolution and 896 pixels wide. MidnightLight releases the render target on exit. Sentinel uses the same hand phase and the positions and colours of the fireworks. The existing StillLand and costume materials remain available if the new shaders cannot load.
