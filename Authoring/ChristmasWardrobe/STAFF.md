# Staff wardrobe (IDs 11–19)

Uses the established measured socket GLB exporter, native avatar wardrobe renderer and native menu controls. No new runtime library or paid asset service.

| Role | ID | Costume | Construction |
|---|---:|---|---|
| DJ | 11 | Аврора | Ivory knit shell, raised musical note, wired torso garland, padded headphones, contrasting sneakers |
| DJ | 12 | Винил | Dark bomber seams, watch cap, sequencer detail, retro padded headphones |
| DJ | 13 | Призма | Angular metallic chevrons, shaped visor and headphones |
| Operator | 14 | Репортёр | Field cap, peaked visor, stitched utility pockets, strap-mounted camera |
| Operator | 15 | Нуар | Asymmetric director beret, waistcoat, camera and talkback mic |
| Operator | 16 | Эфир | Production headset, radio with aerial, camera and broadcast jacket |
| Host | 17 | Гала | Teal evening tailoring, peaked lapels, bow tie, pocket watch chain, crest cap |
| Host | 18 | Конферансье | Wine tailcoat, topper, fringed epaulettes and double-breasted buttons |
| Host | 19 | Звездочёт | Ivory tailoring, star lapels and star circlet |

Rebuild with Blender `build.py --` followed by the model names in `staff.py`. `preview.py --portraits` emits a 19-tile atlas in stable preset order. Preserve IDs 1–10: the quest wardrobe draws only from these public outfits.

DJ emission uses the existing emissive palette and a shared material property block per attachment. Only emissive texels (headphone diffusers and garland) shift hue smoothly over 14 seconds. This is smooth RGB, not claimed beat tracking.

Server authority: staff outfits require the exact assigned role. Admin reassignment clears an incompatible outfit to preset 1; local rendering and publishing apply the same fallback. Stored preference is retained for when the assigned role returns. Menu has guest and three staff tabs; locked previews are browseable but cannot equip.

## Compact player roster

`CabaretRoster` presents eight rows per page (eight pages at the 60-player capacity), with 22-unit portrait tiles, a plain-text ellipsized nickname, a separate server role label, the game's own local voice-volume slider/voice meter, and the existing host controls. Global moderation gain is shown below the role rather than appended to a potentially long nickname. The local player's redundant self-volume slider is hidden. Previous/next controls and an empty-state message handle roster changes without overflowing.

Create roster TMP labels as fresh GameObjects and copy only font/material/style. Do not instantiate the popup body-text GameObject: the roster list is its child, so that would recursively clone the list and all existing rows.

## Opt-in game verification

`staff-roster-probe.patch` extends the companion native-server `RoleViewChecks.cs` without changing its ordinary mode. Apply in an **isolated probe copy**, build it, and install the resulting diagnostic DLL only while holding the shared stand lock. Run the existing `--roles-only` harness with `RED_STAFF_VERIFY=1` for all nine role costumes, role denial/revocation, temporal RGB samples, game-rendered gallery/portrait tiles and roster checks; `RED_ROSTER_VERIFY=1` runs just the roster and final atlas checks. `RED_STAFF_OUT` can override the screenshot directory (include the trailing slash; the directory must exist and be reachable by Wine).

The roster checks first exercise actual peers, local voice gain and server moderation, then temporarily replace only the diagnostic client's membership/state with a 60-member UI fixture and an empty fixture. They restore the original state before returning to the wardrobe. This is a UI stress check, not a claim of 60 live network peers. Screenshot capture must settle for a frame before changing page: Unity captures at the end of the frame. For TMP Ellipsis, check `isTextTruncated` / rendered character count, not `isTextOverflowing` (which becomes false after truncation).
