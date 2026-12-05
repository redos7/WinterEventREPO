# 2.20 integrated release gate

Final source checkpoint: `8ff0059`, version 2.20.0. Exact tested hashes: artifacts.json. Package rebuilt at the same checkpoint; packaged DLL and ZIP member match tested DLL exactly (`efa2021e55853eacfdec86263842648d6de02b8aea643ea586defdb2012c5938`). Later evidence/package commit does not rebuild the DLL.

## Final verification

- Combined Rust suite: 272 passed, zero failed, four intentionally ignored. World release build passed.
- Final C# build: zero errors, four pre-existing warnings.
- Ten real Direct3D11 game scenarios passed: DJ actual-pointer controls and independent monitoring; generated UI audio; stage roles; shipped props; complete quest evening including host console, wardrobe/roster, operator and train; connection lifecycle authority/dedupe/reconnect/fade; festive shop/economy/effects; repeated creaking floor; screen synchronization; native-feel movement.
- Native-feel: 1080 yaw checks, zero bob-steering mismatches.
- Screen: 19 flash/audio pairs, mean offset -22 ms, worst absolute offset 100 ms; continuous sound across segments, one decoder start/resync. This is a measured local run, not a universal latency guarantee.
- SDK bridge resilience: 13/13. World/adapter unchanged between this check and final client run. Adapter is paired a9417ab, binary a3fe113b..., not old shared main.
- Reviewed contact sheets show roster/console layout, shop/card presentation/effects and DJ controls/HUD.

## Integration defects and fixture corrections

Initial candidate e5b5d81 omitted the last UI commits dd15e70 and5e36e96. Actual pointer test reproduced frozen A/B headphone controls after a nested text dialog. Merged the full UI tail (including audit31957ca), retaining both pointer Harmony registrations and new UI-audio registration. Rebuilt and repeated all ten game scenarios on8ff0059. This is a product integration correction, not a waived assertion.

Other failures were diagnostic-only: quest fixture assumed a root MenuSlider and combined player-name/role label, pre-dating the new separate-column roster. It now checks child native slider, separate name/role/avatar, unchanged host controls and server gains. Presence fixture serviced SDK transport only every0.3s, then depended on absolute timing that either preceded join or followed the legitimate5.5s fade. It now services every frame and advances bounded phases on actual lifecycle events; all authority/dedupe/reconnect/fade assertions retained. Failed-run evidence is preserved in integrated/ and presence-fixture-failure/. No product relaxation was introduced for these fixtures.

## Scope and limits

All checks use a private isolated stand, serialized by /tmp/red-stand.lock. Source/probe patches and per-scenario runner/game/world/adapter logs are retained. Final screenshot and timing evidence is specific to this local game run. No60-client rendered stress test, perceptual60/120/144FPS certification, human listening judgment or optional Rapier certification is claimed. Plex-specific checks were completed earlier on the media feature; the final integrated run exercises screen synchronization, not a new Plex credential/library audit. Optional generated music remains authoring-only and is not auto-played over the DJ.

Publishing/deployment occur only after these gates; deployment requires zero humans/connections and preservation of saved progression/map identity.
