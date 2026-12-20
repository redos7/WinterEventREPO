# Starlight Cabaret ground audit

## Footprint edges at the courtyard and station · 2.33.7

The two remaining dry contacts were at the transparent edge of a footprint. The courtyard heel crossed a paving bevel between support rays. At the station, the snow drift passes below the gravel at a seam. The outer edge of a running print crossed this narrow patch.

| Location in venue metres (X, Y, Z) | Step and yaw | Dry samples before → after | Approximate minimum clearance on the ground plane |
| --- | --- | ---: | ---: |
| Courtyard (−9.889137, 0, −22.569140) | Left walk, 170.25470° | 41 → 0 | 2.2 mm |
| Station (20.858070, 0.01662, −27.870000) | Right sprint, 292.80450° | 9 → 0 | 3.0 mm |

The check clips the perimeter against the same triangles and height range used by the decorative surface mask. At changes in support near hard ground, it bisects the interval down to 0.5 mm. When only the rim fails, an inset of 4 mm on each side of the short dimension preserves the centre and aspect ratio. The narrowed footprint must pass all support checks again. If it fails, a heel or toe can still make a smaller impression.

### Reproduction and checks

- Start at each position with no earlier tracks. Check snow under the foot and call the regular step logic with a heading rotated clockwise from the positive X axis around Y. The sprint includes its usual 4 cm toe offset. Read the two final triangles after fitting and lifting. Sample both axes at 241 positions including both endpoints. Check the entire quad regardless of opacity. All 116,162 points in the two corrected prints landed on snow.
- Compare the recorded outline with the projected courtyard paving triangles or the part of the station drift at or below the floor. The estimates in the table use the recorded vertex precision and nearest horizontal distance. Both corrected footprints have zero projected overlap. Their centres shifted less than 0.01 mm at measurement precision. The two impressions kept about 88% and 92% of their original areas.
- Move the foot centre in 2 mm increments over ±20 mm on each horizontal axis. Repeat for walking, sprinting and crouching where the centre is supported. All 2,394 trials around these two positions passed. In 2.33.6 there were eight courtyard and eighteen station contacts with dry ground in the same sweep.
- Repeat the three main estate passes from 2.33.6. The grid and faces, edge cases and earlier routes covered 405,102 placements with no missing marks or dry contact at any tested point, including the outer margins. Separate tests covered 1,470 synthetic corner and slab placements, 360 headings on the grotto strip, 73 opposing pairs, ten plank and body controls and 88,104 Snowman yard contacts.
- In the separate 41 × 41 check, the previously reported Glasswater clearance point is on snow. The 241 × 241 check there measured up to 41.016 mm vertically from the original foot plane and 29.002 mm along the shifted sprint toe normal, at zero opacity. The alignment of that slope is unchanged.

These were isolated Unity tests. They sample the map and do not exhaust every possible heading, stacked trail or live multiplayer condition. The original large grid test under CrossOver wrote all 276,361 results and its completion marker, then required manual shutdown. The other suites exited normally. The 2.33.3 server remains compatible.

### Batch audit shutdown

The [footprint audit runner](FootprintAudit/README.md) now waits for the test scene to load, takes a single physics snapshot and requests quit as soon as the two output files close. Progress is still flushed during the sweep. The launcher checks the player has exited and the tables are complete before recording `DONE`. A 30-second shutdown timeout preserves the results and flags the run as failed.

Two full runs with the packaged 2.33.7 client under CrossOver exited normally after 230.3 and 229.2 seconds. Unity logged physics cleanup and input shutdown for both. Each covered 252,995 sites and 276,361 placements. The two new placement tables matched byte for byte. Compared with the original audit, 13 placements had recorded surface heights that differed by up to 0.05 mm. The horizontal locations and headings matched. There were no missing prints or dry samples. The runner changes only affect testing.

## Remaining footprint coverage · 2.33.6

The isolated Unity survey filled in 142,419 previously untested columns on a 25 cm grid over the 95 × 103 m estate. Combined with the earlier 14,141 columns, that covers all 156,560 grid positions. The survey also used 39,398 extra triangle centres on the authored snow meshes. These are finite samples of the playable area. The client still merges dense trails and fades old steps.

| Estate check | Eligible snow contacts | Boot placements | Failed visible treads |
| --- | ---: | ---: | ---: |
| Additional grid and face samples | 151,268 | 276,361 | 0 |
| Creases, transitions and paving, three gaits | 24,543 | 73,629 | 0 |
| Previously tested routes | 12,818 | 55,112 | 0 |
| Total steps, including overlapping routes | | 405,102 | 0 |

The tests use a fresh mark at each heading. The grid starts at X −45.94 and Z −69.87 in venue metres and checks separate height layers, a standing capsule and a snow normal with Y of at least 0.57. Each new grid contact gets two perpendicular headings. Each extra triangle gets one. Test the two lifted triangles of each mark against vertical support at 121 points or more. The visible tread uses at least half opacity in the footprint atlas. A missing mark, an unsupported tread, penetration beyond 0.5 mm or clearance above 40 mm counts as a failure. The three main passes measured visible clearance from 3.404 to 36.499 mm.

Two edge probes touched hard ground only at the transparent outer edge of the texture near (−9.889, −22.569) and (20.858, −27.870). A separate 41 × 41 check of 2,100 selected steps, including artificial edge cases, also found a 40.482 mm gap outside the visible tread. All painted points passed. Ice, paving, overhangs and melted ground have separate eligibility checks. For example, 107 former snow contacts on the earlier routes are now correctly excluded from boot placement.

### Recheck the repaired areas

- Walk, sprint and crouch across the Frostline deck edge. Test (11.06, −64.87) and (37.06, −3.12), where the exposed drift is only millimetres above the deck. Check the crossing near (−8.137, −19.946) while sprinting. Keep the heel on the snow when the toe reaches the paving. Also test two level slabs with a 12 mm slot, then join them. The 1,470 artificial trials are separate from the estate count.
- At the grotto, follow the edge of the visible floor. The 5 cm strip near (−37.69, −61.87) accepted a partial mark at all 360 integer headings. Both 135° and 315° gave a 26 × 34 mm contact with 14.999 mm clearance. Check the rear snow passage while crawling.
- Walk the roof above the icehouse. All 401 previously obscured test positions now have a boot mark and exposed roof snow. Clipping the decorative triangles against the roof planes found no intersections. Minimum clearance beneath the roof was 4.55 mm. Collision heights are unchanged.
- Check the octagonal beacon plinth, wagon and greenhouse steps, belfry base, firewood, lodge and blue ice arches. The footprint mask uses their static triangles above the snow. Tree branches and the feathered outer edge of the melt effect can overhang visible snow.
- In the Snowman yard, the three gaits produced 75,164 marks on snow and correctly skipped 12,940 contacts. All 3,223 additional landing, kick and compressed snow marks produced in the fixture stayed on visible snow. All 188 skating quads stayed on curling ice. Quest room collision still matches all 449 server boxes.
- Reversing direction on the steep bank still gives matching vertices and normals across the 73 test pairs. Moving a plank over a step blocks it, moving it away restores the impression. All ten plank and body controls passed.

The changes affect local rendering. The server stays on 2.33.3. The audit used a local Unity test player. Live multiplayer timing, untested positions between probes and other graphics configurations can still differ. The large CrossOver survey player stalled during shutdown after writing its completion marker and all results. It was closed manually. The packaged client completed the earlier routes and yard checks and exited cleanly.

## Estate and quest footprint audit · 2.33.5

The survey covered the estate in an isolated Unity player. The map spans 95 × 103 m. A metre grid used X + 0.31 and Z + 0.63 offsets from integer coordinates. Extra half-metre samples covered the lodge, railway, station, observatory and northern banks. The pass also tested the previous crests and 1,250 selected fold coordinates from adjacent terrain triangles. At each location, separate vertical layers were considered. A clear standing capsule, an exposed snow surface and an upward normal of at least 0.57 were required for a boot placement.

At 12,925 eligible locations, rotate a 0.26 × 0.34 m walking print from +X around +Y. Use 0°, 45°, 90° and 135° on the grid and add 22°, 67°, 112° and 157° at folds and earlier regression sites. Clear old impressions between trials. Check an 11 × 11 grid on each rendered quad against the ground directly below. Interpolate the two triangles in double precision before converting to Unity positions. Score the visible tread using its atlas opacity, and check the margins separately.

| Result per attempted step | 2.33.4 | 2.33.5 |
| --- | ---: | ---: |
| Missing | 3,138 | 0 |
| Crosses a hard surface, ice or air | 42 | 0 |
| Clips more than 0.5 mm below the surface | 26 | 0 |
| Floats more than 40 mm above the surface | 1,425 | 0 |
| Supported | 50,909 | 55,540 |

Each step counts once in the order shown. These are sampled outcomes. The final pass also had no failed checks in the transparent margins. A separate set of 2,056 open contacts exercised both directions with walking, crouching and sprinting. The 78 intentional omissions were in the campfire melt zone. Existing marks in a crowded path still merge and fade.

### Changes and controls

- Check both triangles at their drawing height. On a smooth surface the renderer can use fewer probes. At a sharp fold it tries a smaller patch and can project the heel or toe straight down. Reject unsupported powder around the step independently of the boot.
- Check the lip of the creek near (−17.69, −0.225, −27.37) and the embankment near (−13.354, 1.482, 24.046). Also repeat the previous 73 pairs of opposite headings.
- Place a loose plank at (37, −0.28, −29). The plank should block steps and rolling tracks. Move it aside to restore the snow. Keep walking on ice, clean decks and sheltered ground free of boot prints.
- In the Snowman yard, compare the rendered surface against the path beside the east fence, the crossing, the west wall and the gallery. All 187 tested boot and rolling mark centers were visible after reshaping 22 decorative drifts. The previous geometry buried 14 of them. The gallery stays dry.
- Skate the curling sheet for 14.4 m. The test recorded 155 blade marks on ice and none on wood. All 449 quest collision boxes match the server.

## Opposite footprints on the Glasswater bank · 2.33.4

The partial print search previously tried the left side of the foot first. Turning around reversed the order of the candidate patches on the ground. At (−39.5, 3.09, −63.6), this moved the center of the impression by 103.93 mm between 45° and 225°. The smaller change in height came from resting on two different parts of the bank.

Use one orientation for the search and put the toe and heel back in walking order once the mark has been fitted and separated from older marks. Compute partial corners relative to the contact point before adding the world position. This keeps the corner on the same triangle when it coincides with the footfall. The normal and depth limits, full-size footprint rules and server physics are unchanged.

### Checking the result

In a staged Unity player, get the point and normal once from the bank at the coordinates above. Clear the last impression between samples. Stamp a 0.26 × 0.34 m boot at that point, starting along world +X. Rotate around +Y in 5° increments and compare each heading with its opposite. Match corners 0 and 2, and 1 and 3. The forward direction must reverse while the normals stay attached to their original corners.

For each impression sample an 11 × 11 grid on the two triangles, including the shared diagonal. Use integer interpolation weights and double precision before converting each sample to Unity coordinates. That way, summing the same four world positions in opposite orders cannot move the sample through rounding. Measure clearance along the bank normal.

| Heading | Peak in 2.33.3 | Peak in 2.33.4 |
| --- | ---: | ---: |
| 45° | 22.756 mm | 17.910 mm |
| 225° | 17.896 mm | 17.910 mm |
| Difference | 4.860 mm | 0.000 mm |

All 36 pairs were also tested by reversing the original forward vector. A separate mirrored 45° and 225° pair brought the total to 146 impressions. The regression pass covered 43 locations, 12 edge cases, 32 headings on earlier missing prints and 16 headings on the creek and high bank. All 103 kept their expected outcomes.

Across the 36 independently rotated pairs, peak clearance and corner normals matched at every angle. The largest difference in a corresponding vertex position was below 0.008 mm. At 45° and 225° the vertex positions also matched exactly.

## Footprints and snowball contact · 2.33.3

### Glasswater

A footprint can fail the full-size projection when the two sides of a ridge slope away from the boot. Try a smaller, rounded impression on the supported part of the step. Check the middle, corners, edge midpoints, surface normals and clearance before drawing it. A second static collider through the patch rules it out. If an otherwise valid print needs more than 25 mm of lift to clear a fold, prefer the smaller impression when it fits.

In a staged Unity player, repeat the step at the following estate-local coordinates. Each of these eight locations lost its footprint in 2.33.2. Each now leaves a print. Four additional headings per location produced 32 marks, up from one. The 43-location pass produced all 35 expected snow impressions and left eight dry locations clear. Twelve controls cover edges, open air, hard ground, walls and curbs.

| X | Y | Z |
| ---: | ---: | ---: |
| −16.875 | 2.443 | −60.125 |
| −15.875 | 2.218 | −60.625 |
| −6.375 | 2.097 | −65.875 |
| −14.875 | 2.049 | −61.375 |
| −9.375 | 1.981 | −64.875 |
| −13.875 | 1.915 | −62.125 |
| 0.125 | 1.810 | −67.125 |
| 5.625 | 0.940 | −67.625 |

At the creek near (−27.125, −0.225, −28.375), the previous mark ranged from 11.2 mm below the surface to 90.8 mm above it. The new impression stays 15 mm above it at the 121 sample points in each of eight directions. This is the normal drawing offset.

On the high bank at (−39.5, 3.09, −63.6), the peaks at 135° and 315° dropped from 61.5 to 25.9 mm. At 45° and 225° the highest points are 22.8 and 17.9 mm respectively as the impressions fit different patches of the slope. The 25 ordinary prints kept their original vertices to six decimal places.

### Winterglass and the lodge

The server and client check the first solid below the ball, skipping its own collider. Start 5 cm above the center so a small ball can still find the surface on a fast landing. A snow mesh is valid only where it supports the ball. A flat field must match the top of a fixed surface within 1 mm. Keep the same exclusions for ice and shelter, and exclude swept paving on the courtyard slab. This check controls rolling and landing behavior. Hand packing uses the existing player footing rules.

The server test `rolling_on_wood_does_not_gather_the_snow_underneath` sets down a ball of radius 120 mm, then rolls it at an initial 2 m/s for 18 physics ticks. The test checks actual travel and the support under the ball throughout the roll.

| Support | Radius gain in 2.33.2 | Radius gain in 2.33.3 |
| --- | ---: | ---: |
| Lodge floor | 12.24 mm | 0 mm |
| Loose plank | 12.23 mm | 0 mm |

The three roof walks 30, 55 and 90 mm above snow and the swept lane each added zero. The open snow control gained more than 5 mm. The test `the_first_surface_at_the_winterglass_ramps_decides_whether_a_ball_finds_snow` also checks two ramps and four snowy slopes, including the 15 mm gap at (9.6, 3.625, −35.62).

The staged Unity check used radii of 0.2 and 0.6 m at 32 sites, including a board-to-snow transition. No powder appeared on wood or swept paving. Both layers at the Glasswater embankment accepted snow contact. Eight additional checks with the center of a 0.1 m ball 1 cm inside the surface distinguished snow from wood and paving. The server drop test checks ice, snow, walls and gentle set-downs across five sizes.

## Estate snow · 2.33.2

The 95 × 103 m estate has a continuous supporting surface, with two cuts for the service stairs. The missing snow was on higher surfaces. The octagonal observatory alone left players at the four outside corners standing 31 cm above what they could see.

A staged Unity comparison with 2.33.1 projected readable opaque triangles onto a 5 cm grid over the playable rectangle. These figures measure the top visible surface in that projection. Overhangs hide surfaces below them. Packaged meshes that Unity cannot read back need separate visual and collider checks.

| Previous top surface | Change in the projection |
| --- | --- |
| Frostline slate walk | 95.12 m² of snow along the open edge |
| Frostline painted snow strip | 92.66 m² of fitted drift on top of the strip |
| Ballast and platform tiles | 0 m² newly covered |
| Courtyard stone | 8.95 m² under the new banks |
| Creek frost | 11.78 m² under the banks and around tree trunks |
| Walnut over the archive stairs | 15.98 m² under the new roof cap |
| Observatory interior tiles | 0 m² newly covered |

The ground and rail snow uses the same triangles for drawing and collision. The server indexes the projected faces in metre cells and tests the actual height on each layer. The trestle edge at (−36.815388, −31.929947) has snow at both 4.127 m and −0.192 m. Interpolating between these two heights used to lose the upper contact.

The four new banks outside the observatory reach the diagonal glazing. The front of the station bank meets the raised apron. The platform, photo booth, skating pond and freight routes retain their original clearances. Keep the courtyard parcel stack level and leave the open bend north of Glasswater flat enough to build snowmen.

Glasswater keeps all 3,731 original faces. The server splits snow and frost from bare rock and fittings, and batches the static roof walks with the roofs to stay within 16 mesh slots. The frosted creek retains normal traction. The skating pond remains slick. The client uses separate surfaces for hard footsteps on the roof walks and snow on the slopes.

### Rebuilding the snow

Use the fitted deck in the shipped server map. Changes to the station roof classification also require the Places bake in `Authoring/routes.py`. Run these commands from the checkout root.

```sh
python3 Authoring/snow_grounds.py
python3 Server/export_map.py . --props-only
python3 Authoring/verify_ground.py
python3 Authoring/verify_map.py
cargo test --manifest-path Server/Cargo.toml --release --locked
```

The ground check walks the slab boundaries and open mesh edges, tests exposed and indoor corners, and reconstructs the original Glasswater face winding from the estate GLB. The map check compares the Places collider faces and surface flags and requires the original model sources. The server tests settle players on the new snow and adjacent dry surfaces, attempt packing, and check the two snow layers above the creek.

## Earlier ground checks · 2.29.0

The estate has continuous base support across its 95 × 103 m playable rectangle. The snowfield collision boxes meet at a height of −0.31 m. The visible base covers the same area. The original base already passed this check. The defects were in the surfaces above it.

| Check | Before, at 7029531 | After |
| --- | --- | --- |
| Exposed snowdrift edges at the map boundary | 261 edges up to 23 cm above the plain | 0 |
| Exposed edges along the west crawl tunnel | 44 edges, 12 mm above the plain | 0 |
| Drift and embankment faces coincident with the plain within 0.1 mm | 737 | 0 |
| Folded seams on the railway bank, counted as repeated directed edges | 82 | 0 |
| Downward-facing walkway triangles south of Frost Halt | 3 | 0 |
| Steepest drift triangle | 72.1° | 48.2° |
| Snow covering the belfry signpost base | 1.24 m | 0 m |

The railway embankment still has steep sides up to 76°. Its walkable road deck peaks at 23.6°. The generator flags tight clearances near samples 91, 117 and 210. Downward probes against the final meshes found all 64 pond rim points and all five signpost centres clear. The separate bridge puzzle keeps its 4.6 m opening. The voyage activity uses the train on the main map.

## Reproduce the checks

Run from the repository root. The ground check needs only Python 3. The existing map and room checks also use the original Tripo and authoring files, which may be outside a sparse checkout.

```sh
python3 Authoring/verify_ground.py
python3 Authoring/verify_map.py
python3 Authoring/verify_rooms.py
python3 Authoring/verify_surfaces.py
cargo test --manifest-path Server/Cargo.toml --locked --release
```

The ground check partitions the base and each quest floor at the exact edges of their supporting rectangles. It compares the shipped client and server meshes, checks triangle orientation and exposed boundaries, and projects the pond and sign locations onto the terrain. It does not establish that every slope is climbable.

## Rebuild after editing

Export props first if the layout changed. Snow generation reads the current colliders for clearance and shading. Clearings in `Mod/Places/places.json` are now baked into the terrain before normals are generated. The exterior walkway adjustment is applied to the same vertices on both sides of the network. The original GLB and its identity are unchanged.

```sh
python3 Server/export_map.py . --props-only
python3 Authoring/snow_grounds.py
python3 Authoring/crawlway.py
python3 Server/export_map.py . --props-only
python3 Authoring/verify_ground.py
python3 ci/package.py --build
```

Use the matching `Server/data/cabaret.json` with the new client. The native world reads this file on startup. The map identity check alone cannot distinguish the old snow surfaces.

## Verification limits

The native world suite passed 470 tests with 14 ignored. The isolated Unity 6000.6.2f1 test sampled 12,000 scene updates, checked repeatable poses after clock seeks, and rendered the event models with test lighting. The preview uses isolated models and the generated cues. A live multiplayer walk-through and a listening test in the game's final mix remain unverified.
