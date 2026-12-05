# 2.20 PhysX migration close-out

Candidate: merged gameplay `92d88eb`; paired adapter `a9417ab` (`red/220-shop`). This is an audit, not a deployment. The shared adapter main/admin-build must not be substituted: shared main `982e8b3` still has the old 45-input/s refill. The paired adapter contains profile 3, the 50 Hz contract, 75-input/s refill, presence and festive allowlist.

## Reviewed paths

- Default engine is PhysX; Rapier remains an explicit non-default rollback feature, not this release's tested engine. `TICK_HZ=50`, process scheduler interval 1/50 s, physics STEP 0.019999992 is deliberately the captured Unity float. The motor uses 20 ms logical integration. Their tiny float distinction is covered by stock recorded trajectory parity; do not round the physics constant.
- Player mass 2 kg, impulse-based jump and extra downward impulse, idle/moving friction, crouch/tumble and seated state are unchanged by this audit. Server motion state and client prediction carry the motor history; repeated ACK simulation uses elapsed authority ticks divided by negotiated TickHz.
- Grab uses physics STEP, per-body mass and stock spring law. Minimum authored mass remains 0.25 kg; changing it is not a tick migration fix. Corrected its obsolete 30 Hz comment.
- Snow timers use TICK_HZ; reference drag interval 1/30 s is intentional: damping is raised to dt/reference-span so retained velocity per second is unchanged. Do not replace it with 1/50.
- Train acceleration/progress and clock use TICK_HZ; kinematic target initialization, boarding and retained-state placement have regression coverage in motion.rs.
- Quest timers, cup lifetime/refill, litter lifetime and snow assembly/expiry use TICK_HZ or ticks(seconds). Relay tick/7 selects a pseudo-random next symbol only after a separate seconds-based expiry; it is not a timer. Test traces expressed as ticks(old_count/30) preserve old duration. Corrected the quest countdown comment to TICK_HZ.
- Client props, guest interpolation, quest/media timestamps use negotiated tick rate. Cosmetic StageProps rope refresh at 30 FPS is independent of authoritative simulation. Motor profile3 and exact50Hz checks are already in the merged client and paired adapter.

No additional timing/physics defect was confirmed in these inspected migration paths. No gameplay constants changed solely to make tests pass.

## Integration defect fixed

The full suite exposed three wardrobe failures. Staff skins expanded MAX_COSTUME_PRESET to19, and the wardrobe quest drew from the same pool although guests are forbidden to wear11–19. This made generated puzzles impossible. The pool now filters through the existing guest authorization predicate (not a second hard-coded role mapping), preserving the unique-costume draw. Added a public-range assertion to the existing four-guest functional regression; the original costume actions and solve checks exercise the entire failure. Role permissions remain intact.

## Existing real-game evidence recovered

The merge carried an early audit report saying real-game validation was pending. Restored the final report from motion branch e588a41: native-feel passed, 1457 yaw checks with zero bob-steering mismatches, jump/landing, slide and three tumble/rise sequences; 1029 recorded frames, average39.6FPS. This is historical evidence for the motion checkpoint, not a claim that the final combined package has been tested. Evidence paths are in physx-client-audit.md.

## Remaining release gate

Parent must run combined game regression and package/hash validation with the paired adapter. This audit does not certify 60/120/144FPS perceived smoothness, a 60-player stress run, or the optional Rapier rollback backend. No production service/configuration changed.

## Fresh verification

- `cargo test --release` on this audited/fixed tree: 271 passed, 0 failed, 4 intentionally ignored measurements/audits. Full log: physx-server-tests.log. Quest74/74 and world11/11 pass; unit suite includes exact-role staff permissions. Updated old world-test expectation to distinguish restricted preset11 from invalid preset20.
- Captured-stock PhysX trajectory parity:7/7 pass over300 steps/case. Maximum positional deviation1.4509mm (2mm bound); walker0.0213mm, held prop0.0003mm. Machine-readable metrics in physx-parity-metrics.json and raw log in physx-parity.log. Physics code unchanged by wardrobe fix.
- `git diff --check` passes. No client runtime code or adapter code changed in this audit.
