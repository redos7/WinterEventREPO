# Winter estate · quest room review

15 December 2026 · Starlight Cabaret 2.28.3 · 22 activities

## What changed for a player

The highest priority was preserving a completed answer when a second input arrived. Two interactions arriving before the same physics step could index beyond the telegraph code, undo a completed sequence or penalize a team that had already finished. The server now keeps the completed state through the transition to the result. The photolab also keeps a correct answer until the next exposure.

On arrival the chalk used to hide the objective while it redrew the board. The new text appears immediately. A brass gauge below the board shows **time left above** and **team progress below**. Amber turns red in the last 30 seconds. Mint follows actual progress, including setbacks. The numbers, instructions and symbols carry the same information without relying on colour alone. The gauge travels with the lock on the night train.

The mission line tells the local player what to do now. Partners still have to talk. Codes, recipes, the catalogue, manuals and diagrams stay on their own surfaces. Gold corners identify the control that will respond to the configured use key. This uses the existing server reach rules. It adds no collision. The host retains the hint, level, skip and team controls. The patch leaves score values, time limits, spawns and collision boxes unchanged.

## Room findings and interventions

| Room | Play problem | Change to play and presentation |
| --- | --- | --- |
| 01 · Гардеробная · Wardrobe | Players could miss the change from searching to posing. | The search count gives way to the frame delivery prompt, then a timed costume and expression hold. Empty hiding places stop responding. The gauge separates the three phases. |
| 02 · Телеграф · Telegraph | A late repeat could run past the code. A generic goal gave both sides the same job. | The last digit latches. The reader dictates and the operator presses numbered controls with marked bases. The operator sees the count alone. |
| 03 · Сундук · Chest | The joint lift gave little feedback when a teammate let go or left. | Live hands and remaining carriers share one count. The prompt changes from lifting to releasing. The far plinth has corner lights and a brass landing ring. |
| 04 · Склад · Warehouse | The high button was hard to locate and a failed jump gave no measure of distance. | A dial surrounds the button. The HUD measures the gap to interaction range from the body, then confirms reach. |
| 05 · Котельная · Boiler | Team readiness was hard to judge from separate valves. Rounding could disguise overpressure. | Show how many gauges are in range, the actual band and simultaneous hold. Signs give high and low readings distinct marks. Hard hints explain shared steam. |
| 06 · Скрипучий пол · Creaking floor | A fall changes the path and crossing can swap the roles. Both changes were easy to miss. | Show the crossing number, active walker count and a short reroute or handover message. Chevrons mark only the finish. The gallery keeps the route. |
| 07 · Кладовая памяти · Memory pantry | A matched pair and a temporary reveal looked alike. Closed neighbours could catch a press. | Locked, exposed and paired drawers are distinct. A disabled target absorbs focus. The prompt counts pairs and tells players when to remember a mismatch. |
| 08 · Зеркальная галерея · Mirror gallery | Completing the beam did not explain which final action was left. Solo players could be told to stand on two plates. | The beam counter reserves the last step for the plates. The brass plates light when the receiver is reached. The required count follows the team present. |
| 09 · Мост · Bridge | Reaching the far lip did not explain how far to walk or who was missing. | A marked landing area and inward chevrons use the authoritative goal. The counter shows arrived players and the live total. |
| 10 · Оранжерея · Greenhouse | Water reaching the last tile could look like a working fountain even if the outlet faced the wrong way. | The meter follows the furthest connected column. The outlet changes only on confirmed flow. The prompt then asks the player to leave the circuit intact. |
| 11 · Кухня · Kitchen | It was easy to lose the next ingredient or hold it over the wrong surface. | Numbered recipe entries distinguish completed, current and remaining items. A marked counter shows where to release. Easy explains that only the wrong item returns. |
| 12 · Библиотека · Library | A worker could struggle to identify the delivery surfaces without the gallery catalogue. | Neutral corners and numbers mark the desks. The gallery reader gets a dictation prompt and the private colour list. No colour clue is painted onto a desk. |
| 13 · Тир · Snowball range | The right tub could be refused for the wrong turn. Two balls settling together could undo the final hit. | A short handoff notice survives the normal HUD refresh. Turn guidance follows the current rotation. Rim markers frame the tubs. The final correct hit is preserved. |
| 14 · Фотолаборатория · Photolab | A second press could erase a correct call. The hint assumed five calls at every difficulty. | Each exposure accepts one success. The reader sees the accepted symbol turn green. Both sides get the streak, actual target and remaining call time. |
| 15 · Тёмный погреб · Dark cellar | A previous longer run could leave extra symbols. Blind inputs could target dark marks. | The row clears unused positions, distinguishes entered marks and highlights the current slot. The use prompt requires a visible lantern mark. Final input is protected. |
| 16 · Звонница · Belfry | Background music competed with the melody. A late input could interrupt a completed round. | Personal music fades out. The prompt separates playback from response, respects the hard listening challenge and gives the answer length. Bases have matching trim. |
| 17 · Ночной рейс · Night voyage | Players tried the lock before a sign was eligible. A hint on the station board was out of sight. | The carriage lock dims while waiting. The key prompt and gauge travel with it. A hint explains where to aim. Extra input cannot erase the last symbol. |
| 18 · Почтовая суматоха · Mail rush | The dispatch total alone could not direct a player between lamp, orders and stamp. | Live prompts and hints switch at the stamp pad and when orders arrive. The gauge tracks deliveries against the level’s actual total. |
| 19 · Живые весы · Living scales | The doorway hid part of the gauge. A reader and a carrier needed different instructions. | The slate sits above the lintel. The reader directs the team. A stage and timed hold replace the carry prompt as the load settles. Easy uses the public needle. |
| 20 · Сейф · Safe | Small adjacent controls and changing roles made miscommunication costly. | Smaller focus brackets fit the safe. The vault player describes the device, the archivist reads the matching rule. Module progress fits the narrow archive board. |
| 21 · Снеговик · Snowman | Height alone could reveal a hard blueprint from a stack in the yard. The hint assumed a fixed key. | The blueprint requires gallery height and position. Near-camera snowflakes are capped at 0.9% of the viewport so that they do not blot out the hint. The HUD changes from rolling to dressing and holding, and the hint uses the configured key. |
| 22 · Кёрлинг · Curling | The lobby still advertised the second team after the join window closed. | The invitation expires at the server deadline. End, side, stone and sweeping prompts follow the match. A wide gauge sits above the score. |

## Verification

| Check | Evidence |
| --- | --- |
| Server | 449 passed, 14 ignored, 0 failed in the isolated offline release suite. The 82 quest tests include repeat entry, exposure latching, solo and paired mirrors, live chest grips and a departing carrier. Two process tests require local sockets. |
| Targeting | Scripted gaze checks rejected 107 distant attempts, 25 reverse-facing attempts and 25 phase-locked attempts. A matched drawer stopped responding while a closed drawer remained available. |
| Reading the first frame | In the sampled arrival window the baseline had visible objective glyphs on 1 of 22 boards. The updated set showed 22 of 22. This compares a short chalk transition, not a permanent blank board. |
| Difficulty coverage | Two guest slots, 22 rooms, three levels, hints off and on. 132 starting states were rendered and checked for missing props, hidden glyphs, truncation and a nonempty next action. Six additional hard partner views tested the telegraph, floor, library, photolab, safe and snowman roles. |
| Physical layout | The placement lint checked 248 authored models with zero findings. All 449 wing colliders matched both authoritative maps. Client-only trim uses render meshes. |
| Sound | The in-game probe started the music and both effects. The belfry reached zero score volume. Offline analysis of the mastered files measured true peaks of −2.0 dBFS for progress, −2.1 for retry and −2.9 for music. |
| Scope | The offline game copy runs the Built-in renderer at 1280 × 720 with a scripted camera, two server guest slots and a local presentation probe. The frame gallery includes staged drawer and completed beam states. Mission text is read from the game's prompt function. Steam was offline and the stock menu input manager logged errors. This leaves live multiplayer input, voice-chat balance and full human playthroughs to verify. |

The original captures use `72490cd`. The release checks use `a1620e2` with the committed physics changes and this quest work. Separate in-progress train edits are excluded from the review binaries. A separate copy including the in-progress train edits also compiled and passed 452 server tests with 14 ignored. The review package keeps the checkout’s existing version. It does not replace the installed game or the tracked release parts.

## Reproduction

- Run `python3 Authoring/quest/prepare_audio.py` with FFmpeg on PATH. The stereo source music is trimmed and folded to a 21-second loop. The two mono effects remove leading silence and add a short rising or falling answer. The game reads the 44.1 kHz PCM files from `Audio`.
- Run `python3 Authoring/quest_lint.py`, then `dotnet build Mod/StarlightCabaret.csproj -c Release -p:UseSharedCompilation=false` and `python3 Authoring/verify_rooms.py --built` on a machine with the game assemblies.
- From `Server`, run `cargo test --locked --release --test quest` for the activity tests, then `cargo test --locked --release --no-fail-fast` for the world suite.
- For a manual pass, start a two-guest team on each level. Check both sides of the separated rooms before requesting a hint. Compare the board to the server count, request the hint, play one correct and one incorrect action, then skip and restart. Listen for the return of the estate music. In the belfry, repeat one hard phrase by ear.

## Visual review

The art direction keeps painted walnut and brass on the fittings. Deep teal frames the instrument. Gold picks out time and current actions, mint marks accepted work, and red signals urgency. Lighting and camera behaviour use the estate’s existing conventions.

These are visual judgments on the room presentation from the gameplay camera. Each pair is the baseline followed by the updated frame, on a five-point scale.

| Area | Before | After | Evidence |
| --- | --- | --- | --- |
| Palette discipline | 3 | 4 | The slate title, team line, gauge and floor marks share the same three accent colours. |
| Style uniformity | 3 | 4 | The newer archive, post and rink boards use the same clockwork fittings as the older rooms. |
| Lighting depth | 3 | 3 | Existing lamps retain their warm pools and the cellar stays dark. Emissive trim keeps the controls readable. |
| Silhouette | 3 | 4 | Gold brackets separate a selected control from its neighbours. The cap, dark boots and circular surround remain distinct at board distance. |
| UI intentionality | 2 | 4 | The title and team line are separate. Long hints use a smaller line. The scales gauge clears the lintel. |
| Feedback visibility | 2 | 4 | The board answers immediately. The gauge, clock rim and moving figure reinforce progress and retry sounds. |

### Build and capture notes

- Review the local `dist/quest-audit/index.html` for paired frames, the six partner views, the listening controls and the eight-second demonstration. The capture uses a manually moved camera and staged steps. Its music and effects were mixed against the captured frames for review.
- The Windows BepInEx mod (100,937,099 bytes compressed) is in `dist/quest-audit/StarlightCabaret-2.28.3-quest-review.zip`. It requires the matching world for the new counters and input fixes. The local macOS arm64 world process and map (3,677,468 bytes compressed) are in `dist/quest-audit/Cabaret-world-macOS-arm64-quest-review.zip`. They use the existing Luxon transport. Both archives are for local testing. No service was deployed. See `checks.json` beside the archives for SHA-256 checksums and per-room results.
- The assembly in the review ZIP was byte-compared to the test player’s DLL. `python3 Authoring/quest/verify_feedback.py --built` checks PCM endpoints and sample counts, provenance hashes, the stationmaster atlas, triangle indices, skin weights, pose rotations and embedded bytes.
- The compact stationmaster file contains one skinned mesh, a 512-pixel colour atlas and an idle clip sampled at 24 Hz. One local figure follows the team. It tilts on a correct step and shakes on a retry. The board and server continue to work independently of the figure.
- The Unity CLI AI plugin was upgraded to 0.4.0-beta.1 and the mirrored skills refreshed. A temporary Rust toolchain, copied game files, a separate CrossOver bottle and an offline probe were used for verification. No additional Unity project package, installed game change or project-wide organization default was needed.

The Unity review used the mid-project guidance for art direction, character motion, the playable loop, game feel, audio and the visual scorecard. The references were `art-direction.md`, `character-motion.md`, `playable-loop.md`, `game-feel.md`, `game-audio.md`, `visual-scorecard.md` and the CLI generation, model, rig and preview guides. The existing Built-in renderer, player controller, lighting, camera, lobby and network services were retained. There was no separate Unity Editor player export. The review used the installed player assemblies and the offline game copy.

Unity 6.3 API references used for the offline checks and audio routing include [LoadScene](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/SceneManagement.SceneManager.LoadScene.html), [timeScale](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-timeScale.html), [runInBackground](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-runInBackground.html), [AudioMixer](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Audio.AudioMixer.html) and [AudioMixer.SetFloat](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Audio.AudioMixer.SetFloat.html).

## Asset provenance and credit record

Unity AI generated the transparent stationmaster reference with GPT Image 2.6 Flare, two 0.8-second source effects with ElevenLabs Sound Effects V3 and a 24-second instrumental with ElevenLabs Music v2.5. The raw takes, concept, Tripo rig, animated GLB and provenance sidecars are in [sources](sources/). The mastered files have no clipped samples. The score has no silent padding or sample jump across its seam. The effects start within 3 ms.

Both attempts to turn the reference into a textured model through Unity AI failed at the provider. The free job recovery calls also failed. Those Unity jobs supplied no mesh. The successful direct Studio workflow below used a separate account balance.

| Step | Job or source | Confirmed credits | Additional amount counted against the cap |
| --- | --- | ---: | ---: |
| Concept | Keeper.png | 10 | 0 |
| Two feedback sounds | Step.wav and Slip.wav | 4 | 0 |
| Music | Nocturne.mp3 | 27 | 0 |
| Tripo P2, provider timeout | `01a279f6-40a2-7752-84c2-b0f3ee1c80ca` | Unconfirmed | 243 |
| Tripo H3.5, provider failure | `01a27a0a-c535-7b7d-be4e-d1c04741872a` | Unconfirmed | 128 |

The last redos7 Unity AI balance check showed 381 available. The confirmed charge was 41. Neither failed job returned an explicit release marker. Reserving both worst cases for the session ledger used 412 of the 422 approved credits and left 10. This is a spending safeguard, not a report of a 412-credit debit.

### Tripo Studio MCP and local motion

[StationmasterRig.glb](sources/StationmasterRig.glb) preserves the original export, including the 2K colour map and 67-joint Unity biped. [Stationmaster.glb](sources/Stationmaster.glb) adds a front-facing four-second idle in ordinary uncompressed glTF geometry. The animated copy is suitable for import without a Meshopt decoder. The local Blender prototype remains available as [Clockwork.glb](sources/Clockwork.glb).

| Direct Studio step | Result | Studio charge seen |
| --- | --- | ---: |
| Smart Mesh P2 from Keeper.png, texture enabled, 10,000 triangle target | Model `01a27a33-d7e5-79bb-af4a-d1f302e7ec9f` | 100 + 10 |
| Unity biped | Rigged model `01a27a37-30b1-7a13-a91f-77d97b65cd7b` | 20 |
| Biped idle | Task `01a27a37-8ec4-72a4-ba33-0dca09a91c6c` expired without a clip | 0 |
| GLB export | Export `01a27a43-c138-7d19-8963-1c1c3b02b0c9` | 0 |

The separate Studio workflow used 130 credits. The balance went from 2,890 to 2,760, matching the three fulfilled charges in usage history. No paid retry was submitted. The Unity sidecars trace the source concept through the Tripo and Blender steps. Only the concept came from Unity AI in this chain.

The game uses **Tripo geometry, texture and rig with locally authored motion**. The head turns, the shoulders swing and the boots stay planted. The endpoints coincide. The compact mesh has 6,728 vertices, 10,164 triangles, a single material and 96 poses. Combining rigid descendants into seven transforms saves 161,280 bytes. Across all poses the largest vertex displacement relative to the full skeleton was under 0.000001 of model height. The embedded asset is 500,720 bytes.

The Unity preview reported one skinned draw, zero ground gap and 380 open edges on the assembled toy, including at cuffs, boot tops and trim. It is a display mesh with no physics role. The in-game close-up and board views showed no visible gaps. The eight-second demonstration uses the same figure and staged success and retry events.

To reproduce the animated copy and game asset, run the following with Blender 5.2.2 and FFmpeg on PATH.

```sh
blender -b --factory-startup --python-exit-code 1 -P Authoring/quest/keeper_idle.py
blender -b --factory-startup --python-exit-code 1 -P Authoring/quest/prepare_keeper.py
python3 Authoring/quest/verify_feedback.py
```

The last command verifies reviewed hashes back through the concept, original Tripo export and local animation. Re-exporting can change container metadata. Preserve the original and its sidecar when changing a take and use `unity ai sidecar derive` for the new file.
