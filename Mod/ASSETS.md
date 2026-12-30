# Starlight Cabaret — asset provenance and AI disclosure

**AI-generated content.** This mod contains assets made with generative AI tools.

## The author's statement (redos7, 16 Dec 2026)

- **3D models** were generated with **Meshy** and **Tripo**.
- **Sounds** were generated with **Unity AI** (Unity's generative audio tools).

This is the author's own statement about how the assets were made.

## Kuzma and Varya’s postcard

`Mod/Places/KuzmaAndVarya.jpg` is an original illustrated winter postcard generated with OpenAI ImageGen. The project’s Alba and Bram costume renders supplied the robot silhouettes. Kuzma wears a railway cap and Varya carries a lantern outside the hut. The loose card and the reading panel use the same image.

## Cat biscuit

`Mod/CatTreatArt.cs` generates the fish-shaped biscuit mesh and its baked crust texture at runtime. The market icon and the feeding animation use the same model.

## Portable bonfire

`Mod/BonfireArt.cs` generates the stone ring, logs, coals and surface textures at runtime. The shader source and Windows bundle builder are in `Authoring/Bonfire`. The fire uses the estate’s existing flame, smoke, spark and crackling sound effects.

## Estate ambience

`Authoring/Foley/cavern.py` synthesizes the two original 24 kHz PCM loops
`Audio/foley-tide-air.wav` and `Audio/foley-tide-glass.wav` from filtered noise and
tuned partials using the Python standard library. No external samples are used.

## Quest sound in 2.33.1

The four `Audio/quest_*.wav` scores and the three `Audio/foley-choir-*.wav` cues are original synthesized recordings.
The scores in `Authoring/quest_music.py` use Python and NumPy. The percussion and response cues in
`Authoring/choir_cues.py` use Python’s standard library. Both scripts render directly to PCM without external samples.

## Notification cards

`Authoring/notice_chimes.py` synthesizes the four `Audio/foley-notice-*.wav` chimes with the Python standard library.
`Authoring/notice_art.py` draws `Authoring/NoticeArt/*.svg` and renders them to `Mod/NoticeArt/*.png` with headless Chrome.
The engine, wheels, steam, glow and clock hands are the loading screen's (`Mod/LoadingArt/`), and the wagons share its chassis.
The semibot and the lettering are the game's own, looked up at runtime. No external samples or images are used.

## The prison

`Authoring/prison/room.py` and `bake.py` build and light the mine (`Map/Prison.glb`) in Blender with no outside models.
The Nutcracker and the Mouse King (`Mod/Prison/*.bin`) are 3D models made with Tripo through Unity AI from drawings made with
Unity AI (`gpt-image-2-6-flare`); `Authoring/prison/characters.py` cuts and rigs them. `Authoring/prison/sounds.py` cuts the
14 `Audio/foley-prison-*.wav` from Unity AI takes. The records are in `Authoring/prison/sources/` and `Authoring/Foley/Takes/`.

## What the repository's own records show

The repository keeps provenance records for part of the assets. They cover fewer files than the statement above, so the
numbers here are what the records cover, not more:

- Models: 90 model files (GLB) are embedded in the DLL. `Authoring/README.md` lists 17 Tripo task ids (plus one study),
  and `Tripo/` holds 22 original Tripo exports. One model (the shop cat) has a Unity AI record that names Meshy
  (`Mod/Grounds/StallCat.glb.unityai.json`, model `model3d-meshy-7-5-text-to-3d`). The venue, the estate, the quest
  wings and the costumes are put together by the repository's own Blender/Python scripts (`Authoring/`) around those
  generated props.
- Sounds: The mod embeds 257 WAV files from `Audio/` and a joining sound from `Mod/JoinArt/`. 7 have a Unity AI record next to them (`Audio/*.unityai.json`), and
  79 more Unity AI source takes live under `Authoring/*/`. Unity AI made them with ElevenLabs sound and music models
  (`elevenlabs-sound-effects-v3`, `elevenlabs-music-v2-5`). Other sounds, including footsteps and some effects, have
  no per-file record.
- Images: the mechanical stationmaster figure's picture (`Mod/Quest/stationmaster.bin`) was made with Unity AI
  (`gpt-image-2-6-flare`). The other 106 embedded PNGs (procedural surface textures, fire, sky, loading-screen and
  menu art, costume portraits) have no provenance records. The author's statement does not cover them.
- Fonts: eight Google Fonts under the SIL Open Font License 1.1, unmodified. Full texts are in `LICENSES-fonts.txt`.
- Not embedded: films, film posters and YouTube videos on the stage screen. The event server you connect to fetches
  those at run time, and its operator is responsible for them.

## Attribution

- Some models were created with [Meshy](https://www.meshy.ai/). Meshy asks free-plan users to credit it, and outputs
  made on a free plan are under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- Some models were created with [Tripo](https://www.tripo3d.ai/).
- Some sounds and one image were created with Unity AI (ElevenLabs and OpenAI image models through Unity).

The terms of those services apply in addition to the MIT licence (see `LICENSE` and `THIRD_PARTY_NOTICES.md`).
R.E.P.O. and its assets belong to semiwork and are not covered by anything in this package.
