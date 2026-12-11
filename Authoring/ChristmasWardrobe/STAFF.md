# Staff wardrobe (IDs 11–28)

Uses the established measured socket GLB exporter, native avatar wardrobe renderer and native menu controls. No new runtime library or paid asset service.

| Role | ID | Costume | Construction |
|---|---:|---|---|
| DJ | 11 | Аврора | Nordic knit, headphones, swinging crystal chimes and a string of warm and cool bulbs |
| DJ | 12 | Винил | Ribbed cap, cassette controls and a rotating record under a fixed pickup |
| DJ | 13 | Призма | Faceted visor, spinning chest crystal and a seven-band spectrum on the back |
| Operator | 14 | Репортёр | Press cap, focusing camera, film bag and utility pockets |
| Operator | 15 | Нуар | Asymmetric beret, clapperboard and twin moving reels on a vintage camera |
| Operator | 16 | Эфир | Boom headset, moving level needle, transmitter and flexible aerial |
| Host | 17 | Гала | Emerald fan, swinging jewel, tuxedo and working seconds hand |
| Host | 18 | Конферансье | Braided tailcoat, gold epaulettes, spring-mounted feathers and ribbons |
| Host | 19 | Звездочёт | Orbiting planets, star lapels and a luminous constellation on a navy cape |
| DJ | 20 | Ня | Cat ears, swinging twin tails, heart outlines, a tiny cat backpack and a pleated skirt |
| DJ | 21 | Сирена | Pearl drops, shell fan, scalloped skirt and a wave returning to the shell hinge |
| Operator | 22 | Полюс | Fur earflaps, expedition camera, telescoping lens, travel pack and bedroll |
| Operator | 23 | Импульс | Monitor, twin aerials, goggles and a radar sweep |
| Host | 24 | Маскарад | Venetian mask, peacock feathers and an opal pendant |
| Host | 25 | Маэстро | Powdered curls, piano keys and a swinging metronome |
| DJ | 26 | Искра | Seven independently lit mohawk locks and a lime fringe, cropped biker jacket and an animated lightning bolt |
| Operator | 27 | Ирис | Scarf bow, instant camera, moving print and a photo satchel |
| Host | 28 | Дива | Art Deco embroidery, bobbed waves, chandelier earrings and a vintage microphone |

Rebuild with Blender `build.py --` followed by the model names in `staff.py`. `preview.py --portraits` emits a 43-tile atlas in stable preset order. Preserve all saved IDs. The wardrobe quest draws from public outfits 1–10 and 29–43.

Each lamp triangle has one palette swatch. The exporter tags lit pieces. The loader adds a second submesh with those triangles only, using the built-in unlit sprite shader over the opaque depth pass. One property block per outfit tints material slot 1. The operator follows their own broadcast and the host follows the microphone.

The DJ meter reads the stereo decks before the microphone is mixed in. Listeners meter the individual DJ playback stream after network buffering. The remote mix includes the DJ microphone. Where available, the server's track and actor gate the meter. The exporter stores the beat channel for each lamp swatch in the material extras. An instance-local palette texture updates only when a value changes. Aurora sweeps two runs of eleven bulbs. Vinyl switches the two sides on consecutive hits. Prism reads seven octave bands at 63–4032 Hz, with five cells per column and a separate two-part visor accent. Искра reverses a three-segment bolt on alternate attacks and echoes it in the headphones. Channels 6–12 each light a whole lock of the mohawk, from forehead to nape. The number of lit locks follows stereo RMS over 20 ms, scaled from −48 to −6 dBFS. The locks go dark in reverse order. The fringe keeps its original lime dye. Test with a steady tone, opposite-phase stereo and a pause with no incoming buffers. Ирис uses one clock for the shutter light and the photo feed. Дива follows the stage microphone. Metering and playback share no writable audio data. Accessory motion remains independent of the music. For a regression check, compare the lamp pass on a quiet frame and a kick, then verify silence and a held note do not cause repeated pulses.

The server checks the assigned role. Deploy the updated server alongside the client for IDs 20–28. The role tabs group noncontiguous preset IDs while the atlas and network keep the original order. Admin reassignment clears an incompatible outfit to preset 1; local rendering and publishing apply the same fallback. Stored preference is retained for when the assigned role returns. Menu has two guest tabs and three staff tabs; locked previews are browseable but cannot equip.

## Compact player roster

`CabaretRoster` presents eight rows per page (eight pages at the 60-player capacity), with 22-unit portrait tiles, a plain-text ellipsized nickname, a separate server role label, the game's own local voice-volume slider/voice meter, and the existing host controls. Global moderation gain is shown below the role rather than appended to a potentially long nickname. The local player's redundant self-volume slider is hidden. Previous/next controls and an empty-state message handle roster changes without overflowing.

Create roster TMP labels as fresh GameObjects and copy only font/material/style. Do not instantiate the popup body-text GameObject: the roster list is its child, so that would recursively clone the list and all existing rows.

## Opt-in game verification

`staff-roster-probe.patch` extends the companion native-server `RoleViewChecks.cs` without changing its ordinary mode. Apply in an **isolated probe copy**, build it, and install the resulting diagnostic DLL only while holding the shared stand lock. Run the existing `--roles-only` harness with `RED_STAFF_VERIFY=1` for all eighteen role costumes, role denial/revocation, temporal RGB samples, game-rendered gallery/portrait tiles and roster checks; `RED_ROSTER_VERIFY=1` runs just the roster and final atlas checks. `RED_STAFF_OUT` can override the screenshot directory (include the trailing slash; the directory must exist and be reachable by Wine).

The roster checks first exercise actual peers, local voice gain and server moderation, then temporarily replace only the diagnostic client's membership/state with a 60-member UI fixture and an empty fixture. They restore the original state before returning to the wardrobe. This is a UI stress check, not a claim of 60 live network peers. Screenshot capture must settle for a frame before changing page: Unity captures at the end of the frame. For TMP Ellipsis, check `isTextTruncated` / rendered character count, not `isTextOverflowing` (which becomes false after truncation).

The model exporter stores opaque and translucent triangles as separate glTF primitives sharing the same vertex attributes. Kaspar's plume uses both primitives. Keep each primitive's material slot when loading an outfit. Staff lamps use an additional, final submesh for their independent lighting.
