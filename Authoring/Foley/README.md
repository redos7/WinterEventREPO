# Recorded winter effects

The 61 stereo source takes in Takes were generated with ElevenLabs Sound Effects V3 through Unity AI. Each WAV has its original prompt, generation record and SHA-256 digest. Bank.json maps each exported clip to its sources. Names beginning with @ refer to the existing Unity AI coin, whistle, snow and wood recordings in Audio. The stereo sources stay out of the game package.

Run `python3 Authoring/foley.py` with NumPy installed to rebuild all 119 exports locally. Run `python3 Authoring/verify_foley.py --built` after a Release build to check every embedded recording and the 17 organ, safe and belfry pitches. `python3 Authoring/verify_routes.py` also checks the six-note listening puzzle and needs Pillow. These steps are offline.

The export filters rumble, trims attacks, adjusts playback speed, mixes recordings and limits peaks. The music box, ice and belfry parts reuse the 842 Hz glass strike. The carriage waltz keeps its 16 bars in Waltz.json. Bell timings follow bell_score.py. Braking uses the upper frequencies of the station arrival, drink splashes use the pour and pop, and snow impacts mix footsteps with a parcel thud. The two karaoke reactions use staggered hand-like impacts cut from the page turn and wood knock. The cheer adds the recorded brass victory sting.

The keeper's globe unlocks after the train arrives. Its shared timestamp controls the rotating village, two train laps, snowfall and 12-second spatial cue. A second press stirs the local flakes and taps a high glass note. The tap leaves the shared clock unchanged. The keeper room and its controls have no new server state.
