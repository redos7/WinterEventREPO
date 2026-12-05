# Staff wardrobe (IDs 11–19)

Uses the established measured socket GLB exporter, native avatar wardrobe renderer and native menu controls. No new runtime library or paid asset service.

| Role | ID | Costume | Construction |
|---|---:|---|---|
| DJ | 11 | Аврора | Nordic knit, headphones, swinging crystal chimes and a string of warm and cool bulbs |
| DJ | 12 | Винил | Ribbed cap, cassette controls and a rotating record under a fixed pickup |
| DJ | 13 | Призма | Faceted visor, spinning chest crystal and seven illuminated bars on the back |
| Operator | 14 | Репортёр | Press cap, focusing camera, film bag and utility pockets |
| Operator | 15 | Нуар | Asymmetric beret, clapperboard and twin moving reels on a vintage camera |
| Operator | 16 | Эфир | Boom headset, moving level needle, transmitter and flexible aerial |
| Host | 17 | Гала | Emerald fan, swinging jewel, tuxedo and working seconds hand |
| Host | 18 | Конферансье | Braided tailcoat, gold epaulettes, spring-mounted feathers and ribbons |
| Host | 19 | Звездочёт | Orbiting planets, star lapels and a luminous constellation on a navy cape |

Rebuild with Blender `build.py --` followed by the model names in `staff.py`. `preview.py --portraits` emits a 19-tile atlas in stable preset order. Preserve IDs 1–10: the quest wardrobe draws only from these public outfits.

Each lamp triangle has one palette swatch. The exporter tags lit pieces. The loader adds a second submesh with those triangles only, using the built-in unlit sprite shader over the opaque depth pass. One property block per outfit tints material slot 1. The operator follows their own broadcast and the host follows the microphone.

The DJ meter reads the stereo decks before the microphone is mixed in. Listeners meter the individual DJ playback stream after network buffering. The remote mix includes the DJ microphone. Where available, the server's track and actor gate the meter. Bass attacks trigger a short hold and exponential decay. Accessory motion remains independent of the music. For a regression check, compare the lamp pass on a quiet frame and a kick, then verify silence and a held note do not cause repeated pulses.

Server authority: staff outfits require the exact assigned role. Admin reassignment clears an incompatible outfit to preset 1; local rendering and publishing apply the same fallback. Stored preference is retained for when the assigned role returns. Menu has guest and three staff tabs; locked previews are browseable but cannot equip.

## Compact player roster

`CabaretRoster` presents eight rows per page (eight pages at the 60-player capacity), with 22-unit portrait tiles, a plain-text ellipsized nickname, a separate server role label, the game's own local voice-volume slider/voice meter, and the existing host controls. Global moderation gain is shown below the role rather than appended to a potentially long nickname. The local player's redundant self-volume slider is hidden. Previous/next controls and an empty-state message handle roster changes without overflowing.

Create roster TMP labels as fresh GameObjects and copy only font/material/style. Do not instantiate the popup body-text GameObject: the roster list is its child, so that would recursively clone the list and all existing rows.

## Opt-in game verification

`staff-roster-probe.patch` extends the companion native-server `RoleViewChecks.cs` without changing its ordinary mode. Apply in an **isolated probe copy**, build it, and install the resulting diagnostic DLL only while holding the shared stand lock. Run the existing `--roles-only` harness with `RED_STAFF_VERIFY=1` for all nine role costumes, role denial/revocation, temporal RGB samples, game-rendered gallery/portrait tiles and roster checks; `RED_ROSTER_VERIFY=1` runs just the roster and final atlas checks. `RED_STAFF_OUT` can override the screenshot directory (include the trailing slash; the directory must exist and be reachable by Wine).

The roster checks first exercise actual peers, local voice gain and server moderation, then temporarily replace only the diagnostic client's membership/state with a 60-member UI fixture and an empty fixture. They restore the original state before returning to the wardrobe. This is a UI stress check, not a claim of 60 live network peers. Screenshot capture must settle for a frame before changing page: Unity captures at the end of the frame. For TMP Ellipsis, check `isTextTruncated` / rendered character count, not `isTextOverflowing` (which becomes false after truncation).
