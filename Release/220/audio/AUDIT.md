# 2.20 general audio follow-up

## Scope
Recovered the existing Unity AI masters and provenance from the integration tree's untracked Authoring/audio220 directory. No new generation, paid service, mixer, or SDK. Reused the game's menu feedback dispatch and SoundMasterGroup.

The generated UI confirmation now replaces the Action/Confirm menu sound only while CabaretPauseMenu.Active. Native feedback still supplies selection animation and controller rumble. Deny, Dud, Tick, hover and all non-cabaret menus retain their existing sounds. The stock sound invocation receives volume zero, avoiding an audible double tap; its own next invocation restores the ordinary default volume. One local 2D source, restart rather than overlapping PlayOneShot, 80 ms repeat cap, .3 gain, ignoreListenerPause for pause-menu use. Explicit zero-volume calls stay silent. No voice, DJ, cinema, ambience or economy changes.

The 30-second music master is retained under Authoring only, **not embedded or auto-played**: original placement intent could not be recovered (session memory search handler unavailable). Parent explicitly directed not to introduce background music over DJ. Choosing its eventual use remains unresolved; this is not a claim that a new music feature is finished.

## Asset preparation
Original UI master: 44.1 kHz stereo, .522 s, Unity AI preview peak -5.9 dBFS, -24.2 LUFS, zero clips/overs. Converted to PCM16 mono 24 kHz through ffmpeg, trimmed 40 ms pre-roll and 32 ms trailing tail to .45 s, added 5 ms fade in and 32 ms fade out. Converted peak approximately -9 dBFS before runtime .3 gain. Original files and exact Unity AI job/model/prompt metadata preserved.

## Checks
C# Release build passed: zero errors, four pre-existing warnings. Dedicated diagnostic fixture exercises the actual game's MenuManager.MenuEffectClick dispatch after joining an isolated native room. No production or owner session touched. Stand lock serializes the run. See runtime result below.

Two development runs correctly failed on missing UI feedback: first the new Harmony class lacked the project's explicit registration; second its helper name `Prepare` collided with Harmony's conventional preparation callback. Both are fixed (explicit registration and `EnsureSource` helper); these failed builds are not release candidates.

## Final runtime result
PASS in real Direct3D11 game: 8/8 grouped assertions (playback with advancing time; SoundMasterGroup route; mono .45s clip; 2D/pause/loop policy; gain .3; explicit zero-volume silence; denied action does not trigger custom sound; Confirm triggers). Tested DLL was built on base 92d88eb with this source patch, hash in tested-dll.sha256. No human listening judgement claimed. Final parent merged-build regression remains required. The fixture is diagnostic-only, not distributed. The final runner uses /tmp/red-220-shop-world and /tmp/red-shop-adapter-build/red-luxon-native, under /tmp/red-stand.lock.
