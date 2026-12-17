# Starlight Cabaret ground audit · 2.29.0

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
