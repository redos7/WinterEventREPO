# Winterglass interiors and foxes

The rebuilt interiors are authored in [interiors.py](interiors.py). Regenerate the shared manifest from the checkout root. Run the verification again after rebuilding the client.

```sh
python3 -B Authoring/room_detail.py
python3 -B Authoring/quest_lint.py
python3 -B ci/package.py --build
python3 -B Authoring/verify_rooms.py --built
```

Coordinates are in metres, with Y up and positive Z toward the hall. Each room uses a single static mesh, grouped by finish. A panel has four corners. Repeating its last corner gives a triangle. Both sides have their own normals. The desk, wrapping star, bells, orrery, stamp, train, optics and miniature village retain their interaction positions. The opening checks use the player clearance inside each jamb. Keep the conservatory and quest batches outside `furnish`.

## Generated animals

| Usage | Authoring source | Runtime asset | Charge |
| --- | --- | --- | --- |
| Courtyard and miniature | Meshy Studio 7.5, Bellwood Fox, private textured generation from [fox.png](fox.png) made with [this prompt](fox-prompt.txt) | Bellwood.glb, 14,000 triangles | 45 Meshy credits |
| Running alongside the train | [Tripo Studio H3.5](https://studio.tripo3d.ai/workspace/generate/e82f916a-83e8-4ecf-b8f5-d72d2be0384d), [text prompt](tripo-prompt.txt), 4K GLB export | Vixen.glb, 15,996 triangles | 70 Tripo credits |

The private source downloads are identified by filename and SHA-256 in [Bellwood.json](Bellwood.json) and [Vixen.json](Vixen.json). The Meshy web export identified the job by name. The runtime files under `Mod/Grounds` contain their 1024 px colour maps. No provider account or network access is needed to play or build the project.

To rebake from the original downloads, install NumPy, Pillow and pymeshlab (tested with 2025.7.post1), then run the following commands with paths to the matching source files.

```sh
python3 -B Authoring/estate/foxes.py seated /path/to/Meshy_AI_Bellwood_Fox_20261214_texture.glb
python3 -B Authoring/estate/foxes.py runner /path/to/e82f916a-83e8-4ecf-b8f5-d72d2be0384d.glb
```

Reduction welds UV seams, simplifies each mesh with texture coordinates, seals two tiny openings on the running fox's brush and splits vertices by UV for the game. Check the topology and texture coordinates with `verify_rooms.py`. The pivots in `Mod/EstateFox.cs` are specific to these two silhouettes. Review the seated pose, a greeting, the miniature and both directions of the running stride after any rebake.
