# The living fox

| What | From |
| --- | --- |
| Reference pictures (`side`, `front`, `rear`) | OpenAI ImageGen (gpt-image-2), after the picture of the earlier sleigh fox, [../estate/fox.png](../estate/fox.png), so that she stays who she is |
| Sculpt `fox1.glb`, 758,938 triangles, 35.7 MB, not in the repository | Meshy 7.5 through its own API, from the three pictures, 30 credits, 30 Dec 2026. SHA-256 `0be516dd24f209a0f0badbdfa1000a769b02bccaabc9f2745b7b88bcada9e791` |
| Mesh, eyes, lids, mouth, teeth, collar, bell, skeleton, skin, lie of the fur | [build.py](build.py) |
| Hairs seen from above | [strands.py](strands.py) |
| Voice, twelve sounds | [voice.py](voice.py): synthesised, no recording |
| Fur, skin and eye shaders | [Shaders](Shaders) |

    pip install numpy scipy pillow pymeshlab numba xatlas
    python build.py --sculpt fox1.glb --work /tmp/fox        # writes Mod/Grounds/Fox.glb
    python strands.py ; python voice.py
    python3 Shaders/build.py /path/to/Unity                  # writes Mod/Fox/fox-d3d11

`build.py` wraps the sculpt in one skin and lets the carved locks melt into calm forms, because real layers of fur lie on it. It cuts the
painted eyes out, sets balls behind the openings and lids over them, parts the lips along their line and builds what is behind. The bones warm the skin
(Baran and Popovic) with a hand on what may warm what; nose, brows and the corners of the mouth have bones of their own. Each vertex carries, in its
tangent, which way its hair lies and how long it is. The last part of the mesh is the coat: Unity draws it once more for every further material.

Movement is worked out in `Mod/FoxWay.cs` (line, speed, footfalls), `FoxActs.cs` (postures over time), `FoxBody.cs` (skeleton) and `FoxRig.cs` (joins,
weight, glances). These four know nothing of Unity's scene and run outside the game. `Server/src/fox_ways.rs` has the same line and strides:
`Server/data/fox_way.txt` holds numbers printed by the mod's code, and a test compares them.
