# Model source

Open Map/StarlightCabaret.glb in Blender or any glTF 2.0 editor. Scene units are metres. The source contains named room groups, instanced chairs, tables, place settings, portable parcels and punctual lights. All mesh and material data is embedded. The collision descriptions and interaction positions are stored in the glTF scene extras. The game plugin reads those extras directly.

The original Tripo exports are in Tripo/. Each contains a baked colour atlas. UV seams and source normals are preserved when importing. The thirty chairs share a 3,774-triangle mesh and the twelve tabletop candles share a 4,553-triangle chamberstick mesh. Short connected edges are collapsed in local space while UV islands remain separate. The press, sleigh, locomotive, telescope and carousel keep their original Smart Mesh silhouettes.

| Prop | Tripo task |
| --- | --- |
| Starfall Nordmann fir | b9297345-d5a7-41c6-8ef1-4125c7e43267 |
| Starfall full-size steam locomotive | 1ec6f5ae-c236-45cc-8557-4f7cdbd2c14f |
| Frostline iced cedar | 45211d24-ceb5-4f6f-9def-0ddf57108b53 |
| Frostline silver birch | b3945185-6aa4-4a3b-a675-d25b676b073f |
| Midwinter brass chamberstick | 699d69e9-a4c0-4289-93f3-560b025b2995 |
| Carved stone fireplace | 61a25ac5-a4b3-43ad-8966-a24587e6fa51 |
| Cabaret chair, repainted | b45aed73-7cef-438e-a0ed-475f5b4f81b8 |
| Earlier table lantern | e4f5460e-9ca8-4889-b00d-279bb1aced57 |
| Parcel sleigh | 866e81a2-238a-41b1-887a-0bef05cea55e |
| Ticket press | 44f47238-20f3-46ce-a6d3-5ff17269ede0 |
| Winterglass miniature locomotive | d37aee8c-7a1b-4552-a348-639cf4400f42 |
| Telescope | 5ee11b5b-f2c5-4a84-9151-c53396531995 |
| Music-box carousel | ffb12516-09cd-4030-86e9-61485f834991 |
| Stage ribbon microphone | 7e600d89-37f5-4e99-b32e-d228f81fc4b1 |
| Earlier decorated fir | 5ff5244c-8542-4877-85c1-d05811fa9f1b |
| Three-shade chandelier | d0316b93-eeb0-4652-808e-7d3f76f65fe7 |
| Open excursion wagon | c28e81a3-b829-4050-835c-16ddee98916b |

The editable kit also includes the first enclosed carriage study, Tripo task 7e9259b7-3810-4418-8a20-65961ab6bdaa. The open wagon gives all four riders a view of the grounds.

The estate has 1,914.5 m² of modeled floors and courtyard. Authoring/winter_estate.py builds the south wing, snowy grounds and skyline. Authoring/midnight_post.py builds the archive and observatory. Authoring/winterglass.py builds the four-room station, signal apparatus, moving railway and keeper’s snowglobe. Authoring/event_clips.py adds seven standalone glTF clips for the chest, telescope, meteors, encore, railway departure, wind-up village and working light path. In R.E.P.O. the mod drives those props from room state and moves the lost-luggage collider with its screen. The GLB extras contain collision sizes, thirty arrival slots and all interaction coordinates.

Run from the source folder using Python 3:

    python3 Authoring/build_hall.py
    python3 Authoring/verify_map.py
    python3 Authoring/verify_surfaces.py

To build the plugin with a .NET SDK capable of targeting netstandard2.1:

    dotnet build Mod/StarlightCabaret.csproj -c Release -p:GameManaged="/path/to/REPO_Data/Managed" -p:BepInExCore="/path/to/BepInEx/core"

The generated DLL embeds the map. The mod does not distribute any game assemblies. The preview images are offline renders of the generated geometry. The station previews show the train in transit and the icehouse signal aligned. The layout is a roof cutaway. The game adds moving snowfall, chimes and the fireside toasting fork.

Authoring/express_yard.py builds the exterior rail yard beyond the east gate in the garden. The full-size engine has its own Tripo bodywork. Authoring/starfall_express.py clips the fixed undercarriage and fits articulated spoked wheels, coupling rods, a pilot, coach lamps and a wreath. Mod/ExcursionTrain.cs assembles the engine, coach and headlight as a driven rigidbody and a separately guided passenger carriage. The host applies traction and braking forces, and peers receive timed motion samples. Four rider berths use room property compare-and-swap to resolve simultaneous boarding. TrainSounds.cs plays the recorded rolling loop and whistle, with short Unity AI recordings as backups. The cabaret runner uses adjacent polygons for the inlays and the stage is a single stepped shell. The painted hero meshes undergo coplanar overlap trimming during import.

The Frostline Circuit shares a closed, graded centreline between the track mesh and both train bodies. The route includes a station straight, a snow cutting, a trestle above Glasswater Creek and the northern birch grove. Each fire and candle has an animated wick- or ember-anchored mesh. The tree lights run on eight emissive circuits. The sky uses a camera-centred star field with twelve independently animated banks, drifting aurora and cirrus layers, and an opaque, closed lunar mesh. Authoring/starfall_route.py builds the snow shed, ice arcade and bell crossing. Mod/CabaretLevel.cs registers the dedicated level. CabaretCartography.cs creates the native handheld map floor markers, rail outline and room volumes.

## Sound editing

The 13 stereo takes in `AudioSources/` include their original Unity AI JSON metadata. All were generated in Unity 6.6 with ElevenLabs Sound Effects V3. Run `python3 Authoring/prepare_audio.py` to rebuild the mono 44.1 kHz PCM16 assets. The 43 footsteps cover oak, snow, gravel, ice, wool carpet and ceramic tile. The other nine files in `Audio/` are three loops (fire, rolling train and background music), the train whistle, the crossing bell and four pitched handbell notes. The Join button reads its chime from `Mod/JoinArt/JoinChime.wav`.

The handbell take has a dominant frequency of 1581 Hz. The export tunes it to the four pitches used by the game (392, 494, 587 and 784 Hz). The crossing uses one separate strike played at three speeds. The shorter train whistle and exhaust are fallbacks only.

The 16-second preview in `UnityAI-Soundcheck.wav` plays the carpet and tile steps, the four handbell notes, the three crossing pitches and the Join chime.

## Christmas player presets

The 43 GLBs in `Players/Christmas/` contain the authored wearables. Each node's `extras.cosmeticParent` names its moving attachment on the R.E.P.O. player. The nodes have rest-pose translations for viewing the whole outfit in a glTF editor, and the mesh coordinates are local to each attachment. The plugin uses the live player's shell, eyes and limbs. Each outfit shares a color palette and a metallic/roughness palette across its five standard sockets. Luminous details use an emissive palette.

Rebuild the models with Blender 5.2 from the project root:

    blender -b --factory-startup --python-exit-code 1 -P Authoring/ChristmasWardrobe/build.py

Append character names after `--` to export specific costumes, for example `-- Noel Yelena`. The fitting renderer in `Authoring/ChristmasWardrobe/preview.py` accepts `--collection winter` for Otto, Finn, Lumi and Alba, or `--collection christmas-eve` for Noël and Yelena. Use `--collection guests` for the five 2.24.0 guest costumes. Export those models with `-- Mochi GingerSnap Spruce Cocoa Bandit`. The `ladies` collection uses `-- Pippa Odette Marta Vesper Belle` in preset order. The second row uses the `social` collection with `-- Kitty Pixie Ruby Cleo Nyx`. Both rows keep the native eyes and leg movement. Paired hinges use indices 0 and 1, and Belle’s horses use 0 through 3 to time their rise and fall. Their emissive triangles use dedicated shaders under `Authoring/FestiveShaders/Assets`, with the regular lamp pass as a fallback. Rebuild the bundle with `python3 Authoring/FestiveShaders/build.py` using Unity 6000.3.28f1 with Windows Mono support. Staff collections `dj`, `operators`, and `hosts` add six role-only costumes each (see `ChristmasWardrobe/STAFF.md`). The Blender renderer can generate a studio contact strip with `--portraits`. Use a separate `--output` for that strip to keep the in-game portraits intact.

The menu and roster use the same 43-tile `Players/Christmas/SkinPortraits.png`. To recapture it, include `ChristmasWardrobe/FittingPortraits.cs` in the offline player probe. Allocate a readable RGB24 atlas measuring 128 × preset count in width and 128 pixels in height, without mipmaps. For each preset in saved ID order, call `CabaretFittingPreview.Show`, allow two frames for the rig and shaders to settle, then set the rig yaw to −9° and render the fitting camera. Read the full 384 × 400 target into a readable RGB24 texture and call `FittingPortraits.Capture(camera, rig, frame, atlas, preset)` before turning or stepping. After all presets, call `atlas.Apply()` and save `atlas.EncodeToPNG()`. Inspect the strip at the 46-pixel guest card size before packaging. Run `python3 Authoring/ChristmasWardrobe/check_surfaces.py` to check the exported sockets, motion groups, palettes and atlas dimensions.

### Accessory motion

Each outfit has five fixed socket meshes and at least one independently moving detail. Use `moving_detail` with the pivot in the source socket's coordinates. Give repeated details separate group names and consecutive `candleIndex` values, which also select the motion phase. The exporter converts the pivot and optional hinge axis into game coordinates.

`WardrobeMotion` samples the attachment after the avatar animator. Ribbons, braids and cut flowers have different spring rates and travel limits. Pendants swing freely unless they specify a `motionAxis`, as Lumi's lantern does. These movements are local cosmetic effects and do not change the player collider. After exporting, turn the fitting model, take a step, stop, and check the attachment and rebound from behind as well as in front.

## Table drink assets

`Tripo/Drinks/tasks.json` records six H3.1 generation jobs. `Mod/Drinks/*.json` records source/runtime SHA-256, triangle counts, physical heights and texture sizes. Raw multi-million-triangle downloads are archived privately; the distributable meshes retain their Tripo colour atlases and UV seams after MeshLab texture-aware decimation. Weld identical geometric vertices before decimation while retaining per-corner UVs; independently collapsing UV-chart borders creates visible cracks. Repair isolated non-manifold joins before optimization and close only small residual repair holes. Reject new boundary edges or non-manifold output, and enforce a 20k-triangle ceiling (the current six exports are approximately 9k each). MeshLab flips incoming GLB V coordinates; the exporter flips them back before writing GLB (the Unity reader performs its own standard conversion).

Run `python Authoring/prepare_drinks.py /path/to/raw-exports` in an environment with NumPy, Pillow and PyMeshLab. Files are named Cocoa, Latte, Tea, MulledWine, Sparkling and Berry. Each model is metre-scaled with its base at zero. The plugin shares one mesh/material set per drink among five place settings.

`python Server/export_map.py . --ref HEAD --drinks-only` adds only the thirty existing Place anchors; it deliberately preserves the collision-map hash used by older native clients. Drink ownership is transient, resets on disconnect, and does not replace saved world progression.

## Room geometry and review

The 3D rooms combine four GLBs with a small layer of procedural architecture.
The south wing mesh in `Map/StarlightCabaret.glb` contains the repaired roof valleys.
`Mod/Venue/rooms.json` supplies the fitted detail across the estate and the three wing files. Opening a GLB alone
will omit that detail. The client builds one trim mesh per area during loading, reuses
seven finishes and keeps the existing colliders and light sources.

Run these commands from the project root with the tracked `Authoring/quest`
directory present. Regenerate the manifest after changing a GLB, a room layout or
a fixture. The baked wing supplies the instance names and dimensions.

    python3 Authoring/room_detail.py
    python3 Authoring/quest_lint.py
    python3 Authoring/verify_rooms.py
    dotnet build Mod/StarlightCabaret.csproj -c Release
    python3 Authoring/verify_rooms.py --built

The last check compares embedded resources byte for byte with the four local maps and
the fitted detail. A visual revision of the estate changes the GLB hash. Before
registering it in `GetNativeMapHash`, verify that the collision meshes, transforms,
sockets and game data are identical to the server-compatible revision. In this
revision only the south wing architecture mesh changed.

Blender 5.2 can inspect the combined geometry directly, without any original
generation assets. `--full` adds four corners and three ceiling views to each quest
room. Use `--before` to omit the runtime layer. The static preview uses approximate
lighting. Signs, active puzzles, physics props and dynamic effects run in game.

    blender -b --factory-startup --python-exit-code 1 -P Authoring/preview_rooms.py -- dist/room-review --estate
    blender -b --factory-startup --python-exit-code 1 -P Authoring/preview_rooms.py -- dist/room-review --full


## Animated estate on 2.28.2

The runtime models live in `Mod/Estate*.cs`. Their coordinates use the venue's
local frame in metres. The Foyer compass cycles through three personal trails.
The courtyard fox and ticket copies also respond locally. The bell sequence,
dispatches, orrery, prisms, station and village read the existing festival,
Midnight Post and Winterglass properties. No additional saved state is needed.
For an in-game review, use the configured interaction key at each stop.

* In the Foyer, try each route and look down for the arrows. Start the star in
  Ribbons, ring the low, high and middle bells in Hearth and light the courtyard beacon.
* Read the archive letter, the sleigh tag and the Observatory atlas. Rotate the
  telescope twice from its starting angle. Try bell, pine and moon on the chest.
* Punch the ticket, turn each prism in beam order, ring the Station bell,
  wait for the luggage screen and wind the Keeper's globe. Return to Tickets for a copy.

`RouteSights` and `RouteExtras` use a fitted sleeve for all nine villagers,
including the three skaters and the driver. The Meshy source atlas stays in
`Mod/Grounds/RouteModels.glb`. Rebuild the repaired coat, boots and running fox
from that file with Blender 5.2. The script writes the geometry and UVs to
`Mod/Grounds/RouteFigures.glb` and checks for open edges before export.

    blender -b --factory-startup --python-exit-code 1 -P Authoring/route225/fit_figures.py
    python3 Authoring/verify_rooms.py

`RouteModels` binds the head and boots to the shared meshes. `EstateRoute`
adds separate fox limbs, a two-part tail, sleeves, blades and the carriage.
The pond sits in the clearing beyond the trees at local (-43.6, -0.205, 36.4).
Watch all three skaters for a full ten-second lap and check the lanterns from
both banks. The train fox and the hand-painted courtyard toy have separate
animation controllers. Use the interaction key by the sleigh to greet the toy.

## Winter scenes in 2.29.2 and terrain in 2.29.0

See the [ground audit](GROUND_AUDIT.md) for measured seams, the export order and regression checks. Use the [Unity audit runners](UnityAudit/README.md) for isolated train, drink, footprint and multiplayer checks.

`Mod/WinterNight.cs` provides the room-clock schedule. Channels 1 and 3 run once per 65.536 s window. Channels 2, 4, 5, 6 and 8 run once per 131.072 s window. Channel 7 rotates the four outdoor events every 32.768 s, with a randomized start inside each slot.

`Mod/EstateWinter.cs` schedules the five encounters and handles positional audio. `EstateFlight.cs` animates a shared feather mesh on a pair of eight-section wings per bird. Both wings use positive scale. Mirror the sweep and elevation in local space. Check a full beat from the front and a bank from the side, including the glide and the return stroke. `EstateFrost.cs` controls the vortex, geodes and foyer mobile. `EstateCourier.cs` loads the flying carriage and animates the bells, stag and reins. Their geometry uses `EstateCraft.cs` for curved sections and a shared colour atlas. The powder and ribbon buffers in `EstateDrift.cs` are also used by the pond, lanterns, archive and wells. The effects have no gameplay colliders or server state.

Run `python3 Authoring/winter_coach.py` to rebuild `Mod/Grounds/MidwinterCoach.glb`. Its three material slots are lacquer and fabric, brass, then luminous glass. The model uses the estate frame and includes the parcels, runners and lanterns. The moving bells, stag and reins are separate. Check the hardware from below as well as from the side.

Run `python3 Authoring/foley.py` to rebuild the five embedded mono PCM16 cues at 32 kHz. Keep the flock score aligned with the wing phase and glide envelope in `EstateFlight.cs`, the ice and music box scores aligned with the strikes in `EstateFrost.cs` and the bells aligned with the 0.69 s stride in `EstateCourier.cs`. Use `python3 ci/package.py --build` to refresh the packaged client after changes.

For a visual check, watch from the north campfire, the east snowmen, the grotto approach, the station apron and the foyer doorway. Look for a clear doorway below the pendant, a powder crest near 9 s and the expanding ring on the last ice chord. Seek to the middle of a visit and compare with continuous playback. The same clock should give the same poses and trails. The foyer tune can overlap the outdoor channel, with its own nine-metre listening radius.

The interactive globe and game effects use the same recording bank. See
[the recording notes](Foley/README.md) for provenance, retuning and verification.

### Aurora Bells

`bell_score.py` supplies the casting pitches, six-note phrase and listening
tempo for both the model layout and the sampled score. Run
`python3 Authoring/foley.py` to regenerate the mono PCM sounds, then
`python3 Authoring/paint_routes.py` for the meshes and pivots. The hanging
instruments reuse the tea bell casting. Shutters, carousel, reindeer and pearls
have individual pivots. All mounts sit on existing structures.

Run `python3 Authoring/verify_routes.py` to check the packed meshes, pitches
and agreement with the native reach checks. If a hook moves, update the
matching anchor in `Server/src/activities.rs`. Measure 0.48 m down the rope,
scaled by the casting size. The Rust room test in `Server/src/hinge.rs`
exercises the full sequence, shared progress, restore and timed replay.

### Starfall Sleigh

`starfall.py` builds the three reliefs, sliding rods, velvet shelf, owl pilot,
sleigh and village panorama. Rebuild with the Aurora Bells commands above.
`Mod/StarfallSleigh.cs` reads the same room clock as the music window.
Pole 0 carries the star, 1 the sun and 2 the crescent. The front pole pauses
for 1.46 seconds of each two-second interval starting at 1.12 seconds.
The server accepts an additional 300 ms for delivery during the transition.
The player can carry a partially assembled team into another winding.

`owl.deer` stores the number of accepted stops. `owl.sleigh` dates the most
recent stop and, when the team is complete, starts the flight. A replay
updates just the clock. The native room owns both values. The regular
Photon room writes the two changes together. The harness leap stays local.

### Northern Flight

`sky_ride.py` builds the open-air setting, the three chimney seals, parcels
and the Stag of the North. The sleigh and team reuse the cabinet figures.
The village uses the existing `town` mesh, drawn only for the pilot in a
second layer 40 m higher, clear of the underground station's ceiling.
No new ground collisions are needed. Rebuild art with
`python3 Authoring/paint_routes.py` and sounds with `python3 Authoring/foley.py`.
Run `python3 Authoring/verify_routes.py` to compare the baked targets, game
and server route knots and new audio. The route loops every 32 seconds.
The bakery, clockmaker and post office are at knots 1, 3 and 5.

`Mod/SkyDelivery.cs` covers inputs and timing. `Mod/SkyRouteArt.cs` draws
the sleigh, team, falling parcels, delivery lights and finale. Its render
callbacks borrow the pilot's camera for one render and restore the original
pose and lens afterwards. Keep `Server/src/sky_ride.rs` in step with the
client when adjusting flight timing.
