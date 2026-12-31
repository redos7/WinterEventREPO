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

The Frostline Circuit shares a closed, graded centreline between the track mesh and both train bodies. The route includes a station straight, a snow cutting, a trestle above Glasswater Creek and the northern birch grove. Each fire and candle has an animated wick- or ember-anchored mesh. The tree lights run on eight emissive circuits. The sky uses a camera-centred star field with twelve independently animated banks, drifting aurora and cirrus layers, and an opaque, closed lunar mesh. Authoring/starfall_route.py builds the snow shed, ice arcade and bell crossing. (The shed stays in the GLB and is switched off: see The snow tunnel.) Mod/CabaretLevel.cs registers the dedicated level. CabaretCartography.cs creates the native handheld map floor markers, rail outline and room volumes.

## Sound editing

The 13 stereo takes in `AudioSources/` include their original Unity AI JSON metadata. All were generated in Unity 6.6 with ElevenLabs Sound Effects V3. Run `python3 Authoring/prepare_audio.py` to rebuild the mono 44.1 kHz PCM16 assets. The 43 footsteps cover oak, snow, gravel, ice, wool carpet and ceramic tile. The other nine files in `Audio/` are three loops (fire, rolling train and background music), the train whistle, the crossing bell and four pitched handbell notes. The Join button reads its chime from `Mod/JoinArt/JoinChime.wav`.

The handbell take has a dominant frequency of 1581 Hz. The export tunes it to the four pitches used by the game (392, 494, 587 and 784 Hz). The crossing uses one separate strike played at three speeds. The shorter train whistle and exhaust are fallbacks only.

The 16-second preview in `UnityAI-Soundcheck.wav` plays the carpet and tile steps, the four handbell notes, the three crossing pitches and the Join chime.

## Christmas player presets

The 49 GLBs in `Players/Christmas/` contain the authored wearables. Each node's `extras.cosmeticParent` names its moving attachment on the R.E.P.O. player. The nodes have rest-pose transforms for viewing the whole outfit in a glTF editor, and the mesh coordinates are local to each attachment. The plugin uses the live player's shell, eyes and limbs. Each outfit shares a color palette and a metallic/roughness palette across its sockets. Luminous details use an emissive palette.

Rebuild the models with Blender 5.2 from the project root:

    blender -b --factory-startup --python-exit-code 1 -P Authoring/ChristmasWardrobe/build.py

Append character names after `--` to export specific costumes, for example `-- Noel Yelena`. The fitting renderer in `Authoring/ChristmasWardrobe/preview.py` accepts `--collection winter` for Otto, Finn, Lumi and Alba, or `--collection christmas-eve` for Noël and Yelena. Use `--collection guests` for the five 2.24.0 guest costumes. Export those models with `-- Mochi GingerSnap Spruce Cocoa Bandit`. The `ladies` collection uses `-- Pippa Odette Marta Vesper Belle` in preset order. The second row uses the `social` collection with `-- Kitty Pixie Ruby Cleo Nyx`. The third row uses the `new-year` collection with `-- Penny Runa Clementine Bijou Dasha`. All three rows keep the native eyes and leg movement. Paired hinges use indices 0 and 1, and Belle’s horses use 0 through 3 to time their rise and fall. The emissive triangles of the first two rows use dedicated shaders under `Authoring/FestiveShaders/Assets`, with the regular lamp pass as a fallback. The third row uses the lamp pass, tinted in `Mod/StaffWardrobeGlow.cs`. Rebuild the bundle with `python3 Authoring/FestiveShaders/build.py` using Unity 6000.3.28f1 with Windows Mono support. Staff collections `dj`, `operators`, and `hosts` add six role-only costumes each (see `ChristmasWardrobe/STAFF.md`). The Blender renderer can generate a studio contact strip with `--portraits`. Use a separate `--output` for that strip to keep the in-game portraits intact.

To export Гринч alone, pass `-- Grinch` to the Blender build script. Use `--collection grinch` for a fitting preview with the green enamel. Check that the eyebrow clears both eyes, the heart pulses on the clasp and the rear health display stays visible.

The menu and roster use the same 50-tile `Players/Christmas/SkinPortraits.png`. Keep tiles 1–49 in their original order, including the blank tile at 44. Гринч uses preset 61 and tile 50. Finery and host suits have separate portraits.

To recapture the strip, include `ChristmasWardrobe/FittingPortraits.cs` in the offline player probe. Allocate a readable RGB24 atlas measuring 6400 × 128 pixels without mipmaps. For each costumed tile, call `CabaretFittingPreview.Show` with the actual preset ID, allow two frames for the rig and shaders to settle, then set the rig yaw to −9° and render the fitting camera. Read the full 384 × 400 target into a readable RGB24 texture and call `FittingPortraits.Capture(camera, rig, frame, atlas, tile)` with the one-based tile number. After all portraits, call `atlas.Apply()` and save `atlas.EncodeToPNG()`. Inspect the strip at the 46-pixel guest card size before packaging. Run `python3 Authoring/ChristmasWardrobe/check_surfaces.py` to check the exported sockets, motion groups, palettes and atlas dimensions.

Дед Мороз (preset 62) and Снегурочка (63) do not use the GLB path. They are atlas suits like those of the host: `python Authoring/ChristmasWardrobe/frost_moroz.py rig.json work-dir Mod/HostSuits Authoring/HostSuitShader/Tex` writes `suit6.bin` and its four pictures, `frost_maiden.py` does the same for `suit7`. No Blender is needed, only numpy, scipy and Pillow. Then bake the bundles with `Authoring/HostSuitShader/build.py bundle`. Their menu portraits are `Mod/HostSuits/portrait6.png` and `portrait7.png`, not tiles of the strip.

### Accessory motion

Each outfit has five main socket meshes and at least one independently moving detail. Гринч also has a fur mesh on each arm. Author the fur along local X, positive for ArmLeft and negative for ArmRight before the game loader reflects X. The GLB node rotations lower the arms for fitting previews. The game supplies the arm pose at runtime. Use `moving_detail` with the pivot in the source socket's coordinates. Give repeated details separate group names and consecutive `candleIndex` values, which also select the motion phase. The exporter converts the pivot and optional hinge axis into game coordinates.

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

### The snow tunnel

The line runs through a snow tunnel south-west of the pond, s 59.65 to 99.2 along the rail: a gabled hall that begins behind the
sleigh's crossing, and an arcade past the great tree's square. It takes the place of the GLB's `Lantern snow shed`. The GLB
does not change, because its hash is the map's identity for saves and clients; `Mod/SnowTunnel.cs` draws the tunnel and
switches off the shed, eighteen spans of handrail and two line lanterns, unless the world does not list `snow_tunnel`.

Run in this order from the repository root (the sheet of wood needs NumPy and Pillow):

```sh
python3 Authoring/snow_tunnel_wood.py
python3 Authoring/snow_tunnel.py
python3 Server/export_map.py . --props-only
python3 Authoring/verify_tunnel.py
python3 Authoring/verify_ground.py
```

`snow_tunnel.py` writes `Mod/Grounds/tunnel.json`, the tunnel's cells in `Server/data/snow_roofs.json`, and its banks of snow and
strip of floor at the end of the parts `Grounds drifts` and `Grounds gallery deck` in `terrain.json`; every triangle before them keeps
its number, and a second run gives the same files. If you run `snow_grounds.py`, run these again afterwards.
`verify_tunnel.py` sweeps the coaches, the engine and a rider who leans 0.75 m out along the curve and fails if anything of the
tunnel comes nearer than 0.2 m, enters the 8.4 m of clear ground round the great tree, or crowds the crossing's sign.

### Undertide

The middle green panel on the inner wall of each pipe gallery leads onto
the same bridge. From its compass, walk south through the clock to the
inverted parlour or west down the slope to the lighthouse. The other two
arms return to the stairs. The boiler valves and orrery stay independent.

`routes.py` cuts the two openings. `undertide.py` and `tide_clock.py` build
the rooms, their supports and the beacon. The wall paintings and orbiting
lights in `Mod/Undertide.cs` have no collision. Their motion reveals the
actual floor and room behind each wall. Keep `Places.RecoveryHeight` in
sync with the incline and lighthouse if either floor moves.

Run these from the repository root. Use the incremental export so the
hand-authored fire sources and their prop indices stay in the map.

```sh
python3 Authoring/paint_routes.py
python3 Server/export_map.py . --props-only
python3 Authoring/verify_routes.py
python3 Authoring/verify_ground.py
python3 Authoring/verify_overlap.py
cargo test --release --manifest-path Server/Cargo.toml --test hidden_routes
```

Use the rebuilt client and `Server/data/cabaret.json` together. The tests
walk both routes from the snow and back, check the walls and guardrails,
and fail on a warp or discontinuity.

### Moon door

Go around the west side of the lineman’s lodge. The frame stands in a grove
at estate coordinates `(-42.25, -0.31, 24.35)`, facing south. Both sides of
the frame and the visitor stay at full size. The opening measures 1.9 × 2.6 m.
The posts and lintel are solid from either side. Walk through from the north
to stay outside, or approach from the south to enter the library.

`pocket_room.py` builds the frame, room and flock in the frame’s coordinates.
The off-axis camera draws the study through the opening. During a crossing,
the cameras clip the visitor at the sill. The main camera draws the room
directly when its four corner rays fit within the opening. Every position
uses ordinary world metres. Crossing changes the visitor’s collision group
and visible geometry while preserving their position and velocity.

When checking multiplayer, walk from 1.7 m south of the sill to 1.7 m
north, pause and walk back. Repeat with an adapter that omits `doorway`
from the compact event 186 and delay reliable event 189 by 200 ms.
The world still sends `doorway` in full snapshots and reliable updates.
Check the local camera as well as the host. Both should see one entry
and one exit, with no snow visible while standing in the library.
Walking through from the back must leave the visitor outdoors.

An absent `doorway` on the full player row means the world lacks the
library. A value of `false` means the visitor is outside and can enter.
The base venue hash alone cannot distinguish these cases. Install the
matching world, `Server/data/cabaret.json` and adapter on the host.

Keep `MoonDoor.Local` in `Mod/PocketLibrary.cs`, the fixtures in
`Server/export_map.py` and the packed snow in `snow_grounds.py` aligned.
The two spruces on the approach are in `Mod/Grounds/layout.json`. Keep
tree trunks clear of the floor plan including the snow behind the frame.

The upper room measures 7.5 × 7.9 m. The side aisles pass between the
spiral and the furniture. `moon_desk.py` builds the writing set, `moon_tree.py`
builds the fir and presents, and `moon_furnishings.py` builds the seating,
instruments, clock and drapery. The desk lamp moves with the writing set.
The planets rotate about the sun on the atlas. The clock shows each
visitor’s local time, with its pendulum driven by the game clock.

The `study` texture page gives the furnishings and instruments their own
3072 × 3072 atlas. The library walls, furniture and upper spiral cast
shadows across the three pages. `library_finishes.hpp` contains the
patterns for the carpet, clock, marbled crescent, atlas and archive tiles.
They use coordinates in metres, so moving the desk, clock or carpet may
require moving the corresponding pattern. The sideways room transforms
the atlas back into desk coordinates before shading.

`Mod/LibraryLight.cs` draws the lamp halos, shafts, glints, steam and
particles in a shared transparent mesh. It uses the door camera for a
view through the opening and the main camera for a direct view. Two
point lights illuminate moving players and props in direct views. Keep
their objects inactive between renders so opening the venue cannot
enable them in the snowfield. Adjust the effect locations alongside
the corresponding props in the authoring scripts.

### The Star Tide

Walk towards the brass rail on the carpet and look up as the vault opens.
The reveal is local to each visitor. It stays open for the rest of the
visit, including a trip to the archive, and resets on exit.

`Mod/StarTide.cs` drives both halves of the vault and two counter-rotating
galleries. `moon_sky.py` builds one gallery bay, repeated twelve times per
level, the star field and the eclipse. The whale from `moon_whale.py`
swims along its local +Z axis. The mesh retains a copy of its resting
vertices for the tail and flipper strokes.

### Archive of Lost Tides

Follow the three luminous arrows on the left of the carpet to the gap in
the railing. The first tread is 1.03 m left of the centreline and 3.8 m
from the sill. Two turns of the spiral descend 6.48 m into a 12 × 12 m
library. Four aisles lead to the ship, gramophone, hourglass and reading
octopus. Return by the same stairs. There is no change of coordinates.

`moon_stairs.py` draws the treads, rails, ceiling and planetary core.
`moon_archive.py` builds the shelves and exhibits. The bake also writes
`Server/data/library_stairs.json`. Each row contains the centre, full
dimensions, yaw and pitch of a box in the door frame. The pitch carries
local +Z down the slope and yaw turns it about Y. Each spiral has 48 steps
on 72 overlapping sloped surfaces. The server and client use the same boxes
for these ramps, railings, floors, walls, and the 12 lower furnishings.

`Mod/LibraryStairs.cs` swaps out the section of snow crossing the stair
opening while the local visitor is inside. The server assigns the grove
and library to separate collision groups. Walking under the entrance
or beyond the surface boundary on the lower floor keeps the visitor inside.

The staircases and the lower archive also have individual lightmaps.
`paint_routes.py` transforms the neighbouring meshes into each room's
coordinates and passes them to the baker as shadow casters. These faces
participate in the lighting calculation without occupying space on another
texture page. Moving parts stay out of the static shadows. The lamps use
seven visibility samples over each light source to soften shadow edges.
Keep the stair and furniture positions in sync when rebaking.

### The Clockwork Abyss

The blue spiral starts near the ship at door coordinates
`(-0.954, -6.48, 6.92)`. It descends 6 m to the first numbered landing.
Thirteen straight flights take you 3 m deeper apiece. The numbers on the
landings measure depth below the archive. The branches at 12 and 27 lead
to the sideways study and the clock. At 45, a ring of bridges connects
eight floating islands. Their decks sit 51.48 m below the study upstairs.

`moon_descent.py` supplies the layout, treads and rails. The lights and
furniture of the sideways study turn together in `moon_paradox.py`.
`moon_abyss.py` makes the inverted stacks, sky and rotating books.
`moon_inversion.py` builds the village and its walkways. The main camera
sees all the way down through real openings. `Mod/MoonAbyss.cs` moves
the books, whirlpool and clockwork independently of the walkable geometry.

### Through the clock

At 27 m, pass all three chimes to lift the dial. Cross the lower junction
and walk straight up the far bend. From the ceiling follow either fork
back down. The blue arrows lead around another lap. Follow the gold arrows
through the middle opening on the lower deck to return to the stairs.
The two turquoise stretches slow a jump on opposite sides of the loop.

Run `python3 Authoring/clock_tunnel.py` to rebuild
`Server/data/clock_tunnel.json`. This file uses the stair box format with
its origin at the well lip. The floor and ceiling are 10 m apart. Each
half turn uses 48 plates around a 5 m radius. Keep the axes at y = −22 m,
z = 93 m and z = 40 m in sync with both gravity implementations. The
middle lane at the near axle stays level. The clock rail in the original
stair bake stays in place on older hosts. Offline and on hosts advertising
`clock_tunnel`, the new plates replace it. `Mod/GearTunnel.cs` uses these
same plates for the deck, arrows and rails. Rebuild both binaries.

### Walking on the wall and ceiling

On the 12 m side branch, follow the gold arrows at the south edge of
the jetty. The red carpet curves onto the wall. At 45 m, walk across
the first island and follow the blue arrows straight ahead. At the end
of the half-loop the snow under the houses becomes the walking surface.
You can walk the upper circuit and return by the same curve.

`moon_paradox.wall_walk` and `moon_inversion.half_loop` place a collision
slab every 4.5 degrees. The two turns have radii 2.34 m and 3.813 m.
In coordinates relative to the well lip, the axes pass through
`(14.1, -9.66, -6.9)` and `(0, -41.187, -14.8)` along X. Keep these
values in sync with `Server/src/library_gravity.rs` and
`Mod/LibraryGravity.cs`. Local up points toward the axis. Jumps in the
study are limited to 5.5 m/s to keep the body clear of the bend’s centre.

The host and client predict in the visitor’s local walking frame. Each
snapshot carries a world centre, world velocity and local look angles.
The camera and interpolated guest models derive their rotation from
the same radial direction. Offline, `Mod/StockLibraryGravity.cs` rotates
the controller’s impulse and gravity only on the affected rigidbody.

`Mod/LibraryAcoustics.cs` interpolates seven reverb settings at the
local listener. Clock, page, bell and glass sounds use the effects bus.
The zone and emitters turn off when the listener leaves.

The door bake also generates `Server/tests/data/library_abyss_path.json`
with foot positions in door coordinates. The host test follows those
points and reverses the route using ordinary player commands. The art
checks probe the route for floor support and head clearance. Rebuild
both the client and host when changing the shared floor data.

When the exit is visible, the sky above the cornice has its own horizontal
aperture so you can still see the trestle and winter sky through the door.
This lens and the exterior doorway lens share layer 29. They run at
different times and share the main camera’s eye position.

`Server/src/doorway.rs` locates the opening from the lintel and records
which players crossed it.
Both the client and the server also embed `Server/data/library.json` at
build time. Each row gives the left, front, right and rear edges of an upper
furniture group in metres from the threshold. Rebuild both programs after
changing either file. Ship the map, world, adapter and client together so predicted
crossings can be replayed from the same state the server acknowledged.

```sh
python3 Authoring/paint_routes.py --moon-door
python3 Authoring/verify_village.py
python3 Server/export_map.py . --props-only
python3 Authoring/snow_grounds.py
python3 Server/export_map.py . --props-only
cargo test --release --manifest-path Server/Cargo.toml --test hidden_routes
```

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
