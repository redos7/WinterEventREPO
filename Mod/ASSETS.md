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

## Дед Мороз and Снегурочка

`Authoring/ChristmasWardrobe/frost_moroz.py` and `frost_maiden.py` sculpt both costumes with numpy: cloth hung by the project’s own solver, needlework, fur, hair and ice drawn by code. The reference is a concept drawing made for this project. Meshes, atlases and portraits are in `Mod/HostSuits` (`suit6`, `suit7`), the painted sources in `Authoring/HostSuitShader/Tex`.

## Cat biscuit

`Mod/CatTreatArt.cs` generates the fish-shaped biscuit mesh and its baked crust texture at runtime. The market icon and the feeding animation use the same model.

## Sky lantern, golden fountain, glasses of the year and postcard

`Authoring/StallShow/models.py` models all four (`Mod/StallShow/show.bin`) with NumPy in Blender. Blender’s cloth simulation crumples the lantern’s paper.
No outside models are used. `Authoring/StallShow/paint.py` draws the lantern’s skyline and stars, the fountain’s label and the card’s inside, back and
gold foil as SVG, sets them with headless Chrome in the open fonts of `Mod/FestiveFonts`, and computes the paper fibres, creases and normal maps with NumPy.
The shaders are in `Authoring/StallShow/Assets`; `build.py` bakes the Windows bundle.
All of them bear a year, and the one they are made with is 2027. Any other (2000 to 2099) is laid over them in the game: `Authoring/StallShow/year.py` makes the
digits of each lettering and the places without them (`Mod/StallShow/year.jpg`, `year-ink.bin`, `year.json`) from the same scripts and open fonts, the glasses’ digits
are bent along lines of `models.py`, and `ci/year-tests` holds the result against sheets and models made with that year in one go.

The six cover pictures (`Authoring/StallShow/covers`, cut to `Mod/StallShow/card-1.jpg` … `card-6.jpg`) are illustrations generated with OpenAI ImageGen
(`gpt-image-2`). The references were the project’s own pictures from `ServerHost/web/assets/art`.

`Authoring/StallShow/sounds.py` makes the twelve `Audio/show_*.wav`. `show_warm`, `show_rain`, `show_burst`, `show_dies`, `show_on`, `show_neon`,
`show_digit` and `show_pen` are synthesized. `show_open` and `show_go` also use the project’s take `stall-paper-rustle.wav`, `show_leaf` and `show_shut`
use `foley-page.wav`, and `show_leaf` uses `winter-room-paper.wav`.

## Soap bubbles and glass tree baubles

`Authoring/StallShow/baubles.py` builds the eight bauble forms, cap, ribbon, soap ring and flask (`Mod/StallShow/glass.bin`) from distance fields and
curves with NumPy, with no outside models. The bubbles are made at run time. `Authoring/StallShow/paint.py` grows the ice flowers (`Mod/StallShow/frost.jpg`).
The names on the baubles are set at run time in Marck Script (SIL Open Font License, `Mod/FestiveFonts`).

`Authoring/StallShow/sounds.py` synthesizes `Audio/show_dip.wav`, `show_puff`, `show_breath`, `show_plop`, `show_stand`, `show_tinkle`, `show_ting`,
`show_hang` and `show_crash` without recordings.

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

## Treats of the New Year stall

The mandarin with its peel and segments, the fortune cookie with its slip, the rooster lollipop, the sushki and the chestnuts in their paper bag (`Mod/Goods/goods.bin`) are original shapes, computed from distance fields and folded sheets by `Authoring/Goods/models.py`; no scan, no photograph and no generated model is in them. Their surface sheets (`Mod/Goods/*.png`) are painted by rule by `Authoring/Goods/sheets.py`, the print on the bag among them (its letters are set in Georgia). The twenty `Audio/goods_*.wav` are synthesised by `Authoring/Goods/sounds.py` from noise and small resonances. Rebuild all three with `python3 Authoring/Goods/build.py art` and `python3 Authoring/Goods/sounds.py` (numpy, scipy, Pillow).

Their shaders (light through peel, pulp, sugar and paper) are built with `python3 Authoring/Goods/build.py bundle`, Unity 6000.3.28f1 with Windows build support, into `Mod/Goods/goods-d3d11`; `Mod/Goods/build.json` names the sources. `build.py look` draws stills with the same shaders and the mod's own `GoodsModels.cs`.

The 64 fortunes (`Mod/GoodsFortunes.cs`) were written for the estate, in Russian and English.

## The guests' own fireworks

The Roman candle, the five rockets, the fire wheel on its post, the box of 36 and the little foot for hard ground (`Mod/Fireworks/fireworks.bin`) are modelled by rule in `Authoring/GuestFireworks/models.py` with the geometry kit of the stall's other show pieces; no scan and no generated model is in them. The pictures on their labels (`Authoring/GuestFireworks/labels/*.jpg`) were drawn by an image model (OpenAI `gpt-image-2`) after our own descriptions; `Authoring/GuestFireworks/labels.py` sets frames, names and small print round them in the mod's open fonts (Ruslan Display, Lobster) and works out where the ink is gold (`labels.jpg`, `labels-f.jpg`, `labels-n.jpg`). The twenty-three `Audio/salute_*.wav` are synthesised by `Authoring/GuestFireworks/sounds.py` from noise, tones and small resonances; nothing in them is recorded.

What is seen in the sky has no pictures at all: `Authoring/GuestFireworks/Assets/Salute*.shader` work out every star, tail, spark, feather and fold from the room's clock. They are built with `python3 Authoring/GuestFireworks/build.py /path/to/Unity` (6000.3.28f1 with Windows build support) into `Mod/Fireworks/fireworks-d3d11`; `Mod/Fireworks/build.json` names the sources.

## The guiding star and the call

The star, its footsteps of light, the ring round a friend and the hand bell with its handle and ribbon are made in code (`Mod/GuideLook.cs`, `Mod/GuideStar.cs`); nothing is imported. Their shaders are in `Authoring/GuideStar/Assets`; `python3 Authoring/GuideStar/build.py /path/to/Unity` (editor 6000.3.28f1 with Windows build support) bakes them into `Mod/GuideStar/guide-d3d11`. The three sounds (`foley-callbell`, `foley-guidechime`, `foley-guideway`) are reckoned by `Authoring/GuideStar/sounds.py` from the modes of a small bell and of glass; no recording and no generator is behind them.

## The great tree outdoors

But for the fourteen glass figures nothing here comes from an image generator, and nothing from outside. `Authoring/GreatTree/needles.py` draws the needle sheet (`Mod/GreatTree/needles*.png`) needle by
needle from one seed. Boughs, bulbs, wires, the oak stage, presents, star, baskets and ornaments are grown by rule in `Mod/GreatTree*.cs`; `Authoring/GreatTree/solid.py`
writes what of it is solid (`Server/data/great_tree.json`, read by the world and the mod). The shaders are in `Authoring/GreatTree/Assets`; `build.py` bakes the Windows bundle.

The fourteen blown glass figures (`Mod/GreatTree/toys.bin`, `toys.jpg`, `toys-n.jpg`) were designed for the estate on one drawing, `Authoring/GreatTree/toys/sheet.png`, made with OpenAI
`gpt-image-2` after our own description, without any reference picture. No generated or scanned model is in them: `Authoring/GreatTree/toys/toys.py` cuts each out, fills its outline
with air as a glass blower's mould of two halves does, turns balls, icicle, balloon, caps and loops, and lays the drawing on them. Cut drops, pearl chain, velvet ribbon and stained lanterns are made by rule
in `Mod/GreatTreeToys.cs` and `Authoring/GreatTree/Assets/TreeToy.shader`.

`Authoring/GreatTree/sounds.py` makes `Audio/tree_tenth.wav` and `tree_basket.wav` with the tools of the stall's show pieces; all are synthesised, no recording is used.

The count, the finale and the small show (`Mod/GreatTree/tree_*.wav`, stereo, 48 kHz) are a piece of our own for orchestra and glass: `Authoring/GreatTree/finale_music.py` renders it, with the
bells, the room and the blow of `count3.py`; `finale_sounds.py` cuts it to the tree's timetable and makes the hush, the lever and the small show. The orchestra's instruments are the sound font
MuseScore_General (MIT licence): FluidR3, Copyright (c) 2000-02 Frank Wen; FluidR3Mono, Copyright (c) 2014-17 Michael Cowgill; adaptation for MuseScore_General, Copyright (c) 2018-19
S. Christian Collins; Temple Blocks, Copyright (c) 2002 Ethan Winer; Drumline Cymbals, Copyright (c) 2016 Michael Schorsch. Only sounds rendered with it are shipped, not the font. No voice, no words, no known tune.

## The living fox

The sculpt is a generation of our own by Meshy 7.5 through its API (30 credits) from three reference pictures made with OpenAI ImageGen after the estate's earlier sleigh fox. Mesh, eyes, lids, mouth, teeth, collar, bell, skeleton and the lie of the fur are fitted by `Authoring/fox/build.py` into `Mod/Grounds/Fox.glb`; the hairs (`Mod/Fox/strands.png`) are computed. Her voice (`Audio/fox-*.wav`) is synthesised by `Authoring/fox/voice.py`, without any recording. The shaders in `Mod/Fox/fox-d3d11` are built from `Authoring/fox/Shaders`. Hashes and steps: `Authoring/fox/README.md`.

## The bar (cocktails, tools, sounds, the bartender)
- Ten glasses, their garnish, the tools in the bartender's hands: arithmetic at run time (`Mod/CocktailShapes.cs`, `Mod/BarMix.cs`), no model files.
- Drinks, mist and flame: our own shaders (`Authoring/Cocktails/Assets`, built by `CocktailBundle`), after the idea of the sparkling wine's bottle.
- 22 sounds `Audio/bar_*.wav`: synthesised by `Authoring/Cocktails/sounds.py`, no recordings.
- Outfits `BartenderBlack`, `BartenderWine`: built in Blender by `Authoring/ChristmasWardrobe/staff_bartender.py`.

## The bar «Полярная звезда»

Everything of the bar is original and made by the scripts in `Authoring/Bar`; no generated model, picture or recording is in it.

- Measures, colliders, seats and lamps: `plan.py` writes `bar.json` (the same file is read by the server, `Server/data/bar.json`). Run it after every change of a measure.
- Shapes: `shapes.py`, `room.py`, `goods.py`, `outside.py` (arithmetic only: lathes, mouldings, boxes). The neon «Бар» in the passage is traced from the letters of Marck Script.
- The sign over the back bar bears the server's name (the one the lobby shows), so it is not among the packed shapes: `script.py` traces the middle line of 407 letters of Marck Script, with their widths and pairs, into `Mod/Bar/script.bin` (44 KB); `Mod/BarScript.cs` lays a name out and bends the tubes when the bar stands or the name changes. `ci/sign-tests` checks it and writes signs that `still.py` can draw (`SIGN=a.sign`). The light on wall and beam stays the one baked with «Полярная звезда».
- Light: `ray.py` works it out for every corner (straight from the lamps, then thrown back twice); `pack.py` writes `Mod/Bar/bar.bin`, `round.jpg` (the room all round, for reflections), `sheet.jpg` and `ferns.png`.
  `verify.py` finds faces that look the wrong way, `still.py` draws stills without Unity.
- Labels, menu, dials and frost: `sheet.py`. All names on labels are invented. The eight framed photographs are toned prints of this project's own published pictures (`Map/*.jpg`, `Map/Starlight-Cabaret-Depot.png`).
  Fonts: those of `Mod/FestiveFonts` (SIL Open Font License 1.1).
- Shaders: `Authoring/Bar/Assets`, built for Windows/D3D11 with `python3 Authoring/Bar/build.py /path/to/Unity` into `Mod/Bar/bar-d3d11`.
- Music (`Mod/Bar/lounge-1.ogg`, `-2`, `-3`, played one after another by `Mod/BarMusic.cs`), not ours:
  - "Cool Vibes" Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License, https://creativecommons.org/licenses/by/4.0/
  - "Bossa Antigua" Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License, https://creativecommons.org/licenses/by/4.0/
  - "Vibing Over Venus" Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License, https://creativecommons.org/licenses/by/4.0/

  Changed: the silence at the ends cut, the level evened, re-encoded; in the game they fade in and out.
- The record of our own (`Mod/BarRecord.cs`) is an original piece, made by the program; it plays when none of those files is in the package. The other sounds in the bar are recordings the mod already has.
